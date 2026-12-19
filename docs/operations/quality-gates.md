# BusinessForge quality gates

The fast Git gate rejects Python source instead of counting it as validated.

Setup for a checkout:

    bash scripts/init.sh
    bash scripts/bootstrap/install-git-hooks.sh

The installer changes only this checkout’s Git configuration. It refuses to
replace a custom core.hooksPath or existing pre-commit/pre-push hook. To
disable these repo hooks, if they are still the configured path:

    git config --local --get core.hooksPath
    git config --local --unset core.hooksPath

## What runs

| When | Checks |
|---|---|
| Before commit | Staged whitespace (Git), JSON, YAML, shell and XML syntax. The gate reads staged Git blobs, so fixing only an unstaged buffer does not pass. |
| Before push | Check the exact outgoing commit tree, print a test-case plan from its diff against the exact remote SHA, then verify only the known relevant profile from a fresh archive. Mixed, shared or unknown changes use full verification. Rewinding or deleting main is rejected. |
| GitHub Actions | Reruns fast checks and ESLint from the event revision, then continues the existing .NET and Mac Release verification. Git has already accepted the push by then; this is not branch protection. |

Run checks manually:

    dotnet run --project src/BusinessForge.Engine/BusinessForge.Engine.csproj -c Release -- fast --staged
    dotnet run --project src/BusinessForge.Engine/BusinessForge.Engine.csproj -c Release -- fast --tree HEAD
    bash scripts/quality/frontend-lint.sh
    bash scripts/verify.sh

Prerequisites: the pinned .NET SDK and template (scripts/init.sh), Node 22
(version 22.13 or later for ESLint 10), pnpm, Bash and Ruby/Psych
for the YAML parser. The full pre-push gate also uses Docker for the
disposable PostgreSQL tests. Existing macOS nvm or Homebrew Node 22 can be
detected without changing the machine-wide Node version.

## Coverage and ownership

- EditorConfig supplies shared editor settings; no repository-wide reformat is
  performed. ESLint checks non-generated Studio TypeScript and rules of hooks
  before TypeScript and .NET Release compilation. C# compilation uses the
  existing SDK analyzers. YAML and shell checks are not full yamllint/ShellCheck policy. This gate is not a secret scanner or
  a vulnerability scanner.
- Tooling is locked in quality/frontend instead of Studio's app lockfile.
  The generator does not ship ESLint, @typescript-eslint/parser or the React
  Hooks plugin in generated applications. The Engine's `audit-dependencies` command
  audits both always-on frontend workspaces installed by pnpm. See the
  [dependency decisions](../../config/dependencies/dependency-policy.json) for exact versions
  and development-only, package/version-specific license exceptions.
- Bash delegates orchestration to the .NET Engine; they do not replace the compiler,
  ESLint or Git's own whitespace checker.

