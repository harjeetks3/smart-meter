# MeterLens MR — native spatial UI specification

Submission update, 2026-09-08: the user reports the final effects version working well on Quest.
Features are frozen. See [TEAM_HANDOFF.md](../../TEAM_HANDOFF.md) for teammate operation. Earlier
pending-device notes below describe the coding-session evidence; no exhaustive test pass is implied.

Revision: 2026-09-08 / energy-pulse slice. The broader design below remains a target, not a claim that every feature exists. Use [DESIGN_TOKENS.md](DESIGN_TOKENS.md) for physical sizes, text, colours and motion.

## Current energy-pulse implementation

- The user reported the graph version working. This slice adds effects only; new motion/control/comfort acceptance remains pending. No scene/prefab/package, REST scheduling, API origin, backend or frontend changes. No history tabs, guessed phases or CV.
- One reusable 8-point LineRenderer follows the existing tether from the confirmed meter marker to the active compact/expanded panel. The cue means a new reading, not physical electron direction. Normal cyan (purple for simulated) lasts 600 ms at 8 mm width; entering High usage uses amber for 800 ms at 12 mm width (1.5×). Max one active; no queued backlog or per-sample GameObjects.
- Only subsequent distinct fresh valid-power readings can pulse. Startup/source/recovery establishes a nonanimated baseline. Equal/older timestamps, missing power, unknown/invalid quality, stale/offline/empty/connecting, unconfirmed placement, Move mode, tracking loss, focus loss and suspension suppress effects. Head tracking is required on Quest; no-XR Editor uses the existing input fallback. A pulse is cancelled if its segment approaches within 0.50 m of the head; this is not obstacle detection. Existing manual placement state is not rewritten by the effect.
- Effects in each panel's footer opens an opaque native settings overlay inside existing ray bounds. Compact overlay 552 × 251 mm; expanded 852 × 430 mm. It sits 4 mm above the Canvas plane, clear of the 2 mm raised plot. All controls are 48 mm high: toggles/spike 168 mm wide, threshold steps 112 mm. Row spacing is 12 mm. Authored TMP sizes: heading 18 mm, controls 14 mm, threshold 16 mm, help 13 mm, status 12 mm. These are font sizes, not measured cap height; device readability still needs testing.
- Controls: Pulses On/Off (default On), Reduced Motion (starts from the existing controller option), Warning On/Off (default Off), import threshold 500–10000 W in 500 W steps (default 2000 W), Demo spike. Settings are session-only, not persisted. Selected toggles have explicit On/Off text and a cyan border; inherited hover/press colours remain, disabled actions are dimmed. Effects becomes Close effects while open. Essential source/freshness/header status remains visible; the existing detailed connection explanation moves into the overlay bottom row.
- Reduced Motion immediately cancels travel and marker settle, gives immediate expanded reveal, and retains static timestamp/readout and warning text. Pulses Off cancels travel without disabling warnings or changing acquisition. No additional flashing outline is used in this slice; static feedback avoids animation entirely. Text scale/high-contrast customization are still future features, not new controls here.
- Optional High usage uses two consecutive distinct fresh imports above T to enter, two below 0.9×T to clear, and holds within the band. Single isolated spikes and export magnitude do not trigger it. Stronger pulse occurs once on entry; panel text and a noninteractive 300 × 44 mm badge 90 mm above the meter marker persist. Simulated warnings explicitly say SIMULATED. Stale/offline/interrupted states retain only Last known high usage; tracking/placement loss hides the spatial badge until a stable pose is available.
- Demo spike is enabled only in local Demo with Warning enabled, never against API-backed readings (including simulated API readings). It injects three local 125%-of-threshold power samples into the existing two-second replay; the menu closes so the graph is visible. No stacking. Cumulative fixture totals stay fixed and labelled, no fake phase values/timestamps and no backend write. Switching source clears the pending sequence, graph buffer and warning baseline.
- Pure policy checks and added Editor wiring checks are described in HANDOFF. New menus/Play Mode interactions, actual headset tracking and visual performance still require acceptance; compilation does not validate them.

