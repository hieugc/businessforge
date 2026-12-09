# Frontend Technical Specification — BF-MCP-READ-01

## 1. Screen and route
No Studio screen or MCP App UI in phase 1. Primary surface is a real MCP host's tool listing/result rendering.

## 2. Component tree
Host tool picker → describe_project → structured project descriptor (or safe tool error). Do not render `FactoryApp.tsx` or link `factory.html` as a served resource.

## 3. State ownership
Launch scope belongs to the operator and server host; no UI ability to switch workspace inside tool args. No local storage or API credentials sent to the model.

## 4. User actions and function call graph
Operator enables local fixture host config, restarts host, requests describe_project; host connects via stdio, lists and calls the one tool, then displays known fields or a safe error.

## 5. API contract
Host argv proposal: absolute path of local dotnet executable plus absolute path to built BusinessForge.Mcp.dll; launch cwd explicitly pinned to checkout, workspace/actor binding provided by operator-only config. No production secrets or live data in examples. Concrete per-host config key and file verified in its primary docs during implementation, not guessed.

## 6. Permission matrix
Viewer/Editor/Admin same read-only tool list; no role/tenant selector. Disabling host removes the tool; unsupported client is reported, not worked around with a public endpoint.

## 7. Required UI states
Connected, one tool available, allowed descriptor, denied, unsupported handshake, disabled/offline. No success claim based only on tool listing.

## 8. Accessibility and interaction
Use existing host rendering; no added controls.

## 9. Browser acceptance
N/A. Real host fixture acceptance is MCP-T07. Capture sanitized tool list/response, host name/version and negotiated version; ensure no raw workspace path.

## 10. Reuse and ownership
Do not modify Studio Guide, translations or theme. Future MCP App UI after transport/payload acceptance and separate UIX-08 review.

## 11. Non-goals and unresolved questions
Do not install/configure Codex or Antigravity as part of this spec write. Compatibility is documented per host once verified.
