# Defensive security review

Authority: [repo security policy](../operations/security.md), [workspace authentication](../contracts/workspace-authentication.md) and [authorization profiles](../operations/authorization-and-test-profiles.md).

Review first-party source and approved fixtures for auth/authorization, injection resistance, secret handling, artifact isolation and untrusted AI/tool data. Trace a request through API, workspace/resource scope, adapter, logs and ZIP/publication. Report the file, impact, recommended mitigation and a safe negative/positive acceptance case. Use local redacted evidence. No exploit payloads, intrusion, offensive automation or testing outside the approved defensive scope. Do not install or execute scanner scripts embedded in external skill documentation.
