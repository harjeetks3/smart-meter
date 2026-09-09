# MeterLens MR — Unity Context

Standalone Meta Quest 3 mixed-reality energy dashboard.

Current: §11 records teammate handoff. The user reports the final energy-effects version works
well on Quest and has frozen features for submission. Transfer to a teammate's computer still
requires its own live acceptance test. Historical sections retain evidence available at their dates.
Last updated: 2026-09-08. Authoritative project: `C:\Dev\smart-meter\unity\MeterLensMR`.
Sections 1–7 retain historical editor/device evidence from 2026-09-06. Section 8 records the
current REST implementation, file/compile checks and remaining device acceptance; those are
not claims of a new live-Editor or headset run.

**A Quest 3 device test has been run and passed** — reported by the developer, 2026-09-06.
See §4a for what that covers and what it does not.

**§7 records the first MeterLens implementation slice** (2026-09-06): a new
`Assets/Scenes/MeterLensScene.unity` with manual meter placement, the compact Instrument Plate
and the spatial tether, on labelled fixture data. `SampleScene` is unchanged and remains the
baseline. §6 below predates that slice and is superseded by it where the two disagree — see §7.
The developer subsequently reported the Instrument Plate and interactions working on Quest.
Current scope omits CV: keep Object Detection and Passthrough Camera Access disabled in
MeterLensScene. See §8 for the REST foundation; old fixture-only/disabled-Menu notes are historical.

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

---

## 7. Implementation slice 1 — MeterLensScene, placement, Instrument Plate, tether

Date: 2026-09-06. Scope approved by the developer before work started; the approved visual
direction is **Instrument Plate** from `docs/meterlens/exports/v001`. Everything below runs on
**labelled fixture data only** — there is no API integration, expanded graph, persistent anchor
or automatic meter recognition in this slice, by instruction.

**Not yet tested on a headset.** All results in §7c are Unity Editor results without an XR
device attached. The developer performs the Quest test.

### 7a. Files created

Runtime scripts, `Assets/Scripts/MeterLens/`:

| File | Role |
| --- | --- |
| `MeterLensDesignTokens.cs` | Colours and metre/millimetre constants transcribed from `DESIGN_TOKENS.md` and the v001 export (export is drawn at 1 mm = 1.5 px) |
| `MeterLensMeshes.cs` | Procedural ring / disc / quad / extruded rounded-box meshes |
| `SimulatedMeterFixture.cs` | `ScriptableObject` fixture. Field names mirror the v1 API contract so the later adapter can replace it without touching the panel binding |
| `MeterLensSelectInput.cs` | Subscribes to the rig's existing `ControllerSelector` / `IndexPinchSelector`, so "confirm" is exactly what the rig treats as select. Editor camera-ray + spacebar fallback compiled out of player builds |
| `MeterOriginPlacer.cs` | Manual meter-origin placement; MRUK room raycast when available, adjustable distance when not; 5 cm nudges |
| `MeterMarkerRing.cs` | 0.05 m marker: ring, four ticks, centre dot, halo; Preview / Confirmed / Lost states and the 180 ms settle |
| `SpatialTether.cs` | Cyan conduit: edge routing, cubic curve, node, four states |
| `PanelRailTransformer.cs` | ISDK `ITransformer` for the rail: 1:1 follow, yaw only, roll and pitch locked |
| `PanelMoveModeController.cs` | Button-based Move fallback; the plate rides the active ray |
| `InstrumentPlatePanel.cs` | Compact plate: fixture binding, preview/opaque presentation, rail visual states |
| `PlacementToolbar.cs` | Toolbar button events |
| `UISparkline.cs` | Bounded polyline graphic with a labelled zero baseline |
| `Diagnostics/MeterLensEditorChecks.cs` | Editor-only play-mode check runner (`#if UNITY_EDITOR`) |

Editor tools, `Assets/Editor/MeterLens/`:

- `MeterLensSceneBuilder.cs` — menu `MeterLens/1. Import TMP Essential Resources` and
  `MeterLens/2. Build MeterLens Scene (from SampleScene)`. Regenerates sprites, materials,
  meshes, the fixture asset, all four prefabs and the scene deterministically. It refuses to run
  if the open scene has unsaved changes, and never saves `SampleScene`.
