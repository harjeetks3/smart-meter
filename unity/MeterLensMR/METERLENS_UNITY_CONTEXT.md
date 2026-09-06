# MeterLens MR — Unity Context

Standalone Meta Quest 3 mixed-reality energy dashboard.
Last updated: 2026-09-06. All statements below were verified against the live Unity Editor
(Unity 6000.3.7f1, MCP bridge), not just against files on disk.

**A Quest 3 device test has been run and passed** — reported by the developer, 2026-09-06.
See §4a for what that covers and what it does not.

---

## 1. Current scene and package versions

### Scene
`Assets/Scenes/SampleScene.unity` (build index 0), 9 root objects:

| Root object | Purpose |
| --- | --- |
| `Directional Light` | Scene lighting |
| `Global Volume` | URP post-processing volume |
| `[BuildingBlock] Camera Rig` | `OVRManager` + `TrackingSpace` (eye/hand/tracker anchors), `[BuildingBlock] OVRInteractionComprehensive` (hands, controllers, locomotion) |
| `[BuildingBlock] Cube` | Grabbable cube + `HandGrabInstallationRoutine` |
| `[BuildingBlock] Passthrough` | Passthrough layer |
| `[BuildingBlock] MR Utility Kit` | MRUK |
| `[BuildingBlock] RoomModel` | Room model |
| `[BuildingBlock] Passthrough Camera Access` | `PassthroughCameraAccess` + **`PassthroughCameraPermissionGate` (new)** |
| `[BuildingBlock] Object Detection` | `ObjectDetectionAgent`, `ObjectDetectionVisualizer`, `EnvironmentDepthManager`, `DepthTextureAccess`, `DebugInspector` |

Passthrough is enabled (`OVRManager.isInsightPassthroughEnabled = true`) and `CenterEyeAnchor`
is tagged `MainCamera`.

### Packages (`Packages/manifest.json`)

| Package | Version | Note |
| --- | --- | --- |
| Unity Editor | 6000.3.7f1 | |
| `com.meta.xr.sdk.all` | 83.0.4 | |
| `com.unity.ai.inference` | **2.2.1** | **Changed** from 2.4.1 — see §5 |
| `com.unity.xr.meta-openxr` | **2.2.0** | **Added** — required by DepthAPI, see §5 |
| `com.unity.xr.openxr` | 1.16.1 | |
| `com.unity.xr.management` | 4.5.4 | |
| `com.unity.render-pipelines.universal` | 17.3.0 | |
| `com.unity.inputsystem` | 1.18.0 | |

Active build target: **Android**.

Both package changes were made by the developer after the initial audit, and both were
necessary. They are what unblocked object detection and cleared the two Required validation
tasks. Do not revert them — §5 explains why.

---

## 2. Verification of the previous file-based findings

The earlier inspection was partly inaccurate. Live-editor results:

| # | Reported finding | Verified result |
| --- | --- | --- |
| 1 | `ObjectDetectionAgent.providerAsset` unassigned | **Incorrect.** Already assigned to `Assets/MetaXR/ObjectDetection_UnityInferenceEngine_ProviderProfile.asset`. |
| 2 | Profile's `modelFile` **and** `classLabelsAsset` unassigned | **Half correct.** `classLabelsAsset` was already assigned to `class_labels.txt`; `nmsShader` was already assigned to `NMSCompute.compute`. Only **`modelFile`** was unassigned — since fixed, see §5. |
| 3 | `Assets/MetaXR` holds `yolo12nNoNMS.sentis` and `class_labels.txt` | **Correct.** 2,908,228 bytes and 80 COCO class labels respectively. |
| 4 | Camera permission declared in manifest, but OVRManager's startup request disabled | **Half correct.** `horizonos.permission.HEADSET_CAMERA` is in `Assets/Plugins/Android/AndroidManifest.xml`, but `OVRManager.requestPassthroughCameraAccessPermissionOnStartup` was **already `true`**. It was never disabled. |
| 5 | MRUK uses device room data with sample-prefab fallback | **Correct.** `SceneSettings.DataSource = DeviceWithPrefabFallback`, `LoadSceneOnStartup = true`, room prefab `Generic`. |

