# Backend

Authority: [runtime blueprint](../architecture/engine-blueprint.md), [API contracts](../contracts/README.md) and [workspace authentication](../contracts/workspace-authentication.md).

- Thin HTTP/composition: bind, authenticate/authorize, call Application ports, map typed outcomes. Domain owns invariants; Infrastructure owns external I/O. Follow the actual dependency graph, not a mandatory CQRS/Mediator architecture.
- Match existing ProblemDetails/error codes, DTO ownership, exact revision and workspace boundaries. Scope lookups by membership and resource; use a cancellation token for I/O and job/revision replay rules for repeated actions.
- Preserve pinned NuGet and SDK settings, structured diagnostics and existing tracing. Never log secrets, raw payloads or sensitive identifiers unnecessarily. Run the owning focused Release tests and backend architecture check when changing boundaries.
