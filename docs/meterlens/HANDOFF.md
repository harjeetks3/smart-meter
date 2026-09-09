# MeterLens MR — shared handoff

**2026-09-08 submission update:** the user reports the final effects build works well on Quest
and has stopped feature development. Use [TEAM_HANDOFF.md](../../TEAM_HANDOFF.md) for transfer
to teammates, APK details and the replacement-PC checklist. The pending checks below are historical
coding-session records; exhaustive failure/performance and teammate migration tests are not claimed.

Last updated: 2026-09-08. Stage: user reports live REST and graphs working; energy pulses/Effects controls implemented, awaiting their Editor/Quest acceptance. No commit/push.

## Current energy-pulse handoff — start here

The next approved effects slice is implemented on top of committed graph baseline a74c8cf.
It only subscribes to existing readings. No extra Firebase reads, API routes, history tabs, phases,
CV, package upgrades, scene rebuilds or URL changes. Existing latest polling still consumes quota.

### Import and test on Quest

1. Stop Play Mode, preserve unsaved Editor work and let scripts import. Open the existing
   MeterLensScene. **Do not run the old scene builder/menu 2.** No new Inspector wiring is needed.
2. Run **MeterLens → 7. Run Energy Pulse Checks**, then **3. Run Editor Interaction Checks (Play Mode)**.
   Review Console; the second writes Logs/meterlens_editor_checks.txt and uses local Demo.
3. For a quick manual demo, enter Play Mode or rebuild with the existing Quest profile. Confirm
   the meter marker. **Use Demo → Effects → Warning On → Demo spike**. Leave Pulses On and
   Reduced Motion Off to see travel. Keep threshold 2000 W for this test: ordinary fixture values
   are below it; the spike is 2500 W for three samples. Menu closes to reveal graph/readout.
4. First sample is baseline, not a pulse. Demo updates every 2 seconds. Two distinct high samples
   trigger the stronger amber cue and SIMULATED High usage text; two below 1800 W clear it.
   All demo values stay local; totals remain fixed fixture counters, not integrated demo usage.
5. Repeat in the expanded panel. Grab its rail, use Move, Return and Reposition. The meter stays
   fixed; the pulse follows the active tether. Move/placement suppress travel; a new baseline is
   required afterwards. The short cue is only visible during a new sample, not between polls.
6. Open Effects and test Pulses Off and Reduced Motion separately. Numeric readings and static
   warnings still work. Reduced Motion also stops marker settle and makes expanded reveal instant.
   Settings are session-only; warning starts Off at next app start. Threshold is not a safety limit.
7. Go Live with the existing local API/reader. This clears Demo points, pending spike and warning.
   There is no pulse on first response, repeated timestamps or stale/invalid data. Wait for the
   next distinct fresh sample after baseline. Changing sampleId alone is not a new reading.
8. For local HTTP use the existing Development Build/profile/API origin. No package upgrade or
   camera-access activation is required. Do not claim device success until these checks run there.

### Required new device acceptance

- [ ] Compact and expanded Effects overlays are opaque, readable, selectable with hand/controller
  rays and block selection of the graph underneath. Close effects restores unobstructed readout.
- [ ] Header source/freshness and High usage remain readable; connection error explanation is
  accessible inside Effects. New text is not clipped; marker badge does not obscure meter display.
- [ ] Normal cyan/purple travel 600 ms, high-entry amber 800 ms, at most one active with no backlog.
  Strong cue occurs only on transition; warning does not flash continuously. Same watts with a
  new timestamp still counts; zero/export are valid readings but export magnitude is not high import.
- [ ] Pulses Off cancels travel immediately. Reduced Motion suppresses every new travelling cue,
  including high usage, while static labels continue. Demo spike is disabled outside local Demo.
- [ ] Stop reader: stale stops effects at the server freshness threshold. Stop API: Offline stops
  effects and any prior warning is explicitly last-known. Resume: first new sample is baseline;
  no replay burst. Missing power and invalid responses do not produce current-load alarms.
- [ ] Reposition, app focus loss, suspend/resume and XR tracking loss cancel travel; marker badge
  hides while spatial state is invalid. Recovery never confirms a preview automatically.
- [ ] Expand/Return, grab, movement and source switches preserve existing interaction/data behaviour.
  Pulse target stays on active panel; no effects within the 0.50 m near-head guard. This is not
  collision detection; test seated use and avoid obstructing movement/real-world awareness.
- [ ] Measure Quest frame rate/thermals and visibility. No new visual/performance result is claimed.

