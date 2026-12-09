# Acceptance wave for the 41 in-progress tasks

Baseline: `4f6c4c4b022e3961b9c53e95f2f509e837430c1f`. The registry remains
the source of task status. This document records dependency order, actual
increments and what remains. Local PostgreSQL tests use isolated containers;
publication safety tests use disposable local bare Git repositories.

| Track | In-progress IDs reviewed | Evidence and next gate |
| --- | --- | --- |
| IR, data and migrations | B-08, D-01, D-02, D-03, D-04, D-05 | IR/digest and revision-store suites passed. EF and relationship contracts, live constraint and seed tests passed. Added support for actual EF bootstrap and checksum-bound incremental lineage in the approved migrator; exercised initial plus incremental apply, rollback evidence, idempotency and tamper refusal on disposable PG. |
| Backend generation | BE-01, BE-02, BE-03, BE-04, BE-05, BE-06, BE-07 | New JWT + PG owner-scope smoke and previous gated create validation provide BE-06 evidence. Scaffold normalization, broader CRUD/typed handler execution, custom async validators, Stateful workflow parity and regenerated ownership still need work. |
| Architecture and worker | AR-01, AR-02, AR-03, AR-04, AR-05 | Profile and toolchain snapshots are already pinned. Generation options/structured diagnostics, actual per-adapter async cancellation and receipts, evaluated conformance and worker test execution remain. Generated tests do not become Passed when only source builds. |
| Frontend and Studio | FE-01, FE-02, FE-03, FE-04, FE-05, ST-01, ST-02, ST-06, V-03 | Field rename/delete guards, stable references, SVG relation preview, CAS preservation and Viewer restrictions tested in Chromium with API fixtures. Drag/edit graph persistence, semantic server checks, generated CRUD/navigation, real repository binding and source graph remain. |
| Test/inspection | T-01, T-05, T-06 | CLI now checks actual required TRX outcome, including skipped-test rejection. Studio integration/test profiles and full generated acceptance framework remain. T-06 depends on T-02/T-03. |
| Snapshot and publication | G-04, G-05, G-06, G-07 | Ignored target fails before copy; only owned failed checkout cleaned. Verification no longer shares FETCH_HEAD; local Git confirms the preflight-to-push race and lost acknowledgement cases. G-03 and GitHub installation-scoped durable publication still required. |
| CLI | C-01, C-02, C-03 | Preview/apply of checkout with explicit manifest, verified snapshot diff, new-directory apply, Release report and real .NET test profile receipts. Reversing EF/OpenAPI/TS into a manifest and in-place merge are not implemented. |
| Execution | EX-01, EX-02, EX-03, EX-06 | Existing callable registry feeds typed graph bindings. Fixture-only call results can drive If/Switch, with dataflow/dominance and bounded trace tests. Legacy AssignLead graph adapter, live bounded async orchestration and typed custom validator/runtime wiring remain. |

## Reproduce this wave

- `dotnet msbuild BusinessForge.Build.proj -t:CatalogPipeline`
- `python3 tests/Contract/business_flow_contract_smoke.py`
- `python3 tests/Integration/generated_resource_policy_smoke.py`
- `python3 -m unittest tests.Integration.test_snapshot_workspace tests.Integration.test_main_publication`
- `python3 -m unittest tests.Unit.test_businessforge_cli tests.Unit.test_migration_safety`
- `python3 tests/Integration/businessforge_cli_smoke.py`
- See the [migration acceptance](04-generation-msbuild.md) and [Studio editor acceptance](07-visualization.md) for isolated PostgreSQL and browser commands.

## Closed in this wave

The [baseline GitHub Actions #341](https://github.com/hieugc/businessforge/actions/runs/48234810795)
passed all three jobs on `4f6c4c4`. Focused successor evidence was run on the
same workspace before publishing the wave.

| Task | Closure evidence |
| --- | --- |
| B-08 | 13 Business IR contract tests plus the focused revision/callable suite (27 .NET tests); PostgreSQL revision CAS, append-only and workspace isolation. |
| D-01 | Two EF metadata/assembly/byte-repeatability tests; contract generation for independent sample domains. |
| D-02 | 20 relationship contracts and 6 disposable PostgreSQL constraint tests, including FK/delete behavior and uniqueness. |
| D-03 | Real EF 10.0.3 initial, additive nullable column, NoChanges, and destructive review classification; no automatic apply. |
| D-04 | Actual PostgreSQL reference isolation, repeated demo seeding and invalid FK rollback. |
| D-05 | 13 units plus both initial and incremental review, verified backup/restore, approved apply, retry, and tamper refusal on disposable PostgreSQL. |
| BE-06 | Actual JWT, owner scope before count/paging, 404/403/401 and prior Viewer write denial. |
| EX-01 | Callable tests, exact feature/method version binding, typed Flow ports, fixture-only graph integration; no second registry. |

CLI and Flow work not named above remains open as stated in the track table.

## Follow-on increments

- **AR-01:** Canonical generation option snapshots join the existing pinned
  inputs. PostgreSQL/HTTP test evidence is in the [kiến trúc AR-01](14-architecture-engine-blueprint.md).
  An explicit metadata migration is required on deployed Control API databases.
- **AR-02:** Structured diagnostics and typed plan references are verified against
  three canonical sample digest fixtures. The compiler validates the graph;
  generic execution, extra profiles and generated test execution are not claimed.
- **C-01:** Local OpenAPI 3 import can propose scalar entities with provenance
  without running the source. EF and TypeScript files are detected for review;
  full inference is still open.
- **FE-05:** List/detail custom slots survive byte-for-byte regeneration and have
  a tested default fallback. Create/edit slots and FE-03 are still open.
