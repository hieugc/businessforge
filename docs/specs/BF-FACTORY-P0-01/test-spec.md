# Independent Test Specification — BF-FACTORY-P0-01

## Source of expected behavior
- Approved Business Definition revision/SHA: `11a11b9`
- UC IDs: `FAC-P0-01..04`

## Test matrix
| ID | Layer | Scenario | Given | When | Expected result | Expected persisted state |
|---|---|---|---|---|---|---|
| T-01 | Engine + ControlApi | `BE-08` + `AR-04` + `AR-05` | Valid CRM/HRM/Inventory manifests | Enqueue & run worker | Validators emitted, architecture gate passes, ZIP SHA-256 recorded | Job `Succeeded` |
| T-02 | Clean-room E2E (`C-06`) | Extracted ZIP | Fresh directory + isolated PostgreSQL | `dotnet test` + `pnpm build` + Playwright | CRUD, auth (`401`/`403`), and DB constraints pass | Isolated DB rows |
| T-03 | Studio (`V-04`, `V-05`) | Graph & source preview | Pinned revision | Click node | Opens exact source span | Unchanged |

## RED proof
- `v04-v05-ui.test.mjs` and clean-room HRM/Inventory acceptance currently fail/block where rule examples or bindings are missing.

## GREEN proof
- `bash scripts/verify.sh` + clean-room `R0–R5` matrix pass for CRM, HRM, and Inventory.
