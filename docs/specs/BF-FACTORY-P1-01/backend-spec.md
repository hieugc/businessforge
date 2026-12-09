# Backend Technical Specification — BF-FACTORY-P1-01

1. **Flow 1.1+ Runtime**: Support callable execution during simulation, true concurrent parallel-branch execution with deterministic join, bounded loops, subflow invocation, typed data mapping, and structured error/compensation handlers.
2. **Generation Observability**: Persist structured `JobStageLog` and `ExecutionTraceStep` records keyed by `(jobId, attemptNumber, stageId, commitSha)` and expose via scoped GET endpoint.
3. **GitHub App & Durable Lease**: Upgrade `InstallationConnectionService` (GitHub App JWT + installation token exchange), `GenerationLeaseService` (PostgreSQL advisory/row lease replacing in-memory/file-only lock), `RemoteReceiptVerifier`, and `MainPublisher` atomic fast-forward push + retry audit.
