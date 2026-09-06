# MeterLens MR — design exports

This folder initially contains only this README. No Claude Design session, connection, visual export or approved design is implied.

## What to save here

Use revision folders such as `v001/` after a design is actually exported:

- Setup, placement, compact and expanded views, with component/state sheets.
- Annotated dimensions in metres/millimetres and text/interaction sizes.
- PNG/PDF reference sheets; editable source and SVG/PNG icons where available.
- Motion storyboard or a short preview with a reduced-motion equivalent.
- Optional HTML prototype, clearly marked REFERENCE ONLY — not a Unity runtime implementation.
- A small `MANIFEST.md` recording export date, design revision, source link (private if applicable), filenames, approval status/approver, fonts/licences, fixture provenance and known differences from the UI specification.

Example filename: `compact-stale-v001.png`. Keep earlier approved revisions; do not overwrite them silently. Reference exact revision filenames in implementation tasks.

## Required review

1. Confirm all fixtures are sanitised and every invented reading is labelled SIMULATED; real phase examples remain null/unavailable.
2. Include loading, stale, disconnected, unavailable and demo states, not only fresh readings.
3. Check the exported design against [UI_SPEC.md](../UI_SPEC.md) and [DESIGN_TOKENS.md](../DESIGN_TOKENS.md). Record deviations explicitly.
4. Review font/icon redistribution licences and source provenance. Do not imply a web font is already bundled with Unity.
5. Record team approval before Unity implementation. A browser prototype cannot validate stereoscopic depth, reachability or headset performance.
6. Import approved runtime assets later through Unity with generated `.meta` files preserved. Keep reference exports here; do not copy a rendered dashboard image as the functional UI.

Never include API keys, `.env`, provider credentials, meter identity registers, private room imagery, production history dumps, APKs or Unity caches. Avoid external scripts/trackers in preview bundles. No public prototype publishing or Git commit/push is authorised by this handoff.
