#if UNITY_EDITOR
using LegoPuzzle.Runtime;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace LegoPuzzle.Editor
{
    /// <summary>
    /// Shrinks menu-city NavMesh: sidewalks Not Walkable + larger agent radius bake.
    /// </summary>
    public static class CityNavMeshBakeTools
    {
        private const string MenuScenePath = "Assets/Scenes/Menu.unity";

        [MenuItem("LEGO/City Traffic/Mark Sidewalks Not Walkable")]
        public static void MarkSidewalksNotWalkable()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[CityNavMesh] Exit Play Mode first.");
                return;
            }

            GameObject city = GameObject.Find(CityDistrictProgressController.CityRootName);
            if (city == null)
            {
                Debug.LogWarning("[CityNavMesh] BuildCity not found.");
                return;
            }

            int marked = 0;
            Transform[] all = city.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null) continue;
                if (!IsSidewalkOrCurbName(t.name)) continue;

                var modifier = t.GetComponent<NavMeshModifier>();
                if (modifier == null)
                    modifier = Undo.AddComponent<NavMeshModifier>(t.gameObject);

                Undo.RecordObject(modifier, "Mark sidewalk Not Walkable");
                modifier.overrideArea = true;
                modifier.area = NavMesh.GetAreaFromName("Not Walkable");
                if (modifier.area < 0)
                    modifier.area = 1;
                EditorUtility.SetDirty(modifier);
                marked++;
            }

            Debug.Log($"[CityNavMesh] Marked sidewalk/curb pieces Not Walkable: {marked}");
        }

        [MenuItem("LEGO/City Traffic/Rebuild Narrow Road NavMesh")]
        public static void RebuildNarrowRoadNavMesh()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[CityNavMesh] Exit Play Mode first.");
                return;
            }

            MarkSidewalksNotWalkable();

            // Project Humanoid agentRadius is set to 1.75 in ProjectSettings/NavMeshAreas.asset
            // so bake clearance shrinks away from road edges / sidewalks.

            NavMeshSurface surface = Object.FindAnyObjectByType<NavMeshSurface>(FindObjectsInactive.Include);
            if (surface == null)
            {
                Debug.LogError("[CityNavMesh] NavMeshSurface not found in open scenes. Open Menu.unity first.");
                return;
            }

            Undo.RecordObject(surface, "Rebuild City NavMesh");
            // Voxel size ~ agentRadius/3. Larger radius => thicker clearance => narrower corridors.
            surface.overrideVoxelSize = true;
            surface.voxelSize = 0.35f; // ~1.75/5 — coarser, less sidewalk bleed
            surface.minRegionArea = 4f;
            EditorUtility.SetDirty(surface);

            surface.BuildNavMesh();
            EditorSceneManager.MarkSceneDirty(surface.gameObject.scene);
            EditorSceneManager.SaveScene(surface.gameObject.scene);

            var network = Object.FindAnyObjectByType<CityRoadNetwork>(FindObjectsInactive.Include);
            if (network != null)
            {
                Undo.RecordObject(network, "Bake road network after NavMesh");
                network.BakeFromRoads();
                EditorUtility.SetDirty(network);
            }

            Debug.Log("[CityNavMesh] Rebuilt NavMesh with sidewalks excluded + larger clearance. Road network rebaked.");
        }

        [MenuItem("LEGO/City Traffic/Open Menu And Rebuild Narrow NavMesh")]
        public static void OpenMenuAndRebuild()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[CityNavMesh] Exit Play Mode first.");
                return;
            }

            EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            RebuildNarrowRoadNavMesh();
        }

        private static bool IsSidewalkOrCurbName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (name.IndexOf("Sidewalk", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (name.IndexOf("Crosswalk", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (name.IndexOf("Curb", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (name.IndexOf("Kerbs", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (name.IndexOf("Kerb", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }
}
#endif
