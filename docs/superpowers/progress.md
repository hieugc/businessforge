# SDD ledger — plan: docs/superpowers/plans/2026-11-21-businessforge-application-factory.md

## Execution environment and rulings

- Execution method: inline Superpowers plan execution; no subagent dispatch tool is available.
- Workspace constraint: user and repository explicitly require a single `main` branch and no PRs. No local shell/worktree tool is available in this session. Use GitHub Git Data API for atomic, fast-forward-only commits and the repository's MacBook M3 self-hosted Actions runner for command execution.
- Ruling: execute directly on `main` rather than create a worktree/branch — explicit project-owner branch policy overrides Superpowers' default isolated branch workflow. Cost if wrong: a bad commit reaches shared main; mitigate with one-task commits, expected-SHA updates and CI before the next task.
- Verification constraint: commands cannot be run interactively in this session; each task must be verified by a fresh GitHub Actions run against the exact commit SHA. A task is not DONE until that evidence exists.

## Task 0: complete

- Commit: `eb3298298d6526db77adcb8c5d3f4ced5e1ee4fa`
- Change: replaced stale hard-coded product-task count 69 with dynamic consistency checks; added design/spec/plan and current Superpowers workflow entrypoint.
- Verification: [Actions run 44804709753](https://github.com/hieugc/businessforge/actions/runs/44804709753) — success.
- Evidence: 29/29 Python; 99/99 .NET Release tests, 0 skipped; dependency audit passed (22 direct decisions, 4 resolved NuGet and 69 npm licenses); FullBuild succeeded with 0 errors; Studio production build passed; schema smoke 9/9; relationship smoke 15/15; API smoke passed.
- Existing warnings observed: NU1510 Microsoft.Extensions.Identity.Core; nullable diagnostics in BootstrapSeeder, TokenService, FileUserPasswordStore, ControlApi Program and test configuration; Node punycode deprecation; GitHub actions Node 20 deprecation. These are recorded for later targeted cleanup, not silently suppressed.

## Task 0.1: complete

- Finding: `BusinessForge.Build.proj` defaulted Configuration to Debug and `scripts/verify.sh` called FullBuild without overriding it.
- RED evidence: test-only commit `6e87da181bb48abc26de83c7681ea97fc1219191`, Actions run `44806200434` failed because API smoke did not select Release.
- GREEN commits: `af40bbab7736a85ce359452668fd1c14c2db176c` changed the MSBuild default and verification invocation; `c90b4711c069fb00c888254476002328d8d33d8f` aligned API smoke to Release.
- Verification: [Actions run 44806505434](https://github.com/hieugc/businessforge/actions/runs/44806505434) — success; 30 Python tests, 99/99 .NET Release tests, dependency audit, Release FullBuild (0 errors), Studio production build, schema 9/9, relationship 15/15 and API smoke.
- Process correction: all Git trees are now built from the tree SHA of the current main commit; verify changed paths and commit diff before every ref update.

## B-03: implementation pushed; verification pending

- Registry status: `IN_PROGRESS`; dependency B-02 is DONE.
- Test-first commit: `0d811eeae6aae750bf988afa34aed87ed621ce2b` adds the five-representation smoke, verify registration and bootstrap assertion.
- Implementation commits: `ffa4faf095781fcd3e94d70aef0bebebc7358c51`, `52117261c2fde7fb0d81352166ab1fee78e680e9`, `c6b9d9d1b78842ac3d97d099db1fda096c9cd3e4`, `81d4bf4f20193d5dd6aaf9e7f536a91471e77a29`.
- Scope: legacy values compatibility; structured id/wireValue/label; enum serialization attributes and label lookup; constants; record struct; class wrapper; lookup catalog with required/unique key and required string label validation; lookup-to-entity relationship storage-type matching.
- Tests added: five-kind generated C# and TypeScript compile, old JSON wire value after label change, duplicate wire rejection, lookup key invariant and relationship mapping.
- Verification status: Actions runs `44808435892`, `44809981789`, `44810203101`, `44810629881` and `44810884431` are queued. The self-hosted MacBook M3 runner has not accepted a job; no RED/GREEN result is claimed. A standalone TypeScript type-shape check passed, but it is not a substitute for generated-output verification.
- Next: restore the self-hosted runner, run `bash scripts/verify.sh`, fix every failure and obtain a successful run for the latest source SHA. Do not start B-04 until B-03 is verified.

## Product task ledger

B-03 is the only active product task. Registry: 83 total / 17 DONE / 65 TODO / 1 IN_PROGRESS / 0 BLOCKED.
