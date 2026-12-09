# Frontend Technical Specification — UIX-04

## 1. Screen and route
- BusinessForge Studio; ST-UI-001 Sign In and ST-UI-002 Projects. Current SPA entry is `/` with selection driven by in-memory state, not two new routes.
- Owners: `src/BusinessForge.Studio/src/features/auth/SignIn.tsx` and `WorkspaceDashboard.tsx`. Reuse `App`, `StatusMessage` and `useProjectCatalog`. Workbench is navigation target only.
- Evidence baseline: `9eb1393`. Existing flow is wired; typography, layout and accessibility improvements are proposed, not implemented here.
- Layout: [L1/L2](../../architecture/ui/05-studio-screen-specifications.md). At 1440px Sign In card centered, max 440px, padding 24px, gap 16px under 64px shell. At 390px use 16px outer gutter and full-width 44px submit. Projects shows 3/2/1 columns at 1200+/768–1199/<768, gaps 16px, cards min 168px and padding 20px. Use [tokens](../../architecture/ui/03-design-system.md). Proposed screenshot IDs UIX04-V01/02 at 1440×900 and 390×844.

## 2. Component tree
~~~text
App (existing)
├── App header (existing)
├── SignIn when session is null
│   ├── Heading and workspace help
│   ├── Username / Password fields
│   ├── Submit action
│   └── StatusMessage
└── WorkspaceDashboard when session is verified
    ├── Workspace heading and Refresh
    ├── Loading / Error / Empty
    ├── Project cards → Open Studio → existing ProjectWorkbench
    └── Editor/Admin create form → status
~~~
Preserve existing lower panels and behavior; do not modify concurrent Guide work or bring it into this slice.

## 3. State ownership
| State | Type | Owner | Source | Lifetime | Update function | Reset condition |
| --- | --- | --- | --- | --- | --- | --- |
| Session | Session or null | App | Login response then `/api/auth/me` | In memory | `setSession` | Sign-out, unauthorized scoped request, reload |
| Credentials / error / busy | Local | SignIn | User input / request outcome | Form mount | `submit` with abort guard | Password clears after attempt; abort on unmount |
| Project list | Server-derived | useProjectCatalog | `GET /api/projects` | Scoped to identity | `reload` | Workspace/actor change cancels stale result |
| Create draft | Local | WorkspaceDashboard | User input | Dashboard mount | `submit` and field setters | Only reset on successful create/scope change |
| Selected project | Local | WorkspaceDashboard | A permitted list item | Workspace session | `setSelectedProject` | Back or scope change |

## 4. User actions and function call graph
| Action ID | User action | Component handler | Function | API operation | Success state | Failure state |
| --- | --- | --- | --- | --- | --- | --- |
| UIX04-A01 | Sign In | `SignIn.submit(FormEvent)` | `login(username,password,signal)` | UIX04-API01/02 | App sets verified session | Generic invalid-credentials error; signal prevents stale set |
| UIX04-A02 | Refresh Projects | Existing reload callback | `listProjects(token,signal)` | UIX04-API03 | Scoped list rerendered | Retry notice, `401` signs out |
| UIX04-A03 | Create project | `WorkspaceDashboard.submit(FormEvent)` | `createProject(token,draft,signal) → reload` | UIX04-API04 then 03 | One new scoped card | `400/403/409` show error; keep draft |
| UIX04-A04 | Open Studio | Card callback | `setSelectedProject(project)` | None in this click; Workbench loads separately | Existing Workbench mounted | No cross-workspace or undeclared deep link |

~~~mermaid
flowchart TD
    submit[SignIn.submit] --> login[session-api.login]
    login --> identity[Login then verified identity]
    identity --> app[App.setSession]
    create[WorkspaceDashboard.submit] --> post[createProject]
    post --> reload[useProjectCatalog.reload]
    reload --> list[listProjects]
~~~

## 5. API contract
| Operation ID | Client function | Method/path | Request | Response | Permission |
| --- | --- | --- | --- | --- | --- |
| UIX04-API01 | `login` | `POST /api/auth/login` | Username/password | Token and server login result | Anonymous |
| UIX04-API02 | `login` | `GET /api/auth/me` | Bearer | userId/workspaceId/role | Authenticated |
| UIX04-API03 | `listProjects` | `GET /api/projects` | Bearer | Project[] projection | Viewer+ |
| UIX04-API04 | `createProject` | `POST /api/projects` | ProjectDraft | Project projection; `400/403/409` possible | Editor+ |

