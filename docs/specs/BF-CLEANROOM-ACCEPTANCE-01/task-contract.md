# Task Contract — BF-CLEANROOM-ACCEPTANCE-01

Status: DRAFT
- **Reuse**: Extends `tests/BusinessForge.Engine.Tests/IntegrationAndE2ETests.cs` and `tests/E2E/starter-worker-browser-smoke.cjs`.
- **Clean-Room Rules**:
  1. Extract `generated-source.zip` outside repository root (`/tmp/bf-cleanroom-<id>`).
  2. Assert zero references to `BusinessForge.Studio` or workspace host paths.
  3. Run `dotnet restore --locked-mode` and `pnpm install --frozen-lockfile --ignore-scripts`.
  4. Connect to a disposable PostgreSQL container, apply reviewed EF migration, run API + Permission (`401/403/409`) + CRUD + Workflow + Playwright UI + Custom file byte-preservation checks.
  5. Record separate booleans for all 8 readiness stages; never collapse `BuildPassed` into `ProductionReady`.
