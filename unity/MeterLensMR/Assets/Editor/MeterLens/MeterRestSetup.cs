using System.Linq;
using MeterLens.Diagnostics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MeterLens.EditorTools
{
    public static class MeterRestSetup
    {
        public const string ConfigPath = "Assets/Data/MeterLens/MeterApiConfig_Local.asset";

        [MenuItem("MeterLens/4. Wire REST Foundation (current MeterLensScene)")]
        public static void Wire()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != MeterLensSceneBuilder.ScenePath || scene.isDirty)
            {
                Debug.LogError("Open and save MeterLensScene, then run REST wiring outside Play Mode. This tool never rebuilds the scene.");
                return;
            }
            var controller = Object.FindAnyObjectByType<MeterLensSceneController>();
            var config = AssetDatabase.LoadAssetAtPath<MeterApiConfig>(ConfigPath);
            if (controller == null || config == null) { Debug.LogError("REST controller/configuration missing"); return; }
            var manager = controller.GetComponent<DataConnectionManager>();
            if (manager == null) manager = Undo.AddComponent<DataConnectionManager>(controller.gameObject);
            var so = new SerializedObject(manager);
            so.FindProperty("config").objectReferenceValue = config;
            so.ApplyModifiedProperties();
            so = new SerializedObject(controller);
            so.FindProperty("dataConnection").objectReferenceValue = manager;
            so.ApplyModifiedProperties();
            // Preserve the explicit no-CV decision, including after someone used the old scene builder.
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "[BuildingBlock] Object Detection" || root.name == "[BuildingBlock] Passthrough Camera Access")
                { Undo.RecordObject(root, "Keep CV disabled"); root.SetActive(false); }
            }
            PlayerSettings.insecureHttpOption = InsecureHttpOption.DevelopmentOnly;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeObject = config;
            Debug.Log("REST wired without rebuilding. Set baseUrl to the local PC origin, then use a Development Build for HTTP.");
        }

        [MenuItem("MeterLens/5. Run REST Foundation Checks")]
        public static void Check()
        {
            int count = MeterRestChecks.Run(line => Debug.Log("[MeterLens REST] " + line));
            var config = AssetDatabase.LoadAssetAtPath<MeterApiConfig>(ConfigPath);
            if (config == null) throw new System.Exception("Missing MeterApiConfig_Local");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path == MeterLensSceneBuilder.ScenePath)
            {
                foreach (var name in new[] { "[BuildingBlock] Object Detection", "[BuildingBlock] Passthrough Camera Access" })
                {
                    var obj = scene.GetRootGameObjects().FirstOrDefault(o => o.name == name);
                    if (obj == null || obj.activeSelf) throw new System.Exception(name + " must remain disabled");
                }
                var passthrough = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "[BuildingBlock] Passthrough");
                if (passthrough == null || !passthrough.activeSelf) throw new System.Exception("Normal passthrough must remain active");
                var controller = Object.FindAnyObjectByType<MeterLensSceneController>();
                if (controller == null || controller.DataConnection == null || controller.DataConnection.Config != config)
                    throw new System.Exception("REST scene references are not wired");
            }
            if (!config.TryBaseUri(out _)) Debug.LogWarning("REST code checks passed; baseUrl still needs configuration.");
            Debug.Log($"[MeterLens REST] {count} pure checks passed. Scene checks only apply when MeterLensScene is open. No network/device test performed.");
        }
    }
}
