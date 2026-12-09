# Studio tests

Keep each `*.test.mjs` one directory below this index. Put feature-specific
helpers/data beside their owner; use canonical manifests by reference rather than
copying them. Browser flows belong to `tests/E2E/` at repo root. No package or
new test framework is needed.

| Group | Boundary |
| --- | --- |
| auth | Session and shared HTTP contracts |
| projects | Workspace catalog, conflict and refresh |
| workbench | Model edits, rules, permissions, API-validation and draft guards |
| graph | Projections of manifests, impact and source pinning |
| generation | Jobs, artifacts, polling and evidence |
| guide | Guide validation and local import |
| shared-ui | Tokens and primitive behavior |
| generated-app | Scaffold templates, routing, typed client and mock integration |
| code-index | TypeScript source indexing |

## Naming

- Folder = owner or feature under test; cross-cutting contracts and helpers
  follow their actual ownership, not the page from which they were discovered.
- File = behavior surface or module, such as `auth/session-api.test.mjs`
  or `workbench/model-draft.test.mjs`. A focused browser smoke belongs to
  `tests/E2E/`, not the Node suite.
- Case = observable result and condition, e.g. “duplicate slug returns 409
  and preserves the draft”. Include an ST/UIX/acceptance ID when one exists,
  but never use just the ID or a generic “success” label.

From repo root:

~~~bash
bash scripts/quality/studio-tests.sh workbench,graph
bash scripts/quality/studio-tests.sh --list studio-model
bash scripts/quality/studio-tests.sh all
~~~

`studio-model` selects auth, workbench, graph and generation (a draft
can enqueue after save); `studio-generation` selects auth and generation.
Overlapping groups run once. Unknown/empty groups and misplaced test files
fail explicitly. `verify-studio-scope.sh` reuses that runner and adds
build/lint plus the optional browser fixture. Full verification runs the
Studio suite once and still runs MCP checks separately.