### Verification in this coding session

- **42 pulse-policy + 31 graph + 48 REST pure C# checks passed.** Exact timestamp precision,
  duplicates, older data, baseline/recovery, missing/invalid power, dwell, hysteresis, zero/export,
  simulated provenance and source reset are covered without network access.
- **29 backend regression tests passed.** Runtime and Editor compilation passed against installed
  Unity 6000.3.7f1 references. The expanded Play Mode runner compiles but was not executed here.
- New menu 7 provides repeatable policy checks without another Unity test package. Added menu 3
  assertions cover both controls, tether endpoints, motion toggles, queued Demo spike and unchanged
  source session. Neither compilation nor pure tests validate headset ray input or visual comfort.
- No real endpoint queries/cloud writes, APK/IL2CPP build, Play Mode visual render or headset test
  performed in this session. Final diff/metadata reviewed; prior graph evidence remains below.

### Exact authored file inventory — energy-pulse slice

Paths are relative to C:\Dev\smart-meter. **10 created, 9 updated tracked-candidate files.**

Created (each listed .cs also has a new matching .cs.meta; ten files in total):

- unity/MeterLensMR/Assets/Scripts/MeterLens/MeterPulsePolicy.cs
- unity/MeterLensMR/Assets/Scripts/MeterLens/EnergyPulseSystem.cs
- unity/MeterLensMR/Assets/Scripts/MeterLens/EnergyEffectsControls.cs
- unity/MeterLensMR/Assets/Editor/MeterLens/MeterPulseChecks.cs
- unity/MeterLensMR/Assets/Editor/MeterLens/MeterPulseChecksMenu.cs

Updated:

- unity/MeterLensMR/Assets/Scripts/MeterLens/MeterGraphPresenter.cs — local replay event and bounded Demo spike.
- unity/MeterLensMR/Assets/Scripts/MeterLens/SpatialTether.cs — sample existing arc-length path/material.
- unity/MeterLensMR/Assets/Scripts/MeterLens/MeterLensSceneController.cs — runtime effect wiring/motion preference.
- unity/MeterLensMR/Assets/Scripts/MeterLens/MeterMarkerRing.cs — immediately stop settle for Reduced Motion.
- unity/MeterLensMR/Assets/Scripts/MeterLens/Diagnostics/MeterLensEditorChecks.cs — effect wiring/control assertions.
- METERLENS_MR_CONTEXT.md — current snapshot and dated session entry; historical notes retained.
- unity/MeterLensMR/METERLENS_UNITY_CONTEXT.md — current snapshot and §10; historical notes retained.
- docs/meterlens/UI_SPEC.md — current-slice physical UI/behaviour and superseding implementation status.
- docs/meterlens/HANDOFF.md — this inventory, instructions, checks and remaining acceptance.

Local verification-only files under ignored unity/MeterLensMR/Logs/RestChecks: updated
RestChecks.csproj and Program.cs; added PulseRuntime.rsp/PulseEditor.rsp; generated compiler/test
outputs. These are not product assets and should not be force-added to Git. No staging/commit/push.

## Previous graph handoff (historical)

The approved graph slice is implemented. Both views use the existing latest-reading connection;
expansion does not add Firebase reads. Existing polling still consumes quota. No history fetch,
phase bars, energy pulses, CV, Vercel or package changes.

### What to do in Unity

1. Stop Play Mode and allow scripts to import. Open the existing MeterLensScene. Preserve any
   unsaved scene edits before accepting an external-file reload. Do NOT run menu 2 / old scene builder.
2. Run **MeterLens → 6. Run Graph Buffer Checks**. This checks the data buffer and prefab import.
3. Run **MeterLens → 3. Run Editor Interaction Checks (Play Mode)**. It uses Demo and exercises
   the existing placement flow plus expanded dimensions, ray bounds, graph sharing, tether,
   sample inspection, grab/Move and Return pose. Review Console and Logs/meterlens_editor_checks.txt.
4. For manual Live testing, enter Play Mode with the existing API/reader running and Start In Demo
   off. Graph starts empty/one dot and builds from new timestamps. It does not download history.
5. Confirm placement, then **Expand graph**. Grab its rail or use Move. Select the plot or use
   Previous/Next to inspect samples. **Return to meter panel** restores compact to its saved pose.
6. Use Demo for deterministic replay (one point every 2 seconds); verify SIMULATED, relative
   elapsed time and no live freshness claim. Go Live clears demo points. The fixture's cumulative
   totals remain fixed demonstration values; replay powers are not actual meter measurements.
