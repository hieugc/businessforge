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

## Task 0.1: implementation committed; verification pending

- Finding: `BusinessForge.Build.proj` defaulted Configuration to Debug and `scripts/verify.sh` called FullBuild without overriding it. The previous CI run's .NET test suite was Release, but the platform FullBuild was Debug.
- RED evidence: test-only commit `7acd3a2a1c2eb944bbf588fbd0a1089e85f22776`, Actions run `44805253759` failed exactly at `BuildConfigurationTests.test_full_build_defaults_to_release`; assertion showed the source still contained Debug.
- GREEN change: set the MSBuild default to Release and pass `-p:Configuration=Release` explicitly from `scripts/verify.sh`.
- Implementation commit: `af40bbab7736a85ce359452668fd1c14c2db176c`.
- CI run [44805506064](https://github.com/hieugc/businessforge/actions/runs/44805506064) exposed the next integration mismatch: Release build completed, but `tests/api_smoke.py` still invoked `dotnet run --no-build` with Debug defaults, so it failed to find `bin/Debug/net10.0/BusinessForge.ControlApi`.
- Ruling: the first implementation commit accidentally used the pre-test Git tree as its base, which dropped the new BuildConfigurationTests class. Restore the regression test and always build Git trees from the current main tree SHA. Cost if wrong: a CI run can omit a test that was intended to guard the change; verify changed filenames and commit diff before every ref update.
- Test authoring correction: the first regression-test draft had invalid Python quoting. Replaced it with quote-safe assertions for Release present/Debug absent before interpreting the behavior-level RED.
- RED evidence: test-only commit `6e87da181bb48abc26de83c7681ea97fc1219191`, Actions run `44806200434` failed exactly because `tests/api_smoke.py` did not contain the Release configuration argument.
- GREEN change: API smoke now starts the prebuilt Control API with `dotnet run --configuration Release --no-build`.
- Implementation commit: pending creation below. Do not start B-03 until the full Actions run passes.

## Product task ledger

No product task has started. Registry remains 83 total / 17 DONE / 66 TODO / 0 IN_PROGRESS / 0 BLOCKED.
