# Independent Test Specification — UIX-04

## Source of expected behavior
- Approved Business Definition revision/SHA: not applicable (platform shell); no new approval. Source baseline `9eb1393` and documented [Studio contracts](../../contracts/frontend-studio.md).
- UC IDs: UIX04-UC01–03. Rule IDs: AUTH-01, CATALOG-01–03. Permissions: current Viewer/Editor policies.
- API/UI contract revision: [Backend spec](backend-spec.md) / [Frontend spec](frontend-spec.md), both DRAFT. Expected behavior is from scoped contracts, not the output of the new design.

## Test matrix
| ID | Layer | Scenario | Given | When | Expected result | Expected persisted state |
| --- | --- | --- | --- | --- | --- | --- |
| UIX04-T01 | Unit/contract | Credential/identity | Missing identity or invalid credential | Login invoked | No session; deterministic error path | unchanged |
| UIX04-T02 | Integration | Workspace isolation | Distinct projects A/B | A lists/refreshes | No B project | No project mutation |
| UIX04-T03 | Integration | Viewer rejected | Viewer authenticated | Direct create request | `403` | No mutation |
| UIX04-T04 | Integration | Validation/concurrency | Bad slug or repeated existing slug | Direct create | `400/409`, existing project untouched | unchanged |
| UIX04-T05 | E2E | Authorized journey | Ephemeral Editor and unique slug | Sign in → create → refresh → open | Verified identity, one new card; keyboard focus and no root overflow | One A project |
| UIX04-T06 | E2E | Unauthorized journey | Ephemeral Viewer | Load dashboard and attempt create | No create control, server denial independently observed | No mutation |

## RED proof
- Proposed file/name: `tests/E2E/studio-signin-projects-browser.cjs`, desktop/mobile authorized journey and visible permission feedback. No such new file is created in this drafting task.
- Candidate command after implementing test only: `node tests/E2E/studio-signin-projects-browser.cjs` with approved ephemeral fixture. Existing baseline regression above may already be GREEN; don't falsify RED.
- Expected failing assertion for proposed acceptance: 390px safe layout / visible focus or approved form-specific status fails prior to change. A compile/setup failure is not RED.
- Observed RED: not run; draft-only scope.

## GREEN proof
- Same file, case, viewport, role and expected values; confirm exact request paths and file registry effects.
- Command/receipt: pending. Capture browser report, redacted screenshot/network, and project-file equality assertions. Never weaken an assertion merely to pass.

## Regression and independence
- `node --test --experimental-strip-types src/BusinessForge.Studio/tests/auth/session-api.test.mjs src/BusinessForge.Studio/tests/projects/project-catalog.test.mjs`.
- `dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --filter 'FullyQualifiedName~LoginEndpointTests|FullyQualifiedName~ProjectRegistryWorkspaceScopeTests' -nodeReuse:false`.
- `bash scripts/quality/frontend-lint.sh` and `pnpm --dir src/BusinessForge.Studio run build`, plus focused Browser/E2E, not a fresh agent-written mock claiming persistence.
- Deterministic regeneration: not applicable; generated files must remain unchanged. Never point tests at actual workspace credentials/data.
