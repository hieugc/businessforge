# Testing and evidence

Authority: [quality gates](../operations/quality-gates.md), [testing contracts](../contracts/execution-testing.md), [factory acceptance](../specs/factory-acceptance.md), and [skill evaluation](skill-evaluation.md).

Write RED against observable acceptance before changing implementation; startup failure is not RED. Use scoped Release xUnit checks with a nonzero filter, Studio test groups (`bash scripts/quality/studio-tests.sh --list <group>`), and focused browser cases. Check a real browser for focus, close/Escape, theme, and interaction; a mocked fixture is UI evidence, not PostgreSQL or API evidence. Capture SHA or dirty-worktree status, commands, case counts/workspace scope, artifact evidence, and NotRun separately. Do not run the full suite on every edit.