7. Rebuild using the existing Quest profile with Development Build for local HTTP. Keep the saved
   API origin; no reconfiguration, SDK update or scene rebuild is required.

### Quest acceptance to record

- Empty → dot → line as distinct timestamps arrive; repeated polls create no extra points.
- Change a load and compare graph/readout; zero and negative power are not mistaken for missing data.
- Stop reader/API and resume: honest stale/offline status and graph gaps, not fabricated lines.
- Expanded plot readable at 1 m: actual timestamps/W, signed zero baseline, source and freshness.
- Hand/controller rail grab and ray Move leave marker fixed; tether follows the expanded edge.
- Return restores exact compact pose; repeated expansion adds no duplicate panels/subscriptions.
- Selection remains on the same sample as new points arrive; eviction/source switching clears it.
- Source switch while expanded remains labelled and never mixes Live/Demo points.
- Reduced Motion on controller gives immediate reveal; normal reveal briefly fades content with
   input locked. Test headset suspension, reactivation, and nearby-panel movement/release.
- Measure frame rate/thermals; check text overlap, ray selection and readability on device. These
   have NOT been verified by compilation. Surface-distance guard is not real obstacle detection.

### Checks actually run

- **31 graph + 48 REST pure C# checks passed** via the ignored Logs/RestChecks harness.
- **29 backend tests passed.** No backend edits or real API calls were needed for graph verification.
- Runtime and editor C# compilation passed against installed Unity 6000.3.7f1 references.
- New prefab/scene GUID links, CV-off/passthrough-on flags and before/after hashes reviewed.
- New Unity menus/updated Play Mode runner were compiled, not executed. No new APK/IL2CPP build,
  visual render, real headset input or performance test was performed in this session.

### Exact authored changes in this graph slice

Relative to C:\Dev\smart-meter. This list excludes pre-existing uncommitted REST/Unity work.

Created (each also has a matching .meta; **12 files total**):

- unity/MeterLensMR/Assets/Scripts/MeterLens/MeterGraphBuffer.cs
- unity/MeterLensMR/Assets/Scripts/MeterLens/MeterGraphPresenter.cs
- unity/MeterLensMR/Assets/Scripts/MeterLens/ExpandedGraphPanel.cs
- unity/MeterLensMR/Assets/Prefabs/MeterLens/ExpandedGraphPanel.prefab
- unity/MeterLensMR/Assets/Editor/MeterLens/MeterGraphChecks.cs
- unity/MeterLensMR/Assets/Editor/MeterLens/MeterGraphChecksMenu.cs

Updated (**10 files**):

- unity/MeterLensMR/Assets/Scripts/MeterLens/UISparkline.cs — timestamp mesh, gaps, isolated points, selection.
- unity/MeterLensMR/Assets/Scripts/MeterLens/InstrumentPlatePanel.cs — enable Expand, separate scalar/graph ownership, shared expanded surface geometry.
- unity/MeterLensMR/Assets/Scripts/MeterLens/MeterLensSceneController.cs — graph setup, active surface, expanded movement/return and gap setting.
- unity/MeterLensMR/Assets/Scripts/MeterLens/DataConnectionManager.cs — source-session version only; network code unchanged.
- unity/MeterLensMR/Assets/Scripts/MeterLens/Diagnostics/MeterLensEditorChecks.cs — replay and expanded regression assertions.
- unity/MeterLensMR/Assets/Scenes/MeterLensScene.unity — expandedGraphPrefab reference only.
- METERLENS_MR_CONTEXT.md — current state and dated session entry.
- unity/MeterLensMR/METERLENS_UNITY_CONTEXT.md — §9/current note; identical duplicate §8 consolidated, unique history retained.
- docs/meterlens/UI_SPEC.md — graph-slice amendment; REST-only snapshot retained as historical.
- docs/meterlens/HANDOFF.md — this inventory and acceptance guide.

Ignored verification artifacts under unity/MeterLensMR/Logs/RestChecks were updated/generated;
they are not app assets or files to commit. Existing compact prefab/mesh/materials, API origin,
packages, project settings, SampleScene, frontend/backend are unchanged by this graph task.
Next owner: developer for Unity/Quest acceptance above; coordinate any scene edits with the Unity
agent. Nothing staged, committed or pushed. Older REST setup/records below remain historical context.

## Source of truth

