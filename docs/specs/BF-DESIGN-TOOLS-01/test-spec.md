# Independent Test Specification — BF-DESIGN-TOOLS-01

## Source of expected behavior
- Approved Business Definition revision/SHA: `1bd30f8504fa31c9d290aa92fbe97124fe49f69a`
- UC IDs: `UC-DT-01` .. `UC-DT-03`
- Rule IDs: `R-DT-01` .. `R-DT-03`
- Permission IDs: `RequireViewer`, `RequireEditor`
- API/UI contract revision: `docs/specs/BF-DESIGN-TOOLS-01/backend-spec.md` & `frontend-spec.md`

## Test matrix
| ID | Layer | Scenario | Given | When | Expected result | Expected persisted state |
|---|---|---|---|---|---|---|
| T-DT-01 | Integration | Lifecycle `workflows` round-trip | Project có entity `Order` | `POST /revisions` thêm `workflows` | `201`, manifest reload giữ nguyên | Revision mới lưu DB |
| T-DT-02 | Integration | Invalid lifecycle state rejected | Transition trỏ state lạ | `POST /revisions/validate` | `422 Unprocessable Entity` | No change |
| T-DT-03 | E2E | Dedicated `ST-12` Flow nav + simulate | Project đã chọn | Mở `ST-12` từ nav, simulate `If`, save | Trace đúng, `businessFlows` reload đúng | Revision mới lưu DB |
| T-DT-04 | Integration | Architecture profiles list | `ArchitectureProfileCatalog` | `GET /api/architecture-profiles` | `200`, danh sách khớp catalog | No change |
| T-DT-05 | Integration | Reject unknown profile in settings | Profile `unknown` | Editor `PUT /api/projects/{id}/settings` | `400`/`422` | Settings không đổi |
| T-DT-06 | E2E | Studio `ST-11/12/13` 1440 & 390 + a11y | ControlApi + PostgreSQL thật | Chạy Playwright cho 3 màn | Pass visual & axe/a11y | Đúng DB sau reload |

## Original reproduction / exit predicate
- Exact command, fixture and expected observable outcome:
  - Backend: `dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~Flow|ArchitectureProfile|ProjectSettings"`
  - E2E: Chạy `tests/E2E/studio-support-design-tools.cjs` ở `1440x900` và `390x844`.
- Repeat the original verification after the smallest change; unrelated green tests or mocks do not substitute for a required real runtime path.

## RED proof
- Test file and test name: `ArchitectureProfileEndpointsTests` (`ControlApi.Tests`) & `tests/E2E/studio-support-design-tools.cjs` (`PROPOSED`).
- Command and receipt: Chạy ở GIAI ĐOẠN 2.
- Expected failing assertion: `/api/architecture-profiles` trả 404 hoặc UI tab chưa mount.
- Observed failure proves intended business rule: Pending BUILD.

## GREEN proof
- Same test file and expected values: Pending BUILD.
- Command and receipt: Pending BUILD.
- No expected assertion weakened/deleted: Pending BUILD.

## Regression and independence
- Existing affected tests: `tests/E2E/studio-support-flow.cjs`, `tests/E2E/studio-support-projects.cjs`
- Cross-feature tests: `bash scripts/verify.sh`
- Browser/API/DB tests: Playwright + real ControlApi + PostgreSQL.
- Deterministic regeneration: `verify.sh` pass.
- Explain why expected values come from the approved business definition, not the implementation under test: Tách biệt `workflows`, `businessFlows`, và `GenerationPlan` là bất biến kiến trúc trong `AGENTS.md` và `BF-DESIGN-TOOLS-01`.
