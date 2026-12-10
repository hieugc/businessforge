# PostgreSQL and EF Core

Authority: [runtime blueprint](../architecture/engine-blueprint.md), [workspace authentication](../contracts/workspace-authentication.md), [backend generation](../contracts/backend-generation.md) and [security](../operations/security.md).

- Place EF Core/Npgsql persistence in the owning Infrastructure adapter or generated-app template. Review workspace scope, keys, FKs, uniqueness, nullability, and transaction/revision semantics with every schema or query change.
- Keep queries bounded and projected; compare query counts or safe query plans against representative data before recommending indexes. Use a disposable PostgreSQL fixture for migrations and concurrent writers.
- Generate and review migration SQL separately, including lock/rollback risks. Do not alter dev or production data as a side effect of checks. Supabase references are generic PostgreSQL guidance here, not approval to add Supabase services/extensions or another database.
