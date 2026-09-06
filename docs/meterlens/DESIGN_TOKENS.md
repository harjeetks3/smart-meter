# MeterLens MR — design tokens

Revision: 2026-09-06 / draft 1. These are initial project targets, not Meta-certified measurements or already-tested headset settings. Validate with the device checklist in [UI_SPEC.md](UI_SPEC.md).

## Units, placement and geometry

Use metres for Unity world geometry; 1 world unit = 1 metre. Millimetres below describe rendered geometry, not display pixels. Keep ancestor scale predictable. Do not equate TMP font size with millimetres: measure rendered glyph bounds after font and Canvas scale are applied.

| Token | Initial value | Rule |
|---|---|---|
| `panel.setup` | 0.56 m wide × 0.42 m high | World-locked after summon; page secondary settings if needed |
| `panel.compact` | 0.60 m × 0.42 m | Primary meter readout; no tiny multi-tab strip |
| `panel.expanded` | 0.90 m × 0.60 m | One expanded inspection panel, not several floating windows |
| `view.distance.default` | 1.0 m | User-to-panel distance at placement/summon |
| `view.distance.range` | 0.8–1.2 m | Initial readable range; do not automatically chase the user's head |
| `view.height` | Centre about 10° below eye level | User-relative, supports seated users; do not hard-code standing height |
| `view.nearLimit` | 0.50 m | Reject/undo a manipulated panel pose closer than this; not a safe obstacle detector |
| `panel.meterOffset` | Centre 0.45 m left/right and 0.15 m above marker | Initial compact-panel preview only; adjust for the actual meter and clear space |
| `panel.clearance` | Aim for at least 0.10 m from visible meter edges | Keep meter display, controls and physical access unobscured; user verifies |
| `panel.thickness` | 0.008 m | Matte backing, no unnecessary heavy extrusion |
| `graph.depth` | 0.02–0.06 m toward viewer from backing | Data axes remain planar; depth is visual separation, not a third measurement |
| `marker.diameter` | 0.05 m | Outline cue, not a large opaque disk over the meter |
| `layout.gap` | 8 / 16 / 24 mm | Small / default / section spacing |
| `layout.padding` | 24 mm outer; 16 mm card | Reflow or paginate before reducing text |
| `corner.radius` | 12 mm panels; 6 mm buttons | Rounded, not pill-shaped everywhere |

If the physical meter is too low/high or obstructed, keep the marker at the meter and offset the dashboard to a comfortable clear position. No automatic continuous rotation after placement. While explicitly placing, a preview may face the user with roll locked; freeze orientation on confirmation.

## Typography

Use a licensed, bundled sans-serif TMP font with German glyph support (`ä ö ü ß`, minus sign, degree and units), medium/semibold weights and tabular numerals. The web uses Inter/Segoe UI/Arial; that does not prove a redistributable font asset is present. Unity agent must confirm the chosen asset/licence. Do not depend on a Windows-only font on Quest.

| Role | Rendered capital/digit height at default scale | Use |
|---|---|---|
| Power hero | 32 mm | Current watts, fixed-width numeric region |
| Panel title / energy figures | 18–20 mm | Main section title and kWh totals |
| Body / button label | 12 mm | Status and actions |
| Secondary / chart ticks / raw values | 10 mm minimum | No essential copy below this target |

At 1 m, 10 mm spans approximately 0.57°; at 1.2 m, approximately 0.48°. These are geometry estimates, not legibility guarantees. Use line spacing around 1.3–1.4 times the font's normal line box and avoid all-caps paragraphs.

Offer 100%, 125% and 150% text scale. Reflow, enlarge the panel or page content; do not clip text or shrink it back with auto-fit. Allow longer German labels. Show values at 1 decimal W and 3 decimals kWh in primary panels, but preserve API precision internally and in raw details. Never round a nonzero tiny reading to a misleading exact zero without a less-than label.

## Interaction targets

| Token | Initial value |
|---|---|
| Primary action target | At least 140 × 48 mm; grow width for label |
| Secondary action target | At least 100 × 48 mm; grow width for label |
| Icon-only target | At least 48 × 48 mm; visible label/help available |
| Target separation | At least 8 mm edge-to-edge; no overlapping hit regions |
| Grab rail | At least 120 × 32 mm with a 16 mm depth capture zone |
| Selection feedback | Visible within 100 ms target; optional brief haptic |

