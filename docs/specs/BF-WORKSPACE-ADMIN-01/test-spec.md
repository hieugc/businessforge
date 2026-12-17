# Independent Test Specification — BF-WORKSPACE-ADMIN-01

## Source of expected behavior
- Approved Business Definition revision/SHA: `1bd30f8504fa31c9d290aa92fbe97124fe49f69a`
- UC IDs: `UC-WA-01` .. `UC-WA-06`
- Rule IDs: `R-WA-01` .. `R-WA-06`
- Permission IDs: `RequireAdmin`, `RequireEditor`, `RequireViewer`
- API/UI contract revision: `docs/specs/BF-WORKSPACE-ADMIN-01/backend-spec.md` & `frontend-spec.md`

## Test matrix
| ID | Layer | Scenario | Given | When | Expected result | Expected persisted state |
|---|---|---|---|---|---|---|
| T-WA-01 | Integration | Viewer denied `/api/users` | Viewer trong workspace A | Gọi `GET/POST /api/users` | `403 Forbidden` | No change |
| T-WA-02 | Integration | Admin user CRUD + role sync | Admin trong workspace A | `POST /api/users` → `PUT /api/users/{id}/role` | `201` rồi `200`, role mới | Row & membership cập nhật |
| T-WA-03 | Integration | Cross-workspace delete isolation | User B ở workspace B | Admin A gọi `DELETE /api/users/{userB}` | `404 Not Found` | User B không đổi |
| T-WA-04 | Integration | Workspace switch isolation | User có membership A và B | `POST /api/workspaces/{B}/switch` | Token mới scope B; project A không hiện | No unintended write |
| T-WA-05 | Integration | Repository binding persistence | Project hợp lệ | `PUT .../repository-binding` (`ExpectedVersion = null`) | `200`, `Version = 1` | Lưu trong PostgreSQL |
| T-WA-06 | Integration | Stale binding conflict | Binding đang `Version = 1` | `PUT` với `ExpectedVersion = 0` | `409 Conflict` | `Version` giữ nguyên 1 |
| T-WA-07 | E2E | Studio `ST-03/04/05` 1440 & 390 + a11y | ControlApi + PostgreSQL thật | Chạy hành trình Admin/Editor/Viewer | UI khớp trạng thái thật, axe/a11y pass | Đúng dữ liệu sau reload |

## Original reproduction / exit predicate
- Exact command, fixture and expected observable outcome:
  - Backend: `dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~UserEndpoints|Workspace|RepositoryBinding"`
  - E2E: Chạy Playwright script `tests/E2E/studio-support-admin.cjs` ở `1440x900` và `390x844` với ControlApi + PostgreSQL thật.
- Repeat the original verification after the smallest change; unrelated green tests or mocks do not substitute for a required real runtime path.

## RED proof
- Test file and test name: `tests/BusinessForge.ControlApi.Tests` (`UserEndpointsTests`, `WorkspaceEndpointsTests`, `RepositoryBindingEndpointsTests`) & `tests/E2E/studio-support-admin.cjs` (`PROPOSED`).
- Command and receipt: Chạy ở GIAI ĐOẠN 2 sau khi bundle được duyệt.
- Expected failing assertion: Chưa có UI Users/Workspaces/RepoBinding hoặc endpoint `PROPOSED` trả 404.
- Observed failure proves intended business rule: Pending BUILD.

## GREEN proof
- Same test file and expected values: Pending BUILD.
- Command and receipt: Pending BUILD.
- No expected assertion weakened/deleted: Pending BUILD.

## Regression and independence
- Existing affected tests: `tests/E2E/studio-support-projects.cjs`, `tests/BusinessForge.ControlApi.Tests`
- Cross-feature tests: `bash scripts/verify.sh`
- Browser/API/DB tests: Playwright + real ControlApi + real PostgreSQL container.
- Deterministic regeneration: `verify.sh` kiểm tra không drift `GitControlContracts.g.cs`.
- Explain why expected values come from the approved business definition, not the implementation under test: Các rule phân quyền Admin/Editor/Viewer, isolation theo `workspace_id`, và optimistic concurrency `ExpectedVersion` được quy định trực tiếp từ hợp đồng `BF-WORKSPACE-ADMIN-01` và `BF-STUDIO-UI-01`.
