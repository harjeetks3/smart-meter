// Editor-only diagnostics and setup helpers for MeterLens MR.
// Reads Meta's Project Setup Tool task list and drives the SDK's own fixes,
// rather than reimplementing them. Nothing here ships in a player build.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace MeterLens.EditorTools
{
    internal static class MeterLensSetupTools
    {
        private const string ProviderProfilePath =
            "Assets/MetaXR/ObjectDetection_UnityInferenceEngine_ProviderProfile.asset";
        private const string SentisModelPath = "Assets/MetaXR/yolo12nNoNMS.sentis";
        private const string ReportPath = "Logs/meterlens_validation.txt";

        private const BindingFlags Any =
            BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static Type FindType(string fullName) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(fullName))
            .FirstOrDefault(t => t != null);

        // OVRProjectSetup exposes Level/Message/FixMessage as OptionalLambdaType<BuildTargetGroup, T>.
        private static object Unwrap(object optionalLambda, BuildTargetGroup group)
        {
            if (optionalLambda == null) return null;
            var getValue = optionalLambda.GetType().GetMethod("GetValue", new[] { typeof(BuildTargetGroup) });
            return getValue == null ? optionalLambda : getValue.Invoke(optionalLambda, new object[] { group });
        }

        private static IEnumerable<object> GetTasks(BuildTargetGroup group)
        {
            var setup = FindType("OVRProjectSetup");
            if (setup == null) throw new InvalidOperationException("OVRProjectSetup type not found.");

            var getTasks = setup.GetMethod("GetTasks", Any, null, new[] { typeof(BuildTargetGroup) }, null);
            if (getTasks == null) throw new InvalidOperationException("OVRProjectSetup.GetTasks not found.");

            return ((IEnumerable)getTasks.Invoke(null, new object[] { group })).Cast<object>();
        }

        [MenuItem("MeterLens/Report Project Setup Tasks (Android)")]
        public static void ReportProjectSetupTasks()
        {
            const BuildTargetGroup group = BuildTargetGroup.Android;
            var sb = new StringBuilder();
            sb.AppendLine($"Meta Project Setup Tool report - {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Unity {Application.unityVersion} | active build target {EditorUserBuildSettings.activeBuildTarget}");
            sb.AppendLine();

            var outstanding = new List<string>();
            var total = 0;

            foreach (var task in GetTasks(group))
            {
                total++;
                var type = task.GetType();

                bool valid;
                bool done;
                try
                {
                    valid = (bool)Unwrap(type.GetProperty("Valid", Any)?.GetValue(task), group);
                    var isDone = (Func<BuildTargetGroup, bool>)type.GetProperty("IsDone", Any).GetValue(task);
                    done = isDone(group);
                }
                catch (Exception e)
                {
                    outstanding.Add($"[EVAL-FAILED] {e.InnerException?.Message ?? e.Message}");
                    continue;
                }

                if (!valid || done) continue;

                var level = Unwrap(type.GetProperty("Level", Any)?.GetValue(task), group);
                var message = Unwrap(type.GetProperty("Message", Any)?.GetValue(task), group);
                var fixMessage = Unwrap(type.GetProperty("FixMessage", Any)?.GetValue(task), group);
                var taskGroup = type.GetProperty("Group", Any)?.GetValue(task);
                var ignored = (bool)type.GetMethod("IsIgnored", Any).Invoke(task, new object[] { group });
                var hasSyncFix = type.GetProperty("FixAction", Any)?.GetValue(task) != null;
                var hasAsyncFix = type.GetProperty("AsyncFixAction", Any)?.GetValue(task) != null;

                outstanding.Add(
                    $"[{level}] ({taskGroup}){(ignored ? " [IGNORED]" : "")} {message}" +
                    $"\n        fix: sync={hasSyncFix} async={hasAsyncFix}{(fixMessage != null ? " | " + fixMessage : "")}");
            }

            sb.AppendLine($"{total} registered tasks, {outstanding.Count} outstanding:");
            sb.AppendLine();
            foreach (var line in outstanding) sb.AppendLine(line);
            if (outstanding.Count == 0) sb.AppendLine("  (none)");

            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath)!);
            File.WriteAllText(ReportPath, sb.ToString());
            Debug.Log($"[MeterLens] Project Setup report written to {ReportPath}\n\n{sb}");
        }

        /// <summary>
        /// Runs the SDK's own fix for every outstanding task whose message mentions the
        /// Unity Inference Engine provider (missing model / labels / NMS shader).
        /// </summary>
        [MenuItem("MeterLens/Fix Object Detection Content (SDK fix)")]
        public static async void FixObjectDetectionContent()
        {
            const BuildTargetGroup group = BuildTargetGroup.Android;

            foreach (var task in GetTasks(group))
            {
                var type = task.GetType();
                var message = Unwrap(type.GetProperty("Message", Any)?.GetValue(task), group) as string;
                if (message == null || !message.Contains("UnityInferenceEngineProvider")) continue;

                var isDone = (Func<BuildTargetGroup, bool>)type.GetProperty("IsDone", Any).GetValue(task);
                if (isDone(group))
                {
                    Debug.Log($"[MeterLens] Already satisfied: {message}");
                    continue;
                }

                Debug.Log($"[MeterLens] Running SDK fix for: {message}");
                var fixAsync = type.GetMethod("FixAsync", Any, null, new[] { typeof(BuildTargetGroup) }, null);
                var result = await (Task<bool>)fixAsync.Invoke(task, new object[] { group });
                Debug.Log($"[MeterLens] Fix returned {result}; task now done = {isDone(group)}");
            }

            AssetDatabase.SaveAssets();
        }

        [MenuItem("MeterLens/Diagnose Object Detection Model")]
        public static void DiagnoseModel()
        {
            var sb = new StringBuilder();

            var fullPath = Path.Combine(Directory.GetCurrentDirectory(), SentisModelPath);
            sb.AppendLine($"{SentisModelPath}: exists={File.Exists(fullPath)}" +
                          (File.Exists(fullPath) ? $" size={new FileInfo(fullPath).Length} bytes" : ""));
            sb.AppendLine($"  importer: {AssetImporter.GetAtPath(SentisModelPath)?.GetType().FullName ?? "none"}");
            sb.AppendLine($"  main asset: {AssetDatabase.LoadMainAssetAtPath(SentisModelPath)?.GetType().FullName ?? "null"}");

            var modelAsset = AssetDatabase.LoadAssetAtPath<Unity.InferenceEngine.ModelAsset>(SentisModelPath);
            sb.AppendLine($"  as ModelAsset: {(modelAsset == null ? "NULL (import produced no ModelAsset)" : "OK")}");

            // Load straight from disk to separate "file is unreadable" from "importer re-serialization fails".
            try
            {
                var model = Unity.InferenceEngine.ModelLoader.Load(fullPath);
                if (model == null)
                {
                    sb.AppendLine("  ModelLoader.Load -> null");
                }
                else
                {
                    sb.AppendLine($"  ModelLoader.Load -> OK: {model.inputs.Count} inputs, " +
                                  $"{model.outputs.Count} outputs, {model.layers.Count} layers, " +
                                  $"{model.constants.Count} constants");
                    var produced = new HashSet<int>();
                    foreach (var i in model.inputs) produced.Add(i.index);
                    foreach (var c in model.constants) produced.Add(c.index);

                    var dangling = 0;
                    foreach (var layer in model.layers)
                    {
                        foreach (var input in layer.inputs)
                        {
                            if (input >= 0 && !produced.Contains(input))
                            {
                                if (dangling < 10)
                                    sb.AppendLine($"  DANGLING: layer {layer.GetType().Name} reads index {input} " +
                                                  "before anything produces it");
                                dangling++;
                            }
                        }
                        foreach (var output in layer.outputs) produced.Add(output);
                    }
                    sb.AppendLine($"  dangling input references: {dangling}");
                }
            }
            catch (Exception e)
            {
                sb.AppendLine($"  ModelLoader.Load threw: {e.GetType().Name}: {e.Message}");
            }

            var profile = AssetDatabase.LoadAssetAtPath<ScriptableObject>(ProviderProfilePath);
            if (profile != null)
            {
                var so = new SerializedObject(profile);
                foreach (var field in new[] { "modelFile", "classLabelsAsset", "nmsShader" })
                {
                    var prop = so.FindProperty(field);
                    sb.AppendLine($"  profile.{field} = " +
                                  (prop?.objectReferenceValue == null
                                      ? "NULL"
                                      : AssetDatabase.GetAssetPath(prop.objectReferenceValue)));
                }
            }

            Debug.Log($"[MeterLens] Model diagnosis:\n{sb}");
        }

        /// <summary>
        /// Adds the runtime headset-camera permission gate to the scene and points it at the
        /// components that must not run before the permission is granted.
        /// </summary>
        [MenuItem("MeterLens/Install Camera Permission Gate")]
        public static void InstallPermissionGate()
        {
            var cameraAccess = UnityEngine.Object.FindAnyObjectByType<Meta.XR.PassthroughCameraAccess>(
                FindObjectsInactive.Include);
            if (cameraAccess == null)
            {
                Debug.LogError("[MeterLens] No PassthroughCameraAccess in the scene; nothing to gate.");
                return;
            }

            var host = cameraAccess.gameObject;
            var gate = host.GetComponent<PassthroughCameraPermissionGate>();
            if (gate == null)
            {
                gate = Undo.AddComponent<PassthroughCameraPermissionGate>(host);
                Debug.Log($"[MeterLens] Added {nameof(PassthroughCameraPermissionGate)} to '{host.name}'.");
            }

            var gated = new List<Behaviour> { cameraAccess };
            var agent = UnityEngine.Object
                .FindAnyObjectByType<Meta.XR.BuildingBlocks.AIBlocks.ObjectDetectionAgent>(
                    FindObjectsInactive.Include);
            if (agent != null) gated.Add(agent);

            var so = new SerializedObject(gate);
            var array = so.FindProperty("gatedComponents");
            array.arraySize = gated.Count;
            for (var i = 0; i < gated.Count; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = gated[i];
            }
            so.ApplyModifiedProperties();

            EditorUtility.SetDirty(gate);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(host.scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(host.scene);
            Debug.Log($"[MeterLens] Gate wired to {gated.Count} component(s): " +
                      $"{string.Join(", ", gated.Select(g => g.GetType().Name))}. Scene saved.");
        }

        /// <summary>
        /// Narrows down why the importer's shape-inference pass throws
        /// KeyNotFoundException for tensor index 56.
        /// </summary>
        [MenuItem("MeterLens/Probe Model Tensor Index")]
        public static void ProbeTensorIndex()
        {
            const int probe = 56;
            var sb = new StringBuilder();
            var fullPath = Path.Combine(Directory.GetCurrentDirectory(), SentisModelPath);
            var model = Unity.InferenceEngine.ModelLoader.Load(fullPath);

            sb.AppendLine($"Probing tensor index {probe}");
            sb.AppendLine($"  is a model input: {model.inputs.Any(i => i.index == probe)}");
            sb.AppendLine($"  is a constant:    {model.constants.Any(c => c.index == probe)}");

            for (var i = 0; i < model.layers.Count; i++)
            {
                var layer = model.layers[i];
                if (layer.outputs.Contains(probe))
                    sb.AppendLine($"  produced by layer[{i}] {layer.GetType().Name}");
                if (layer.inputs.Contains(probe))
                    sb.AppendLine($"  consumed by layer[{i}] {layer.GetType().Name} " +
                                  $"(inputs: {string.Join(",", layer.inputs)})");
            }

            // Run the real inference pass one layer at a time to find the true failure point.
            var inferPartial = typeof(Unity.InferenceEngine.ModelLoader).Assembly
                .GetType("Unity.InferenceEngine.PartialInferenceContext");
            var ctx = Activator.CreateInstance(inferPartial, true);
            var add = inferPartial.GetMethod("AddPartialTensor", Any);
            var partialTensorType = typeof(Unity.InferenceEngine.ModelLoader).Assembly
                .GetType("Unity.InferenceEngine.PartialTensor");
            var create = partialTensorType.GetMethod("Create", Any, null,
                new[] { typeof(Unity.InferenceEngine.DataType), typeof(Unity.InferenceEngine.DynamicTensorShape) }, null);

            foreach (var c in model.constants)
                add.Invoke(ctx, new[] { (object)c.index, c.GetType().GetMethod("GetPartialTensor", Any).Invoke(c, null) });
            foreach (var input in model.inputs)
                add.Invoke(ctx, new[] { (object)input.index, create.Invoke(null, new object[] { input.dataType, input.shape }) });

            for (var i = 0; i < model.layers.Count; i++)
            {
                var layer = model.layers[i];
                try
                {
                    layer.GetType().GetMethod("InferPartial", Any).Invoke(layer, new[] { ctx });
                }
                catch (Exception e)
                {
                    var inner = e.InnerException ?? e;
                    sb.AppendLine($"  FIRST FAILURE at layer[{i}] {layer.GetType().Name}: " +
                                  $"{inner.GetType().Name}: {inner.Message}");
                    sb.AppendLine($"    inputs:  {string.Join(",", layer.inputs)}");
                    sb.AppendLine($"    outputs: {string.Join(",", layer.outputs)}");
                    break;
                }
            }

            Debug.Log($"[MeterLens] Tensor probe:\n{sb}");
        }

        /// <summary>
        /// Assigns the imported ModelAsset to the provider profile. Only succeeds once the
        /// .sentis file actually imports as a ModelAsset.
        /// </summary>
        [MenuItem("MeterLens/Assign Object Detection Model")]
        public static void AssignModel()
        {
            var profile = AssetDatabase.LoadAssetAtPath<ScriptableObject>(ProviderProfilePath);
            if (profile == null)
            {
                Debug.LogError($"[MeterLens] Provider profile not found at {ProviderProfilePath}");
                return;
            }

            var so = new SerializedObject(profile);
            var changed = false;

            var modelAsset = AssetDatabase.LoadAssetAtPath<Unity.InferenceEngine.ModelAsset>(SentisModelPath);
            var modelProp = so.FindProperty("modelFile");
            if (modelAsset == null)
            {
                Debug.LogError($"[MeterLens] {SentisModelPath} did not import as a ModelAsset, so modelFile " +
                               "cannot be assigned. Run 'Diagnose Object Detection Model' for details.");
            }
            else if (modelProp.objectReferenceValue != modelAsset)
            {
                modelProp.objectReferenceValue = modelAsset;
                changed = true;
            }

            var labels = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/MetaXR/class_labels.txt");
            var labelsProp = so.FindProperty("classLabelsAsset");
            if (labels != null && labelsProp.objectReferenceValue != labels)
            {
                labelsProp.objectReferenceValue = labels;
                changed = true;
            }

            var nmsProp = so.FindProperty("nmsShader");
            if (nmsProp.objectReferenceValue == null)
            {
                var nms = Resources.Load<ComputeShader>("NMSCompute");
                if (nms != null)
                {
                    nmsProp.objectReferenceValue = nms;
                    changed = true;
                }
            }

            if (!changed)
            {
                Debug.Log("[MeterLens] Provider profile already up to date.");
                return;
            }

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            Debug.Log("[MeterLens] Provider profile updated and saved.");
        }
    }
}