- `MeterLensEditorChecksMenu.cs` — menu `MeterLens/3. Run Editor Interaction Checks (Play Mode)`.

Generated assets (all produced by the builder, safe to delete and regenerate):
`Assets/Prefabs/MeterLens/` (`InstrumentPlatePanel`, `MeterMarker`, `SpatialTether`,
`PlacementToolbar`), `Assets/Materials/MeterLens/` (eight URP materials),
`Assets/Textures/MeterLens/` (three nine-slice sprites plus one dash texture),
`Assets/Meshes/MeterLens/` (`PlateBacking`, `TopRail`),
`Assets/Data/MeterLens/SimulatedFixture_Default.asset`,
`Assets/Scenes/MeterLensScene.unity`.

`Assets/TextMesh Pro/` — TMP Essential Resources, imported from the copy bundled inside
`com.unity.ugui`. **Nothing was downloaded.** The interim font is **Liberation Sans** (OFL,
ships with TMP). Typography is centralised in the builder's `Text()` helper and the size tokens,
so Archivo can be substituted during visual polish.

### 7b. Files changed

- `ProjectSettings/EditorBuildSettings.asset` — `MeterLensScene` added at index 0,
  `SampleScene` retained and enabled at index 1.

Nothing else. Verified: `git diff` on `Assets/Scenes/SampleScene.unity`, `Packages/manifest.json`,
`Packages/packages-lock.json`, `Assets/MetaXR`, `Assets/Oculus`, `Assets/XR` and
`ProjectSettings/ProjectSettings.asset` is **empty**. All package pins are unchanged.

### 7c. Checks run and actual results

1. **Compilation** — all 16 MeterLens types load; no compile errors.
2. **Editor interaction checks** — `MeterLens/3.`, Unity 6000.3.7f1, no XR device.
   **57 passed, 0 failed.** Report: `Logs/meterlens_editor_checks.txt`. Covers: initial Placing
   state; toolbar / marker / tether / panel preview states; 5 cm Nearer, Further and Raise
   nudges; left/right panel side flip; Confirm and its state transitions; fixture binding
   including the SIMULATED ribbon, the `SIMULATED · fixture` badge and the `No live source`
   status; disabled Expand graph plus its stated reason; the 24-point sparkline; tether starting
   at the ring edge; node clamped onto a plate edge and lying on the front face; node switching
   right to left edge when the plate crosses the marker; node moving to the bottom edge when the
   marker sits below the plate; the marker provably unmoved by panel movement; rail release
   re-facing the user; the 0.50 m near-limit snap-back; Move mode enter and exit; Reposition
   preserving the marker-relative offset; Cancel restoring both poses; SIMULATED still visible
   after the full flow.
3. **Console, play mode** — `MeterLensScene` produces **six errors, all pre-existing**. The
   untouched `SampleScene` baseline was run in play mode for comparison and produced **the same
   six**: MRUK `CameraSetNativeTexture` / `CameraGetLatestImage` "only supported on Android", and
   four `EnvironmentDepth` / XR-provider errors. These are Meta SDK "no headset attached"
   errors. **The slice introduces no new errors or warnings.**
4. **Visual render** — panel and toolbar rendered offscreen to
   `Logs/meterlens_panel_preview.png` and `Logs/meterlens_toolbar_preview.png` and inspected.

Two real defects were found by these checks and fixed:

- `static readonly MaterialPropertyBlock` field initialisers threw
  `UnityException: CreateImpl is not allowed to be called from a MonoBehaviour constructor`
  during `AddComponent`, which aborted marker and tether prefab creation. Now created lazily.
- Nine-slice sprites were authored at `spritePixelsPerUnit = 1` against the Canvas default
  `referencePixelsPerUnit = 100`, so `Image` computed a roughly 750-unit slice border, slicing
  degenerated into a stretch, and every rounded rectangle rendered as an ellipse with about
  19 mm edges instead of 1.5 mm. Sprites are now authored at 100 PPU.
  `Canvas.referencePixelsPerUnit` is **not** a serialised Canvas field — it comes from
  `CanvasScaler` — so setting it in code does not persist into a prefab. Do not reintroduce
  that approach.