## Previous session graph implementation (historical)

- User reported the previous live REST build working. This new graph code is compiled/tested as described in HANDOFF; its visual/interaction acceptance on Quest is still required.
- One session buffer stores at most 120 timestamp-deduplicated readings. Both views reuse the existing capabilities/latest connection; expanding and inspecting causes no new requests. No startup history fetch. Existing polling still consumes quota.
- Compact graph uses actual sample time and signed powerW, cyan for non-simulated data, purple for simulated data. Zero samples = waiting; one valid sample = dot; all missing power = unavailable. Nulls, transport interruptions and gaps over graphGapSeconds (Inspector default 30) break the line. Axes include zero, expand with padding, and reset on source/session change. No inferred points or tweened measurements.
- Expand opens a separate 0.90 × 0.60 m native panel near the saved compact pose, at least 1 m from the head. Compact hides; meter marker stays fixed and the tether targets active-panel bounds. Plot mesh sits 2 mm proud of its card; depth is decorative. Content reveal is 160 ms, or immediate with the existing reducedMotion Inspector option.
- Existing rail grab and Move fallback act on the expanded surface. Return restores the saved compact pose. Expansion/return is blocked during grab/Move/transition; meter repositioning remains compact-only. Expanded near-limit checks use the nearest panel-face point at release. This is a UI comfort guard, not obstacle detection.
- Expanded buttons are 48 mm high: Return 230 mm wide, Move/Previous/Next 100 mm, source toggle 48 mm. Plot labels use 15 mm authored TMP size, inspection 16 mm. Compact retains its original dimensions/12 mm chart labels. Verify headset readability; authored font size is not cap height.
- Select the expanded plot to inspect the nearest sample, or use Previous/Next. Inspection shows full local timestamp/offset, watts and source. Selection stays on the same sample during updates and clears with an explanation upon eviction. Hover-only tooltips and two-hand resizing are deferred.
- Local Demo replays existing fixture power values every 2 seconds, labelled SIMULATED with relative elapsed time and no physical timestamp. No resume catch-up burst; cumulative fixture totals stay fixed demonstration values. Real and simulated points never mix. Stale/offline plots retain points and truthful badges without fake extension to now.
- Still excluded: downloaded history, Today/7/30-day tabs, phase readings, energy pulses, CV, persistence, SDK and Vercel changes. Do not run the old scene builder; wiring targets the existing scene.

## Previous REST-only slice (historical)

- The approved v001 Instrument Plate, manual meter placement, grabbing, repositioning and tether exist; the developer reports the fixture version working on Quest. The REST addition needs its own device acceptance.
- Live is the default. Configure the server origin in `MeterApiConfig_Local`; a blank/invalid origin shows Invalid without sending requests. The existing 48 × 48 mm Menu target now offers two-line **Use Demo / Go Live**, using 13 mm authored TMP font size. It is a source toggle, not the full setup menu. Verify its legibility in headset.
- Only `powerW`, `energyImportTotalKwh`, `energyExportTotalKwh` and their provenance/freshness bind here. Missing values are `—`; partial quality is visible. Cumulative totals are not period consumption. No phase bars or guessed phases.
- `GET /api/v1/capabilities` is attempted once per explicit Live session. Resume/retry does not repeat it. Valid recommendations are bounded to 1–300 seconds; missing/failed capabilities use configurable 3 seconds. The client exposes `CapabilitiesAvailable`; no optional views are enabled from this flag.
- Connecting, Live, Stale, Offline, Invalid, Empty (404) and Simulated are represented. Offline/invalid retain clearly labelled last-known readings and advancing age. Local Demo has no invented freshness or sample timestamp; server simulation stays labelled even when stale/offline.
- Latest deduplication uses the UTC **timestamp**, scoped by meter/source/simulation provenance, not sampleId. Equal timestamps do not emit new-reading events, even if ID changes; older responses do not replace the current reading. Same-sample age cannot decrease. App suspension stops requests; resume retains deduplication. Explicit Go Live starts a new session/baseline.
- No history, expanded graph, live sparkline or energy pulses in this slice. The existing fixture sparkline is shown only in labelled local Demo; Live hides it and states that the live graph is not implemented. Expand stays disabled. New-reading events are infrastructure only, not animation triggers yet.
- Automatic recognition/CV is omitted. Object Detection and Passthrough Camera Access stay disabled in MeterLensScene. Normal passthrough is preserved; manual placement does not depend on camera frames.
- Local HTTP is allowed in Development Builds only; release builds require HTTPS. No credentials or ingestion tokens enter Unity. See [HANDOFF.md](HANDOFF.md) for setup/checks and remaining acceptance.

