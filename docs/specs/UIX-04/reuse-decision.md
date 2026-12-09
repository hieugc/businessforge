# Reuse Decision — UIX-04

Decision: REUSE

## Search evidence
| Search area | Tool | Query | Result paths/IDs | Evidence reference |
| --- | --- | --- | --- | --- |
| Existing implementation | `git grep` | `SignIn`, `WorkspaceDashboard` | `src/BusinessForge.Studio/src/app/` | [Frontend spec](frontend-spec.md) |
| Interfaces/call sites | `git grep` | `login`, `listProjects`, `createProject` | `shared/api/session-api.ts`; `ProjectCatalogController` | [Interface contract](interface-contract.md) |
| NuGet/npm packages | Manifest and dependency policy | `react` and `vite` | Existing pnpm pins and ESLint; no package requested | [Dependency policy](../../../config/dependencies/dependency-policy.json) |
| Generator/template | Source ownership review | `FrontendGeneration` | Standalone generator does not own Studio shell | [Architecture spec](architecture-spec.md) |

## Decision rationale
- Chosen capability: existing App/SignIn/WorkspaceDashboard, session API, catalog hook/controller, and `StatusMessage`.
- Why it satisfies contract: existing effects and scoped permissions can stay fixed; only presentation and acceptance are specified.
- Rejected alternatives: second login adapter, new router, global state store, duplicated UI/spec templates, and a whole-app UI kit migration. Proposed: qualify a small Tailwind/shadcn pilot without a global reset.
- License and maintenance: continue using reviewed dependencies. Tailwind/shadcn are proposals only; audit direct and resolved dependencies before approval. See [Tailwind Vite integration](https://tailwindcss.com/docs/installation/using-vite) and [shadcn Vite integration](https://ui.shadcn.com/docs/installation/vite).
- Version/pinning: retain pnpm and React/Vite pins; choose exact compatible versions and review the frozen lockfile only if the pilot is approved.

## If creating a reusable tool/template
- Stable ID and version: not applicable; no new tool/template.
- Typed input schema: use current `Session`, `ProjectDraft` and `Project`.
- Output manifest and ownership: handwritten Studio, no generated output.
- Extension points: existing presentation/handler props; no registry extension.
- Supported profiles: Studio web UI only.
- Fixtures and deterministic test: existing session/catalog unit fixtures; new browser state fixtures in [test spec](test-spec.md) are proposed.
- Existing consumers and migration plan: preserve current clients, routes, wire types and build.