Default interaction is distance ray + select with the existing Meta hand/controller rig. Direct touch is optional in an explicitly brought-near panel; users must never reach toward real electrical equipment. Provide a labelled Move action equivalent to grabbing and explicit Expand/Return controls. No required two-handed pinch, hold-duration challenge or gaze-only activation.

## Colour and materials

Hex colours are sRGB. Values marked inherited come from `index.html` CSS. MR additions are proposed design choices.

| Token | Value | Meaning |
|---|---|---|
| `surface.base` | `#0B1220` | Inherited background |
| `surface.panel` | `#131D30` | Inherited main backing |
| `surface.card` | `#19253A` | Inherited inset surface |
| `text.primary` | `#E8EEF8` | Inherited primary copy |
| `text.secondary` | `#9BACBF` | Inherited secondary copy |
| `data.power` | `#F59E0B` | Inherited amber power line/readout; not an alarm by itself |
| `data.import` | `#38BDF8` | Inherited cyan cumulative import |
| `data.export` | `#4ADE80` | Inherited green cumulative export |
| `status.fresh` | `#4ADE80` | Check icon + Fresh label |
| `status.stale` | `#FBBF24` | Inherited warning; clock icon + age |
| `status.error` | `#F87171` | Inherited danger; disconnected/error icon + explanation |
| `status.simulated` | `#C4B5FD` | Added purple + persistent SIMULATED label |
| `focus.ring` | `#7DD3FC` | Added 2 mm outline for focus/hover |
| `border.structural` | `#64748B` | Added visible boundary; web's 8%-white border is too subtle as the only cue |

Use opaque backing by default for dependable contrast against passthrough. Decorative outer trim may be translucent; critical text must have solid backing. No expensive background blur or bloom-dependent legibility. Target at least 4.5:1 text contrast and 3:1 meaningful control/graph boundaries on final composited surfaces; verify actual font/material/rendering, including disabled explanations. Never use white text directly on a bright amber/cyan/green filled button; use dark text or a dark button with a coloured outline.

## Button state tokens

| State | Visual and behaviour |
|---|---|
| Default | Card fill, primary text, structural border |
| Hover/focus | Focus ring + label emphasis; no layout shift |
| Pressed | 2 mm inset visual travel maximum and darker fill; keep collider stable |
| Selected | Accent outline + check/underline; selected tab also has text cue |
| Disabled | Muted icon/text, unavailable label nearby; no click action, no misleading hover |
| Busy | Keep label, add static hourglass/optional spinner; prevent duplicate request |

## Motion and accessibility

| Effect | Normal target | Reduced-motion equivalent |
|---|---|---|
| Hover/press | 80–120 ms colour/inset change | Immediate colour/outline |
| Placement confirmation | 180 ms marker settle | Static confirmed marker |
| Expand/return | 250–350 ms eased transition, no overshoot | Instant layout switch or ≤100 ms fade |
| Sample pulse | One 600 ms travelling cue, max one active | Static sample timestamp update and brief outline, no travel |
| High-load transition | One 800 ms stronger cue, max 1.5× normal radius | Persistent High usage badge only |

No flashing, camera movement, screen shake, rotating numerals, looping alarm rings or numerical tweening through fabricated intermediate readings. Keep pulse paths away from the user's face. A warning pulse never overrides the reduced-motion preference. Audio is off by default; all information remains visible without audio, colour discrimination or haptics.

Offer reduced motion, text scale, high-contrast backing and pulse on/off in setup/settings. Keep one-handed controller and hand-ray alternatives. Test seated use, both dominant hands, glasses and tracking loss. Target stable 72 FPS or better for the chosen refresh mode; no measured performance claim yet. Bound graph geometry, pool effects and avoid unnecessary transparent layers.

## Reference basis

Meta's [hands UI guidance](https://developers.meta.com/horizon/design/hands-ui-best-practices/) supports distance-aware sizing and ergonomic panel placement. Its [comfort guidance](https://developers.meta.com/horizon/design/comfort/) supports readable non-extruded text, consolidated controls and seated access. Exact numerical targets above are MeterLens proposals, not quotations from those guides.