## Architecture boundary

Use native world-space Canvas/TextMeshPro for panels and a bounded 3D line mesh/LineRenderer for graphs. Reuse the installed Meta interaction rig. Do not add a browser, duplicate XR rig, new interaction framework or AI dependency. The REST data adapter provides presentation state; object-detection `BoxData` is not an energy reading. Anchor placement is manual and independent of camera-frame access.

Proposed logical flow: Setup → Placement preview → Compact dashboard ↔ Expanded inspection. Connection, freshness, quality and simulation are independent state dimensions throughout, not mutually exclusive screens.

## API bindings (case-sensitive)

Use [API_V1.md](../API_V1.md) and the implementation in `api/readings.js` and `api/v1-handlers.js`. All requests below are GET; no dashboard writes to Firebase or ingestion.

| Route | UI responsibility |
|---|---|
| `/api/v1/capabilities` | Startup/recovery capability check; read `fields.<field>.available`, `fields.phasePowerW.phases`, `connection.recommendedLatestPollSeconds`, `history.maxLimit` and `observation` |
| `/api/v1/readings/latest` | One normalized reading; update compact/Now views; no-store |
| `/api/v1/readings?from=<ISO>&to=<ISO>&limit=300&order=desc` | Bounded history on range selection, sorted ascending locally for plotting; no-store |

There is no WebSocket/SSE, interval-aggregation route, guaranteed cursor or `hasMore` field. History default limit is 300, maximum 1000. Start latest polling at the advertised 3 seconds; provide a 10-second economy setting and pause in application suspension. One request at a time, 10-second timeout target; retry failures with 3/6/12/30-second capped backoff. Fetch capabilities on startup/reconnect, not every poll. Fetch history only on explicit view/range selection or Refresh; cache per range and cancel/ignore obsolete responses. Reopening unchanged content need not refetch immediately.

These cadence/timeout settings are proposed client behaviour, not existing Unity code. The current web dashboard polls latest every 10 seconds; do not restore repeated full-history downloads. Handle quota/server failures without a retry storm.

| Display | Source and treatment |
|---|---|
| Current power | `powerW`, W; nullable signed number |
| Imported energy total | `energyImportTotalKwh`, cumulative kWh; not today's usage |
| Exported energy total | `energyExportTotalKwh`, cumulative kWh |
| Identity/deduplication | Preserve `sampleId` as metadata; deduplicate UTC `timestamp` within meter/source provenance |
| Sample time / received time | ISO `timestamp` / `receivedAt`; display sample time, separate received time in details |
| Freshness | `freshness.state`, `ageSeconds`, `staleAfterSeconds` (currently 30); not the browser's 20-second heuristic |
| Quality/provenance | `quality.status`, `source`, `isSimulated`, `meterDataset`, `available` |
| Optional phase readings | `phasePowerW.l1/l2/l3`; currently all null in the real dataset |
| Optional electrical details | `voltageV.l1/l2/l3`, `currentA.l1/l2/l3`, `frequencyHz`; currently unavailable |
| Raw technical view | `rawObis[obisId].value`, `.unit`, `.label`; map may be null |
| Interval energy | `summary.energyImportDeltaKwh`, `energyExportDeltaKwh`; only across returned samples |
| Interval reliability | `summary.periodStart`, `periodEnd`, `sampleCount`, `importResetCount`, `exportResetCount`, `isComplete` |

