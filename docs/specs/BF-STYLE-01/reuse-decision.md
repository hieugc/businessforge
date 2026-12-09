# Reuse Decision — BF-STYLE-01

Decision: EXTEND

## Search evidence

| Search | Tool | Finding |
| --- | --- | --- |
| Style | git grep and local SDK help | .editorconfig, SDK 10.0.404, dotnet format style --help |
| Existing gate | git grep | architecture-check.sh, FastGateRunner, outgoing snapshot in pre-push |
| Hooks | inspect repo | eslint-plugin-react-hooks already locked; no new package needed for exhaustive-deps |
| DevOps | inspect repo | DevOpsChecks and bash -n already exist; no dedicated ShellCheck/actionlint wired |

## Decision rationale

Use EXTEND: reuse Roslyn via pinned SDK and existing dispatch. Reject custom C# style parser, duplicate quality wrapper and whole-repo formatting. Review CLI-versus-compiler diagnostic coverage before promising naming enforcement. No additional dependency for Phase 1.

## If creating a reusable tool/template

No new template or package. Reuse the current exact snapshot, .editorconfig and focused fixtures. Any later shell/workflow linters must use reviewed version/license and no implicit downloads.
