# 07. MCP host application

## Existing implementation versus target

- [FactoryApp prototype](../../../tools/BusinessForge.Mcp/app/FactoryApp.tsx) calls `useApp` and `useHostStyles`. `ontoolinput` sets running text; `ontoolresult` looks for a structured `Descriptor` with project IDs, manifest SHA, entity count and task IDs. `runGenerate()` calls `run_generation` and, if a job ID exists, `review_diff`; `attachContext()` checks `updateModelContext` capability. This is source evidence, not a bundled/served MCP App.
- [Engine stdio](../../../src/BusinessForge.Engine/Mcp/FactoryMcpServer.cs) currently recognizes an allowlist and replies with a placeholder "tool/server" object on `tools/call`. Do not wire a UI to that object as if it were a real generation result. [FactoryTools](../../../tools/BusinessForge.Mcp/FactoryTools.cs) defines .NET typed methods `DescribeProjectAsync(string, McpSessionContext, CancellationToken) → Task<ContractResult<McpProjectDescriptor>>` and `RunGenerationAsync(McpRunGenerationRequest, McpSessionContext, CancellationToken) → Task<ContractResult<McpToolResult>>`. There is no verified host registration, served UI resource, supported host matrix or complete transport for app capabilities here.

~~~mermaid
flowchart LR
    H[MCP Host] -. proposed UI resource / bridge .-> P[Factory panel]
    H --> T[Scoped tool transport]
    T -. contract mapping required .-> A[Typed FactoryTools adapter]
    A --> C[Application / Control services]
    P -. capability-gated structured requests .-> T
    H --> S[Host styles and lifecycle]
    S --> P
~~~

## MCP-UI-01 host panel specification (proposed)

Compact panel, width 100% of host, max 640px, 16px padding (12 below 480), heading 20/28, status region directly under heading, then project/revision short digest, actions, and a collapsed structured diff. Respect host font, colors, spacing and reduced motion. Use a scoped semantic fallback only if host provides no effective styles. No Studio resets, global CSS, top-level navigation or arbitrary remote content.

| Action/state | Required behavior |
| --- | --- |
| Input received | Pending status; blank input says “Choose a project in the host.” Validate runtime shape before trusting structured content. Identity/session are server-derived, never added as privileged tool arguments from UI. |
| Describe success | Render stable project ID and short manifest digest; show entity count as plain text. Unverified or malformed results show safe error and disable actions. |
| Generate | Disable if host has no server-tool capability or descriptor is stale. Send project ID, expected SHA and one stable idempotency key per attempt; new key only for new explicit attempt. Render queued/running/failed/finished from receipt, not from click. |
| Diff | Expose only when tool returns a scoped verified job/receipt. Escape output, collapse long sections, show unavailable if not implemented. Do not claim app attachment grants local filesystem access. |
| Attach context | Explicit user activation, host capability check; pass only project/digest/status/selected short summary. Never attach credentials, local paths, full source or unreviewed payloads; show success only on tool confirmation. |
| Missing host/offline/cancel | Read-only explanation rather than broken buttons, clear stale data when scope changes, do not resubmit automatically. Backend still checks permission independent of disabled state. |

M-01 acceptance: host fixture covers missing capabilities, invalid result, valid describe, await generation outcome and explicit attach; assert no call after capability removal and no security-sensitive fields. Full MCP transport registration is gated work before UI integration, with no change authorized by this spec.
