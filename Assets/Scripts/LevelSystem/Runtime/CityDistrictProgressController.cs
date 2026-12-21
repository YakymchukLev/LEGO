using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LegoPuzzle.Runtime
{
    /// <summary>
    /// Splits BuildCity into painted districts (1..13) + roads/cars unlock layers.
    /// </summary>
    [DisallowMultipleComponent]
    public class CityDistrictProgressController : MonoBehaviour
    {
        public const string CityRootName = "BuildCity";
        public const string RuntimeUiRootName = "CityDistrictWorldUI";

        [Serializable]
        public class DistrictDef
        {
            public string id;
            public string label;
            public Color color = Color.white;
            [Tooltip("Normalized rect inside city building bounds. x/y = min XZ, width/height = size XZ (0..1). y=0 is bottom of the painted map.")]
            public Rect normalizedRect;
            [NonSerialized] public readonly List<GameObject> members = new List<GameObject>(64);
            [NonSerialized] public Vector3 worldCenter;
            [NonSerialized] public Button worldButton;
            [NonSerialized] public Image worldButtonImage;
            [NonSerialized] public TextMeshProUGUI worldButtonLabel;
        }

        [Header("Scene")]
        [SerializeField] private Transform cityRoot;
        [Tooltip("If true, painted bottom (sector 1) maps to max Z. Auto-detected from houses when left default.")]
        [SerializeField] private bool invertNormalizedZ;
        [SerializeField] private bool autoDetectOrientation = true;
        [Tooltip("World Y offset above cityBounds.min.y for upgrade buttons (near ground).")]
        [SerializeField] private float buttonHeight = 0.55f;
        [SerializeField] private float buttonSize = 9f;
        [SerializeField] private float centerButtonSize = 11f;

        [Header("Districts (painted map 1..13)")]
        [SerializeField] private DistrictDef[] districts = CreateDefaultDistricts();

        [Header("Runtime UI colors")]
        [SerializeField] private Color lockedButtonTint = new Color(0.15f, 0.15f, 0.18f, 0.92f);
        [SerializeField] private Color roadsButtonColor = new Color(0.40f, 0.40f, 0.44f, 0.95f);
        [SerializeField] private Color carsButtonColor = new Color(0.20f, 0.55f, 0.95f, 0.95f);

        [Header("Sector build VFX")]
        [SerializeField] private GameObject sectorBuildVfxPrefab;
        [Tooltip("Prefab footprint that maps to scale 1. Lower = bigger effect.")]
        [SerializeField] private float sectorVfxReferenceSize = 10f;
        [SerializeField] private float sectorVfxScaleMultiplier = 1.85f;
        [SerializeField] private float sectorVfxMinScale = 2.5f;
        [SerializeField] private float sectorVfxMaxScale = 14f;
        [SerializeField] private float sectorVfxHeightPadding = 2.5f;
        [SerializeField] private int sectorVfxSortingOrder = 32000;
        [SerializeField] private float sectorVfxLifetime = 5.5f;

        private const string SectorBuildVfxAssetPath =
            "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Misc/CFXR Magic Poof.prefab";

        private readonly List<GameObject> alwaysOnObjects = new List<GameObject>(256);
        private readonly List<GameObject> roadObjects = new List<GameObject>(256);
        private readonly List<GameObject> vehicleObjects = new List<GameObject>(128);
        private readonly List<GameObject> roadFoundationUnderlays = new List<GameObject>(256);

        private Bounds cityBounds;
        private bool hasCityBounds;
        private bool classified;

        private Transform worldUiRoot;
        private Transform roadFoundationsRoot;
        private Button roadsButton;
        private Button carsButton;
        private int districtMask;
        private bool roadsUnlocked;
        private bool carsUnlocked;
        private bool initialized;
        private static readonly Color RoadFoundationColor = new Color(0.62f, 0.62f, 0.58f, 1f);
        private static Material sharedRoadFoundationMaterial;
        private static Sprite cachedUpgradeButtonSprite;
        private static Texture2D fallbackPuffTexture;
        private static Material mobilePoofMaterial;
        private const string SectorBuildVfxResourcesPath = "VFX/CFXR Magic Poof";
        private const string MobilePoofMaterialResourcesPath = "Materials/SectorBuildVfxFallback";
        private const string UpgradeButtonAtlasPath = "Assets/300Mind/2D Game UI Kit/Sprites/UI-pack_Sprite_1.png";
        private const string UpgradeButtonSpriteName = "UI-pack_Sprite_1_8";

        // CITY upgrade gem prices (Roads → sectors 1..13 → Cars).
        private const int RoadsUpgradeCost = 5;
        private const int CarsUpgradeCost = 30;
        private static readonly int[] SectorUpgradeCosts =
        {
            8, 10, 12, 14,   // 1-4  warm-up
            16, 18, 20, 22,  // 5-8  mid
            25, 28, 32, 36,  // 9-12 noticeable
            45               // 13 hero
        };

        public static CityDistrictProgressController EnsureInScene()
        {
            var existing = SceneLookup.Find<CityDistrictProgressController>(true);
            if (existing != null)
            {
                existing.Initialize();
                return existing;
            }

            GameObject city = GameObject.Find(CityRootName);
            if (city == null) return null;

            var created = city.AddComponent<CityDistrictProgressController>();
            created.cityRoot = city.transform;
            created.Initialize();
            return created;
        }

        private void Awake()
        {
            Initialize();
        }

        private void Start()
        {
            if (!initialized) Initialize();
            else ApplyAllVisualState();
        }

        private void OnEnable()
        {
            SaveDataService.OnReset -= HandleSaveReset;
            SaveDataService.OnReset += HandleSaveReset;
            SaveDataService.OnLoaded -= HandleSaveLoaded;
            SaveDataService.OnLoaded += HandleSaveLoaded;
        }

        private void OnDisable()
        {
            SaveDataService.OnReset -= HandleSaveReset;
            SaveDataService.OnLoaded -= HandleSaveLoaded;
        }

        private void HandleSaveReset()
        {
            ResetProgressVisuals();
        }

        private void HandleSaveLoaded(GameSaveData data)
        {
            // After a full wipe OnReset already forced visuals; still re-sync from save.
            if (!classified)
            {
                initialized = false;
                Initialize();
                return;
            }

            ReloadFromSave();
        }

        public void Initialize()
        {
            if (initialized) return;

            if (cityRoot == null)
            {
                GameObject city = GameObject.Find(CityRootName);
                if (city != null) cityRoot = city.transform;
            }

            if (cityRoot == null) return;

            // Always refresh layout to the painted 1..13 map (avoids stale serialized rects).
            districts = CreateDefaultDistricts();

            LoadSave();
            ClassifyCityObjects();
            EnsureWorldUi();
            ApplyAllVisualState();
            // Upgrade buttons only while CITY explore is open.
            SetUpgradeButtonsVisible(false);
            initialized = true;
        }

        /// <summary>
        /// World-space ROADS / CARS / sector buttons — visible only in CITY explore mode.
        /// </summary>
        public void SetUpgradeButtonsVisible(bool visible)
        {
            if (worldUiRoot == null)
            {
                Transform existing = cityRoot != null ? cityRoot.Find(RuntimeUiRootName) : null;
                if (existing != null) worldUiRoot = existing;
            }

            if (worldUiRoot == null) return;
            if (worldUiRoot.gameObject.activeSelf != visible)
                worldUiRoot.gameObject.SetActive(visible);
        }

        private static DistrictDef[] CreateDefaultDistricts()
        {
            // Painted map, y=0 is the bottom of the city (sectors 1–2), y=1 is the top strip (13).
            //
            //   [################ 13 ################]
            //   [ 9 ][ 10 ][ 11 ][ 12 ]
            //   [ 5 ][  6 ][  7 ][  8 ]
            //   [     3     ][     4     ]
            //   [     1     ][     2     ]
            //
            const float left = 0.00f;
            const float midL = 0.49f;
            const float midR = 0.51f;
            const float right = 1.00f;
            const float q0 = 0.00f;
            const float q1 = 0.245f;
            const float q2 = 0.255f;
            const float q3 = 0.495f;
            const float q4 = 0.505f;
            const float q5 = 0.745f;
            const float q6 = 0.755f;
            const float q7 = 1.00f;

            return new[]
            {
                D("s1", "1", new Color(0.62f, 0.42f, 0.22f), new Rect(left, 0.00f, midL - left, 0.22f)),
                D("s2", "2", new Color(0.42f, 0.26f, 0.14f), new Rect(midR, 0.00f, right - midR, 0.22f)),

                D("s3", "3", new Color(0.20f, 0.45f, 0.95f), new Rect(left, 0.24f, midL - left, 0.16f)),
                D("s4", "4", new Color(0.48f, 0.22f, 0.85f), new Rect(midR, 0.24f, right - midR, 0.16f)),

                D("s5", "5", new Color(0.55f, 0.92f, 0.28f), new Rect(q0, 0.42f, q1 - q0, 0.22f)),
                D("s6", "6", new Color(0.20f, 0.78f, 0.28f), new Rect(q2, 0.42f, q3 - q2, 0.22f)),
                D("s7", "7", new Color(0.05f, 0.42f, 0.28f), new Rect(q4, 0.42f, q5 - q4, 0.22f)),
                D("s8", "8", new Color(0.15f, 0.75f, 0.90f), new Rect(q6, 0.42f, q7 - q6, 0.22f)),

                D("s9", "9", new Color(1.00f, 0.42f, 0.08f), new Rect(q0, 0.66f, q1 - q0, 0.22f)),
                D("s10", "10", new Color(1.00f, 0.58f, 0.08f), new Rect(q2, 0.66f, q3 - q2, 0.22f)),
                D("s11", "11", new Color(1.00f, 0.86f, 0.12f), new Rect(q4, 0.66f, q5 - q4, 0.22f)),
                D("s12", "12", new Color(1.00f, 0.92f, 0.28f), new Rect(q6, 0.66f, q7 - q6, 0.22f)),

                D("s13", "13", new Color(0.90f, 0.16f, 0.16f), new Rect(0.00f, 0.90f, 1.00f, 0.10f)),
            };
        }

        private static DistrictDef D(string id, string label, Color color, Rect rect)
        {
            return new DistrictDef
            {
                id = id,
                label = label,
                color = color,
                normalizedRect = rect
            };
        }

        private void LoadSave()
        {
            var save = SaveDataService.Instance != null ? SaveDataService.Instance.Data : null;
            if (save == null)
            {
                districtMask = 0;
                roadsUnlocked = false;
                carsUnlocked = false;
                return;
            }

            districtMask = save.cityDistrictUnlockedMask;
            roadsUnlocked = save.cityRoadsUnlocked;
            carsUnlocked = save.cityCarsUnlocked && roadsUnlocked;
        }

        private void PersistSave()
        {
            if (SaveDataService.Instance == null || SaveDataService.Instance.Data == null) return;
            GameSaveData data = SaveDataService.Instance.Data;
            data.cityDistrictUnlockedMask = districtMask;
            data.cityRoadsUnlocked = roadsUnlocked;
            data.cityCarsUnlocked = carsUnlocked;
            SaveDataService.Instance.Save();
        }

        /// <summary>
        /// Reloads unlock state from save and reapplies hide/show + buttons.
        /// Called after Settings "Reset progress".
        /// </summary>
        public void ReloadFromSave()
        {
            LoadSave();
            if (!classified)
            {
                initialized = false;
                Initialize();
                return;
            }

            ApplyAllVisualState();
            SyncUpgradeButtonsToExploreMode();
        }

        /// <summary>
        /// Hard wipe of city upgrades in memory + visuals (sectors / roads / cars).
        /// </summary>
        public void ResetProgressVisuals()
        {
            districtMask = 0;
            roadsUnlocked = false;
            carsUnlocked = false;

            if (cityRoot == null)
            {
                initialized = false;
                Initialize();
                return;
            }

            // Re-map so buildings that previously leaked into alwaysOn get sector members.
            ClassifyCityObjects(force: true);
            EnsureWorldUi();
            ApplyAllVisualState();
            PersistSave();
            initialized = true;
            SyncUpgradeButtonsToExploreMode();
        }

        private void SyncUpgradeButtonsToExploreMode()
        {
            var explore = SceneLookup.Find<MenuCityExploreController>(true);
            SetUpgradeButtonsVisible(explore != null && explore.IsExploreActive);
        }

        public static void ReloadAllFromSave()
        {
            CityDistrictProgressController[] all =
                FindObjectsByType<CityDistrictProgressController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                // Prefer hard wipe path used after Settings reset so in-memory unlocks cannot stick.
                all[i].ResetProgressVisuals();
                all[i].ReloadFromSave();
            }
        }

        private void ClassifyCityObjects(bool force = false)
        {
            if (cityRoot == null) return;
            if (classified && !force) return;

            alwaysOnObjects.Clear();
            roadObjects.Clear();
            vehicleObjects.Clear();
            ClearRoadFoundations();
            if (districts == null || districts.Length == 0)
                districts = CreateDefaultDistricts();

            for (int i = 0; i < districts.Length; i++)
                districts[i].members.Clear();

            RebuildBuildingBoundsAndOrientation();
            EnsureRoadFoundationsRoot();
            BuildMemberLists(createRoadUnderlays: true);

            ReclaimSector9EdgeBuildings();

            for (int i = 0; i < districts.Length; i++)
                districts[i].worldCenter = GetSectorFolderCenter(i);

            classified = true;
            Debug.Log(
                $"[CityDistricts] Mapped {districts.Length} sectors. invertZ={invertNormalizedZ}. " +
                $"roads={roadObjects.Count} cars={vehicleObjects.Count} alwaysOn={alwaysOnObjects.Count}");
            for (int i = 0; i < districts.Length; i++)
                Debug.Log($"[CityDistricts] Sector {districts[i].label}: {districts[i].members.Count} objects @ {districts[i].worldCenter}");
        }

        private void BuildMemberLists(bool createRoadUnderlays)
        {
            var roots = new List<Transform>(512);
            CollectAssignableRoots(cityRoot, roots);

            for (int i = 0; i < roots.Count; i++)
            {
                Transform t = roots[i];
                if (t == null) continue;
                string name = t.name;

                if (IsRoadName(name))
                {
                    roadObjects.Add(t.gameObject);
                    if (createRoadUnderlays)
                        CreateRoadFoundationUnderlay(t);
                    continue;
                }

                if (IsVehicleName(name))
                {
                    vehicleObjects.Add(t.gameObject);
                    continue;
                }

                if (IsLotFoundationName(name))
                {
                    alwaysOnObjects.Add(t.gameObject);
                    continue;
                }

                int districtIndex = TrySectorFromHierarchy(t);
                if (districtIndex < 0)
                {
                    Vector3 point = GetClassifyPoint(t);
                    districtIndex = FindDistrictIndex(point);
                    if (districtIndex < 0)
                        districtIndex = FindNearestDistrictIndex(point);
                }

                if (districtIndex < 0)
                    continue;

                districts[districtIndex].members.Add(t.gameObject);
            }
        }

        private int TrySectorFromHierarchy(Transform t)
        {
            Transform p = t;
            while (p != null && p != cityRoot)
            {
                if (p.name.StartsWith("Sector ", StringComparison.Ordinal))
                {
                    string suffix = p.name.Substring("Sector ".Length).Trim();
                    if (int.TryParse(suffix, out int number) && number >= 1 && number <= districts.Length)
                        return number - 1;
                }

                p = p.parent;
            }

            return -1;
        }

        private static Vector3 GetClassifyPoint(Transform t)
        {
            Renderer r = t.GetComponentInChildren<Renderer>(true);
            return r != null ? r.bounds.center : t.position;
        }

        private void EnsureRoadFoundationsRoot()
        {
            if (cityRoot == null) return;
            if (roadFoundationsRoot != null) return;

            Transform existing = cityRoot.Find("_RoadFoundations");
            if (existing != null)
            {
                roadFoundationsRoot = existing;
                return;
            }

            GameObject go = new GameObject("_RoadFoundations");
            go.transform.SetParent(cityRoot, false);
            roadFoundationsRoot = go.transform;
        }

        private void ClearRoadFoundations()
        {
            for (int i = 0; i < roadFoundationUnderlays.Count; i++)
            {
                if (roadFoundationUnderlays[i] != null)
                    DestroyImmediateSafe(roadFoundationUnderlays[i]);
            }

            roadFoundationUnderlays.Clear();

            if (roadFoundationsRoot == null && cityRoot != null)
            {
                Transform existing = cityRoot.Find("_RoadFoundations");
                if (existing != null)
                    roadFoundationsRoot = existing;
            }

            if (roadFoundationsRoot != null)
            {
                DestroyImmediateSafe(roadFoundationsRoot.gameObject);
                roadFoundationsRoot = null;
            }
        }

        private void CreateRoadFoundationUnderlay(Transform road)
        {
            if (road == null || roadFoundationsRoot == null) return;
            Renderer r = road.GetComponentInChildren<Renderer>(true);
            if (r == null) return;

            Bounds b = r.bounds;
            // Top of the slab sits on the road bed, so the footprint stays visible while the road mesh is off.
            const float thickness = 0.35f;
            float top = b.min.y + 0.04f;

            GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pad.name = "RoadFoundation_" + road.name;
            pad.transform.SetParent(roadFoundationsRoot, true);
            pad.transform.position = new Vector3(b.center.x, top - thickness * 0.5f, b.center.z);
            pad.transform.localScale = new Vector3(
                Mathf.Max(1.2f, b.size.x * 1.05f),
                thickness,
                Mathf.Max(1.2f, b.size.z * 1.05f));

            if (pad.TryGetComponent(out Collider collider))
            {
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }

            Renderer padRenderer = pad.GetComponent<Renderer>();
            if (padRenderer != null)
                ApplyRoadFoundationMaterial(padRenderer);

            roadFoundationUnderlays.Add(pad);
        }

        private static void ApplyRoadFoundationMaterial(Renderer padRenderer)
        {
            if (padRenderer == null) return;

            // CreatePrimitive defaults to Built-in Standard, which is often stripped on URP Android → magenta.
            Material mat = GetOrCreateRoadFoundationMaterial();
            if (mat != null)
                padRenderer.sharedMaterial = mat;

            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            padRenderer.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", RoadFoundationColor);
            mpb.SetColor("_Color", RoadFoundationColor);
            padRenderer.SetPropertyBlock(mpb);
        }

        private static Material GetOrCreateRoadFoundationMaterial()
        {
            if (sharedRoadFoundationMaterial != null) return sharedRoadFoundationMaterial;

            Material source = Resources.Load<Material>("Materials/RoadFoundationMaterial");
            if (source != null)
            {
                sharedRoadFoundationMaterial = new Material(source)
                {
                    name = "RoadFoundation_Runtime",
                    hideFlags = HideFlags.HideAndDontSave
                };
            }
            else
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                            ?? Shader.Find("Sprites/Default")
                            ?? Shader.Find("Standard");
                if (sh == null) return null;

                sharedRoadFoundationMaterial = new Material(sh)
                {
                    name = "RoadFoundation_Runtime",
                    color = RoadFoundationColor,
                    hideFlags = HideFlags.HideAndDontSave
                };
            }
            if (sharedRoadFoundationMaterial.HasProperty("_BaseColor"))
                sharedRoadFoundationMaterial.SetColor("_BaseColor", RoadFoundationColor);
            if (sharedRoadFoundationMaterial.HasProperty("_Color"))
                sharedRoadFoundationMaterial.SetColor("_Color", RoadFoundationColor);
            return sharedRoadFoundationMaterial;
        }

        private void RebuildBuildingBoundsAndOrientation()
        {
            hasCityBounds = false;
            Transform[] all = cityRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null) continue;

                // Include buildings + lot pads so park rows (3/4) sit in the correct normalized band.
                bool usable = t.name.StartsWith("Building", StringComparison.OrdinalIgnoreCase)
                              || IsLotFoundationName(t.name);
                if (!usable) continue;

                Renderer r = t.GetComponentInChildren<Renderer>(true);
                if (r == null) continue;

                if (!hasCityBounds)
                {
                    cityBounds = r.bounds;
                    hasCityBounds = true;
                }
                else
                {
                    cityBounds.Encapsulate(r.bounds);
                }
            }

            if (!hasCityBounds)
            {
                cityBounds = new Bounds(cityRoot.position, new Vector3(80f, 10f, 80f));
                hasCityBounds = true;
            }

            float midZ = cityBounds.center.z;
            int housesLowZ = 0;
            int housesHighZ = 0;
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null || !t.name.StartsWith("Building_House", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (t.position.z < midZ) housesLowZ++;
                else housesHighZ++;
            }

            if (autoDetectOrientation)
                invertNormalizedZ = housesHighZ > housesLowZ;
        }

        private void CollectAssignableRoots(Transform root, List<Transform> results)
        {
            // Prefer leaf-ish placed prefab instances: skip empty organizers, pick objects with Renderer in children.
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child == null) continue;
                if (child.name == RuntimeUiRootName) continue;
                if (child.name.StartsWith("_", StringComparison.Ordinal)) continue;
                if (child.name.StartsWith("Sector ", StringComparison.Ordinal))
                {
                    CollectAssignableRoots(child, results);
                    continue;
                }

                bool hasRenderer = child.GetComponentInChildren<Renderer>(true) != null;
                if (!hasRenderer)
                {
                    CollectAssignableRoots(child, results);
                    continue;
                }

                // If this node looks like a group with many building children, recurse.
                if (child.childCount > 8 && child.GetComponent<Renderer>() == null &&
                    !IsRoadName(child.name) && !IsVehicleName(child.name) &&
                    !child.name.StartsWith("Building", StringComparison.OrdinalIgnoreCase) &&
                    !child.name.StartsWith("Natures", StringComparison.OrdinalIgnoreCase) &&
                    !child.name.StartsWith("Props", StringComparison.OrdinalIgnoreCase))
                {
                    CollectAssignableRoots(child, results);
                    continue;
                }

                results.Add(child);
            }
        }

        private static bool IsRoadName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (IsLotFoundationName(name)) return false;
            return name.StartsWith("Road", StringComparison.OrdinalIgnoreCase)
                   || name.IndexOf("Sidewalk", StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Crosswalk", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsVehicleName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.StartsWith("Vehicle", StringComparison.OrdinalIgnoreCase)
                   || name.IndexOf("Ambulance", StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Taxi", StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Bus_", StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Police Car", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Ground plates / house pads that should stay visible even when a sector is locked.
        /// Park trees/benches are NOT included — they belong to their sector (esp. 3 & 4).
        /// </summary>
        private static bool IsLotFoundationName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            // Keep this list tight — broad "Ground"/"Terrain" substrings previously pulled
            // props into alwaysOn and left them visible after reset.
            return name.IndexOf("House Floor", StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Grass Tile", StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Concrete Tile", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsBuildingName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.StartsWith("Building", StringComparison.OrdinalIgnoreCase);
        }

        private void WorldToPaintedUv(Vector3 worldPos, out float u, out float v)
        {
            u = Mathf.InverseLerp(cityBounds.min.x, cityBounds.max.x, worldPos.x);
            v = Mathf.InverseLerp(cityBounds.min.z, cityBounds.max.z, worldPos.z);
            if (invertNormalizedZ)
                v = 1f - v;
        }

        private int FindDistrictIndex(Vector3 worldPos)
        {
            if (!hasCityBounds || districts == null) return -1;
            WorldToPaintedUv(worldPos, out float u, out float v);
            for (int i = 0; i < districts.Length; i++)
            {
                Rect r = districts[i].normalizedRect;
                if (u >= r.xMin && u <= r.xMax && v >= r.yMin && v <= r.yMax)
                    return i;
            }

            return -1;
        }

        private int FindNearestDistrictIndex(Vector3 worldPos)
        {
            if (!hasCityBounds || districts == null || districts.Length == 0) return -1;
            WorldToPaintedUv(worldPos, out float u, out float v);

            int best = 0;
            float bestDist = float.MaxValue;
            for (int i = 0; i < districts.Length; i++)
            {
                Rect r = districts[i].normalizedRect;
                float cu = Mathf.Clamp(u, r.xMin, r.xMax);
                float cv = Mathf.Clamp(v, r.yMin, r.yMax);
                float du = u - cu;
                float dv = v - cv;
                float dist = du * du + dv * dv;
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>
        /// Sector 9's block includes three edge buildings whose centers sit in the road gutter
        /// or the outer rim of a neighbor (terracotta corner, brown awning, yellow roof).
        /// Pull those into sector 9 without moving buildings that sit in another sector's core.
        /// </summary>
        private void ReclaimSector9EdgeBuildings()
        {
            if (!hasCityBounds || districts == null) return;

            int sector = -1;
            for (int i = 0; i < districts.Length; i++)
            {
                if (districts[i].label == "9")
                {
                    sector = i;
                    break;
                }
            }

            if (sector < 0) return;

            Rect home = districts[sector].normalizedRect;
            const float margin = 0.05f;
            Rect reach = new Rect(
                home.xMin - margin,
                home.yMin - margin,
                home.width + margin * 2f,
                home.height + margin * 2f);
            const float coreInset = 0.035f;

            for (int s = 0; s < districts.Length; s++)
            {
                if (s == sector) continue;
                List<GameObject> list = districts[s].members;
                Rect other = districts[s].normalizedRect;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    GameObject go = list[i];
                    if (go == null || !IsBuildingName(go.name)) continue;
                    if (TrySectorFromHierarchy(go.transform) >= 0) continue;

                    WorldToPaintedUv(GetClassifyPoint(go.transform), out float u, out float v);
                    if (u < reach.xMin || u > reach.xMax || v < reach.yMin || v > reach.yMax)
                        continue;

                    bool inOtherCore = u >= other.xMin + coreInset && u <= other.xMax - coreInset
                                       && v >= other.yMin + coreInset && v <= other.yMax - coreInset;
                    if (inOtherCore)
                        continue;

                    list.RemoveAt(i);
                    districts[sector].members.Add(go);
                    Debug.Log($"[CityDistricts] Sector 9 edge building: {go.name}");
                }
            }
        }

        private Transform FindSectorFolder(int index)
        {
            if (cityRoot == null || index < 0) return null;
            return cityRoot.Find("Sector " + (index + 1));
        }

        private Vector3 GetSectorFolderCenter(int index)
        {
            Transform sector = FindSectorFolder(index);
            if (sector != null)
            {
                bool any = false;
                Bounds bounds = new Bounds();
                Renderer[] renderers = sector.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] == null) continue;
                    if (!any)
                    {
                        bounds = renderers[i].bounds;
                        any = true;
                    }
                    else
                    {
                        bounds.Encapsulate(renderers[i].bounds);
                    }
                }

                if (any)
                {
                    float y = hasCityBounds ? cityBounds.min.y + buttonHeight : bounds.center.y + buttonHeight;
                    return new Vector3(bounds.center.x, y, bounds.center.z);
                }
            }

            return GetDistrictWorldCenter(index);
        }

        /// <summary>
        /// Button N shows or hides the hierarchy object "Sector N" and nothing else.
        /// </summary>
        private void SetSectorFolderActive(int index, bool active)
        {
            Transform sector = FindSectorFolder(index);
            if (sector == null) return;

            for (int i = 0; i < sector.childCount; i++)
            {
                Transform child = sector.GetChild(i);
                if (child == null) continue;
                if (IsLotFoundationName(child.name) || IsRoadName(child.name))
                    continue;
                if (child.gameObject.activeSelf != active)
                    child.gameObject.SetActive(active);
            }
        }

        private Vector3 GetCityCenterWorld()
        {
            return new Vector3(cityBounds.center.x, cityBounds.min.y + buttonHeight, cityBounds.center.z);
        }

        private Vector3 GetDistrictWorldCenter(int index)
        {
            // Button sits in the geometric center of the painted sector rect.
            Rect r = districts[index].normalizedRect;
            float u = r.xMin + r.width * 0.5f;
            float v = r.yMin + r.height * 0.5f;
            if (invertNormalizedZ) v = 1f - v;

            float x = Mathf.Lerp(cityBounds.min.x, cityBounds.max.x, u);
            float z = Mathf.Lerp(cityBounds.min.z, cityBounds.max.z, v);
            return new Vector3(x, cityBounds.min.y + buttonHeight, z);
        }

        private void EnsureWorldUi()
        {
            if (cityRoot == null) return;

            Transform existing = cityRoot.Find(RuntimeUiRootName);
            if (existing != null)
                DestroyImmediateSafe(existing.gameObject);

            GameObject rootGo = new GameObject(RuntimeUiRootName);
            rootGo.transform.SetParent(cityRoot, false);
            worldUiRoot = rootGo.transform;

            // Face strategy camera yaw so labels stay readable.
            Quaternion billboard = Quaternion.Euler(90f, 45f, 0f);

            for (int i = 0; i < districts.Length; i++)
            {
                int captured = i;
                DistrictDef d = districts[i];
                CreateWorldButton(
                    parent: worldUiRoot,
                    name: $"DistrictButton_{d.id}",
                    worldPos: d.worldCenter,
                    rotation: billboard,
                    size: buttonSize,
                    color: d.color,
                    label: d.label,
                    onClick: () => RequestDistrictUnlock(captured),
                    out d.worldButton,
                    out d.worldButtonImage,
                    out d.worldButtonLabel);
            }

            CreateWorldButton(
                parent: worldUiRoot,
                name: "RoadsButton",
                worldPos: GetCityCenterWorld(),
                rotation: billboard,
                size: centerButtonSize,
                color: roadsButtonColor,
                label: "ROADS",
                onClick: RequestRoadsUnlock,
                out roadsButton,
                out _,
                out _);

            CreateWorldButton(
                parent: worldUiRoot,
                name: "CarsButton",
                worldPos: GetCityCenterWorld() + new Vector3(0f, 0f, -centerButtonSize * 1.15f),
                rotation: billboard,
                size: centerButtonSize * 0.9f,
                color: carsButtonColor,
                label: "CARS",
                onClick: RequestCarsUnlock,
                out carsButton,
                out _,
                out _);
        }

        private void CreateWorldButton(
            Transform parent,
            string name,
            Vector3 worldPos,
            Quaternion rotation,
            float size,
            Color color,
            string label,
            Action onClick,
            out Button button,
            out Image image,
            out TextMeshProUGUI tmp)
        {
            GameObject canvasGo = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(parent, false);
            canvasGo.transform.position = worldPos;
            canvasGo.transform.rotation = rotation;

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;

            RectTransform canvasRt = canvasGo.GetComponent<RectTransform>();
            canvasRt.sizeDelta = new Vector2(100f, 100f);
            float scale = size / 100f;
            canvasGo.transform.localScale = new Vector3(scale, scale, scale);

            GameObject btnGo = new GameObject("Button", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(canvasGo.transform, false);
            RectTransform btnRt = btnGo.GetComponent<RectTransform>();
            btnRt.anchorMin = Vector2.zero;
            btnRt.anchorMax = Vector2.one;
            btnRt.offsetMin = Vector2.zero;
            btnRt.offsetMax = Vector2.zero;

            image = btnGo.GetComponent<Image>();
            Sprite upgradeSprite = GetUpgradeButtonSprite();
            if (upgradeSprite != null)
            {
                image.sprite = upgradeSprite;
                image.type = Image.Type.Simple;
                image.preserveAspect = true;
                // Keep the authored blue circle look; labels differentiate sectors/roads/cars.
                image.color = Color.white;
            }
            else
            {
                image.color = color;
            }

            button = btnGo.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.92f, 0.95f, 1f, 1f);
            colors.pressedColor = new Color(0.78f, 0.84f, 0.95f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.65f, 0.65f, 0.7f, 0.7f);
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                if (GameSettingsManager.HasInstance)
                    GameSettingsManager.Instance.PlayClickSound();
                onClick?.Invoke();
            });

            GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            labelGo.transform.SetParent(btnGo.transform, false);
            RectTransform lrt = labelGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(6f, 6f);
            lrt.offsetMax = new Vector2(-6f, -6f);

            tmp = labelGo.GetComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 18f;
            tmp.fontSizeMax = 42f;
            tmp.fontSize = 42f;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            TMP_FontAsset font = MenuSettingsPanel.GetGameFontAsset();
            if (font != null) tmp.font = font;
        }

        private static Sprite GetUpgradeButtonSprite()
        {
            if (cachedUpgradeButtonSprite != null) return cachedUpgradeButtonSprite;

            // Exact name first — Resources/Sprites/UI-pack_Sprite_1_8 for Android.
            cachedUpgradeButtonSprite = MenuSettingsPanel.LoadAtlasSprite(
                UpgradeButtonAtlasPath, UpgradeButtonSpriteName);
            return cachedUpgradeButtonSprite;
        }

        private static void DestroyImmediateSafe(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        private void ApplyAllVisualState()
        {
            for (int i = 0; i < districts.Length; i++)
                ApplyDistrictVisual(i);

            SetActiveList(alwaysOnObjects, true);
            SetActiveList(roadObjects, roadsUnlocked);
            SetActiveList(vehicleObjects, roadsUnlocked && carsUnlocked);
            if (roadFoundationsRoot != null)
                roadFoundationsRoot.gameObject.SetActive(true);
            SetActiveList(roadFoundationUnderlays, !roadsUnlocked);
            EnforceLockedBuildingsHidden();
            RefreshRoadCarButtons();
        }

        /// <summary>
        /// Safety net: after mis-classification / old alwaysOn lists, no Building* may stay
        /// visible unless it belongs to an unlocked sector.
        /// </summary>
        private void EnforceLockedBuildingsHidden()
        {
            if (cityRoot == null || districts == null) return;

            var unlockedIds = new HashSet<int>();
            for (int i = 0; i < districts.Length; i++)
            {
                if (!IsDistrictUnlocked(i)) continue;
                List<GameObject> members = districts[i].members;
                for (int m = 0; m < members.Count; m++)
                {
                    if (members[m] != null)
                        unlockedIds.Add(members[m].GetInstanceID());
                }
            }

            // Strip buildings that leaked into alwaysOn.
            for (int i = 0; i < alwaysOnObjects.Count; i++)
            {
                GameObject go = alwaysOnObjects[i];
                if (go == null || !IsBuildingName(go.name)) continue;
                if (!unlockedIds.Contains(go.GetInstanceID()) && go.activeSelf)
                    go.SetActive(false);
            }

            Transform[] all = cityRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null || t == cityRoot) continue;
                if (!IsBuildingName(t.name)) continue;
                // Prefab roots are named Building*; nested meshes usually are not.
                if (unlockedIds.Contains(t.gameObject.GetInstanceID())) continue;
                int folder = TrySectorFromHierarchy(t);
                if (folder >= 0 && IsDistrictUnlocked(folder)) continue;
                if (t.gameObject.activeSelf)
                    t.gameObject.SetActive(false);
            }
        }

        private void ApplyDistrictVisual(int index)
        {
            if (index < 0 || index >= districts.Length) return;
            DistrictDef d = districts[index];
            bool unlocked = IsDistrictUnlocked(index);
            SetSectorFolderActive(index, unlocked);
            for (int i = 0; i < d.members.Count; i++)
            {
                GameObject go = d.members[i];
                if (go == null) continue;
                int folder = TrySectorFromHierarchy(go.transform);
                if (folder >= 0 && folder != index) continue;
                if (go.activeSelf != unlocked)
                    go.SetActive(unlocked);
            }
            // Sector buttons exist only after roads are built, and disappear once that sector is built.
            SetButtonRootActive(d.worldButton, roadsUnlocked && !unlocked);
        }

        private void RefreshRoadCarButtons()
        {
            SetButtonRootActive(roadsButton, !roadsUnlocked);
            // CARS only after every sector is built.
            SetButtonRootActive(carsButton, roadsUnlocked && AreAllDistrictsUnlocked() && !carsUnlocked);
        }

        private bool AreAllDistrictsUnlocked()
        {
            if (districts == null || districts.Length == 0) return false;
            for (int i = 0; i < districts.Length; i++)
            {
                if (!IsDistrictUnlocked(i)) return false;
            }

            return true;
        }

        private static void SetButtonRootActive(Button button, bool active)
        {
            if (button == null) return;
            Transform canvas = button.transform.parent;

            if (active)
            {
                if (canvas != null && !canvas.gameObject.activeSelf)
                    canvas.gameObject.SetActive(true);
                if (!button.gameObject.activeSelf)
                    button.gameObject.SetActive(true);
                return;
            }

            // Hide the world-space canvas, not only the inner Button.
            // Deactivating the clicked object in this same click is undone by the EventSystem.
            GameObject root = canvas != null ? canvas.gameObject : button.gameObject;
            if (root.activeSelf)
                root.SetActive(false);
        }

        private static void SetActiveList(List<GameObject> list, bool active)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].activeSelf != active)
                    list[i].SetActive(active);
            }
        }

        private bool IsDistrictUnlocked(int index)
        {
            if (index < 0 || index >= 32) return false;
            return (districtMask & (1 << index)) != 0;
        }

        private void SetDistrictUnlocked(int index, bool unlocked)
        {
            if (index < 0 || index >= 32) return;
            if (unlocked) districtMask |= (1 << index);
            else districtMask &= ~(1 << index);
        }

        public void RequestDistrictUnlock(int index)
        {
            if (!roadsUnlocked) return;
            if (index < 0 || index >= districts.Length) return;
            if (IsDistrictUnlocked(index)) return;

            string label = districts[index] != null && !string.IsNullOrEmpty(districts[index].label)
                ? districts[index].label
                : (index + 1).ToString();
            int cost = GetSectorUpgradeCost(index);

            CityUpgradeConfirmPanel.Show(
                title: $"SECTOR {label}",
                description: $"Spend {cost} gems to build this sector.",
                cost: cost,
                onPurchasedUnlock: () => ToggleDistrict(index));
        }

        public void RequestRoadsUnlock()
        {
            if (roadsUnlocked) return;

            int cost = RoadsUpgradeCost;
            CityUpgradeConfirmPanel.Show(
                title: "ROADS",
                description: $"Spend {cost} gems to unlock city roads.",
                cost: cost,
                onPurchasedUnlock: UnlockRoads);
        }

        public void RequestCarsUnlock()
        {
            if (!roadsUnlocked || carsUnlocked || !AreAllDistrictsUnlocked()) return;

            int cost = CarsUpgradeCost;
            CityUpgradeConfirmPanel.Show(
                title: "CARS",
                description: $"Spend {cost} gems to unlock city traffic.",
                cost: cost,
                onPurchasedUnlock: UnlockCars);
        }

        private static int GetSectorUpgradeCost(int index)
        {
            if (index < 0) return SectorUpgradeCosts[0];
            if (index >= SectorUpgradeCosts.Length)
                return SectorUpgradeCosts[SectorUpgradeCosts.Length - 1];
            return SectorUpgradeCosts[index];
        }

        public void ToggleDistrict(int index)
        {
            if (!roadsUnlocked) return;
            if (index < 0 || index >= districts.Length) return;
            if (IsDistrictUnlocked(index)) return;
            SetDistrictUnlocked(index, true);
            ApplyDistrictVisual(index);
            PlaySectorBuildVfx(index);
            PersistSave();
            HideUpgradeButtonNextFrame(districts[index].worldButton);
            // Reveal CARS only once the last sector is built.
            RefreshRoadCarButtons();
        }

        private void EnsureSectorBuildVfxPrefab()
        {
            if (sectorBuildVfxPrefab != null) return;

            // Player builds cannot use AssetDatabase — load from Resources first.
            sectorBuildVfxPrefab = Resources.Load<GameObject>(SectorBuildVfxResourcesPath);

#if UNITY_EDITOR
            if (sectorBuildVfxPrefab == null)
            {
                sectorBuildVfxPrefab =
                    UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(SectorBuildVfxAssetPath);
            }
#endif
            if (sectorBuildVfxPrefab == null)
                Debug.LogWarning("[CityDistricts] CFXR Magic Poof prefab missing. Assign sectorBuildVfxPrefab or place it at Resources/VFX/CFXR Magic Poof.");
        }

        private void PlaySectorBuildVfx(int index)
        {
            if (!TryGetSectorFootprint(index, out Vector3 center, out Vector2 sizeXZ, out float topY)) return;

            float footprint = Mathf.Max(sizeXZ.x, sizeXZ.y);
            float scale = footprint / Mathf.Max(0.01f, sectorVfxReferenceSize);
            scale *= Mathf.Max(0.1f, sectorVfxScaleMultiplier);
            scale = Mathf.Clamp(scale, sectorVfxMinScale, sectorVfxMaxScale);

            // Spawn above sector roofs so the poof reads over buildings.
            float y = topY + sectorVfxHeightPadding;
            Vector3 pos = new Vector3(center.x, y, center.z);

            // Same poof on Editor, PC and mobile so CITY upgrades look identical.
            SpawnMobileFallbackPoof(pos, scale * 0.55f, index);
        }

        private void ConfigureSpawnedVfx(GameObject vfx)
        {
            if (vfx == null) return;

            ParticleSystem[] systems = vfx.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps == null) continue;
                var main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.useUnscaledTime = true;

                ParticleSystemRenderer psRenderer = ps.GetComponent<ParticleSystemRenderer>();
                if (psRenderer != null)
                {
                    psRenderer.sortingOrder = sectorVfxSortingOrder;
                    psRenderer.sortingFudge = -1000f;
                }

                ps.Clear(true);
                ps.Play(true);
            }

            Renderer[] renderers = vfx.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                    renderers[i].sortingOrder = sectorVfxSortingOrder;
            }
        }

        private void SpawnMobileFallbackPoof(Vector3 pos, float scale, int index)
        {
            GameObject go = new GameObject("SectorBuildVfxFallback_" + (index + 1));
            go.transform.SetParent(cityRoot, true);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * Mathf.Max(0.5f, scale);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            // AddComponent starts playback immediately. Duration cannot change while it is playing.
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.6f;
            main.startLifetime = 0.7f;
            main.startSpeed = 4.5f;
            main.startSize = 1.4f;
            main.startColor = new Color(1f, 0.92f, 0.55f, 1f);
            main.gravityModifier = 0.15f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.useUnscaledTime = true;
            main.maxParticles = 48;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.6f;

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.95f, 0.55f), 0f),
                    new GradientColorKey(new Color(1f, 0.55f, 0.15f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0f, 1f)
                });
            colorOverLifetime.color = grad;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.15f));

            ParticleSystemRenderer psRenderer = go.GetComponent<ParticleSystemRenderer>();
            if (psRenderer != null)
            {
                psRenderer.sortingOrder = sectorVfxSortingOrder;
                psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
                Material mat = GetMobilePoofMaterial();
                if (mat != null)
                    psRenderer.sharedMaterial = mat;
            }

            ps.Play(true);
            Destroy(go, 2.2f);
        }

        private static Material GetMobilePoofMaterial()
        {
            if (mobilePoofMaterial != null)
                return mobilePoofMaterial;

            Material source = Resources.Load<Material>(MobilePoofMaterialResourcesPath);
            if (source != null)
            {
                mobilePoofMaterial = new Material(source) { name = "SectorBuildVfxFallback_Runtime" };
                return mobilePoofMaterial;
            }

            Shader sh = Shader.Find("Mobile/Particles/Alpha Blended")
                        ?? Shader.Find("Mobile/Particles/Additive")
                        ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                        ?? Shader.Find("Particles/Standard Unlit")
                        ?? Shader.Find("Legacy Shaders/Particles/Additive");
            if (sh == null)
                return null;

            mobilePoofMaterial = new Material(sh) { name = "SectorBuildVfxFallback_Runtime" };
            Texture2D puff = GetOrCreateFallbackPuffTexture();
            if (mobilePoofMaterial.HasProperty("_BaseMap")) mobilePoofMaterial.SetTexture("_BaseMap", puff);
            if (mobilePoofMaterial.HasProperty("_MainTex")) mobilePoofMaterial.SetTexture("_MainTex", puff);
            if (mobilePoofMaterial.HasProperty("_BaseColor")) mobilePoofMaterial.SetColor("_BaseColor", Color.white);
            if (mobilePoofMaterial.HasProperty("_Color")) mobilePoofMaterial.SetColor("_Color", Color.white);
            return mobilePoofMaterial;
        }

        private static Texture2D GetOrCreateFallbackPuffTexture()
        {
            if (fallbackPuffTexture != null) return fallbackPuffTexture;

            fallbackPuffTexture = Resources.Load<Texture2D>("Sprites/SectorBuildVfxPuff");
            if (fallbackPuffTexture != null) return fallbackPuffTexture;

            const int size = 64;
            fallbackPuffTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "SectorBuildVfxFallback_Puff",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color[] pixels = new Color[size * size];
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - center) / center;
                    float dy = (y - center) / center;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(1f - d);
                    alpha *= alpha;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            fallbackPuffTexture.SetPixels(pixels);
            fallbackPuffTexture.Apply(false, true);
            return fallbackPuffTexture;
        }

        private bool TryGetSectorFootprint(int index, out Vector3 center, out Vector2 sizeXZ, out float topY)
        {
            center = Vector3.zero;
            sizeXZ = Vector2.one;
            topY = hasCityBounds ? cityBounds.min.y : 0f;

            Transform sector = FindSectorFolder(index);
            if (sector != null)
            {
                bool any = false;
                Bounds bounds = new Bounds();
                Renderer[] renderers = sector.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer r = renderers[i];
                    if (r == null || !r.enabled) continue;
                    // Prefer buildings/props over thin road strips for footprint.
                    string n = r.name;
                    if (IsRoadName(n) || IsLotFoundationName(n)) continue;

                    if (!any)
                    {
                        bounds = r.bounds;
                        any = true;
                    }
                    else
                    {
                        bounds.Encapsulate(r.bounds);
                    }
                }

                if (!any)
                {
                    renderers = sector.GetComponentsInChildren<Renderer>(true);
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        if (renderers[i] == null) continue;
                        if (!any)
                        {
                            bounds = renderers[i].bounds;
                            any = true;
                        }
                        else
                        {
                            bounds.Encapsulate(renderers[i].bounds);
                        }
                    }
                }

                if (any)
                {
                    center = bounds.center;
                    sizeXZ = new Vector2(Mathf.Max(2f, bounds.size.x), Mathf.Max(2f, bounds.size.z));
                    topY = bounds.max.y;
                    return true;
                }
            }

            if (!hasCityBounds || districts == null || index < 0 || index >= districts.Length)
                return false;

            Rect rct = districts[index].normalizedRect;
            float w = cityBounds.size.x * Mathf.Max(0.05f, rct.width);
            float d = cityBounds.size.z * Mathf.Max(0.05f, rct.height);
            center = GetDistrictWorldCenter(index);
            sizeXZ = new Vector2(w, d);
            topY = cityBounds.max.y;
            return true;
        }

        public void UnlockRoads()
        {
            if (roadsUnlocked) return;
            roadsUnlocked = true;
            // Capture before ApplyAllVisualState — EventSystem can revive the clicked canvas.
            Button clicked = roadsButton;
            ApplyAllVisualState();
            PersistSave();
            // CARS stays hidden until all sectors are unlocked.
            HideUpgradeButtonNextFrame(clicked, clearRoadsRef: true);
        }

        public void UnlockCars()
        {
            if (!roadsUnlocked || carsUnlocked || !AreAllDistrictsUnlocked()) return;
            carsUnlocked = true;
            Button clicked = carsButton;
            ApplyAllVisualState();
            PersistSave();
            HideUpgradeButtonNextFrame(clicked, clearCarsRef: true);
        }

        private void HideUpgradeButtonNextFrame(Button button, bool clearRoadsRef = false, bool clearCarsRef = false)
        {
            if (!isActiveAndEnabled || button == null) return;

            Transform canvas = button.transform.parent;
            GameObject root = canvas != null ? canvas.gameObject : button.gameObject;

            if (clearRoadsRef) roadsButton = null;
            if (clearCarsRef) carsButton = null;

            // Clear district ref if this was a sector button.
            if (districts != null)
            {
                for (int i = 0; i < districts.Length; i++)
                {
                    if (districts[i].worldButton == button)
                        districts[i].worldButton = null;
                }
            }

            StartCoroutine(HideAndDestroyUpgradeButtonRoutine(root));
        }

        private System.Collections.IEnumerator HideAndDestroyUpgradeButtonRoutine(GameObject root)
        {
            // EventSystem may restore the clicked hierarchy for 1–2 frames after onClick.
            yield return null;
            if (root != null) root.SetActive(false);
            yield return new WaitForEndOfFrame();
            if (root != null) root.SetActive(false);
            yield return null;
            if (root != null)
                Destroy(root);
        }

