# Evidence-first bug fix

Adapted from [pstack bug-fix](https://github.com/cursor/plugins/blob/main/pstack/skills/poteto-mode/playbooks/bug-fix.md). Follow [bounded autonomous execution](autonomous-run.md) and existing BusinessForge gates.

1. Pin the reported behavior, expected result, environment, exact reproduction and acceptance predicate. Reproduce before patching; capture the actual error, request/response, state and relevant logs. If not reproducible, report NotRun/Blocked rather than claim a fix.
2. Trace the smallest actual call path. Test a falsifiable hypothesis against the observed failure; distinguish root cause from symptoms. Record why the evidence supports the cause.
3. Write or select a regression test that fails for the observed business reason. A build error or unrelated red test is not valid reproduction.
4. Make the smallest change in reserved source. Preserve interfaces and acceptance unless a separately reviewed SPEC change is required.
5. Re-run the exact original reproduction with the same fixture and assertions, then the regression and required scoped checks. UI/API/persistence defects require the real path if that was the reported failure; a mock or a green test elsewhere cannot substitute.
6. Record before/after evidence on the candidate, remove ineffective changes and apply the stop rules. Stop when the predicates pass; no opportunistic cleanup.