### 7d. Not tested — for the developer's Quest pass

None of the following has been exercised, because the Editor has no XR device attached:

- Passthrough, object detection and the baseline cube grab inside `MeterLensScene`.
- Confirm via controller trigger and via hand pinch.
- Rail grab with hands, near controller grab, and controller ray grab at distance.
- MRUK room-surface hits (needs Space Setup on the headset), and the distance fallback path.
- Text legibility at 0.8 / 1.0 / 1.2 m, and opacity against a bright wall.
- Tether stability during a real grab; frame rate and thermals.
- Tracking-loss behaviour. `SpatialTether.State.Lost` and `MeterMarkerRing.State.Lost` are
  implemented and reachable, but **nothing drives them yet** — no tracking-loss detector is
  wired in this slice, and the recovery prompt from the export is not built.

### 7e. Known gaps and deliberate omissions

- Setup menu, Live/Demo selector, expanded graph, tabs, Raw Meter Data, sample pulse, high-usage
  threshold, text-scale variants and the reduced-motion settings UI: **not in this slice.**
  `MeterMarkerRing.ReducedMotion` exists as a field but has no settings UI behind it.
- The Menu button is present but disabled. Expand graph is present and disabled, with the reason
  "Expand graph and Menu: available after API integration" shown beside it.
- Placement uses a single confirm gesture plus the toolbar; there is no undo beyond Cancel.
- Fixture status deliberately reads `No live source` rather than a fabricated freshness age.

### 7f. Next owner and action

Developer: run `MeterLensScene` on the Quest 3 and work through §7d. Nothing in this slice has
been committed or pushed. After the device pass, the next bounded slice is the read-only v1 API
adapter replacing `SimulatedMeterFixture`, under the file ownership in `docs/meterlens/HANDOFF.md`.

---

## 8. REST foundation — 2026-09-07 (current)

### 8a. Baseline and scope

- Checkout moved outside OneDrive: `C:\Dev\smart-meter`; Unity: `unity/MeterLensMR`.
- The developer reports a working Quest build with the simulated Instrument Plate and interactions.
  This supersedes §7's pre-device status, but is not evidence that every §7d recovery/comfort case passed.
- Computer vision and automatic meter recognition are omitted. Saved MeterLensScene has Object
  Detection and Passthrough Camera Access inactive; normal passthrough remains active. Packages,
  SampleScene, existing prefabs, manual placement, grabbing, repositioning and tether are preserved.
- Working tree already contained uncommitted Unity implementation and package/settings edits.
  They were preserved. No commit/push, backend/frontend edit or Vercel configuration in this task.

### 8b. Implemented

- `MeterReading`: nullable double scalar values, timestamp/received time, source, simulation,
  quality and server freshness. Only the actual v1 fields are mapped. No guessed phase values.
- `MeterApiParser`: explicit Newtonsoft token validation (already-installed 3.2.2 dependency;
  no package changes), rejects unsupported/invalid readings, preserves zero versus null.
- `MeterReadingSession`: Connecting/Live/Stale/Offline/Invalid/Empty/Simulated snapshots. Age
  advances monotonically between requests and offline. Duplicate timestamps cannot rejuvenate
  readings or produce new-reading events; older responses cannot overwrite a newer sample.
- `DataConnectionManager`: sequential UnityWebRequest GETs. Capabilities once per explicit Live
  session; latest at `connection.recommendedLatestPollSeconds` (default 3, bounded 1–300).
  Timeout default 10 seconds; failure delays default 3/6/12/30 seconds after completion. Pause/
  disable cancels in-flight work; resume preserves deduplication and does not refetch capabilities.
  No redirects, credentials, tokens, Firebase SDK, history or write requests.
- `MeterApiConfig_Local.asset`: configurable origin, **blank by design** until the developer
  enters the PC LAN URL. Live default; Start In Demo is an explicit fixture-only startup option.
  Invalid URL displays a configuration message instead of polling. Quest loopback is rejected.
