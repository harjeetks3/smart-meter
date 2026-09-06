# MeterLens MR — shared handoff

Last updated: 2026-09-06. Stage: design specification draft, ready for Claude Design; not approved or implemented. No commit/push in this session.

## Source of truth

1. Current code and [API_V1.md](../API_V1.md) for routes/data semantics.
2. Dated [Unity context](../../unity/MeterLensMR/METERLENS_UNITY_CONTEXT.md) for recorded editor/device evidence; distinguish that evidence from a new test of the copied project.
3. Current snapshot in [root context](../../METERLENS_MR_CONTEXT.md).
4. [Design brief](DESIGN_BRIEF.md), [UI spec](UI_SPEC.md) and [tokens](DESIGN_TOKENS.md) for proposed UI.
5. Approved, version-labelled [exports](exports/README.md). Screenshots never override nullability, provenance or safety constraints.

## Current state and discrepancy resolution

- Backend phases 0–2 committed in `2e582f5`; dashboard read-quota correction committed in `6e5c48c` (HEAD at inspection). Deployment and cloud-key rotation were not reverified.
- Existing `unity/` was untracked at session start. Preserve it; no Unity files were edited, staged or added to Git by this handoff task.
- Native Quest baseline has developer-reported passthrough, detection and cube-grabbing success. No dashboard placement/data integration exists in the inspected first-party scripts.
- Keep Unity 6000.3.7f1, Meta XR 83.0.4, Inference Engine 2.2.1 and Meta OpenXR 2.2.0 pins; no upgrade as part of UI work.
- Unity context §6 proposes wiring detection results into a dashboard. For this design, that proposal is superseded: manual anchor + REST readings drive MeterLens; generic COCO boxes remain a separate optional demo. This task does not edit that Unity context file.
- The root's earlier “Unity not created”, legacy DTO-first and phase/raw availability notes are preserved as dated history, not current instructions.
- Web visual identity is reusable, but its current `freshness()` uses 20 seconds and cumulative averages are not interval energy. MR uses v1 server freshness and delta semantics instead.

## Ownership and shared working directory

| Owner | Proposed write responsibility after approval | Must not change incidentally |
|---|---|---|
| Claude Design | Design variants, component/state sheets, approved export bundle | API schema, Unity packages or production UI code |
| Unity Claude agent | Native prefabs, scene wiring, existing Meta input integration, editor/device checks | Backend contract, working SDK pins, Codex-owned files during active work |
| Codex | API/domain adapter, nullability/simulation/history tests, documentation, integration review | Live scene/prefab files while Unity agent owns them |
| Developer/team | Design approval, device testing, Git review/commit/push authorisation | Treating a successful screenshot as proof of every recovery path |

All agents must confirm the repository checkout and Unity project path before work. The authoritative Unity path is `unity/MeterLensMR`, not the old Downloads copy. Use the same agreed branch when sharing a checkout. Do not switch branches or concurrently edit the same file while Unity is importing or another agent is working. Separate branches require separate worktrees/checkouts and explicit integration; they do not isolate two agents editing one shared directory.

No automatic Claude Design ↔ Unity prefab sync is assumed. Export references/specifications to this repository, review them, then translate to native components. If the Claude Design/Code connector is configured later, verify its actual access and restrict scope; it does not eliminate design review or Unity validation.

## Next three tasks

1. Developer: verify the copied project opens/builds on Quest, then save the known-good baseline through a separately authorised Git action. This documentation does not certify the copied build.
2. Claude Design: read the brief/spec/tokens; produce setup, placement and compact-panel variants plus all data states. Keep live phase fields null. Save approved artifacts under exports with a manifest.
3. Team: approve one design revision, then assign a bounded implementation slice: native placement + compact panel with labelled local fixtures before real API integration. Preserve SampleScene as baseline; choose a new scene/prefabs explicitly during implementation.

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
