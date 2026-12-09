# Task Contract — BF-AGENT-WORKFLOW-01

Status: DRAFT
- **Pipeline**: `Business Requirement → Business Spec → Architecture Spec → Interface Contract → Test Spec → Implementation → Lint → Build → Test → Review → Acceptance`.
- **10 Roles**: Business Analyst, Architecture Designer, Backend Spec Agent, Frontend Spec Agent, Interface Contract Agent, Test Designer, Implementation Agent, QA Agent, Security Review Agent, Documentation Agent.
- **MCP Boundary**: `tools/BusinessForge.Mcp/FactoryTools.cs` currently exposes read-only `describe_project` (`BF-MCP-READ-01`). Write tools (`save_revision_draft`, `enqueue_generation`) are `PROPOSED` only and must enforce workspace authorization, `Status: APPROVED`, and never mutate business rules autonomously.
