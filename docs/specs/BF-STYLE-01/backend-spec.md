# Backend Technical Specification — BF-STYLE-01

## 1. Runtime and architecture context

Quality tooling on SDK 10.0.404. Runtime Domain/Application/Infrastructure/API and all Business IR are unchanged. Reuse Quality and current dispatcher; no published runtime contract changes.

## 2. API contract

Not applicable: no HTTP method, route, auth permission, network or response model changes.

## 3. Typed interfaces and functions

See interface-contract.md. Tool inputs are repo-relative handwritten C# paths, candidate root and pinned SDK/config. No new runtime types.

## 4. Actual call graph

Outgoing Git candidate / CI checkout → existing quality command → SDK → rule diagnostic + exit. No workspace staging or formatter edit as part of validation.

## 5. Data model and database effects

No DbContext, entity, schema, migration, DB or business-effect change.

## 6. Validation, authorization and transaction sequence

Resolve exact candidate paths; exclude deleted/non-owned outputs; fail if comparison unavailable according to task contract; invoke check-only SDK argument vector. No auth or transaction to run.

## 7. Test-first specification

T-01–T-05 in test-spec.md. Test representative file-scoped namespace and using-placement diagnostics separately. Require separate proof before enforcing naming (IDE1006 or a reliable compiler diagnostic), since a fixer-only command is not sufficient evidence.

## 8. Tool plan

Discovery: git grep and pinned SDK help. RED/GREEN: focused Engine fixture and check-only SDK command in interface contract. Architecture: bash scripts/quality/architecture-check.sh backend only where scope warrants. Record checkout SHA and diagnostic IDs.

## 9. Generated/custom ownership

Do not rewrite SDK-generated, compiler-owned, generated starter or Custom output. Keep test cases isolated.

## 10. Observability and security

Reports include repo-relative path, rule and status. No source dump, secrets, remote service, data retention or new audit stream.

## 11. Non-goals and unresolved questions

No broad warning-as-error rollout. Determine first enforced IDs and the baseline for legacy style before wiring any failures.
