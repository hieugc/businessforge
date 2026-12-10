# Reuse Decision — BF-SPEC-PILOT-LIB-01

Decision: GENERATE from an approved Library definition and profile if the reviewed binder supports the intended semantics. Draft ADR `ADR-LIB-01`; no implementation or dependency acquisition authorized.

## Search evidence

| Search area | Tool / query | Result paths/IDs | Evidence |
| --- | --- | --- | --- |
| Standalone artifact | `git grep` `ArchiveSourceAsync`, `starter-source` | `ApplicationStarterGenerationExecutor.GenerateAsync`, `GenerationEndpoints` artifact metadata/content | [O-LIB-01](OBSERVATIONS.md) |
| Existing create/detail bindings | `git grep` `ValidatedCreateEmitter.CompileCreates`, `CompileDetails`, `CrmLeadCrudBinding` | `ApplicationGenerator`, `ValidatedCreateEmitter`, `RuntimeApiContracts`, CRM-specific bindings | [O-LIB-02](OBSERVATIONS.md) |
| Frontend | `git grep` `resourceUrl` and `FrontendGeneration` | `QueryShell.tsx`, `FrontendGeneration.cs`, generated Chromium smoke | [O-LIB-03](OBSERVATIONS.md) |
| Toolchain | `git show HEAD:business/architecture/toolchain.lock`, profile/central packages | SDK `10.0.404`, starter `1.1.0`, NJsonSchema `11.6.1`, Npgsql EF `10.0.3`, JWT bearer `10.0.0`, Node `22`, pnpm `12.4.2`; xUnit `2.9.2`, Testcontainers PostgreSQL `4.10.0` are repository references | [O-LIB-04](OBSERVATIONS.md) |

## Decision rationale

| Option | Compatibility | Failure mode | Disposition |
| --- | --- | --- | --- |
| A. Reuse the generator and framework profile. Bind an approved Library manifest to reviewed Book operations and derive client and models from one contract | Preserves stable IDs, typed IR, deterministic ownership and archived source provenance. Existing generic create supports UUID and required string input | At the baseline it requires companion same-route List and List grants, binds framework errors, emits `201` entity JSON without `Location` and uses a hash-based resource page. Direct reuse does not meet `AC-LIB-01/02/03` as drafted | Preferred direction conditional on a reviewable compatible spec/candidate. Otherwise stop and return the IDs to SPEC |
| B. Create a separate hand-written .NET/React Book sample with duplicated DTOs and direct SQL | Could model every draft status and route quickly | Drops the generator-produced source provenance, canonical IR, re-generation guarantees and worker identity. A passing demo cannot prove the clean-room scenario | Rejected for the audit |

Any necessary support gap must be mapped to an owning interface or existing generator capability and independently reviewed. A future owner can review feasibility of a different fixture contract that matches the baseline. This draft keeps the proposed UX and error contract explicit for the handoff test. Reuse the repository's approved dependencies and official framework where compatible. Package and license evidence for the actual runtime comes from its lockfiles and the pinned project policy, checked before any adoption. No dependency version is invented for an unobserved candidate. Use the pinned profile/toolchain identity as input and confirm standalone React/Playwright and resolved PostgreSQL image versions/digests from reviewed candidate/fixture artifacts.

## If creating a reusable tool/template

No new reusable tool/template, engine, version, profile or dependency is authorized by this proposal. If existing binders cannot satisfy the approved fixture, reopen SPEC with observed gaps, affected existing consumers, versioned inputs, expected output ownership and deterministic tests. The current dry run has no implementation prototype or runtime evidence.