1. Current code and [API_V1.md](../API_V1.md) for routes/data semantics.
2. Dated [Unity context](../../unity/MeterLensMR/METERLENS_UNITY_CONTEXT.md) for recorded editor/device evidence; distinguish that evidence from a new test of the copied project.
3. Current snapshot in [root context](../../METERLENS_MR_CONTEXT.md).
4. [Design brief](DESIGN_BRIEF.md), [UI spec](UI_SPEC.md) and [tokens](DESIGN_TOKENS.md) for proposed UI.
5. Approved, version-labelled [exports](exports/README.md). Screenshots never override nullability, provenance or safety constraints.

## Current state and discrepancy resolution

- Current HEAD: `3a6dff5` (UI design); earlier baseline `63249db`, backend phases 0–2 `2e582f5`, dashboard read-quota correction `6e5c48c`. Deployment and cloud-key rotation were not reverified.
- Authoritative checkout is `C:\Dev\smart-meter`, outside OneDrive. Existing uncommitted Unity implementation and settings/package changes were preserved; this REST task does not own all entries in Git status.
- Developer reports MeterLensScene's simulated Instrument Plate and interactions working on Quest. Manual placement, grabbing, repositioning and tether exist. REST binding is now implemented but has not yet received a live network/device test.
- Keep Unity 6000.3.7f1, Meta XR 83.0.4, Inference Engine 2.2.1 and Meta OpenXR 2.2.0 pins; no upgrade as part of UI work.
- Unity context §6 is historical and superseded by §8: CV/automatic meter recognition is omitted. Keep Object Detection and Passthrough Camera Access disabled in MeterLensScene, and normal passthrough enabled. Do not remove or upgrade packages.
- The root's earlier “Unity not created”, legacy DTO-first and phase/raw availability notes are preserved as dated history, not current instructions.
- Web visual identity is reusable, but its current `freshness()` uses 20 seconds and cumulative averages are not interval energy. MR uses v1 server freshness and delta semantics instead.

## Ownership and shared working directory

| Owner | Proposed write responsibility after approval | Must not change incidentally |
|---|---|---|
| Claude Design | Design variants, component/state sheets, approved export bundle | API schema, Unity packages or production UI code |
| Unity Claude agent | Native prefabs, scene wiring, existing Meta input integration, editor/device checks | Backend contract, working SDK pins, Codex-owned files during active work |
| Codex | API/domain adapter, nullability/simulation/history tests, documentation, integration review | Live scene/prefab files while Unity agent owns them |
| Developer/team | Design approval, device testing, Git review/commit/push authorisation | Treating a successful screenshot as proof of every recovery path |

All agents must confirm the repository checkout and Unity project path before work. The authoritative Unity path is `C:\Dev\smart-meter\unity\MeterLensMR`, not the old Downloads or OneDrive copy. Use the same agreed branch when sharing a checkout. Do not switch branches or concurrently edit the same file while Unity is importing or another agent is working. Separate branches require separate worktrees/checkouts and explicit integration; they do not isolate two agents editing one shared directory.

No automatic Claude Design ↔ Unity prefab sync is assumed. Export references/specifications to this repository, review them, then translate to native components. If the Claude Design/Code connector is configured later, verify its actual access and restrict scope; it does not eliminate design review or Unity validation.

## Next three tasks

1. Developer: configure the local API origin and run the checks below, then perform a Quest Development Build test. Do not rebuild MeterLensScene from SampleScene.
2. Unity agent/developer: verify source-button readability and Live/Demo, stale/offline recovery, suspend/resume and existing placement/grab/reposition behaviour on-device. Record actual outcomes in Unity context §8.
3. Team: only after local REST acceptance, approve the next bounded graph/history slice. Vercel configuration, energy pulses, phases and persistence are not part of this REST task. Commit/push requires separate authorisation.

## Local REST setup and acceptance