Upstream references: [Git hooks](https://git-scm.com/docs/githooks),
[ESLint configuration](https://eslint.org/docs/latest/use/configure/configuration-files),
[typescript-eslint](https://typescript-eslint.io/getting-started/),
and the [React Hooks plugin](https://github.com/facebook/react/tree/main/packages/eslint-plugin-react-hooks).

## Source size and architecture review

Pre-commit checks the staged index; pre-push and CI check the exact commit;
`scripts/verify.sh` checks the current workspace. The limit is **400 physical
code lines** in a handwritten source file, excluding blank lines and comments.
A line with both code and a comment counts; required multiline literals and
here-document payloads count as code. These rules do not count Markdown as source.

For a cohesive feature that cannot be reasonably split, add a reviewed exact
path, reason and ceiling of **401–420** to `docs/architecture/rules/source-size.json`.
Existing oversized files are temporarily pinned by byte digest: they pass
only unchanged. On touching one, split it by responsibility or bring it
under the normal ceiling; do not refresh its legacy hash. Only the listed,
marked generator-owned outputs are exempt; handwritten generator templates
still count.

Before changing code, map layer/feature ownership and the intended call chain,
then run `bash scripts/quality/architecture-check.sh backend`. Comment the
reason for non-obvious contracts, boundary checks or generated output; do not
pad short files with comments or narrate routine statements. Prefer typed
constants for shared tokens and versioned templates for longer emitter
fragments. Reuse the pinned SDK and checked package references/lockfiles for
DLLs rather than copying loose binaries; re-run dependency and Release gates
when a library version changes.

## Fast CI for known feature-only changes

Lint and the stable verification job still run on every matching workflow
event. Pushes to `main` and manually dispatched verification always run the
complete gate. A pull request or a push to `work/**` can select a shorter run
when every changed file belongs to supported Studio groups:

| Changed feature | Checks |
| --- | --- |
| Business Definition / Entity Designer | Studio build; draft, session and generation API tests |
| Generation Explorer | Studio build; session and generation API tests |

The selector compares the PR base to the tested merge SHA, or uses the
cumulative branch diff from its merge base with main. Shared
code, manifests, generated output, dependencies, tooling, unknown paths,
missing history, and empty diffs select full verification. Renames are
treated as removal plus addition, so moves out of shared code cannot silently
narrow the run. Browser smoke runs for the model scope when
`BF_SMOKE_PLAYWRIGHT_MODULE` points to a local Playwright installation; CI
does not claim browser coverage when this optional tool is absent.

For fast local feedback:

```bash
bash scripts/quality/frontend-lint.sh
bash scripts/quality/studio-tests.sh workbench,graph  # Node tests only
bash scripts/quality/verify-studio-scope.sh studio-model
# Or: bash scripts/quality/verify-studio-scope.sh studio-generation
```

## Local pre-push test cases

Preview before pushing: `dotnet run --project src/BusinessForge.Engine/BusinessForge.Engine.csproj -c Release -- local-scope --base <remote-sha> --head <local-sha>`.
The report says which checks run and why. It never consumes commands supplied
by a manifest. The push still verifies the committed archive, not local
edits. Diffs are cumulative over the outgoing push, and renames count as
removal plus addition.

| Files changed | Cases checked before push | Expected |
|---|---|---|
| Docs, specs, task registry only | Architecture and task contracts | Required task contracts remain present; no app or PostgreSQL build |
| CRM Lead contract/template only | OpenAPI parity, typed request fields, HTTP CRUD, workspace isolation, same-ETag race, linked Contacts | Only one edit commits; wrong workspace is rejected; DELETE never detaches Contact |
| Known Studio scope | Build, session and related feature tests | Typecheck and applicable UI/model/API tests pass |
| Local selector or hook only | Changed-path decisions and pre-push fixture tests | Mixed or unknown changes cannot bypass full; failing scope stops push |
| Shared, unknown, new branch, or incomplete diff | Existing complete Release suite | No guessing about coverage |

The GitHub main-branch regression remains full and runs after push.

## Studio architecture lint

`bash scripts/quality/frontend-lint.sh` checks the current TypeScript/TSX
source. The shared layer cannot import app/features, features cannot
import the app shell, cross-feature imports require a reviewed edge in
`docs/architecture/rules/scaffold.json`, and Entity Designer cannot import
session transport. Static and type-only imports, re-exports, literal
dynamic imports and direct require calls are checked. This is a source
boundary check, not a bundle or API authorization check.

The same rule runs in the existing CI lint job, full verifier and
scoped Studio pre-push. The rule fixtures run with the lint command.

## Backend and DevOps checks

Run `bash scripts/quality/architecture-check.sh all` locally, or pass
`backend` or `devops` for focused feedback. The Backend check runs the
Release project-boundary tests and compiles Control API, whose Roslyn
analyzer rejects direct EF `DbContext` use from Endpoint sources
(`BFARC0003`). Composition and persistence are outside that rule.

The DevOps check validates Bash syntax, literal local script references,
GitHub Actions job prerequisites, and local MSBuild target dependencies.
It does not execute deployment commands or evaluate dynamic shell
references; it is not a full workflow or PowerShell linter.

Before push, the existing archived-commit dispatcher adds the DevOps gate
for full or hook/selector changes. The full verifier already runs the
Backend test/build; the focused CRM profile explicitly runs the Backend
gate. CI runs both gates in full mode. Known Studio-only scopes still run
Studio checks only; shared or unknown changes keep full verification.

Use the separate [performance harness](../../quality/performance/README.md) for manual baseline measurements. It is not a required hook or CI job.
