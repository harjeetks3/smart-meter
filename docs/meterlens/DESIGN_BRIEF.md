# MeterLens MR — design brief

Revision: 2026-09-06 / draft 1. Documentation handoff only; no UI implementation or design approval implied.

## Goal

Make a household's invisible energy use understandable beside the physical meter in Quest 3 passthrough. Build a native spatial interface, not a browser, WebView, screenshot-as-dashboard, or port of the desktop page. The existing web dashboard remains a separate client of the same backend.

The experience should feel like a calm industrial instrument: glance at watts, inspect a graph, understand freshness, and return to the real room. Spatial movement should communicate origin and interaction, not decorate every surface.

## Read these sources first

- [API v1 contract](../API_V1.md): routes, fields, nullable values, freshness and bounded history.
- [Web dashboard](../../index.html): visual reference and domain terminology, not the implementation template.
- [Current project context](../../METERLENS_MR_CONTEXT.md): current snapshot followed by preserved historical notes.
- [Unity context](../../unity/MeterLensMR/METERLENS_UNITY_CONTEXT.md): recorded editor/device evidence and package pins.
- [UI specification](UI_SPEC.md), [tokens](DESIGN_TOKENS.md), [handoff](HANDOFF.md), [export rules](exports/README.md).

Where these disagree, current code determines the wire contract; dated device observations determine what actually ran. Design targets in this folder are proposals to validate, not measured headset results.

## Verified starting point

- Unity project: `unity/MeterLensMR`; saved scene: `Assets/Scenes/SampleScene.unity`.
- Unity 6000.3.7f1, Meta XR 83.0.4, OpenXR 1.16.1, Meta OpenXR 2.2.0, Inference Engine 2.2.1, URP 17.3.0. Preserve these working versions.
- The developer reported a successful Quest build, passthrough, common-object detection and cube grabbing. Unity context records the successful camera-permission grant path. Denial, sustained performance and thermal behaviour remain unverified.
- This project was copied into the repository. A new device test of this exact copied working tree is not established by this documentation session.
- The 80-class COCO model has no electricity-meter class. Detection is a separate demonstration, not the anchor source, reading source, or prerequisite for the meter dashboard.
- Real captured meter data: total watts, cumulative imported/exported kWh and a safe raw OBIS subset. No real phase power, voltage, current or frequency in the current INFO dataset.
- API integration, manual placement and the MeterLens panels are planned, not implemented in the inspected project scripts.

## MVP experience

1. Open a small setup menu in passthrough; see connection and Live/Demo selection.
2. Point at the visible meter, adjust a manual placement marker and confirm. No touching or opening meter equipment is required.
3. A compact dashboard appears beside the meter with watts, cumulative energy, freshness and a small graph.
4. Expand the graph into a larger movable inspection panel. Return it with an explicit button; grabbing is an alternative, not the only control.
5. A restrained pulse travels from the meter marker on each distinct fresh sample. Duplicate polls do not create activity.
6. Enter visibly labelled Demo mode to demonstrate a high-load pulse without writing invented data to Firestore.
7. Reposition or reset without restarting the app.

## Required design deliverables for Claude Design

- Setup menu, placement preview, compact panel, expanded graph and Raw Meter Data layout.
- State sheets for loading, fresh, stale, disconnected, simulated, invalid/partial, empty and unavailable data.
- Button default/hover/pressed/selected/disabled states and grab-handle affordances.
- Annotated physical dimensions, viewing distances, hierarchy, text sizes, safe margins and depth layers from the tokens document.
- Motion storyboard for placement confirmation, expansion, sample pulse and threshold crossing, each with a reduced-motion alternative.
- Variants at normal and enlarged text scales, bright/dark passthrough backgrounds, and left/right panel placement.
- Component references and editable source where export supports it. A web prototype is a review artifact only; it is not a Unity prefab.

Use the dashboard's dark navy, amber power, cyan import and green export as continuity cues. Do not carry over its dense table, small web typography, average cumulative-register summaries or 20-second browser freshness heuristic. MR uses the v1 freshness contract.

## Scope and non-goals

Include Now, Today, 7 Days, 30 Days, Phases and Raw Meter Data navigation, with truthful availability and coverage. Phases is disabled in real mode with an explanation; mock phase bars are allowed only in labelled Demo mode. Historical tabs show returned coverage, not an invented full period.

Exclude automatic meter recognition, OCR, appliance identification, production cloud writes, persistent-anchor guarantees, new XR packages and a replacement web frontend. Persistent spatial anchors are a later enhancement; MVP placement lasts for the session. High-load feedback is a configurable visual aid, not an electrical safety alarm or tariff calculation.

## Approval gates

1. Team approves the layout and state sheets before prefab implementation.
2. Unity agent proves placement and readable native panels with labelled fixtures.
3. Codex/Unity agent integrate the read-only v1 adapter under explicit file ownership.
4. Developer tests both inputs, one-handed/seated use, reset, loss states and comfort on Quest.
5. Record actual measurements and commit only through a separately authorised workflow.

A design passes only when missing data cannot look like zero consumption, simulation cannot look like a physical reading, and the panel remains useful without object detection.
