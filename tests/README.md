# Verification layout

- `BusinessForge.Engine.Tests`: CLI, generator, architecture, and quality contracts.
- `BusinessForge.ControlApi.Tests`: API, workers, and persistence contracts.
- Studio tests live with Studio under `src/BusinessForge.Studio`.

Use `dotnet test` with a focused `--filter` during implementation.
Run `bash scripts/verify.sh` from the repository root for platform verification.
