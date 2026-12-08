#if UNITY_EDITOR
using System.Collections.Generic;
using LegoPuzzle.Runtime;
using UnityEditor;
using UnityEngine;

namespace LegoPuzzle.Editor
{
    public static class CityDistrictSceneSetup
    {
        [MenuItem("LEGO/City Districts/Rebuild Runtime Controller")]
        public static void RebuildController()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[CityDistricts] Exit Play Mode first.");
                return;
            }

            var existing = Object.FindAnyObjectByType<CityDistrictProgressController>(FindObjectsInactive.Include);
            if (existing != null)
                Undo.DestroyObjectImmediate(existing);

            GameObject city = GameObject.Find(CityDistrictProgressController.CityRootName);
            if (city == null)
            {
                Debug.LogWarning("[CityDistricts] BuildCity not found.");
                return;
            }

            var controller = Undo.AddComponent<CityDistrictProgressController>(city);
            AssignSectorBuildVfx(controller);
            EditorUtility.SetDirty(city);
            Debug.Log("[CityDistricts] Controller added on BuildCity. Enter Play Mode to classify + spawn buttons.");
        }

        [MenuItem("LEGO/City Districts/Assign Sector Build VFX (Magic Poof)")]
        public static void AssignSectorBuildVfxMenu()
        {
            var controller = Object.FindAnyObjectByType<CityDistrictProgressController>(FindObjectsInactive.Include);
            if (controller == null)
            {
                Debug.LogWarning("[CityDistricts] No CityDistrictProgressController in scene.");
                return;
            }

            AssignSectorBuildVfx(controller);
            EditorUtility.SetDirty(controller);
            Debug.Log("[CityDistricts] Assigned CFXR Magic Poof to sectorBuildVfxPrefab.");
        }

        [MenuItem("LEGO/City Districts/Ensure Upgrade Confirm Panel")]
        public static void EnsureUpgradeConfirmPanel()
        {
            if (Application.isPlaying)
            {
                CityUpgradeConfirmPanel.Ensure();
                Debug.Log("[CityDistricts] CityUpgradeConfirmPanel ensured (Play Mode).");
                return;
            }

            var panel = CityUpgradeConfirmPanel.Ensure();
            if (panel == null)
            {
                Debug.LogWarning("[CityDistricts] Could not create CityUpgradeConfirmPanel (no Canvas).");
                return;
            }

            panel.gameObject.SetActive(false);
            EditorUtility.SetDirty(panel);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
            Debug.Log("[CityDistricts] CityUpgradeConfirmPanel ready under Menu canvas.");
        }

        private static void AssignSectorBuildVfx(CityDistrictProgressController controller)
        {
            if (controller == null) return;
            const string path = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Misc/CFXR Magic Poof.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning("[CityDistricts] Prefab not found: " + path);
                return;
            }

            SerializedObject so = new SerializedObject(controller);
            SerializedProperty prop = so.FindProperty("sectorBuildVfxPrefab");
            if (prop == null) return;
            prop.objectReferenceValue = prefab;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("LEGO/City Districts/Toggle Invert Z (if colors are flipped)")]
        public static void ToggleInvertZ()
        {
            var controller = Object.FindAnyObjectByType<CityDistrictProgressController>(FindObjectsInactive.Include);
            if (controller == null)
            {
                Debug.LogWarning("[CityDistricts] No controller in scene.");
                return;
            }

            SerializedObject so = new SerializedObject(controller);
            SerializedProperty prop = so.FindProperty("invertNormalizedZ");
            if (prop == null) return;
            prop.boolValue = !prop.boolValue;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(controller);
            Debug.Log($"[CityDistricts] invertNormalizedZ = {prop.boolValue}. Re-enter Play Mode.");
        }

        [MenuItem("LEGO/City Districts/Group Buildings Into Sectors")]
        public static void GroupBuildingsIntoSectors()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[CityDistricts] Exit Play Mode first.");
                return;
            }

            const string scenePath = "Assets/Scenes/Menu.unity";
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);

            GameObject city = GameObject.Find(CityDistrictProgressController.CityRootName);
            if (city == null)
            {
                Debug.LogError("[CityDistricts] BuildCity not found.");
                return;
            }

            var controller = city.GetComponent<CityDistrictProgressController>();
            if (controller == null)
                controller = Undo.AddComponent<CityDistrictProgressController>(city);

            controller.EditorPrepareMemberLists();

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Group city buildings into sectors");
            int undoGroup = Undo.GetCurrentGroup();

            var parents = new Transform[controller.EditorDistrictCount];
            for (int i = 0; i < parents.Length; i++)
            {
                string sectorName = "Sector " + controller.EditorDistrictLabel(i);
                Transform existing = city.transform.Find(sectorName);
                if (existing == null)
                {
                    var go = new GameObject(sectorName);
                    Undo.RegisterCreatedObjectUndo(go, "Create " + sectorName);
                    existing = go.transform;
                    existing.SetParent(city.transform, false);
                }

                existing.localPosition = Vector3.zero;
                existing.localRotation = Quaternion.identity;
                existing.localScale = Vector3.one;
                existing.SetSiblingIndex(i);
                parents[i] = existing;
            }

            int moved = 0;
            int buildings = 0;
            for (int i = 0; i < controller.EditorDistrictCount; i++)
            {
                List<GameObject> members = controller.EditorDistrictMembers(i);
                int sectorBuildings = 0;
                for (int m = 0; m < members.Count; m++)
                {
                    GameObject go = members[m];
                    if (go == null) continue;
                    if (!go.name.StartsWith("Building", System.StringComparison.OrdinalIgnoreCase))
                        continue;

                    buildings++;
                    sectorBuildings++;
                    if (go.transform.parent == parents[i])
                        continue;

                    Undo.SetTransformParent(go.transform, parents[i], "Parent building to sector");
                    moved++;
                }

                Debug.Log($"[CityDistricts] Sector {controller.EditorDistrictLabel(i)}: {sectorBuildings} buildings");
            }

            Undo.CollapseUndoOperations(undoGroup);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[CityDistricts] Hierarchy grouped. buildings={buildings} reparented={moved}");
        }
    }
}
#endif
