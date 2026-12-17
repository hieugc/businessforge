# Independent Test Specification — BF-OPS-AGENT-REGISTRY-01

## Source of expected behavior
- Approved Business Definition revision/SHA: `1bd30f8504fa31c9d290aa92fbe97124fe49f69a`
- UC IDs: `UC-OP-01` .. `UC-OP-04`
- Rule IDs: `R-OP-01` .. `R-OP-04`
- Permission IDs: `RequireViewer`, `RequireEditor`, `RequireAdmin`
- API/UI contract revision: `docs/specs/BF-OPS-AGENT-REGISTRY-01/backend-spec.md` & `frontend-spec.md`

## Test matrix
| ID | Layer | Scenario | Given | When | Expected result | Expected persisted state |
|---|---|---|---|---|---|---|
| T-OP-01 | Integration | Audit event từ policy mutation | Admin đổi tool policy | `GET /api/operations/audit-events` | Có audit row khớp actor và tool | 1 audit row |
| T-OP-02 | Integration | Cross-workspace audit isolation | Audit ở workspace B | User A gọi `GET /api/operations/audit-events` | Không chứa event của B | No change |
| T-OP-03 | Integration | Skill CRUD (`AW-06`) | Editor đăng nhập | `POST/PUT /api/agent/skills` | `201`/`200` và skill reload đúng | Row + audit lưu DB |
| T-OP-04 | Integration | Viewer denied skill/memory | Viewer đăng nhập | `POST /api/agent/skills`, `PUT /api/operations/memory-entries/k` | `403 Forbidden` | No change |
| T-OP-05 | Integration | Tool inventory (`AW-07`) | Admin đăng nhập | `POST /api/operations/tools` | `201`, liên kết policy | Row + audit lưu DB |
| T-OP-06 | Integration | Memory optimistic concurrency | Entry ở `version = 1` | `PUT` với `expectedVersion = 0` | `409 Conflict` | `version` giữ nguyên 1 |
| T-OP-07 | E2E | Studio `ST-24`, `AW-06..08` 1440 & 390 + a11y | ControlApi + PostgreSQL thật | Chạy Playwright hành trình đầy đủ | UI khớp DB sau reload, a11y pass | Đúng dữ liệu DB |

## Original reproduction / exit predicate
- Exact command, fixture and expected observable outcome:
  - Backend: `dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~OperationsEcosystem|AgentSkills"`
  - E2E: Chạy `tests/E2E/studio-support-ops-registry.cjs` ở `1440x900` và `390x844`.
- Repeat the original verification after the smallest change; unrelated green tests or mocks do not substitute for a required real runtime path.

## RED proof
- Test file and test name: `OperationsEcosystemTests` (`ControlApi.Tests`) & `tests/E2E/studio-support-ops-registry.cjs` (`PROPOSED`).
- Command and receipt: Chạy ở GIAI ĐOẠN 2.
- Expected failing assertion: Endpoint mới trả 404 hoặc UI tab chưa mount.
- Observed failure proves intended business rule: Pending BUILD.

## GREEN proof
- Same test file and expected values: Pending BUILD.
- Command and receipt: Pending BUILD.
- No expected assertion weakened/deleted: Pending BUILD.

## Regression and independence
- Existing affected tests: `tests/E2E/studio-support-operations.cjs`, `tests/BusinessForge.ControlApi.Tests`
- Cross-feature tests: `bash scripts/verify.sh`
- Browser/API/DB tests: Playwright + real ControlApi + PostgreSQL.
- Deterministic regeneration: `verify.sh` pass.
- Explain why expected values come from the approved business definition, not the implementation under test: Tách biệt `/api/evaluation/skills` và `/api/agent/skills`, transactional audit logging, và optimistic concurrency `expectedVersion` được chốt từ spec trước khi code.