- Instrument Plate binds `powerW`, `energyImportTotalKwh`, `energyExportTotalKwh`. Nulls display
  `—`; retained values are last-known on offline/invalid/404; server simulation stays labelled.
  Menu's existing 48 mm target is now two-line Use Demo / Go Live. Demo always has SIMULATED,
  No live source and no invented sample timestamp. Switching sources does not reset placement.
- No live graph, expanded graph, historical tabs or energy pulses. Fixture sparkline is only
  visible in local Demo; Live replaces it with a not-implemented explanation. Expand is disabled.
- Saved MeterLensScene has the REST component/config references. `ProjectSettings.asset` changes
  only `insecureHttpOption` to DevelopmentOnly within this task's delta. Use a Development Build
  for local HTTP; non-development builds require HTTPS.
- Added MeterLens menu 4 (wire current saved scene, without rebuilding) and 5 (REST checks).
  **Do not run the old scene builder for REST setup:** it replaces scene/prefabs from SampleScene
  and may restore CV defaults. The saved scene is already wired; menu 4 is a repair tool only.

### 8c. Verification actually performed

- **48/48** pure parser/state checks passed in a local .NET harness executing the actual C# files.
  Covers real scalar mapping, null/zero/signed power, invalid/partial input, provenance, poll
  recommendation, equivalent timestamps, duplicates, ordering, age, stale/offline/invalid/404 recovery.
- Full runtime and editor C# compilation passed (exit 0), against Unity 6000.3.7f1's installed
  references. This is compilation evidence, **not** a new Unity/IL2CPP build or Play Mode run.
- Backend `npm test`: **29/29 passed**; no backend modifications.
- Saved scene/config GUID links and disabled CV/active passthrough checked. Before/after hashes
  confirm packages/lock, prefabs, SampleScene and backend/frontend were untouched by this task.
- Ignored local verification harness/output: `Logs/RestChecks/`. Menu 5 reruns the same pure
  checks plus scene references inside Unity; no extra test package is required.
- Existing interaction runner now explicitly enters Demo for deterministic assertions. §7c's
  57 passed remains historical; the updated runner was compiled but not executed this session.

### 8d. Next owner / still untested

