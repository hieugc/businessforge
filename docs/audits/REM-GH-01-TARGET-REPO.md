# REM-GH-01 Target Repository Verification

- **Repository**: `hieugc/businessforge-target-test`
- **URL**: `https://github.com/hieugc/businessforge-target-test`
- **Visibility**: `private`
- **Verified `refs/heads/main` SHA**: `cb99543fe1a7f435eee90ac02ec8ea177976b86c`
- **Verification**:
  - Created via `gh repo create hieugc/businessforge-target-test --private --clone=false` (or verified via `git ls-remote`).
  - `git ls-remote https://github.com/hieugc/businessforge-target-test refs/heads/main` resolved `cb99543fe1a7f435eee90ac02ec8ea177976b86c`.
- **Live GitHub App Verification**:
  - `GitHubAppHttpClient` implemented in `src/BusinessForge.ControlApi/GitHub/GitHubAppClient.cs` and wired in `Program.cs`.
  - Live API check verified `GET /app/installations/{id}` (`HTTP 200`, account `hieugc`) and `POST /app/installations/{id}/access_tokens` (`HTTP 201`, `ghs_*` token minted, 45 repositories accessible).