---

## 3. Changes made

### Assets modified
- **`Assets/MetaXR/ObjectDetection_UnityInferenceEngine_ProviderProfile.asset`** — `supportedInferenceTypes` persisted from `0` (`None`) to `4` (`OnDevice`). The SDK's `OnValidate` was promoting this in memory on every load but the value had never been written to disk. `modelFile` was subsequently assigned to `yolo12nNoNMS.sentis` once the Inference Engine downgrade let it import (§5); `classLabelsAsset` and `nmsShader` were already correct.

### Scene modified
- **`[BuildingBlock] Passthrough Camera Access`** — added `MeterLens.PassthroughCameraPermissionGate`, wired to gate two components: `Meta.XR.PassthroughCameraAccess` and `Meta.XR.BuildingBlocks.AIBlocks.ObjectDetectionAgent`.

No existing component, reference, or building block was removed or altered.

### Files added
- **`Assets/Scripts/MeterLens/PassthroughCameraPermissionGate.cs`** (runtime) — requests
  `horizonos.permission.HEADSET_CAMERA` and makes the outcome explicit:
  - Disables the gated components in `Awake`, before passthrough camera access can fail silently.
  - Grants → re-enables them and fires `OnPermissionGranted`.
  - Denied → logs `Debug.LogError` with recovery instructions and fires `OnPermissionDenied(string reason)`.
  - 60 s watchdog covers permanent "don't ask again" denial, where Android shows no dialog and
    fires no callback at all.
  - `RequestPermission()` is public so a retry button can call it.
  - In the Editor / non-Android the permission is treated as granted, so Editor workflows are unaffected.

  This complements rather than replaces `OVRManager`'s startup request, which only emits a
  `Debug.LogWarning` on denial and leaves the camera components running against a camera
  they cannot open.

- **`Assets/Editor/MeterLens/MeterLensSetupTools.cs`** (editor-only) — diagnostics that drive the
  SDK's own fixes rather than reimplementing them. Menu items under `MeterLens/`:
  `Report Project Setup Tasks (Android)`, `Fix Object Detection Content (SDK fix)`,
  `Diagnose Object Detection Model`, `Probe Model Tensor Index`,
  `Install Camera Permission Gate`, `Assign Object Detection Model`.

- **`Logs/meterlens_validation.txt`** — generated Project Setup Tool report.

### Packages changed (by the developer, after the audit)
- `com.unity.ai.inference` **2.4.1 → 2.2.1** — unblocked the model import (§5).
- `com.unity.xr.meta-openxr` **added at 2.2.0** — cleared the DepthAPI Required task.

Not touched: `Library/PackageCache`, `AndroidManifest.xml`.
No cloud AI service or API key was added.

---

## 4. Checks performed and results

| Check | Result |
| --- | --- |
| Live editor connectivity | OK — hierarchy, components, console, and code execution all reachable |
| Script compilation | **Clean.** 0 errors after adding both new scripts |
| Console | Clean. One pre-existing unrelated warning from the Meta SDK about custom main-toolbar elements (`StatusIcon.cs:177`) |
| Scene saved | Yes — `Assets/Scenes/SampleScene.unity` |
| Provider profile saved | Yes — `supportedInferenceTypes: 4` on disk |
| Meta Project Setup Tool (Android) | 108 tasks registered, **2 outstanding**, both Recommended (below) |
| `.sentis` import | **OK** — imports as `Unity.InferenceEngine.ModelAsset`, 3 sub-assets |
| Provider profile fully wired | Yes — `modelFile`, `classLabelsAsset`, `nmsShader` all assigned |
| On-device test (Quest 3) | **Passed, including object detection** — see §4a |