Never coerce null to zero. Use `—` with a reason. Preserve genuine 0 W/0 kWh. Show `quality.source` honestly: non-simulated legacy/API/manual data is not independently verified physical data. Use “Meter” only when provenance supports it; freshness does not prove source.

## Setup menu

- Header: MeterLens MR; subtitle “Energy beside your meter”.
- Live / Demo selector. Default Live. Demo always explicitly labelled; no silent fallback.
- Connection row: Checking API / API reachable / Disconnected; separate sample freshness row once available.
- Primary: Place dashboard. Placement remains usable without data.
- Secondary settings page: text scale, reduced motion, pulse toggle, high contrast, polling mode, optional high-usage threshold.
- Show configured API host for debugging; never display credentials. Configure the base URL outside normal headset typing where possible. Quest `localhost` is the headset, not the PC. A local PC endpoint requires network reachability and Android transport configuration; those are later integration checks, not changes authorised by this design.
- Camera/detection permission failure may show “Object detection unavailable”; it must not prevent the manually placed meter UI. Do not imply this independent behaviour has already been implemented in the baseline.

## Manual meter placement and anchor lifecycle

1. Enter preview with the explicit Place/Reposition action. Show “Point at the meter. Adjust position, then Confirm.”
2. Use controller or hand ray and an adjustable distance marker. A room-surface hit is optional assistance; provide distance +/− controls when no mesh/depth is available. Do not require a detection label or physical touch.
3. Preview a marker at the chosen origin and the compact panel at the default left/right offset. Provide Left/Right, Raise/Lower, Nearer/Further controls in a paged placement toolbar. Use 5 cm position increments as a starting target.
4. Confirm creates the session anchor pose and panel offset; Cancel restores the prior pose or setup when none exists. Placement is user-selected, not certified object recognition or obstacle clearance.
5. Marker remains fixed while the dashboard can move relative to it. A subtle tether explains the relationship without covering the meter display.
6. Reposition edits the meter origin with Confirm/Cancel. Move dashboard/grab changes only the panel offset. Reset anchor asks confirmation, clears the pose and returns to placement; it does not delete readings or reset meter counters.
7. Summon menu brings a world-locked menu into view on explicit request, not continuous head-following. Include Return panel to meter for off-screen/lost panels.
8. On tracking loss, cancel manipulations, suspend pulses and show a stable recovery prompt when tracking permits. Do not automatically confirm a floating preview. If the pose cannot be recovered, request replacement.

No persistent-anchor promise in MVP; restarting requires placement again. Never suggest opening a cabinet, touching wiring or walking into an obstacle to reach UI. Depth/room data can be incomplete; the preview is not a safety system.

## Compact meter panel

At 0.60 × 0.42 m, use a two-column layout within 24 mm margins:

- Top: MeterLens, source badge and visible freshness/connection status; timestamp age in seconds below one minute.
- Dominant left readout: `powerW` + W. “Drawing from grid” above +5 W, “Exporting” below −5 W, “Near idle” otherwise. These thresholds match the web's descriptive convention, not a billing rule. Missing power gets no directional claim.
- Right: Imported energy total and Exported energy total, with explicit cumulative wording/help.
- Lower region: bounded Now sparkline with W/time labels. No data = an empty plot, never a fake zero line.
- Footer: Expand graph, Reposition and Menu. A distinct grab rail cannot overlap buttons.

At larger text scales, stack the two columns and page nonessential metadata. Show the primary number and source/staleness even when history fails. Repeated polls retain the same number without a pulse. Update text directly to the measured value rather than count-tweening through invented values.

## Expanded graph and tabs

Expand replaces the compact graph's inspection role rather than duplicating multiple interactive dashboards. Both views subscribe to one data buffer. Keep the meter marker and optional tether visible; the graph can be grabbed by its rail and moved without changing the meter anchor. Ray-based Move is equivalent. Return collapses to the existing panel offset; Close returns to compact. Maintain a comfortable pose, no camera motion or flight through the user's head.

Use a 0.90 × 0.60 m panel, title/status header, large plot, interval summary and a two-row tab layout if labels do not fit at minimum text sizes. Provide Now, Today, 7 Days, 30 Days, Phases, Raw Meter Data. Do not squeeze six tiny targets into the compact panel.

