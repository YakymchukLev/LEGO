#if UNITY_EDITOR
using LegoPuzzle.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LegoPuzzle.Editor
{
    [CustomEditor(typeof(CityRoadNetwork))]
    public class CityRoadNetworkEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            var network = (CityRoadNetwork)target;

            if (GUILayout.Button("Bake From Road* Pieces", GUILayout.Height(28)))
            {
                Undo.RecordObject(network, "Bake City Road Network");
                int edges = network.BakeFromRoads();
                EditorUtility.SetDirty(network);
                if (!Application.isPlaying)
                    EditorSceneManager.MarkSceneDirty(network.gameObject.scene);
                Debug.Log($"[CityRoadNetwork] Inspector bake finished. Edges={edges}");
            }
        }
    }

    public static class CityRoadNetworkSceneSetup
    {
        private const string MenuScenePath = "Assets/Scenes/Menu.unity";

        [MenuItem("LEGO/City Traffic/Ensure Road Network In Menu")]
        public static void EnsureInMenuScene()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[CityRoadNetwork] Exit Play Mode first.");
                return;
            }

            var scene = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            CityRoadNetwork network = Object.FindAnyObjectByType<CityRoadNetwork>(FindObjectsInactive.Include);
            if (network == null)
            {
                GameObject go = new GameObject(CityRoadNetwork.DefaultObjectName);
                Undo.RegisterCreatedObjectUndo(go, "Create CityRoadNetwork");
                network = go.AddComponent<CityRoadNetwork>();
            }

            network.EnsureCityRoot();
            Undo.RecordObject(network, "Bake City Road Network");
            int edges = network.BakeFromRoads();
            EditorUtility.SetDirty(network);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeObject = network.gameObject;
            Debug.Log($"[CityRoadNetwork] Ensured in Menu. Nodes={network.Nodes.Count}, Edges={edges}");
        }

        [MenuItem("LEGO/City Traffic/Bake Road Network")]
        public static void BakeExisting()
        {
            CityRoadNetwork network = Object.FindAnyObjectByType<CityRoadNetwork>(FindObjectsInactive.Include);
            if (network == null)
            {
                Debug.LogWarning("[CityRoadNetwork] No CityRoadNetwork in open scenes. Run Ensure Road Network In Menu.");
                return;
            }

            Undo.RecordObject(network, "Bake City Road Network");
            int edges = network.BakeFromRoads();
            EditorUtility.SetDirty(network);
            if (!Application.isPlaying)
                EditorSceneManager.MarkSceneDirty(network.gameObject.scene);
            Debug.Log($"[CityRoadNetwork] Bake finished. Nodes={network.Nodes.Count}, Edges={edges}");
        }
    }
}
#endif