1. Open `C:\Dev\smart-meter\unity\MeterLensMR` in Unity Hub, then `Assets/Scenes/MeterLensScene.unity`. Allow scripts to import. If Unity asks whether to reload the externally changed scene, preserve any unsaved editor edits first; the saved scene contains the new REST references.
2. In the Project window, select `Assets/Data/MeterLens/MeterApiConfig_Local.asset`. Set **Base Url** to your PC's LAN origin, for example `http://192.168.1.20:3000` (example only, replace it). Do not append `/api`, a query string or credentials. Leave **Start In Demo** off for Live; turn it on only for an explicitly simulated startup. The URL ships blank intentionally and therefore initially shows Invalid.
3. From the repository root, run `npm run dev` with your existing local `.env` configuration. No secret goes into Unity. The Express service still uses Firestore, so local REST needs that service's network access and valid server-side Firebase configuration.
4. Check `http://<PC-LAN-IP>:3000/api/v1/capabilities` and `/api/v1/readings/latest` from a browser on the same trusted LAN. A latest 404 means the database has no samples. To produce new physical samples, run the existing `npm run meter` in a separate terminal with the real meter connected; do not run a second reader against an already-open serial port. This writes normal meter samples to Firestore; Demo does not.
5. PC and Quest must have network reachability. Use a trusted private Wi-Fi network; check guest/AP isolation and Windows Firewall if needed. Only allow the local service on the required private network; do not disable the firewall globally, expose the service publicly, or forward router ports. Native UnityWebRequest is not browser CORS. Quest `localhost` means the headset; Android loopback URLs are rejected by this client.
6. Run **MeterLens → 5. Run REST Foundation Checks** with MeterLensScene open. The already-saved scene is wired. **4. Wire REST Foundation** is an idempotent repair tool only if references are missing; it saves the current MeterLensScene without regeneration. Do **not** use **2. Build MeterLens Scene (from SampleScene)**: the old builder replaces the scene/prefabs and may restore CV defaults.
7. Enter Play Mode. A valid fresh physical response shows Live and the exact three scalar values. After confirming placement, the former Menu button offers **Use Demo**; Demo displays SIMULATED, No live source and the fixture graph. **Go Live** starts a clean live connection session. Demo is never selected silently on failure. To restore Demo immediately when the server is unavailable, use the button or Start In Demo.
8. For Quest local HTTP, select the working Meta Quest build target and enable **Development Build**. The only transport setting change in this task is **Allow downloads over HTTP = Development Only** (`insecureHttpOption: 1`). Non-development builds require HTTPS. Build and Run using the existing headset workflow; no package changes are needed.

Device/network acceptance still to run:

- Compare watts and cumulative import/export against the returned JSON. Valid zero must stay zero; missing power must be `—`, not an invented idle value. Real phases remain unavailable, with no guessed bars.
- Stop meter acquisition but leave API running: retained reading ages into Stale using server threshold (normally 30 seconds), including repeated latest responses. Polling does not refresh the sample time.
- Stop API: after request failure/timeout, show Offline and increasing-age last-known values. Restart it: recover without manual placement reset. No automatic Demo transition.
- Use a controlled test endpoint for 404, malformed/invalid JSON, partial values and server-simulated data; do not inject broken samples into production Firestore just to test the UI. Confirm stale/offline server simulation still keeps its SIMULATED badge.
- Confirm capabilities is requested once per explicit Live session, latest requests are sequential and normally 3 seconds apart **after completion**, and failed requests back off up to 30 seconds. Bad/missing capability recommendations fall back safely. A capability failure does not prevent validated base readings.
- Subscribe to `DataConnectionManager.NewReading` in diagnostics if checking events: same/equivalent timestamp (even with another sampleId) causes no event, newer timestamp does, older timestamp is ignored. The first accepted sample in a new explicit Live session emits one baseline event; no pulse consumer is implemented.
- Suspend/resume Quest and switch Demo/Live during a request: no old response should overwrite the selected mode, no overlapping poll loop, no lost marker pose. Check hands/controllers, rail grab, Move/Reposition and tether as before. Verify the two-line source button remains readable at the existing viewing distance.

## Session record — 2026-09-07 REST foundation

Implemented UnityWebRequest polling of capabilities/latest only, nullable normalized readings, provenance/freshness/transport state, timestamp deduplication and explicit local Demo. No backend/frontend, package, prefab, history, graph or pulse implementation changes. Existing fixture graph remains only in Demo. Existing placement/tether code is preserved.

Verification performed: **48/48** pure parser/state checks executed through a local .NET harness; complete runtime and editor scripts compiled against the installed Unity 6000.3.7f1 references with exit 0; **29/29** backend tests passed. Saved scene references and CV/passthrough flags checked; tracked whitespace checks and before/after hashes reviewed. Package manifests/lock, prefabs, SampleScene and backend/frontend hashes match the start of this task. The harness and compilation outputs are ignored under `unity/MeterLensMR/Logs/RestChecks/`, not build assets.

Not performed: live Unity menu/interaction test run, actual UnityWebRequest requests, Android/IL2CPP build or headset acceptance of this new REST slice. The earlier 57 interaction checks are historical; the runner now explicitly selects Demo for repeatability and was compiled, not re-executed here. Local API origin remains the only required configuration input; no Vercel changes or cloud writes were performed by this task.