| View | Behaviour |
|---|---|
| Now | Latest 120 distinct samples received during this session; time-based x axis, not equally spaced fabricated cadence. Show actual start/end and point count |
| Today | Europe/Berlin calendar midnight to now; convert bounds to timezone-qualified ISO instants |
| 7 Days / 30 Days | Rolling 7/30 × 24 hours ending now; label “Last 7 days”/“Last 30 days”; do not imply calendar billing periods |
| Phases | Real mode disabled, with visible “Not supplied by this meter dataset”. Provide an adjacent explanation; do not require clicking a disabled button to learn why |
| Raw Meter Data | Scroll/page actual safe `rawObis` entries: OBIS ID, label, value, unit. Null map = unavailable explanation; never invent identity/serial registers |

Chart rules:

- X = actual sample time; Y = signed W with labelled zero baseline. Keep labels flat and readable. Shallow depth is decorative, not another data dimension.
- Break the line across null power, invalid time, source changes or gaps greater than the configured 30-second initial gap threshold; do not interpolate missing history. Explain gaps.
- One point is a dot (“One reading”); no points is “No readings in this range”. Do not fall back to an unrelated date range.
- Inspect a sample via ray hover/select; tooltip shows actual timestamp, watts, provenance and available totals. Provide previous/next sample controls for users unable to target a narrow line.
- Scale from valid values with padding and retain zero; expand range immediately to include outliers, shrink only on range change/reset to avoid jitter. Do not clamp negative export away.
- Up to 120 live points; history render target ≤300 points with min/max-preserving decimation from at most 1000 fetched samples. Tooltip identifies actual retained samples, not averaged points labelled as measurements.
- Label loaded coverage using returned endpoints/count. If count equals limit, show “Result limit reached; this may be a partial window”. Fewer than limit still does not prove continuous coverage.
- `summary.isComplete` checks valid register deltas and resets in returned samples; it does NOT establish full requested-range coverage. Always label totals “Imported/exported during loaded interval”, not “Monthly consumption”. Reset counts or false `isComplete` produce an incomplete-summary explanation. Null delta is `—`, not zero.
- No unlimited auto-pagination. The API has no cursor; a future Load older implementation must explicitly handle inclusive bounds, duplicate timestamps and no-progress termination. Full-range aggregation remains a separate backend task.

## State and recovery contract

Maintain source, transport, sample freshness and field availability separately. For example: “SIMULATED · API disconnected” or “Meter · Stale · API reachable”. Priority for attention text: invalid/error → disconnected → stale/unknown → fresh; simulated provenance remains visible at every priority.

| State / trigger | Presentation | Action and data retention |
|---|---|---|
| Loading / first request | “Connecting…” and static placeholders; no zeros or activity pulse | Placement and Demo remain available |
| Fresh / reachable / valid | “Fresh · 2 s ago”, source badge, actual values | Fresh only while effective age ≤ server threshold |
| Stale sample | “Stale · 45 s ago”; last-known readings and stopped pulses | API may still be reachable; Retry does not make an old sample fresh |
| Unknown freshness | “Sample time unavailable” | No fresh badge, pulse or new current-load alarm |
| Disconnected / timeout / HTTP failure | “Disconnected · last received …”; frozen last values with increasing age | Retry with capped backoff; retain history; offer Use demo explicitly |
| Latest 404 | “No meter readings yet” (not disconnected) | Retry latest normally; retained prior readings, if any, remain clearly historical |
| History empty 200 | Empty range message and no summary | Keep current power; choose another range |
| History request failed | Error within graph only | Keep cached graph labelled previous range/time; do not relabel old data as the newly requested range |
| Partial quality | “Some measurements unavailable” | Show valid fields; `—` for absent fields; never use missing power for effects |
| Invalid quality/malformed payload | “Reading unavailable” / “Unsupported response” | Do not feed invalid readings into graphs, pulses or warnings; show old valid sample explicitly as last-known if retained |
| Simulated source | Persistent SIMULATED on every panel, plot and tooltip | Separate demo buffers; no mixture with real history |
| Unavailable field | `—` and a plain-language explanation | Disable measurement view; never divide total power into guessed phases |