Keep the existing request clients. The backend is authoritative; use [backend spec](backend-spec.md) for exact server DTO/state.

## 6. Permission matrix
| Role | View | Create | Edit | Delete | Action |
| --- | ---: | ---: | ---: | ---: | --- |
| Anonymous | Sign In only | No | No | No | Authenticate |
| Viewer | Yes, own workspace | No | Out of scope | Out of scope | Refresh/Open |
| Editor/Admin | Yes, own workspace | Yes | Out of scope | Out of scope | Refresh/Open/Create |

## 7. Required UI states
- Initial/loading: form label visible, disable duplicate submit, live busy status. Projects loading is not empty.
- Empty: explain no scoped projects and link/focus create form only if allowed. Success: display persisted project after reload, do not infer success from request dispatch.
- Validation: slug 1–63, name 2–80, description max 500, server still checks; retain values on rejected save. Forbidden `403` stays logged in. Not found in this scope is an unavailable selection, not a request to another workspace.
- Conflict `409` retains form, no auto-rename/retry. `412` not defined here. Loss of network/`5xx` shows retry for read and asks to verify list before repeating uncertain create.
- Cancellation ignores stale UI updates; expired session removes scoped views and returns to Sign In.

## 8. Accessibility and interaction
- Tab: username → password → submit; labels and autocomplete intact; allow password manager/paste. Status is announced beside the form, not inferred from color.
- Projects: heading → refresh → cards → allowed create. When returning focus to a card, prefer the triggering action. Use visible focus with no clipping, 44px targets on touch, reduced motion. No modal/focus trap introduced by this pilot.
- Use [responsive and accessibility requirements](../../architecture/ui/09-accessibility-responsive.md) and explicit contrast/text roles from the design system.

## 9. Browser acceptance
| Test ID | Role | Viewport | Action | Expected UI | Expected API/DB effect |
| --- | --- | --- | --- | --- | --- |
| UIX04-T05 | Editor | 1440×900 / 390×844 | Sign in, create, refresh, open | Correct card plus visible identity, no overflow | One A project, no B change |
| UIX04-T06 | Viewer | 390×844 | List with scope, attempt forbidden POST via fixture | No create control; denied state is readable | `403`, no write |
| UIX04-V01/02 | Anonymous/Editor | target widths | Capture login / populated and empty dashboard | Compare approved tokens/layout and focus | No visual fixture business write |

Capture console/network errors and approved screenshot diffs; do not capture tokens or real account data.

## 10. Reuse and ownership
| Component/client/hook | Existing path | Reuse or new | Reason | Owner |
| --- | --- | --- | --- | --- |
| SignIn/App/WorkspaceDashboard | Studio app | Reuse | Keep roles, route and flow | Studio App |
| session-api / useProjectCatalog | shared and projects | Reuse | Keep typed, scoped API access | Existing owners |
| StatusMessage | shared/ui | Reuse | Reusable announcement point | Existing shared UI |

## 11. Non-goals and unresolved questions
No UI implementation in this draft; no router, storage, Guide/3D or API changes.

### Modern style pilot (proposed, not approved)
- Keep React/Vite, the existing API and hooks, and one semantic token source. Map the existing color, font, spacing, radius, and focus tokens into Tailwind CSS v4 using the Vite bridge. Do not introduce a global reset into the legacy views during the pilot.
- Reuse `StatusMessage`; evaluate only the shadcn/ui Button, Input, Label and Card source as shared components for Sign In first. Keep the Projects screen, shared shell and Guide/3D unchanged until file ownership is clear and the pilot is reviewed.
- Test with keyboard and visible focus, validation/error announcement, and busy state; compare 390×844 and 1440×900. Require frozen pnpm install, targeted Studio lint/build, and existing login/scoping checks. Verify no style spill into existing authenticated views.
- Review the dependency and lockfile diff first. If a native install script is blocked, expose it as a separate policy decision; do not enable all lifecycle scripts.
- Reviewer to confirm pilot scope, token mapping, package/license evidence, and visual acceptance before editing production UI.
