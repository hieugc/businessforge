# Backend Technical Specification — BF-THEME-01

## 1. Runtime and architecture context

.NET Engine and ModelGen templates, not a backend business feature.

## 2. API contract

No HTTP API change; actual backend routes and wire models remain identical.

## 3. Typed interfaces and functions

Typed pure Render uses JsonElement; filesystem I/O stays in CLI/emit caller.

## 4. Actual call graph

CLI → Render → fixed projection paths; generation → Render → GenerationArtifacts.Write → output inventory.

## 5. Data model and database effects

No data, migrations, provider, transactions or database writes.

## 6. Validation, authorization and transaction sequence

Validate finite manifest size, fixed identity/version, duplicate and missing keys, bounded supported CSS values. No external resources.

## 7. Test-first specification

T-T01 deterministic reorder; T-T02 injected or duplicate token rejected; T-T03 snapshots match; T-T04 clean starter includes token CSS.

## 8. Tool plan

`dotnet run --project src/BusinessForge.Engine -c Release -- presentation-tokens --check`; targeted Engine tests and starter fixture.

## 9. Generated/custom ownership

Studio/template snapshots and package token CSS are generated; don't hand-edit them or overwrite Custom.

## 10. Observability and security

Report drift paths only; no credential inputs. Disallow custom property injection or URLs.

## 11. Non-goals and unresolved questions

No new profile/job metadata field in this slice. Receipt/inventory only tie CSS to output; per-job theme pinning and new theme versions are separate work.
