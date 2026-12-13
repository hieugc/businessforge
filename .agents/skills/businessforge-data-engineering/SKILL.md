---
name: businessforge-data-engineering
description: Use when working on BusinessForge PostgreSQL, EF Core/Npgsql schema, relationships, indexes, migrations, query shape, isolation, transactions, or concurrency.
---

# businessforge-data-engineering

Start from the [engineering router](../../../docs/engineering-guidelines/README.md), [repository instructions](../../../AGENTS.md) and [pipeline skill](../businessforge-pipeline/SKILL.md). Read [the owning guideline](../../../docs/engineering-guidelines/database-guidelines.md) before implementation. Repository gates and explicit user scope override examples.

## Workflow

Trace the SQL owner and verify server/provider versions. Capture expected cardinality, workspace/resource fences and concurrency invariants. Review constraints and migration SQL on a disposable fixture. Use optimizing-ef-core-queries or generic PostgreSQL guidance from Supabase when appropriate.

Keep queries projected and bounded. Choose an explicit transaction boundary and preserve job/revision idempotency where relevant. Review generated EF migration SQL separately; never apply destructive migrations as a side effect.

## Checklist and example

- Confirm scope, acceptance IDs and candidate.
- Record owning files, existing contract and reuse choice.
- Example: For a new scoped relation, test correct ownership, FK enforcement and a stale concurrent update in an isolated database. Use read-only plan evidence before proposing an index.

## Avoid

Do not add Supabase infrastructure, relax workspace filters, run destructive migrations or require a live database for a unit-only task.

## Verify

Show schema/SQL and fixture case IDs, normalized query evidence where relevant, rollback/locking implications and both favorable and denied workspace outcomes.
