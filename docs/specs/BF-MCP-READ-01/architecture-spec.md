# Architecture and Ownership Specification — BF-MCP-READ-01

## Placement and verification
Host/SDK và transport wire DTO đặt trong `tools/BusinessForge.Mcp`. Domain/Application không tham chiếu MCP SDK. Adapter gọi read services hiện có; không tham chiếu từ ControlApi hoặc Engine ngược vào host.

## Actual project graph
```mermaid
flowchart LR
    CLIENT["MCP host"] -->|stdio| MCP["tools/BusinessForge.Mcp"]
    MCP --> ID["ControlApi file identity/membership and revision stores"]
    MCP --> REG["Infrastructure ProjectRegistry"]
    ID --> DB["Existing dev metadata when configured"]
    REG --> FILES["Workspace-local manifests"]
```

## Dependency matrix
| Source | Target | Allowed | Evidence |
|---|---|---|---|
| MCP executable | Existing SDK and read stores | Yes | Release build and contract tests |
| MCP read handler | GenerationJobRegistry / ProcessExecution | No | Composition test, only read dependencies |
| Application/Domain | MCP SDK or host | No | Backend architecture gate |
| Host args | Paths/token/role supplied through tools/call | No | MCP-T04/T06 |

## Ownership
Handwritten: existing MCP project, FactoryTools seam and proposed `ReadOnly/DescribeProjectTool.cs`, `ReadOnly/WorkspaceAccess.cs`, `Program.cs`; Engine legacy entry only if required by cutover; configuration example and E2E fixtures contain no credentials. Generated app files untouched. Authoritative identity and revision store stay with current owning modules.

## Impact graph
MCP host → stdio SDK → one registered reader → identity guard → scoped snapshot. The existing Studio API calls and generation job paths are unchanged. There is no MCP resource wiring to FactoryApp.

## Required checks
Project-reference direction, no unreviewed dependency, no duplicate production host command, no raw logs on stdout, bounded output, phase 1 diff excludes write operations. Verify cwd, slug and limits against fixtures.
