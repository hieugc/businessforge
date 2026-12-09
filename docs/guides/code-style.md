# Shared code style and architecture checks

Codex, Antigravity and Dot use this guide, [AGENTS.md](../../AGENTS.md), and
[.editorconfig](../../.editorconfig) in the same checkout. Follow the nearest
valid implementation in the same feature. Do not reformat unrelated code
or take old code that violates the architecture as a template.

| Area | Write code this way |
| --- | --- |
| C# | Follow four-space indentation, file-scoped namespaces for new production files, PascalCase public symbols and camelCase locals. Use typed results, await asynchronous I/O, pass cancellation through async boundaries, and reuse existing ports. |
| Backend | Keep HTTP, status mapping and composition in Control API; use-case ports in Application; invariants in Domain or the canonical business definition; EF and external effects in Infrastructure. Do not call EF from endpoint files. |
| React/TypeScript | Follow two-space indentation and existing feature-first folders. Components use PascalCase and hooks use `use…`; reuse shared transport, types and UI. Keep loading, empty, error and success separate. `shared/` must not import a feature or app entrypoint. |
| Generation | Modify the manifest, approved template or emitter. Do not hand-edit generated output or replace handwritten Custom files. Keep fixed source fragments in templates/constants and template arguments typed. |
| Scripts/DevOps | Keep shell entrypoints thin, quote paths, pass arguments without `eval`, reuse the .NET Engine, and fail on check errors. Workflow checks do not run deploy commands. |

## Start each change

In the task's architecture spec, name the owning project and feature folder,
the existing code you will reuse, which direction each new reference goes,
what source is generated, which files can change, and which checks cover
that boundary. Define the real typed interface and test the contract before
implementation where a new boundary is needed. Document only non-obvious
constraints and keep handwritten files within the reviewed size policy.

## What actually blocks a change

| Check | Automatically verified | Still needs task review |
| --- | --- | --- |
| Backend | Release-evaluated project edges, required paths, and Roslyn's direct EF use rule for API endpoints. | Correct feature folder, authorization, transactions, and invariants. |
| Studio | ESLint/React Hooks; shared code cannot import feature or app modules. Use the relevant Studio build/test profile for types and behavior. | Component quality, exact layout/tokens and whether reuse is appropriate. |
| Generator | Ownership/inventory and Release checks on verified starter generation. | Behavior of the generated application against the approved business contract. |
| DevOps | Bash syntax, literal script paths, GitHub job graph and local MSBuild target dependencies. | Dynamic command semantics, PowerShell runtime and release safety. |
| Shared | Editor settings, whitespace and handwritten source size. | Readability and architecture decisions that need judgment. |

Use `bash scripts/quality/architecture-check.sh backend` or `devops`,
`bash scripts/quality/frontend-lint.sh`, and the relevant feature tests.
[Quality gates](../operations/quality-gates.md) explains when each runs.

## Changed-file C# style gate

See [BF-STYLE-01](../specs/BF-STYLE-01/README.md) for
the task contract, candidate scope, tool contract, and negative tests.
Editor preferences are not a mandatory formatter; Git whitespace checks
do not enforce naming, namespace style, or ordering.

Run `bash scripts/quality/architecture-check.sh style -- PATH.cs` with explicit
paths, or `style --diff BASE HEAD` from the checkout of HEAD. Pre-push uses
the outgoing archive; CI uses its checked-out revision. Both check IDE0161
and IDE0065 only. A new ref with no base checks the candidate files; manual
CI compares HEAD with its first parent when available. Compiler-owned output
and detached integration fixtures are out of scope.
