# Studio reference review and migration plan

## Scope and evidence

This review adapts the user's reference list without copying an architecture or
adopting new packages. Observed locally against `64d0a43` with uncommitted
App Shell and Design System moves. This is **not** proof that the moved source
is released or that every browser path is correct. No runtime or file moves
are authorized by this document. See [ADR 0005](../../architecture/adr/0005-studio-ownership-and-design-system.md).

## Read what the references offer, not what they require

| Reference | Transfer to BusinessForge | Decision |
| --- | --- | --- |
| [Bulletproof React structure](https://raw.githubusercontent.com/alan2207/bulletproof-react/master/docs/project-structure.md) and [Thinking in React](https://react.dev/learn/thinking-in-react) | Organize by feature, compose higher up, keep local state with its owner. [Sharing state](https://react.dev/learn/sharing-state-between-components) and [reducer/context](https://react.dev/learn/scaling-up-with-reducer-and-context) help when actual coordination warrants it. | Adopt principles; no required components/hooks/services subfolders or global store. |
| [Nx boundary enforcement](https://nx.dev/docs/features/enforce-module-boundaries) | Explicit allowed dependency direction and affected test selection. | Reuse current ESLint and .NET scope planner; do not add Nx just for a graph. |
| [Primer primitives](https://github.com/primer/primitives), [shadcn theming](https://ui.shadcn.com/docs/theming), [Chakra tokens](https://chakra-ui.com/docs/theming/tokens) | One semantic token owner, stable visual roles and typed component usage. | First light theme contract only; existing CSS remains. These are not required dependencies. |
| [Radix accessibility](https://www.radix-ui.com/primitives/docs/overview/accessibility), [WAI-ARIA APG](https://www.w3.org/WAI/ARIA/apg/), [WCAG 2.2](https://www.w3.org/TR/WCAG22/) | Take interaction/keyboard/focus patterns; verify contrast and actual browser behavior. | Reuse native controls and local primitives first; no automatic Radix install or AA conformance claim. |
| [Refine](https://refine.dev/core/docs/) | Resource/capability separation and feature-specific data access. | Use as guidance for generated UI only; do not replace current typed API and trusted server authorization. |
| [React Flow](https://reactflow.dev/) · [Monaco](https://github.com/microsoft/monaco-editor) | Canvas affordances and revision-pinned source reading/diff. | Defer library decisions until editing semantics, keyboard alternative, source bounds and payload budget are accepted. |
| [Storybook](https://storybook.js.org/docs/writing-docs) · [Playwright accessibility tests](https://playwright.dev/docs/accessibility-testing) | Fixtures for important component states and a distinction between automated tests and manual visual/accessibility acceptance. | Reuse tests and small local fixtures before adding a component hosting service or Storybook. |
| [Mantine](https://mantine.dev/) · [Material UI](https://mui.com/material-ui/) | Compare form/layout behaviors. | Do not add overlapping component libraries; likewise keep daisyUI, Flowbite and Tremor as alternatives, not approved packages. |
| [CleanArchitecture](https://github.com/jasontaylordev/CleanArchitecture), [NSwag](https://github.com/RicoSuter/NSwag), [EF Core provider testing](https://learn.microsoft.com/en-us/ef/core/testing/choosing-a-testing-strategy) | Reuse independently scaffolded .NET layers, typed OpenAPI boundaries and isolated real provider tests. | Keep the approved Engine stack and [factory acceptance protocol](factory-acceptance.md). A reference is not a change of runtime dependency. |

## Observed source, dependency and test ownership

A read-only TypeScript AST inventory found **56 TS/TSX modules**. Five distinct
feature-to-feature directions in that scan were all already listed in
[scaffold policy](../../architecture/rules/scaffold.json): `business-definition`
imports `entity-designer` (7 occurrences), `generation` (1), `review` (3),
`testing` (1) and `graph` (2). No unresolved relative imports, nonliteral
dynamic imports or runtime import cycles were detected by this local pass.
This is not graph reachability through all possible build aliases, browser
execution or evidence that the allowed imports point to public contracts.

| Surface | Owner observed | Evidence and next review |
| --- | --- | --- |
| Session and entry | `app/App.tsx`, with local `app/bootstrap` entry and `app/shell` layout; `features/auth` owns its form | `tests/auth`. Do not create `navigation/` or add a router merely to fit a diagram. |
| Projects | `features/projects` owns catalog and create; shell composes other features | `tests/projects`; preserve workspace scoping and isolated query state. |
| Workbench / graph | `features/business-definition` is the real Workbench name; `entity-designer`, `graph`, `review`, `testing` and `generation` own slices | `tests/workbench` covers combined behavior; `tests/graph` covers projections. Current allowlist allows direct paths, not public modules only. |
| Source index | `tests/code-index` exercises a TypeScript tooling boundary | Do not infer a live `features/code-index` view from its tests or placeholder docs. |
| Transport/contracts | `shared/api` and `shared/contracts`; `ProjectRevisionGateway` belongs to Workbench | Contract type-only references and adapters are separate from shared UI. Do not replace them with global state. |
| Shared UI and design tokens | `shared/ui` has real primitives. Local `shared/design-system/tokens.css` is loaded at bootstrap. Template CSS still overlaps the Studio palette. | One source desired, not yet proved. Current scaffold still expects old `shared/styles/tokens.css`; moving folders independently has created path drift. |
| Generated UI, Guide, catalog | Separate consumers; output/source and runtime capabilities are separate | `tests/generated-app`, `tests/guide`, `tests/generation` and `tests/shared-ui` report separate concerns. Keep browser flows in repo-level `tests/E2E`. |

Test ownership is behavior-driven: 19 Node files in nine groups at this
snapshot, plus shared fixtures. Avoid renaming groups just to match folder
names. Keep the allowed exception count visible; don't add blanket internal
imports to make a move pass. CSS/token comparison and visual acceptance are
separate. Current CSS uses some direct values; the independent token snapshot
must not be claimed from the mere presence of two similarly named files.

## Migration sequence

1. Freeze exact owners and a baseline candidate across agents. Note the
   in-flight shell paths and scaffold check drift before any edit. Resolve
   intentionally, not by creating duplicate token files or compatibility
   folders. Compare active claims, the actual worktree, and committed refs.
2. Review ADR 0005 against accepted ADR 0003. Decide which of the five
   existing Workbench edges actually needs a feature-owned public contract.
   Preserve the old exceptions until consumers migrate; no giant rename
   from `business-definition` to `workbench` is required.
3. Agree on canonical light token source, generated snapshot ownership,
   drift checks, and pinned output evidence. See [BF-THEME-01](BF-THEME-01/README.md).
4. Migrate one coherent slice at a time: boundary tests first, then file/code
   only within a reserved non-overlapping scope. Extend the current fixture
   instead of creating duplicate primitives, access layers or state.
5. Check each exact candidate: scoped Node tests, ESLint, TypeScript, and
   relevant browser keyboard/permission regressions. Upgrade generated UI
   independently from Studio and never let it import Studio runtime.
