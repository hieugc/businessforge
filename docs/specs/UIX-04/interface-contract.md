# Interface and Function Contract — UIX-04

## Boundary declaration
| ID | Interface/type | Namespace/module | Owning layer | Source file | EXISTING/NEW/PROPOSED |
| --- | --- | --- | --- | --- | --- |
| UIX04-IF01 | `Session`, `Project`, `ProjectDraft` | Studio shared session transport | UI boundary | `src/BusinessForge.Studio/src/shared/api/session-api.ts` | EXISTING |
| UIX04-IF02 | `ProjectCatalogController` | Studio projects feature | UI state | `src/BusinessForge.Studio/src/features/projects/project-catalog.ts` | EXISTING |
| UIX04-IF03 | `CreateProjectRequest`, `ProjectSummary` | `BusinessForge.Application.Features.Projects` | Application contracts | `src/BusinessForge.Application/Features/Projects/ProjectContracts.cs` | EXISTING |
| UIX04-IF04 | `SignIn` and `WorkspaceDashboard` props | Studio app | UI composition | `src/BusinessForge.Studio/src/app/` | EXISTING; no new public signature |

## Method inventory
| Method ID | Declaring interface | Exact signature | Caller | Implementation | Side effects | Cancellation |
| --- | --- | --- | --- | --- | --- | --- |
| UIX04-FN01 | Module `session-api.ts` | `login(username: string, password: string, signal?: AbortSignal, fetcher: Fetcher = fetch): Promise<Session>` | `SignIn.submit` | Login request ⇒ identity request | JWT returned; no browser persistence | Same caller signal for both |
| UIX04-FN02 | Module `session-api.ts` | `listProjects(token: string, signal?: AbortSignal, fetcher: Fetcher = fetch): Promise<Project[]>` | Dashboard catalog path | `GET /api/projects` | Read scoped project data | Aborts stale reads |
| UIX04-FN03 | Module `session-api.ts` | `createProject(token: string, draft: ProjectDraft, signal?: AbortSignal, fetcher: Fetcher = fetch): Promise<Project>` | Dashboard submit | `POST /api/projects` | One authorized registry create | Abort guards UI; verify server state before retry |
| UIX04-FN04 | `ProjectRegistry` | `CreateAsync(Guid workspaceId, CreateProjectRequest request, CancellationToken cancellationToken = default): Task<ProjectSummary>` | `ProjectEndpoints.MapProjectEndpoints` mapped delegate | Validates, locks, writes registry/manifest/settings | Existing file-backed workspace only | Existing token through gate and I/O |

`Fetcher` is the module's alias for `typeof fetch`. `Session: {token:string;userId:string;workspaceId:string;role:string}` and `ProjectDraft: {slug:string;name:string;description?:string}` are existing shapes, not new DTOs.

## Function call graph
~~~mermaid
flowchart TD
    SIGN[SignIn.submit] --> LOGIN[session-api.login]
    LOGIN --> AUTH[AuthEndpoints mapped login]
    LOGIN --> ME[SessionEndpoints mapped identity]
    DASH[WorkspaceDashboard.submit] --> CREATE[session-api.createProject]
    CREATE --> POST[ProjectEndpoints mapped POST]
    POST --> REG[ProjectRegistry.CreateAsync]
    DASH --> RELOAD[useProjectCatalog.reload]
    RELOAD --> LIST[session-api.listProjects]
~~~

## Dependency rules
| From | To | Allowed? | Reason / architecture rule |
| --- | --- | ---: | --- |
| Studio App | Features and shared transport | YES | App composes views; controller owns list state |
| Shared UI | App or features | NO | Existing Studio architecture rule |
| API | Application | YES | Existing request/response contracts |
| Application | Domain | YES | Inward dependency direction |
| Domain | Infrastructure | NO | Runtime architecture rule |
| Infrastructure | Application abstractions/contracts | YES | Existing registry adapter |

## Compile and contract checks
- Compile command: `pnpm --dir src/BusinessForge.Studio run build`, `dotnet build src/BusinessForge.ControlApi -c Release`.
- Contract test project: `tests/BusinessForge.ControlApi.Tests` plus Studio `session-api.test.mjs` and `project-catalog.test.mjs`.
- DI registration: reuse existing singleton `ProjectRegistry` and `IdentityService` in API `Program.cs`.
- Runtime wiring entry point: `app/main.tsx → App` and API composition/route mapping; no new adapter.
- Negative test proving invalid behavior is rejected: UIX04-T03 (Viewer forbidden) and UIX04-T04 (duplicate never replaces manifest).
