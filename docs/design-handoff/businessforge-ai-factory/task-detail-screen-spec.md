# BF-IF-01 · Chi tiết Task — DRAFT FOR DESIGN REVIEW

Scope: Studio → Agent Workbench → Implementation Factory → Task Board. This is
one screen spec, not an inventory count. Keep existing navigation, API and
business rules. No production change is approved here.

## Visual authority

| Region | Primary reference | Rule |
| --- | --- | --- |
| Desktop Light shell, surface and hierarchy | [factory-06 showcase](concepts/factory-06-showcase.png), Implementation Factory tile | Use its navy rail/light content/compact tabs; map labels and selected route to the actual Studio navigation. Do not copy sample metrics, logo variants or routes. |
| Dark surfaces, badges and accent | [factory-08 UI board](concepts/factory-08-ui-board.png), Implementation Factory and Agent Workbench tiles | Use dark visual grammar; derive mobile layout from the contract below, not from the thumbnail. |
| Control, panel and badge treatment | [factory-07 UI kit](concepts/factory-07-ui-kit.png) | Use consistent styling with existing semantic tokens; a new color or asset requires separate review. |

Concepts govern appearance. Source governs route, state, access and whether a
control exists. Runtime screenshots are evidence, not visual authority. If two
concepts conflict, use the region mapping above; mark deviations PROPOSED.

## Coordinates and components

These are **design target** dimensions, not measurements of live source.
Desktop frame: 1440 × 900 viewport. At x=0, reserve 224 px for the navy AppShell
rail; top bar x=224, y=0, w=1216, h=64. Main content begins at x=256, y=88, with
32 px outer gutters. Workbench title and existing nav/tabs come before Task Board.
Start the board at x=256, target y=320 with left panel 373 px, gap 16 px, right
panel 763 px; if wrapping needs more height, push the board down, never overlay.
Scroll the page vertically rather than omitting controls.

Mobile frame: 390 × 844 viewport. Use 16 px side gutters (358 px usable width)
and 16 px vertical gap. Existing shell and tabs → list → detail in a single
scrolling page at ≤768 px. The list and detail are not separate routes; no
new Back link. Components stack or wrap, including actions and metadata.
Check 320 px reflow and 200% zoom with no page-wide horizontal scroll.

| Region | Components | Visible content in order |
| --- | --- | --- |
| Header | AppShell, PageHeader, Tabs | Agent Workbench → Implementation Factory → 4. Task Board; preserve existing nav and workspace context. |
| List | Panel, FormField, Button, list items | Danh sách Task triển khai; Approved Spec, Implementation Task, Generate Plan Task (write-capable roles); selected task name, status, agent and retry count. |
| Detail | Panel, Badge, StatusMessage, existing state cards | Chi tiết Task; task status, agent, worktree, retries; last successful step, agent state; blocker and next step when present; evidence; changed files/tests; applicable form/actions. |
| Supporting states | existing shared primitives/assets | Loading; empty task; missing evidence; linked agent blocked; API error; Viewer read-only. Keep error separate from empty. |

Font: Inter with existing system fallback. Use Studio's existing heading
28 px, title 20 px, body 16 px, small 14 px, caption 12 px. Card padding 20 px,
radius 12 px, 16 px horizontal gap, 12 px between detail groups. Colors use
[Studio tokens](../../../src/BusinessForge.Studio/src/shared/design-system/tokens.css):
sidebar #102744, Light bg #F5F7FB, surface #FFF, text #162239, primary #3157A7;
Dark bg #0B1120, surface #131C31, text #F1F5F9, primary #3662E3. Use named
warning/error tokens and text labels; no status conveyed through color alone.
Keep existing locale behavior: do not introduce new translations for controls
inside this visual-only slice. Ensure visible focus and meaningful button names.

## Data, behavior and access

[ImplementationFactoryPanel](../../../src/BusinessForge.Studio/src/features/agent-workbench/ImplementationFactoryPanel.tsx)
owns selection and local form state. Reuse its current API client; read
the implementation collection, selected task and linked agent separately.
Task status is not inferred from agent status: a task can be Planned while
its linked agent is Blocked. Use “Chưa liên kết” for absent association,
“Chưa có bằng chứng” for absent acceptance evidence. Do not invent a history
timeline, new route, provider metric or action with no contract.
Keep existing role gates: Viewer read-only; Editor/Admin can use current
implementation actions; Accept/Reject/Release are Admin-only; Release also
requires Accepted status and a non-busy UI. API authorization remains authoritative.

## Acceptance and handoff

Existing command: `node tests/E2E/impl-task-detail-e2e.cjs` in the repository's
isolated Playwright/API/PostgreSQL environment. Never point at production.

| AC | Expected evidence | Coverage |
| --- | --- | --- |
| BF-IF-AC01 | Same task/agent fixture on Desktop 1440 Light and Mobile 390 Dark; no whole-page horizontal overflow; list before detail on mobile. | Existing test captures both and checks 390 overflow; explicit mobile order assertion still needed. |
| BF-IF-AC02 | Empty task, linked agent Blocked, and missing evidence display independently; simulated HTTP 500 never shows empty. | Existing scoped E2E; add exact assertion for task and agent states being distinct if not already captured in candidate. |
| BF-IF-AC03 | Viewer has no create/transition controls; Editor cannot Accept, Reject or Release; Admin release enables only for Accepted. | Role coverage must be checked separately; do not report as passed from Admin screenshots. |
| BF-IF-AC04 | Pencil frames are editable, match the named concept regions and coordinates, and retain all real controls without introducing routes. | NOT RUN. Require reviewed frame IDs, export paths and SHA-256 and this spec revision/hash before BUILD. Visual acceptance is separate from real API/E2E. |

Do not mark APPROVED or start BUILD from this draft. Keep the old Pencil frames
as comparison only. For each other distinct screen add one comparable spec with
stable screen ID, route, concepts, fixed/dynamic geometry, component tree,
literal text/locales, font/tokens, data/actions/roles, states, responsive UX,
accessibility, AC/test and reviewed frame IDs. A static board or multiple
responsive/state variants do not count as additional screens unless they
introduce a distinct user journey and equivalent standalone screen contract.
