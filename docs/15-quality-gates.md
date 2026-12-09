# BusinessForge quality gates

Setup for a checkout:

    bash scripts/init.sh
    bash scripts/install-git-hooks.sh

The installer changes only this checkout’s Git configuration. It refuses to
replace a custom core.hooksPath or existing pre-commit/pre-push hook. To
disable these repo hooks, if they are still the configured path:

    git config --local --get core.hooksPath
    git config --local --unset core.hooksPath

## What runs

| When | Checks |
|---|---|
| Before commit | Staged whitespace (Git), Python, JSON, YAML, shell and XML syntax. The gate reads staged Git blobs, so fixing only an unstaged buffer does not pass. |
| Before push | For each distinct outgoing branch commit, parse that tree and run Release verification from a throwaway archive of that **commit**, not from the editor or an uncommitted checkout. The archive installs both lockfiles; the verifier runs ESLint, build/architecture/contract checks and the extended EF/generator/PostgreSQL smoke tests. The hook rejects deleting or rewinding main. Tag-only pushes and deletion of other branches do not run the Release suite. |
| GitHub Actions | Reruns fast checks and ESLint from the event revision, then continues the existing .NET and Mac Release verification. Git has already accepted the push by then; this is not branch protection. |

Run checks manually:

    python3 scripts/quality/fast.py --staged
    python3 scripts/quality/fast.py --tree HEAD
    bash scripts/quality/frontend-lint.sh
    bash scripts/verify.sh

Prerequisites: the pinned .NET SDK and template (scripts/init.sh), Node 22
(version 22.13 or later for ESLint 10), npm, Python 3, Bash and Ruby/Psych
for the YAML parser. The full pre-push gate also uses Docker for the
disposable PostgreSQL tests. Existing macOS nvm or Homebrew Node 22 can be
detected without changing the machine-wide Node version.

## Coverage and ownership

- EditorConfig supplies shared editor settings; no repository-wide reformat is
  performed. ESLint checks non-generated Studio TypeScript and rules of hooks
  before TypeScript and .NET Release compilation. C# compilation uses the
  existing SDK analyzers. Python, YAML and shell checks are syntax-level, not
  full Ruff/yamllint/ShellCheck policy. This gate is not a secret scanner or
  a vulnerability scanner.
- Tooling is locked in quality/frontend instead of Studio's app lockfile.
  The generator does not ship ESLint, @typescript-eslint/parser or the React
  Hooks plugin in generated applications. scripts/audit_dependencies.py
  audits both npm workspaces. See the
  [dependency decisions](../config/dependency-policy.json) for exact versions
  and development-only, package/version-specific license exceptions.
- Shell and Python orchestrate checks; they do not replace the compiler,
  ESLint or Git's own whitespace checker.

Upstream references: [Git hooks](https://git-scm.com/docs/githooks),
[ESLint configuration](https://eslint.org/docs/latest/use/configure/configuration-files),
[typescript-eslint](https://typescript-eslint.io/getting-started/),
and the [React Hooks plugin](https://github.com/facebook/react/tree/main/packages/eslint-plugin-react-hooks).