Age must keep increasing between polls and while disconnected: use returned `freshness.ageSeconds` plus monotonic elapsed time, resetting on a valid response. Timestamp is for display and sanity checks, not an unchecked device-clock comparison. Missing/contradictory timing must not generate a false Fresh state. Recover to fresh only when a valid newer/revalidated response supports it.

If capabilities fail, show “Capabilities unavailable”; valid scalar values can still display from a validated latest reading. Keep optional views conservative until capability and per-reading availability agree. Capabilities based on `observation.source: pipeline-default` are not proof a physical reading exists.

## Demo fallback, pulses and high usage

Offer Use demo after failure; never switch silently. Demo is client-local and writes nothing to production. Use `quality.source: simulator` and `quality.isSimulated: true` in fixture/domain equivalents, plus an unmistakable presentation badge. Give local IDs a `demo:` namespace; clear/switch buffers on source change. Server readings marked simulated receive the same label even in Live connection mode. Recovery offers Return to live rather than silently replacing a demo midway through presentation.

An optional Demo Phases view may show deterministic L1/L2/L3 values whose sum matches simulated total power; label each view “Simulated phases — not measured”. The real-data fixture retains null phases. Example capture values (29 W, 0.2204 kWh import, 0 export) are dated test evidence, not a claim about current live values.

Pulse design gate (implemented with the current-slice qualifications above): placed anchor + tracking valid + valid fresh power + distinct timestamp in the active meter/source. `sampleId` changes alone do not create a new sample; reject older arrivals. No burst on initial history load, source switch, reconnect backlog or repeated polls. First latest response establishes baseline; subsequent distinct updates can pulse. A genuinely new sample with the same wattage still represents an update. History fetching itself remains unimplemented.

The cue travels from marker to panel to mean “new reading received”, not literal electron direction or meter polling. For negative power, keep export text/green indicator explicit; the data-update cue does not imply import. Limit one active pulse, no accumulating queue; reduced motion uses static feedback. Freeze effects when data becomes stale/disconnected or placement is lost.

High-usage design default: user-configurable import threshold `T = 2000 W`, disabled until enabled in settings. It is a demo threshold, not a meter rating or safety limit. Enter when two consecutive distinct fresh samples exceed T; clear after two below 0.9 × T; hold state within the band. Disconnection/staleness suspends current alarm claims, showing “Last known high usage” when relevant. A single isolated spike remains inspectable on the graph but does not satisfy this dwell rule. A Demo spike sequence must last at least two samples. Stronger pulse occurs once on entry; persistent icon/text communicates the state without continuous flashing. Export magnitude does not trigger this import warning.

## Device acceptance checklist (not yet run)

- [ ] Approve design and dimension annotations before changing scene assets.
- [ ] Read W/kWh, source and freshness comfortably at 0.8/1.0/1.2 m, at 100/125/150% text scale, in bright and dark rooms.
- [ ] Place, cancel, move panel, reposition origin, expand/return and reset using each hand and controller independently; no physical contact with meter.
- [ ] Seated user can reach all functions by ray without standing, leaning or two-handed gestures.
- [ ] Duplicate samples, initial history and reconnect produce no fake update burst.
- [ ] Test null vs zero, negative power, stale while API reachable, unknown timestamps, partial/invalid JSON, 404, timeout, server/quota failure and recovery.
- [ ] Real mode shows no phase bars; simulated values are labelled everywhere and never stored remotely or merged with real history.
- [ ] Empty, single-point, gapped, capped history and register resets show honest coverage and summary wording.
- [ ] Tracking loss and camera permission denial do not silently destroy placement or misrepresent data.
- [ ] Reduced motion, pulses off, high-contrast backing and large text work without hiding essential status.
- [ ] Measure sustained frame rate/thermals on Quest; verify labels and effects do not occlude the real meter or clip through the user.
