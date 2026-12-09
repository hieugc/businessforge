# Task Contract — BF-FACTORY-PIPELINE-01

Status: DRAFT
- **Existing (`WIRED`/`PARTIAL`)**: `GenerationEndpoints.cs`, `GenerationWorker.cs`, `ApplicationStarterGenerationExecutor.cs`, `ApplicationGenerator.cs`, `GenerationPlanCompiler.cs`, `GenerationOrchestrator` (`ExecutionGraph.cs`).
- **Missing Gaps**: Wire `BE-08` (`ValidatorEmitter.cs`) and `AR-04` (`BusinessForge.ArchitectureAnalyzer`) directly into the live `ApplicationStarterGenerationExecutor` packaging path; expose structured per-stage status (`JobStageTrace`) in `GET /api/generation-jobs/{jobId}` so Studio shows each stage rather than a single spinner.