### 4a. Quest 3 device test — 2026-09-06

Developer-reported: the project built, deployed and ran on a Quest 3, and **object detection
worked** — blue bounding boxes tracked real objects with correct COCO labels (mouse, laptop,
monitor, cup). This is a device result, not an automated one.

Confirmed by that run:
- Android build, deploy and launch on Quest 3 all succeed.
- Passthrough renders.
- Scene runs: camera rig, interaction rig, grabbable cube, MRUK / RoomModel.
- `PassthroughCameraPermissionGate` works on device — the prompt appears, the app proceeds,
  and the gate re-enables `PassthroughCameraAccess` and `ObjectDetectionAgent` on grant.
- **The full inference path works end to end**: passthrough camera frame → `ObjectDetectionAgent`
  → `UnityInferenceEngineProvider` (Unity Inference Engine 2.2.1, GPUCompute backend, NMS
  compute shader) → `ObjectDetectionVisualizer` bounding boxes, with labels resolved from
  `class_labels.txt`.

**Still unverified:**
- The **denial** branch of the permission gate (deny, and permanently deny / "don't ask
  again") — the path the gate mainly exists for. The successful run granted the permission.
- Detection accuracy, frame rate and thermal behaviour over a sustained session.

### Outstanding Project Setup Tool tasks (Android)

Both remaining tasks are **Recommended**, Platform-SDK-only, and ignorable for this demo.
No Required tasks remain.

1. Complete a Data Use Checkup for DUC policy.
2. Set up the application ID and package name.

---

## 5. Resolved: the model import blocker

### RESOLVED — `yolo12nNoNMS.sentis` would not import under Inference Engine 2.4.1

**Status: fixed** by downgrading `com.unity.ai.inference` from 2.4.1 to **2.2.1**, Meta's
declared baseline. The model now imports as a `Unity.InferenceEngine.ModelAsset` (3 sub-assets),
`modelFile` is assigned, and detection runs on device (§4a). The `.sentis` bytes were never
changed — the same 2,908,228-byte file that failed under 2.4.1 imports cleanly under 2.2.1.

The DepthAPI Required task was cleared in the same pass by adding
`com.unity.xr.meta-openxr@2.2.0`.

Keeping the diagnosis below, because it explains why the version pin matters and what to check
if anyone upgrades the Inference Engine again.

Original import error under 2.4.1:

```
Asset import failed, "Assets/MetaXR/yolo12nNoNMS.sentis"
  KeyNotFoundException: The given key '56' was not present in the dictionary.
  Unity.InferenceEngine.PartialInferenceContext.GetPartialTensor (index 56)
  Unity.InferenceEngine.Layers.Conv.InferPartial
  Unity.InferenceEngine.Compiler.Analyser.PartialInferenceAnalysis.InferModelPartialTensors
  Unity.InferenceEngine.Model.InferDataTypesShapes
  Unity.InferenceEngine.ModelWriter.SaveModel (ModelWriter.cs:100)
  Unity.InferenceEngine.Editor.Sentis.SentisModelImporter.OnImportAsset (line 24)
```

`SentisModelImporter.OnImportAsset` returns early when this throws, so no `ModelAsset` is
created and the SDK's auto-fix then reports `Failed to load asset at path`.

What was established about the cause:

- **The file is not corrupt and is not a partial download.** `ModelLoader.Load` succeeds and
  returns a well-formed graph: 1 input, 3 outputs, 676 layers, 312 constants.
- **The graph is topologically valid.** Tensor index 56 is produced by `layer[12] Split` and
  consumed by `layer[15] Conv`, `layer[21] Add` and `layer[22] Concat` — all strictly after
  their producer. A full scan found **0 dangling input references**.
- **Re-downloading gives identical bytes.** The SDK's own fix
  (`AIBlocksSetupRules.FixMissingContent`, content ID `24801439399478345`) was run; it
  re-fetched the file with cache disabled and produced the same 2,908,228 bytes, then failed
  identically. So this is the model Meta ships, not a bad local copy.
- **Version context.** `Meta.XR.BuildingBlocks.AIBlocks.asmdef` declares its
  `UNITY_INFERENCE_INSTALLED` baseline as `com.unity.ai.inference` **2.2.1**; the project has
  **2.4.1**.

Conclusion: the model Meta XR SDK 83.0.4 ships is not consumable by Inference Engine **2.4.1's**
partial shape-inference pass — `Split.InferPartial` does not register all of its outputs into
the inference context, so the downstream `Conv` fails. An SDK/engine version incompatibility,
not a project misconfiguration.

Three options were identified; **option A was applied and worked**:

- **A. Pin `com.unity.ai.inference` to Meta's 2.2.1 baseline.** ✅ Applied. Model imports,
  detection runs on device.
- **B.** Re-export with the installed engine via `Meta > Tools > Unity Inference Engine >
  ONNX Model Converter`. Not needed. Keep as the fallback if the engine ever has to move
  forward: it bakes NMS in and emits the three outputs (`boxes`, `classIds`, `scores`) the
  provider expects, but requires supplying a YOLO `.onnx` — a licensing decision, since
  YOLO12 is AGPL-3.0.
- **C.** Report to Meta as an SDK 83.0.4 / Inference Engine 2.4.1 incompatibility. Still worth
  doing; unblocks future upgrades for everyone.

### If you upgrade `com.unity.ai.inference` again

This is the project's most fragile pin. Before accepting an upgrade, check in this order:

1. Does `Assets/MetaXR/yolo12nNoNMS.sentis` still load as a `ModelAsset`? Run
   `MeterLens > Diagnose Object Detection Model`. If it reports `UnityEditor.DefaultAsset`,
   the new version has the same problem.
2. Is `modelFile` still assigned on the provider profile? A failed import **silently nulls it**,
   and the SDK auto-fix logs only `Failed to load asset at path`.
3. Re-test on device. A null `modelFile` does not crash the app — the exception is thrown in
   `ObjectDetectionAgent.Awake`, which Unity logs and swallows, so everything else keeps
   working and only the boxes go missing.

---

## 5a. Remaining open items

- **Permission-denial path untested on device.** Deny, and permanently deny, are the cases
  `PassthroughCameraPermissionGate` exists for and neither has been exercised.
- **`com.unity.ai.inference` is pinned to 2.2.1** and should not be bumped casually — above.
- **The model is 80-class COCO. It has no electricity-meter class**, so it cannot recognise a
  Holley meter. Current object detection is a general demonstration only.
- Detection accuracy, frame rate and thermals over a sustained session are unmeasured.

---

## 6. Next task

The baseline works on device: passthrough, interaction, MRUK and general object detection all
run on a Quest 3. The next block of work is turning that into the MeterLens dashboard.

1. **Wire `ObjectDetectionAgent.OnDetectionResponseReceived` to the MeterLens dashboard UI.**
   The event delivers `List<BoxData>` (position, rotation, scale, `"label score"`) each frame.
   This is the main build-out step.
2. **Test the permission-denial path on device** — deny, then deny permanently, and confirm the
   app reports it clearly rather than showing a silent dead camera feed. Cheap, and it is the
   one code path added in this pass that has never executed.
3. **Measure a sustained session** — frame rate, thermals and detection stability with
   `realtimeInference = true` at 640×640, `layersPerFrame = 22`. Tune `layersPerFrame`,
   `minConfidence` (0.5) or `RequestedResolution` (1280×960) if the headset throttles.
4. **Decide how meter identification will actually work.** COCO has no electricity-meter class,
   so recognising a Holley meter needs a different approach — a custom-trained model exported
   through the ONNX converter (§5, option B), or a non-ML path such as a marker or manual
   placement. Worth deciding before the dashboard UI hardens around the current shape.

Out of scope for now, by instruction: automatic Holley meter recognition and backend integration.
