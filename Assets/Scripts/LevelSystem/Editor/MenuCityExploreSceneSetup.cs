#if UNITY_EDITOR
using LegoPuzzle.Runtime;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LegoPuzzle.Editor
{
    /// <summary>
    /// Bakes City Explore UI + camera rig into the Menu scene hierarchy (Edit Mode only).
    /// Runtime never creates these objects.
    /// </summary>
    [InitializeOnLoad]
    public static class MenuCityExploreSceneSetup
    {
        private const string ExploreButtonName = MenuCityExploreController.ExploreButtonName;
        private const string ExitButtonName = MenuCityExploreController.ExitButtonName;
        private const string OverlayName = MenuCityExploreController.OverlayName;
        private const string MenuScenePath = "Assets/Scenes/Menu.unity";
        private const string UiKit1 = "Assets/300Mind/2D Game UI Kit/Sprites/UI-pack_Sprite_1.png";
        private const string CloseSpriteName = "UI-pack_Sprite_1_79";

        static MenuCityExploreSceneSetup()
        {
            EditorApplication.delayCall += EnsureDelay;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.sceneOpened += OnSceneOpened;
        }

        private static void OnPlayMode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                EditorApplication.delayCall += EnsureDelay;
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            EditorApplication.delayCall += EnsureDelay;
        }

        private static void EnsureDelay()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += EnsureDelay;
                return;
            }

            EnsureInActiveMenuScene(false);
        }

        [MenuItem("LEGO/Create City Explore (Menu scene)")]
        public static void CreateFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
            {
                Debug.LogWarning("[CityExplore] Cannot edit scene during Play Mode.");
                return;
            }

            if (!EnsureMenuSceneIsActive()) return;
            EnsureInActiveMenuScene(true);
        }

        [MenuItem("LEGO/Rebuild City Explore (Menu scene) - overwrites manual edits")]
        public static void RebuildFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
            {
                Debug.LogWarning("[CityExplore] Cannot edit scene during Play Mode.");
                return;
            }

            if (!EnsureMenuSceneIsActive()) return;

            Canvas canvas = FindMenuCanvas();
            if (canvas != null)
            {
                Transform overlay = FindNamed(canvas.transform, OverlayName);
                if (overlay != null) Undo.DestroyObjectImmediate(overlay.gameObject);
                Transform btn = FindNamed(canvas.transform, ExploreButtonName);
                if (btn != null) Undo.DestroyObjectImmediate(btn.gameObject);

                var controller = canvas.GetComponent<MenuCityExploreController>();
                if (controller != null)
                    Undo.DestroyObjectImmediate(controller);
            }

            Camera cam = Camera.main;
            if (cam != null)
            {
                var rig = cam.GetComponent<MenuCityCameraRig>();
                if (rig != null)
                    Undo.DestroyObjectImmediate(rig);
            }

            EnsureInActiveMenuScene(true);
        }

        /// <summary>Batch / CI: open Menu, bake City Explore if missing, save scene.</summary>
        public static void BakeCityExploreIntoMenuScene()
        {
            EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            EnsureInActiveMenuScene(true);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[CityExplore] Baked into Menu.unity and saved.");
        }

        private static bool EnsureMenuSceneIsActive()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.path == MenuScenePath || active.name.IndexOf("Menu", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            if (!EditorUtility.DisplayDialog(
                    "City Explore",
                    "Open the Menu scene and create City Explore UI there?",
                    "Open Menu",
                    "Cancel"))
                return false;

            EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            return true;
        }

        private static void EnsureInActiveMenuScene(bool forceLog)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
                return;

            Scene active = SceneManager.GetActiveScene();
            if (!active.isLoaded) return;

            bool isMenu = active.path == MenuScenePath
                          || active.name.IndexOf("Menu", System.StringComparison.OrdinalIgnoreCase) >= 0
                          || Object.FindAnyObjectByType<MenuButtonController>() != null;
            if (!isMenu) return;

            if (GameObject.Find(MenuCityCameraRig.CityRootName) == null)
            {
                if (forceLog)
                    Debug.LogWarning("[CityExplore] BuildCity not found — skip.");
                return;
            }

            Canvas canvas = FindMenuCanvas();
            if (canvas == null)
            {
                if (forceLog)
                    Debug.LogWarning("[CityExplore] No Canvas found.");
                return;
            }

            bool hasExploreBtn = FindNamed(canvas.transform, ExploreButtonName) != null;
            bool hasOverlay = FindNamed(canvas.transform, OverlayName) != null;
            bool hasController = canvas.GetComponent<MenuCityExploreController>() != null;
            Camera cam = Camera.main ?? Object.FindAnyObjectByType<Camera>();
            bool hasRig = cam != null && cam.GetComponent<MenuCityCameraRig>() != null;

            if (hasExploreBtn && hasOverlay && hasController && hasRig && !forceLog)
            {
                // Still refresh wiring / close sprite in case of partial bake.
                WireController(canvas, cam, false);
                return;
            }

            BuildUi(canvas, forceLog);
            MenuCityCameraRig rig = EnsureCameraRig(cam);
            WireController(canvas, rig != null ? rig.GetComponent<Camera>() : cam, forceLog);

            EditorSceneManager.MarkSceneDirty(active);
            if (forceLog)
                Debug.Log("[CityExplore] Menu scene hierarchy ready (CityExploreButton, overlay, camera rig).");
        }

        private static void BuildUi(Canvas canvas, bool log)
        {
            Sprite closeSprite = LoadKitSprite(CloseSpriteName);
            TMP_FontAsset font = MenuSettingsPanel.GetGameFontAsset();

            // ---- Explore button (bottom-left) ----
            Transform exploreTr = FindNamed(canvas.transform, ExploreButtonName);
            if (exploreTr == null)
            {
                GameObject go = new GameObject(ExploreButtonName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                Undo.RegisterCreatedObjectUndo(go, "Create CityExploreButton");
                go.transform.SetParent(canvas.transform, false);

                RectTransform rt = go.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(100f, 210f);
                rt.sizeDelta = new Vector2(160f, 160f);

                Image img = go.GetComponent<Image>();
                img.color = new Color(0.18f, 0.62f, 0.92f, 0.95f);

                GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                Undo.RegisterCreatedObjectUndo(labelGo, "Create CityExplore Label");
                labelGo.transform.SetParent(go.transform, false);
                RectTransform lrt = labelGo.GetComponent<RectTransform>();
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(8f, 8f);
                lrt.offsetMax = new Vector2(-8f, -8f);

                TextMeshProUGUI tmp = labelGo.GetComponent<TextMeshProUGUI>();
                if (font != null) tmp.font = font;
                tmp.text = "CITY";
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.fontStyle = FontStyles.Bold;
                tmp.fontSize = 36f;
                tmp.color = Color.white;
                tmp.raycastTarget = false;

                UIButtonPressEffect.AttachHorizontalJelly(go);
                exploreTr = go.transform;
            }

            // ---- Overlay + exit + drag catcher ----
            Transform overlayTr = FindNamed(canvas.transform, OverlayName);
            if (overlayTr == null)
            {
                GameObject root = new GameObject(OverlayName, typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(root, "Create CityExploreOverlay");
                root.transform.SetParent(canvas.transform, false);
                StretchFull(root.GetComponent<RectTransform>());
                root.SetActive(false);
                overlayTr = root.transform;

                GameObject catcherGo = new GameObject("DragCatcher", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CityExploreDragCatcher));
                Undo.RegisterCreatedObjectUndo(catcherGo, "Create CityExplore DragCatcher");
                catcherGo.transform.SetParent(overlayTr, false);
                StretchFull(catcherGo.GetComponent<RectTransform>());
                Image catcherImg = catcherGo.GetComponent<Image>();
                // Pan uses direct Input; catcher must not steal raycasts from the exit button.
                catcherImg.color = new Color(1f, 1f, 1f, 0f);
                catcherImg.raycastTarget = false;
                CanvasRenderer cr = catcherGo.GetComponent<CanvasRenderer>();
                if (cr != null)
                    cr.cullTransparentMesh = false;

                GameObject exitGo = new GameObject(ExitButtonName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                Undo.RegisterCreatedObjectUndo(exitGo, "Create CityExploreExitButton");
                exitGo.transform.SetParent(overlayTr, false);
                RectTransform exitRt = exitGo.GetComponent<RectTransform>();
                exitRt.anchorMin = new Vector2(1f, 1f);
                exitRt.anchorMax = new Vector2(1f, 1f);
                exitRt.pivot = new Vector2(1f, 1f);
                exitRt.anchoredPosition = new Vector2(-28f, -28f);
                exitRt.sizeDelta = new Vector2(100f, 100f);

                Image exitImg = exitGo.GetComponent<Image>();
                exitImg.sprite = closeSprite;
                exitImg.preserveAspect = true;
                exitImg.color = Color.white;
                exitImg.raycastTarget = true;

                UIButtonPressEffect.AttachHorizontalJelly(exitGo);
            }
            else
            {
                // Keep exit sprite up to date when Ensure runs.
                Transform exitTr = overlayTr.Find(ExitButtonName);
                if (exitTr != null)
                {
                    Image exitImg = exitTr.GetComponent<Image>();
                    if (exitImg != null && closeSprite != null)
                    {
                        Undo.RecordObject(exitImg, "Assign City Explore exit sprite");
                        exitImg.sprite = closeSprite;
                        exitImg.preserveAspect = true;
                        exitImg.color = Color.white;

                        // Remove old text "X" label if present from earlier runtime bake.
                        Transform label = exitTr.Find("Label");
                        if (label != null)
                            Undo.DestroyObjectImmediate(label.gameObject);

                        EditorUtility.SetDirty(exitImg);
                    }
                }
            }

            if (log)
                Debug.Log("[CityExplore] UI objects present under Canvas.");
        }

        private static MenuCityCameraRig EnsureCameraRig(Camera cam)
        {
            if (cam == null) return null;
            var rig = cam.GetComponent<MenuCityCameraRig>();
            if (rig == null)
            {
                Undo.AddComponent<MenuCityCameraRig>(cam.gameObject);
                rig = cam.GetComponent<MenuCityCameraRig>();
            }

            return rig;
        }

        private static void WireController(Canvas canvas, Camera cam, bool log)
        {
            var controller = canvas.GetComponent<MenuCityExploreController>();
            if (controller == null)
                controller = Undo.AddComponent<MenuCityExploreController>(canvas.gameObject);

            Button exploreBtn = FindNamed(canvas.transform, ExploreButtonName)?.GetComponent<Button>();
            Transform overlay = FindNamed(canvas.transform, OverlayName);
            Button exitBtn = overlay != null ? overlay.Find(ExitButtonName)?.GetComponent<Button>() : null;
            CityExploreDragCatcher catcher = overlay != null
                ? overlay.GetComponentInChildren<CityExploreDragCatcher>(true)
                : null;
            MenuCityCameraRig rig = cam != null ? cam.GetComponent<MenuCityCameraRig>() : null;

            // Balance widgets (hearts/coins/gems) stay visible in CITY — do not chrome-slide them.
            RectTransform[] left =
            {
                FindRt(canvas.transform, "Daily Rewards Button"),
                FindRt(canvas.transform, "DailyRewardsButton"),
                FindRt(canvas.transform, "LottoButton"),
                FindRt(canvas.transform, "CaseShopButton"),
            };

            RectTransform[] right =
            {
                FindRt(canvas.transform, "CubePassButton"),
                FindRt(canvas.transform, "SlotsButton"),
                FindRt(canvas.transform, "SettingsButton"),
            };

            RectTransform[] down =
            {
                FindRt(canvas.transform, "DownPanel"),
            };

            SerializedObject so = new SerializedObject(controller);
            Set(so, "exploreButton", exploreBtn);
            Set(so, "exitButton", exitBtn);
            Set(so, "overlayRoot", overlay != null ? overlay.gameObject : null);
            Set(so, "dragCatcher", catcher);
            Set(so, "cameraRig", rig);
            SetArray(so.FindProperty("slideLeft"), FilterNull(left));
            SetArray(so.FindProperty("slideRight"), FilterNull(right));
            SetArray(so.FindProperty("slideDown"), FilterNull(down));
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);

            EnsureCanvasGroups(FilterNull(left));
            EnsureCanvasGroups(FilterNull(right));
            EnsureCanvasGroups(FilterNull(down));
            if (exploreBtn != null)
                EnsureCanvasGroup(exploreBtn.transform as RectTransform);

            if (log)
                Debug.Log("[CityExplore] Controller wired to scene refs.");
        }

        private static void EnsureCanvasGroups(RectTransform[] list)
        {
            if (list == null) return;
            for (int i = 0; i < list.Length; i++)
                EnsureCanvasGroup(list[i]);
        }

        private static void EnsureCanvasGroup(RectTransform rt)
        {
            if (rt == null) return;
            if (rt.GetComponent<CanvasGroup>() != null) return;
            Undo.AddComponent<CanvasGroup>(rt.gameObject);
        }

        private static RectTransform[] FilterNull(RectTransform[] src)
        {
            int count = 0;
            for (int i = 0; i < src.Length; i++)
                if (src[i] != null) count++;

            var result = new RectTransform[count];
            int w = 0;
            for (int i = 0; i < src.Length; i++)
            {
                if (src[i] == null) continue;
                result[w++] = src[i];
            }

            return result;
        }

        private static RectTransform FindRt(Transform root, string name)
        {
            Transform t = FindNamed(root, name);
            return t as RectTransform;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
        }

        private static Canvas FindMenuCanvas()
        {
            Canvas[] all = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                Canvas c = all[i];
                if (c == null || c.name.Contains("Dev")) continue;
                if (c.transform.Find("DownPanel") != null || c.GetComponent<MenuButtonController>() != null)
                    return c.rootCanvas != null ? c.rootCanvas : c;
            }

            return all.Length > 0 ? all[0] : null;
        }

        private static Sprite LoadKitSprite(string spriteName)
        {
            Object[] all = AssetDatabase.LoadAllAssetsAtPath(UiKit1);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] is Sprite sp && sp.name == spriteName)
                    return sp;
            }

            return null;
        }

        private static void Set(SerializedObject so, string field, Object value)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogWarning($"[CityExplore] Field not found: {field}");
                return;
            }

            p.objectReferenceValue = value;
        }

        private static void SetArray(SerializedProperty p, Object[] values)
        {
            if (p == null) return;
            p.arraySize = values != null ? values.Length : 0;
            for (int i = 0; i < p.arraySize; i++)
                p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static Transform FindNamed(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindNamed(root.GetChild(i), name);
                if (found != null) return found;
            }

            return null;
        }
    }
}
#endif