#if UNITY_EDITOR
        public void EditorPrepareMemberLists()
        {
            if (cityRoot == null)
            {
                GameObject city = GameObject.Find(CityRootName);
                if (city != null) cityRoot = city.transform;
            }

            if (cityRoot == null) return;

            districts = CreateDefaultDistricts();
            alwaysOnObjects.Clear();
            roadObjects.Clear();
            vehicleObjects.Clear();
            for (int i = 0; i < districts.Length; i++)
                districts[i].members.Clear();

            RebuildBuildingBoundsAndOrientation();
            BuildMemberLists(createRoadUnderlays: false);
            ReclaimSector9EdgeBuildings();
        }

        public int EditorDistrictCount => districts != null ? districts.Length : 0;

        public string EditorDistrictLabel(int index)
        {
            return districts[index].label;
        }

        public List<GameObject> EditorDistrictMembers(int index)
        {
            return districts[index].members;
        }

        private void OnDrawGizmosSelected()
        {
            if (!hasCityBounds || districts == null) return;
            for (int i = 0; i < districts.Length; i++)
            {
                Rect r = districts[i].normalizedRect;
                float x0 = Mathf.Lerp(cityBounds.min.x, cityBounds.max.x, r.xMin);
                float x1 = Mathf.Lerp(cityBounds.min.x, cityBounds.max.x, r.xMax);
                float z0v = invertNormalizedZ ? 1f - r.yMin : r.yMin;
                float z1v = invertNormalizedZ ? 1f - r.yMax : r.yMax;
                float z0 = Mathf.Lerp(cityBounds.min.z, cityBounds.max.z, Mathf.Min(z0v, z1v));
                float z1 = Mathf.Lerp(cityBounds.min.z, cityBounds.max.z, Mathf.Max(z0v, z1v));
                Vector3 center = new Vector3((x0 + x1) * 0.5f, cityBounds.center.y, (z0 + z1) * 0.5f);
                Vector3 size = new Vector3(Mathf.Abs(x1 - x0), 2f, Mathf.Abs(z1 - z0));
                Gizmos.color = new Color(districts[i].color.r, districts[i].color.g, districts[i].color.b, 0.35f);
                Gizmos.DrawCube(center, size);
            }
        }
#endif
    }
}
