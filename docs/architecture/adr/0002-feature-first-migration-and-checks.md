# ADR 0002: Organize the active code by layer, then guard it

Status: implemented locally. No production deployment or schema migration is part of this change.

This is BusinessForge's five-step adaptation of [Lauren Tan’s trust pyramid](https://poteto.fyi/en/prompts/).
We split runtime verification out of the automated-check tier so local acceptance has a separate gate.

1. **Codebase.** Keep domain profile rules in Domain, project contracts in
   Application, filesystem persistence in Infrastructure, and HTTP routes in
   ControlApi/Endpoints. ModelGen is organized by parsing, binding, IR,
   emitters and validation. Studio owns its executable and separates app,
   features and shared API contracts. A single solution and a single Studio
   entry point are active.
2. **Static checks.** Keep the C# reference allowlist, Studio feature-import
   allowlist, registered HTTP route contract, and declared active entry points
   in architecture tests. Compile .NET and run TypeScript strict checking.
   A new dependency edge requires an explicit test/rule change.
3. **Runtime verification.** Run Release verification (including the
   extended PostgreSQL, migration and deterministic-generation tests) and
   an authenticated Studio generation download against disposable PostgreSQL.
4. **Prose.** Record exceptions and commands here; prefer an executable guard
   over a new instruction. Historical ADR 0001 describes the prior scaffold.
5. **Human review.** A maintainer reviews changes to authorization, database
   schemas, public contracts, dependency boundaries, and any publication.
   Passing a build is not approval to deploy or push.

The old ModelGen and Studio project paths are intentionally not aliases.
After updating, run pnpm install --frozen-lockfile --ignore-scripts in src/BusinessForge.Studio (or bootstrap via
scripts/init.sh). Restart a running development Studio from the new path.
This change does not add CRUD, migrate operational data or duplicate apps.