### Exact authored file changes for this slice

Paths below are relative to `C:\Dev\smart-meter`. These are this task's changes, not all existing uncommitted work.

Created (each asset/script **also has its matching `.meta` file**, 16 files total):

- `unity/MeterLensMR/Assets/Scripts/MeterLens/MeterReading.cs`
- `unity/MeterLensMR/Assets/Scripts/MeterLens/MeterApiParser.cs`
- `unity/MeterLensMR/Assets/Scripts/MeterLens/MeterConnectionState.cs`
- `unity/MeterLensMR/Assets/Scripts/MeterLens/MeterApiConfig.cs`
- `unity/MeterLensMR/Assets/Scripts/MeterLens/DataConnectionManager.cs`
- `unity/MeterLensMR/Assets/Editor/MeterLens/MeterRestChecks.cs`
- `unity/MeterLensMR/Assets/Editor/MeterLens/MeterRestSetup.cs`
- `unity/MeterLensMR/Assets/Data/MeterLens/MeterApiConfig_Local.asset`

Updated (10 files):

- `unity/MeterLensMR/Assets/Scripts/MeterLens/SimulatedMeterFixture.cs` — safe normalized, explicitly simulated values; no invented timestamp.
- `unity/MeterLensMR/Assets/Scripts/MeterLens/InstrumentPlatePanel.cs` — live/demo scalar/state binding, source toggle, fixture-only graph.
- `unity/MeterLensMR/Assets/Scripts/MeterLens/MeterLensSceneController.cs` — connection initialization and subscriptions; placement flow untouched.
- `unity/MeterLensMR/Assets/Scripts/MeterLens/Diagnostics/MeterLensEditorChecks.cs` — deterministic Demo selection and updated disabled-Expand reason.
- `unity/MeterLensMR/Assets/Scenes/MeterLensScene.unity` — DataConnectionManager component and two references only.
- `unity/MeterLensMR/ProjectSettings/ProjectSettings.asset` — HTTP Development Only, preserving earlier edits.
- `METERLENS_MR_CONTEXT.md` — current checkout, implementation state and session entry.
- `unity/MeterLensMR/METERLENS_UNITY_CONTEXT.md` — current note and §8; prior evidence retained.
- `docs/meterlens/UI_SPEC.md` — bounded REST-slice amendment, timestamp-only deduplication.
- `docs/meterlens/HANDOFF.md` — this setup, acceptance and ownership record.

No files staged, committed or pushed. Next owner: developer for the local/Quest checks above; coordinate any scene edits with the Unity agent after this handoff.

## Per-task handoff template

Copy into the session record when assigning implementation:

- Task and acceptance criteria:
- Checkout/branch and base commit:
- Owner and exclusive write paths:
- Design revision/export filenames:
- Input/output contract and assumptions:
- Changed files:
- Checks run, actual results and device/build identity:
- Untested paths or blockers:
- Next owner/action; released file ownership:

One writer per path. A file is handed back only after edits finish and the author lists checks/results. Do not claim successful compilation, headset comfort or automatic agent connectivity without evidence.

## Session record — 2026-09-06 design handoff

- Inspected API documentation and implementation, browser CSS/read flow, root/Unity contexts, package manifest, editor version and first-party Unity asset inventory.
- Created DESIGN_BRIEF.md, UI_SPEC.md, DESIGN_TOKENS.md, HANDOFF.md and exports/README.md.
- Updated only the root context with a current snapshot and clearly marked preserved historical material.
- No design assets exported yet. No new UI code, scene, prefab, package or backend/frontend changes.
- Verification: documentation links/required concepts, final diff and whitespace checks; no new device run or runtime tests required for these documentation-only changes.
- Open: visual approval; physical comfort measurements; copied-project device verification; permission denial and sustained performance; exact live endpoint availability and historical coverage at integration time.

## Privacy and distribution

Only share curated documentation and sanitised examples with design services. Exclude `.env`, service-account keys, ingestion tokens, serial identifiers, local assistant credentials, camera captures with private surroundings and raw household history. A private repository is not a reason to include secrets in the APK or exports. Keep prototypes private unless the developer explicitly approves publication.

The local Express app serves its repository directory through static middleware. Git ignore rules are not HTTP access controls; do not store sensitive handoff material under the served root. Review static deployment exclusions for `docs/` and `unity/` separately before the next deployment. No server/deployment changes are made in this task.
