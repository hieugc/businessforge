---
name: dotnet-webapi
description: Use when adding, changing, or reviewing BusinessForge ASP.NET Core HTTP endpoints, OpenAPI metadata, status codes, or ProblemDetails.
license: MIT
---

# ASP.NET Core Web API (.NET upstream)

Run Step 0 of [businessforge-pipeline](../businessforge-pipeline/SKILL.md) first and use [businessforge-senior-dotnet](../businessforge-senior-dotnet/SKILL.md) for BusinessForge architecture and verification. Read just the relevant heading of the [pinned .NET upstream guidance](references/upstream.md).

Use the upstream guidance for HTTP semantics, OpenAPI and standard errors. Preserve the repository's endpoint style, existing contracts and authorization boundaries. Do not replace its ProblemDetails mapping, change serialization defaults, turn examples into new dependencies, or hand-edit an already generated DTO.
