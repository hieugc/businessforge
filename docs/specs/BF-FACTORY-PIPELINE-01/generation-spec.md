# 24-Stage Pipeline Specification — BF-FACTORY-PIPELINE-01

```mermaid
flowchart LR
    S1["1.SchemaValidate"] --> S2["2.BusinessIR"] --> S3["3.ArchProfile"] --> S4["4.GenPlan"]
    S4 --> S5["5.DepResolve"] --> S6["6.DBGen"] --> S7["7.BEGen+BE08"] --> S8["8.OpenAPI"]
    S8 --> S9["9.FEGen+FE04"] --> S10["10.TestGen"] --> S11["11.Build+Lint"] --> S12["12.ArchGate(AR04)"]
    S12 --> S13["13.Security+Policy"] --> S14["14.Int+E2ETests"] --> S15["15.PackageZIP"] --> S16["16.CleanRoom+Accept"]
```

| Stage Group | Callee (`src/BusinessForge.*`) | Input Artifact | Output Artifact + SHA | Error / Retry Policy |
|---|---|---|---|---|
| 1–4 Compile | `ManifestCompiler.cs`, `BusinessIrCompiler.cs`, `GenerationPlanCompiler.cs` | Pinned DB `ProjectRevision` | `generation-plan.json` | Deterministic fail on invalid IR; no retry |
| 5–10 Emit | `ApplicationGenerator.cs`, `ValidatorEmitter.cs`, `EfModelEmitter.cs`, `FrontendGeneration.cs` | `generation-plan.json` + seed digest | Emitted `.NET` + `React` source + `source-inventory.json` | Atomic staging dir; abort on collision |
| 11–14 Verify | `TestProfileRunner.cs`, `ArchitectureConformanceValidator.cs`, `DependencyAuditor.cs` | Emitted source | `release-build.json`, `architecture-report.json`, `test-report.json` | Block ZIP if `failed > 0` or `passed == 0` |
| 15–16 Deliver | `ApplicationStarterGenerationExecutor.cs`, `MainPublisher.cs` | Verified staging dir | `generated-source.zip` + `generation-result.json` | Durable lease required for publish |
