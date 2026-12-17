# Independent Test Specification — BF-RELEASE-01

## Source of expected behavior
- Approved Business Definition revision/SHA: `1bd30f8504fa31c9d290aa92fbe97124fe49f69a`
- UC IDs: `UC-RL-01` .. `UC-RL-03`
- Rule IDs: `R-RL-01` .. `R-RL-03`
- Permission IDs: `RequireViewer`, `RequireEditor`, `RequireAdmin`
- API/UI contract revision: `docs/specs/BF-RELEASE-01/backend-spec.md` & `frontend-spec.md`

## Test matrix
| ID | Layer | Scenario | Given | When | Expected result | Expected persisted state |
|---|---|---|---|---|---|---|
| T-RL-01 | Integration | Reject non-completed job | Job đang `Running` | `POST /api/projects/{id}/releases` | `422 Unprocessable Entity` | No row |
| T-RL-02 | Integration | Fail-closed publish without binding | Release `Candidate`, chưa bind repo | Admin gọi `POST .../publish` | `422`/`409` | Status giữ `Candidate` |
| T-RL-03 | Integration | Stale expectedVersion publish | Release `version = 1` | Admin gửi `expectedVersion = 0` | `409 Conflict` | Unchanged |
| T-RL-04 | Integration | Editor denied publish | Editor đăng nhập | `POST .../publish` | `403 Forbidden` | Unchanged |
| T-RL-05 | Integration | Happy path publish with bare git repo | Release `Candidate` + repo binding + bare git remote | Admin gọi `POST .../publish` | `200`, `Published`, `commitSha` thật | Row `Published` |
| T-RL-06 | E2E | Studio `ST-21` 1440 & 390 + a11y | ControlApi + PostgreSQL thật | Editor tạo candidate, Admin kiểm tra publish | UI phân biệt ZIP vs Publish, reload đúng | Đúng dữ liệu DB |

## Original reproduction / exit predicate
- Exact command, fixture and expected observable outcome:
  - Backend: `dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~Release"`
  - E2E: Chạy `tests/E2E/studio-support-releases.cjs` ở `1440x900` và `390x844`.
- Repeat the original verification after the smallest change; unrelated green tests or mocks do not substitute for a required real runtime path.

## RED proof
- Test file and test name: `ReleaseEndpointsTests` (`ControlApi.Tests`) & `tests/E2E/studio-support-releases.cjs` (`PROPOSED`).
- Command and receipt: Chạy ở GIAI ĐOẠN 2.
- Expected failing assertion: Endpoint trả 404 hoặc UI Releases chưa mount.
- Observed failure proves intended business rule: Pending BUILD.

## GREEN proof
- Same test file and expected values: Pending BUILD.
- Command and receipt: Pending BUILD.
- No expected assertion weakened/deleted: Pending BUILD.

## Regression and independence
- Existing affected tests: `tests/E2E/studio-support-generation.cjs`, `tests/BusinessForge.ControlApi.Tests`
- Cross-feature tests: `bash scripts/verify.sh`
- Browser/API/DB tests: Playwright + real ControlApi + PostgreSQL + local bare git remote.
- Deterministic regeneration: `verify.sh` pass.
- Explain why expected values come from the approved business definition, not the implementation under test: Tách biệt Task Release, ZIP Artifact và Product Publish dựa trên quy tắc nghiệp vụ của `BF-RELEASE-01` và `BF-STUDIO-UI-01`.
