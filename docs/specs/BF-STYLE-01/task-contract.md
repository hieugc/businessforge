# Task Contract — BF-STYLE-01

## 1. Metadata

- Title: Shared style gate and consolidation
- Kind: devops; full seven-artifact review bundle
- Owner: Dot for phase 1 C# only
- Source task: proposed BF-STYLE-01, not in tasks/tasks.json
- Baseline: local repository at 9eb1393 plus existing uncommitted Studio boundary checks; review the exact candidate before approval.
- Approval: Hiếu selected “Duyệt pha 1 C#” (Sentinel_7717fd921964819198b33999e260e64c).

Status: APPROVED

## 2. Business outcome

Agents receive the same actionable diagnostic for the same C# candidate regardless of editor. Existing business behavior, schema, generated output and check profiles remain unchanged.

## 3. Actors and permissions

Maintainers approve scope and exceptions; agents run check-only commands and fix their own files. No command edits source, publishes, or changes Git configuration. CI does not approve a spec.

## 4. Use cases and business rules

| UC | Trigger | Result | Rule |
| --- | --- | --- | --- |
| UC-STYLE-01 | Changed handwritten C# | SDK style checks selected files and reports path/rule | R-S01 |
| UC-STYLE-02 | Changed Studio TS/TSX | Existing lint reports hook and import issues | R-S02 |
| UC-STYLE-03 | Changed shell/workflow | Existing syntax/graph checks remain; qualify semantic linters separately | R-S03 |
| UC-STYLE-04 | Shared checkout with dirty unstaged files | Push validation uses only archived outgoing content | R-S04 |

## 5. Invariants and data effects

No data effects, migrations, business IDs or network calls. The same immutable candidate plus pinned SDK gives the same result. Exclude managed generated output by known ownership, not arbitrary agent-provided bypass.

## 6. Error and edge cases

| Case | Expected |
| --- | --- |
| Violation | Nonzero and actionable file/rule |
| Missing SDK or point of comparison | Explicit failure or documented, bounded safe fallback; never silently pass |
| Docs-only | No style checks outside existing docs/syntax routing |
| New/renamed/deleted C# | Check existing destinations; ignore deletions only |
| Dirty worktree | No unstaged contents included in outgoing check |

## 7. Scope and non-goals

Phase 1: .editorconfig and targeted C# style check via existing quality dispatch. Phase 2: Studio hooks and DevOps lint, independently reviewed. No full-repo reformat, app refactor, UI changes, new MCP, new database, push, or changes to GitHub protection.

## 8. Independent acceptance criteria

| AC | Then | Test |
| --- | --- | --- |
| AC-01 | Wrong namespace style/using placement fails; no source gets rewritten | T-01/T-02 |
| AC-02 | Style check ignores unrelated dirty/generated source | T-03/T-04 |
| AC-03 | Missing scope/tool fails safely | T-05 |
| AC-04 | Local and CI use one command and docs/profile separation holds | T-06/T-07 |

## 9. Approved assumptions and open questions

Phase 1 checks IDE0161 (file-scoped namespaces) and IDE0065 (using directives outside namespaces) on changed owned source only. Naming, sorting, TS/DevOps expansion and entrypoint retirement are deferred.

## 10. Traceability

UC-STYLE-01 → R-S01 → SDK diagnostic → quality dispatcher → T-01/T-02. UC-STYLE-04 → R-S04 → existing archive → T-04. UI/API/DB effects: none.
