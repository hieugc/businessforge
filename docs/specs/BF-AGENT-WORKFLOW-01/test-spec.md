# Independent Test Specification — BF-AGENT-WORKFLOW-01

| Test ID | Layer | Given | When | Expected Result | Command |
|---|---|---|---|---|---|
| AGW-T01 | Pipeline | Unapproved draft (`Status: DRAFT`) | Run `bf-pipeline.sh ready` | Returns `BLOCKED` | `bash scripts/bf-pipeline.sh ready --task <id>` |
| AGW-T02 | MCP | Unknown structured payload | `FactoryApp.ontoolresult` | Rejected cleanly by `descriptor-guard.ts` | `node --test tools/BusinessForge.Mcp/app/descriptor-guard.test.mjs` |
