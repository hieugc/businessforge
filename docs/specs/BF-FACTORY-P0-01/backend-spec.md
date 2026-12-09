# Backend Technical Specification — BF-FACTORY-P0-01

1. **`BE-08` (Validator emitter)**: Wire `ValidatedCreateEmitter` / `ValidatedUpdateDeleteEmitter` / `ValidatorEmitter` into live `ApplicationGenerator` so all manifest rules emit `FluentValidation` validators.
2. **`AR-04` (Architecture gate)**: Invoke `BusinessForge.ArchitectureAnalyzer` inside the publication/packaging pipeline and block ZIP export on any boundary violation.
3. **`AR-05` (End-to-end worker)**: Ensure `GenerationWorker` → `ApplicationStarterGenerationExecutor` pins DB revision + seed digest at enqueue, runs `dotnet test` + `pnpm build`, and rejects inconsistent or zero-test receipts.
