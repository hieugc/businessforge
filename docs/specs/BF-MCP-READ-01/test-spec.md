# Independent Test Specification — BF-MCP-READ-01

## Source of expected behavior
Task AC MCP-AC01..04 and typed input/output descriptor, plus MCP lifecycle/tools specification. Expected fixture hashes derive from checked-in synthetic bytes, not server output.

## Test matrix
| ID | Layer | Scenario | Expected |
|---|---|---|---|
| MCP-T01 | Process integration | Fresh stdio initialize/initialized/tools/list; stdout scanned | Proper response to initialize and no response to notification; exactly one tool with schema; no logs on stdout |
| MCP-T02 | Contract integration | Known workspace/project with revision; second workspace has same slug | Descriptor reflects allowed store only; digest/count from same revision, canonical camelCase; text JSON matches structuredContent |
| MCP-T03 | Contract integration | No head; metadata explicitly absent; then simulated configured DB unavailable | File-backed valid descriptor with null revision; DB outage dependency error, no silent fallback |
| MCP-T04 | Authorization | Viewer active then revoked; try extra scope/role/path inputs and foreign project | Reject unknown args; FORBIDDEN on revoked; foreign/missing project both NOT_FOUND |
| MCP-T05 | Protocol/errors | Invalid slug, unknown method/tool, oversized response candidate, cancellation | Stable safe errors and protocol distinction; dictionary sort/cap; bounded process exits without secret |
| MCP-T06 | Side effects | Attempt run_generation, review_diff, apply_reviewed; hash fixture state before/after | Tools unadvertised/unavailable, no artifacts or new rows, workspace files unchanged |
| MCP-T07 | Real host acceptance | One supported MCP host with synthetic fixture | Host discovers tool, calls describe_project, renders actual descriptor; record versions/config and transcript with scrubbed authorizations |

## RED proof
NotRun. Measure no initialize response or marker without descriptor in current adapter; timeout bounded, no hangs. Existing class tests cannot substitute for subprocess protocol integration.

## GREEN proof
NotRun. Expected commands: `dotnet build tools/BusinessForge.Mcp/BusinessForge.Mcp.csproj -c Release`; focused proposed `FactoryMcpTransportTests` and `McpWorkspaceAuthorizationTests` after test project added; `bash scripts/quality/architecture-check.sh backend`. Run a fixture in actual host and retain sanitized evidence.

## Regression and independence
Do not run generators or real credentials in host smoke. Test same project ID in two separate workspaces and negative authorization after initialize; test fixture no-write and process cleanup even for cancelled calls.