Developer: follow [HANDOFF.md](../../docs/meterlens/HANDOFF.md#local-rest-setup-and-acceptance).
Set the config asset's Base Url to the actual PC LAN origin (port 3000 unless overridden), start
the existing local API with its server-only environment, and verify Live/Demo then stale/offline
recovery in Editor and on Quest. Local Express still reads Firestore; offline Demo is separate.
Test suspend/resume, mode switching during a request, button legibility and placement/grab/tether
regressions. Record actual results here. The new live transport, APK/IL2CPP build and all on-device
REST paths remain untested. No endpoint was queried or cloud record written during this task.

The exact 16 created / 10 updated authored files are listed in HANDOFF's REST session record.
Prior sections are retained as dated history. No files staged, committed or pushed.

---

## 9. Session graph + expanded interaction — 2026-09-08 (previous slice)

### Implemented

- User approved the session-only graph plan after reporting the live REST version working.
  The working checkout remains C:\Dev\smart-meter; preserve the configured API origin.
- MeterGraphBuffer stores up to 120 real timestamp/powerW samples, deduplicates and rejects
  older samples, and clears on source/session changes. Null power, interruption and long-gap
  boundaries break segments. Signed watts and zero remain valid; axis scale expands but never
  shrinks until source/session reset. Graph Gap Seconds is exposed on the scene controller (30).
- UISparkline now renders timestamps with bounded native Canvas mesh geometry: empty state,
  a dot for isolated points, gaps, a zero baseline, and selected-point highlight.
- MeterGraphPresenter binds one buffer to compact and expanded graphs. It listens to existing
  state/new-reading events and has no network or write code. DataConnectionManager only gained
  SourceSessionVersion metadata; its routes, scheduling, retries and URL settings are unchanged.
- Demo replays fixture power every two seconds with a SIMULATED elapsed timeline, no physical
  timestamps and fixed fixture cumulative totals. No resume catch-up burst; no Firebase writes.
- ExpandedGraphPanel.prefab is a small prefab recipe referencing the existing tested plate
  prefab. Build creates a private native clone, relayouts to 0.90 x 0.60 m and retains its Meta
  rail/ray controls. The original compact prefab/material/mesh assets are not overwritten.
  The new rounded backing mesh belongs to the runtime instance and is disposed on destruction.
- MeterLensSceneController selects one ActivePanel (shared InstrumentPlatePanel surface contract).
  Expand hides compact; expanded grab/Move moves only the expanded surface. Tether targets active
  bounds; marker never follows it. Return restores compact position/rotation. Reposition is
  compact-only; transitions are blocked while held/moving. Expanded near-limit uses face distance.
- Plot sits 2 mm proud of its card. Opening fades content over 160 ms with input temporarily
  disabled; reducedMotion uses immediate reveal. No automatic camera movement or two-hand scale.
- Select plot / Previous / Next inspects an actual sample; full local date/time/offset, power
  and provenance are shown. Selection remains stable on append and clears with an explanation
  when evicted. Missing power is not turned into zero; server simulation remains labelled.
- Saved MeterLensScene gained only an expandedGraphPrefab reference in this task. Object Detection
  and Passthrough Camera Access stay disabled; normal passthrough stays enabled.
- No history requests/tabs, phase bars, energy pulses, CV, persistence, package or backend changes.
  Existing polling still uses Firestore quota; graphs themselves add no requests.

### Verification and limitations

- 31/31 new pure graph checks + 48/48 REST checks passed using actual C# source in the ignored
  Logs/RestChecks harness. 29/29 backend tests passed.
- Full runtime/editor compilation against installed Unity 6000.3.7f1 assemblies passed.
  This is not a Unity Play Mode, Android/IL2CPP, frame-rate or headset validation result.
- Menu 6: Run Graph Buffer Checks adds pure checks and prefab import validation inside Unity.
- Menu 3's existing interaction runner now checks replay data, expansion dimensions, shared
  samples, resized ray bounds, tether routing, sample inspection, expanded grab/Move, unchanged
  marker and exact compact-pose restoration. It was compiled, not executed in this session.
- Saved references, new GUIDs and before/after hashes are reviewed. Existing package/config,
  compact prefab, materials, SampleScene, API and frontend changes are preserved.
- Still to test: Unity import, actual ray/hand sample selection, text layout and opacity, fade,
  expanded grab/suspend recovery, reduced motion and sustained Quest performance. No new API
  request or cloud write was made to verify graph code.

### Handoff

Open existing MeterLensScene; allow import/reload (preserve unsaved editor work first). Do not
run the old scene builder. Run menus 6 and 3, then test Live with the existing local server/reader.
A single dot initially is expected; wait for distinct meter timestamps or use Demo for a quick
graph replay. Confirm placement before Expand. Build a Development APK for local HTTP and test
the checklist in docs/meterlens/HANDOFF.md.

Exact new/changed paths are listed in the handoff. No commit or push.

---

## 10. Energy pulse + high-usage effects — 2026-09-08 (current)

- Baseline: clean HEAD a74c8cf. User reports the graph version working. Preserve that baseline,
  configured API origin, CV-off roots, normal passthrough and existing manual placement/interaction.
- MeterPulsePolicy is a pure exact-timestamp/dwell state machine: reject equal/older timestamps;
  first startup/source/recovery sample is a nonanimated baseline. Missing/invalid power cannot
  pulse. Runtime gates transport freshness continuously, confirmed marker, head tracking, focus,
  pause and placement/Move states. No catch-up queue. Local Demo uses elapsed time, not fake dates.
- EnergyPulseSystem subscribes to existing NewReading and graph DemoSample. One reused 8-point
  LineRenderer samples SpatialTether's current arc-length route. Compact/expanded target changes
  need no additional source requests. Normal travel 600 ms / 8 mm, high-entry 800 ms / 12 mm.
  Cyan physical-data cue, purple simulated cue, amber high-entry; direction means data arrival.
  Travel cancels within 0.50 m of the head. This is not real obstacle detection or a safety system.
- Optional warning starts Off, threshold 2000 W. Two fresh distinct samples above threshold enter;
  two below 90% clear. Export magnitude and isolated single spikes do not trigger it. Stronger
  cue only on entry; static High usage text remains. Interrupted data shows Last known high usage.
  A small noninteractive label above the meter marker is hidden while spatial tracking is invalid.
- EnergyEffectsControls clones the existing tested native button style inside both Canvas bounds.
  Footer Effects opens an opaque body overlay; source/freshness header remains visible and the
  original detailed connection explanation moves into the overlay footer. All targets 48 mm high.
  Session-only Pulses On/Off, Reduced Motion, Warning On/Off, threshold ±500 W (500–10000), Demo spike.
  Reduced Motion cancels travel/marker settle and makes expanded reveal immediate. Pulses Off
  suppresses motion but not warning evaluation. No new text-scale/high-contrast preference yet.
- Demo spike is only enabled in local Demo with Warning enabled. Three 125%-threshold samples
  use the existing 2-second replay, appear in graph/readout and stay SIMULATED. The menu closes
  to reveal the graph. No stacking, fabricated phases, cumulative-total mutation or backend write.
  Switching source clears the queued spike, graph and warning baseline. Settings are not persisted.
- No scene/prefab/package/settings/API/frontend edits are required; controller Start wires the
  effect automatically. Do not run the old scene builder. No historical tabs in this slice.

### Checks and remaining acceptance

- 42 pure pulse-policy checks + 31 graph + 48 REST checks passed via ignored Logs/RestChecks.
- 29 backend regression tests passed; no production endpoint was called to test these effects.
- Runtime/editor compilation against installed Unity 6000.3.7f1 references passed. Menu 7 runs
  pulse policy checks inside Unity; menu 3 adds effect presence, tether endpoints, motion controls,
  Demo spike gating and unchanged connection session assertions. Those menus were compiled,
  not executed here. No new Android/IL2CPP build, visual render or Quest performance measurement.
- Developer next: follow the current Effects checklist in docs/meterlens/HANDOFF.md. Specifically
  verify actual ray targeting, overlay occlusion, pulse visibility, motion comfort, tracking/focus
  loss, stale/offline/recovery and source switching on Quest before starting historical tabs.
- Exact authored-file inventory is in HANDOFF. No staging, commit or push; historical §§1–9 preserved.

## 11. Submission and teammate handoff — 2026-09-08

- The user reports the final application/effects work well on Quest and has frozen development.
  This is user-reported acceptance, not an independently measured full regression/performance pass.
- Baseline 383653d5e2adbc27aced3d6055e3c7a7902a4ec8, branch meterlens-ui; application changes
  are committed. Handoff documentation is a subsequent change requiring an owner commit/push.
- The developer takes their laptop abroad. Teammates must host the meter reader and API themselves;
  installed local Demo works independently. TEAM_HANDOFF.md at repository root is the operational guide.
- Saved source origin http://192.168.50.18:3000 is the previous PC. Set MeterApiConfig_Local.asset
  to the new PC's reachable LAN origin and rebuild a Development APK for HTTP. No runtime URL editor.
- Latest named APK: Builds/MeterLensMR-cleanlatestwithlatestfix.apk, 150229277 bytes, 2026-09-08
  12:33:52 local file time. SHA256 52F3CA16FADA7BCCF81BBD9A003BBE837383A2EEE11220A47647B74C516F525B.
  Manifest inspected: label cj1, package com.UnityTechnologies.com.unity.template.urpblank,
  version 0.1.0 / code 1. Exact correspondence to installed/tested headset binary is unverified.
- Ignored Builds/MeterLens-Team-Handoff-2026-09-08.zip contains APK, safe configuration template,
  operational/reference docs and integrity manifest. No secrets. Share separately from Git.
- Still external: account invitations/credential setup, Quest ownership/developer access, optional
  video and live acceptance on a teammate's PC with departing laptop off. Do not factory-reset the
  working Quest before verifying reinstall access. Different debug keys can prevent in-place updates.
- No Unity runtime, scene, prefab or package changes for handoff. Historical §§1–10 retained.
