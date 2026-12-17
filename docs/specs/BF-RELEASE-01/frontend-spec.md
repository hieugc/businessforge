# Frontend Technical Specification — BF-RELEASE-01

## 1. Screen and route
- App: BusinessForge Studio (`src/BusinessForge.Studio`)
- Route and route params: Tab/section `Releases` (`ST-21`) trong `ProjectWorkbench` / `GenerationExplorer`.
- Entry point and owning feature folder: `src/BusinessForge.Studio/src/features/generation/ReleasesView.tsx` (`PROPOSED`).
- Existing screen/component to reuse: `PageHeader`, `DataTable`, `Panel`, `Modal`, `FormField`, `Badge`, `Button`, `StatusMessage`.
- Supported viewport sizes: `1440x900` và `390x844`.

- Surface and state of evidence: Support prototype (`ST-21`) tại `references/support_businessforge/src/features/generation/GenerationScreens.tsx:463`.
- Layout preset, dimensions and semantic tokens: Theo `tokens.css` của Studio.
- Exact baseline revision and one proposed visual test/fixture ID: Support `@aa317213` — `tests/E2E/studio-support-releases.cjs` (`PROPOSED`).

### UI design handoff (OpenPencil route only)

- Route: Direct BUILD from approved Support visual handoff (`BF-STUDIO-UI-01` pinned screenshots). OpenPencil fields N/A.
- Revision binding: `aa3172134644e29f2a4c09d5a335e7585cda9f1c` (`ST-21`).
- Frames: `references/support_businessforge/docs/frontend/acceptance/screenshots/ST-21/desktop-1440x900.png` & `mobile-390x844.png`.
- Existing token/component mapping and reusable assets: `DataTable`, `Panel`, `Modal`, `FormField`, `Badge`, `Button`, `StatusMessage` từ `src/BusinessForge.Studio/src/shared/ui/`.
- Review and fallback: Fallback local screenshots tại `references/support_businessforge/docs/frontend/acceptance/screenshots/ST-21/`.
- Verification: `AC-RL-01` .. `AC-RL-04` kiểm bằng Playwright thật ở `1440x900` và `390x844` kèm a11y.

## 2. Component tree
```text
ProjectWorkbench / GenerationExplorer
└── ReleasesView (ST-21, PROPOSED)
    ├── PageHeader + CreateReleaseButton (Editor/Admin)
    ├── StatusMessage (phân biệt rõ ZIP Artifact vs Task Release vs Product Publish)
    ├── DataTable (releases: versionTag, jobId, artifactSha256, status, commitSha, Publish button Admin-only)
    └── CreateReleaseModal (Modal + FormField)
```

## 3. State ownership
| State | Type | Owner | Source | Lifetime | Update function | Reset condition |
|---|---|---|---|---|---|---|
| `releases` | Server/query | `ReleasesView` | `GET /api/projects/{id}/releases` | Active project | `refreshReleases()` | Project change / sign-out |

## 4. User actions and function call graph
| Action ID | User action | Component handler | Function | API operation | Success state | Failure state |
|---|---|---|---|---|---|---|
| FE-RL-01 | Editor tạo release candidate | `handleCreateRelease` | `releasesApi.create` | `POST /api/projects/{id}/releases` | Hàng `Candidate` mới hiện | Inline error `StatusMessage` |
| FE-RL-02 | Admin publish release | `handlePublishRelease` | `releasesApi.publish` | `POST /api/projects/{id}/releases/{rid}/publish` | Badge `Published` + `commitSha` | `StatusMessage` lỗi 409/422/503 |

```mermaid
flowchart TD
    USER["Editor/Admin click"] --> HANDLER["ReleasesView handler"]
    HANDLER --> API["releasesApi"]
    API --> SERVER["ReleaseEndpoints + MainPublisher"]
    SERVER --> UI["DataTable status update"]
```

## 5. API contract
| Operation ID | Client function | Method/path | Request | Response | Permission |
|---|---|---|---|---|---|
| `Releases.List` | `releasesApi.list` | `GET /api/projects/{projectId}/releases` | None | `ProjectReleaseSummary[]` | Viewer+ |
| `Releases.Create` | `releasesApi.create` | `POST /api/projects/{projectId}/releases` | `{ versionTag, generationJobId, artifactId }` | `ProjectReleaseSummary` | Editor/Admin |
| `Releases.Publish` | `releasesApi.publish` | `POST /api/projects/{projectId}/releases/{id}/publish` | `{ expectedVersion }` | `ProjectReleaseSummary` | Admin |

## 6. Permission matrix
| Role | View | Create | Edit | Delete | Action |
|---|---:|---:|---:|---:|---:|
| Admin | ST-21 | Release Candidate | None | None | Publish |
| Editor | ST-21 | Release Candidate | None | None | None |
| Viewer | ST-21 | None | None | None | None |

## 7. Required UI states
- Loading, Empty (`EmptyState` khi chưa có release), Error / 403 / 409 / 422 (`StatusMessage role="alert"`).
- Không hiển thị ZIP build là `Published` hay `Approved`; tách bạch link sang Task Release (`AgentWorkbench`) nếu có.

## 8. Accessibility and interaction
- Keyboard order and focus return: Modal tạo release trả focus về nút mở.
- Labels and screen-reader names: Đầy đủ label cho `versionTag`, `generationJobId`, nút `Publish {versionTag}`.
- Focus trap for modal: Dùng shared `Modal`.
- Error announcement: `StatusMessage` với `role="alert"`.
- Touch target, contrast and motion: Đạt WCAG 2.2 AA (`tokens.css`).

## 9. Browser acceptance
| Test ID | Role | Viewport | Action | Expected UI | Expected API/DB effect |
|---|---|---|---|---|---|
| FE-RL-01 | Editor | 1440 & 390 | Tạo release candidate; kiểm tra nút Publish | Candidate hiện đúng; nút Publish ẩn/khóa | Row `Candidate` lưu DB |
| FE-RL-02 | Admin | 1440 & 390 | Bấm Publish (có & không có repo binding) | Thiếu binding báo lỗi rõ; hợp lệ hiện `Published` + SHA | DB phản ánh đúng trạng thái thật |

## 10. Reuse and ownership
| Component/client/hook | Existing path | Reuse or new | Reason | Owner |
|---|---|---|---|---|
| `DataTable`, `Modal`, `FormField`, `Badge`, `Button` | `src/BusinessForge.Studio/src/shared/ui/` | Reuse | Component catalog | Studio UI |
| `releasesApi` | `src/BusinessForge.Studio/src/features/generation/releases-api.ts` | New (`PROPOSED`) | Typed release client | Generation feature |

## 11. Non-goals and unresolved questions
- Không port nút deploy/environment giả từ Support `ReleaseAcceptanceScreen`.
