# Independent Test Specification — BF-FACTORY-PIPELINE-01

| Test ID | Layer | Given | When | Expected Result | Command |
|---|---|---|---|---|---|
| PIP-T01 | Generator | Rule in manifest (`BE-08`) | `ApplicationGenerator.Generate` | Validator emitted & rejects invalid DTO | `dotnet test tests/BusinessForge.Engine.Tests` |
| PIP-T02 | Worker | Source with Domain → Infra ref (`AR-04`) | `ApplicationStarterGenerationExecutor` | Stage 12 `Failed`, ZIP blocked | `dotnet test tests/BusinessForge.ControlApi.Tests` |
| PIP-T03 | Worker | Same pinned input generated twice | Compare normalized inventories | Identical SHA-256 across runs | `dotnet test tests/BusinessForge.Engine.Tests` |
