# Backend Technical Specification — BF-MCP-READ-01

## 1. Runtime and architecture context
Target .NET 10 executable in tools/BusinessForge.Mcp. Initial contract targets MCP revision 2025-11-25 when negotiated; advertise only capabilities actually implemented. [Lifecycle](https://modelcontextprotocol.io/specification/2025-11-25/basic/lifecycle) · [Transports](https://modelcontextprotocol.io/specification/2025-11-25/basic/transports) · [Tools](https://modelcontextprotocol.io/specification/2025-11-25/server/tools).

## 2. API contract
| Operation | Request | Success | Failure |
|---|---|---|---|
| initialize and notifications/initialized | SDK lifecycle | serverInfo, protocolVersion, tools capability; no resources/prompts advertised | SDK protocol error for invalid request; notification has no response |
| tools/list | Valid initialized host | Exactly one entry: describe_project, input/output schemas, readOnlyHint | SDK protocol error |
| tools/call | name=describe_project, arguments={projectId} only | structuredContent descriptor and matching JSON text for client compatibility | `isError: true` + safe JSON text with code/message for tool execution errors; protocol-level errors remain distinct |

Input: required string projectId using Studio ProjectRegistry validation (not the legacy CLI rule); 1–63 ASCII characters, lowercase letters or digits at both ends, optional hyphens internally; reject trailing whitespace, coercion and extra properties. Success fields: projectId, workspaceId UUID, revisionId UUID or null when no head, manifestSha256 lowercase 64-hex, entityCount integer >=0, taskIds at most 64 unique project-associated IDs in ordinal order (empty when association cannot be proven). Output schema is descriptor, never a success-shaped error. Example: `{"projectId":"crm","workspaceId":"11111111-1111-4111-8111-111111111111","revisionId":null,"manifestSha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","entityCount":4,"taskIds":[]}`.

## 3. Typed interfaces and functions
Use [interface contract](interface-contract.md). Deadline 5 s per describe and cancellation propagated through access, repository and store; no server retries.

## 4. Actual call graph
Transport → DescribeProject adapter → active actor+membership → existing registry + current revision snapshot → schema mapper. Existing FactoryTools validates non-empty IDs only; authorization guard is mandatory before wiring and must recheck on every call.

## 5. Data model and database effects
Read existing workspace only. No metadata configured: explicit file-backed mode reads canonical file snapshot with revisionId null. When metadata is configured: missing head can use matching file snapshot; DB timeout/error must not silently fall back. Digest and count must come from the same bytes/revision. If a consistent snapshot cannot be obtained, return dependency error. No mutation.

## 6. Validation, authorization and transaction sequence
Validate host launch binding is non-empty, under operator control, never a caller-supplied role. After initialization validate tool arguments, reload actor and active membership and exact workspace, then scope all lookups. Use canonical manifest APIs and reject outside-workspace paths/symlink escapes. Return fixed code/message, without filesystem path, raw manifest, token, SQL error, or cross-workspace metadata.

## 7. Test-first specification
Write MCP-T01..T06 before wiring transport, run against single-use fixture; red proof must show missing handshake/descriptor or scope violation, not startup error.

## 8. Tool plan
Release build net10.0, focused Engine/host tests, backend architecture gate, clean disposable stdio client, followed by a real host test. SDK version and approved license evidence mandatory before adding package.

## 9. Generated/custom ownership
Wire schemas originate from typed contract with strict property validators and fixtures; no manual copy into generated customer code.

## 10. Observability and security
Protocol JSON only on stdout. Logs on stderr with correlation, duration and machine code; no args, private IDs unless approved to log, raw manifest or credentials. Keep host local-only, no secret config in Git, no error fallback that broadens access.

## 11. Non-goals and unresolved questions
No change to Studio auth, no network listener, no new DB, no process launch/generation/review/apply/push capability, no external transfer of workspace content during host validation.
