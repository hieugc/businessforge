# UIX-04 · Filled pipeline specification

**DRAFT, review only.** Sign In → Projects list/create → Open Studio.
Uses the seven [fullstack pipeline templates](../../../config/agent-pipeline/templates).
This is a versioned review copy, not a registered backlog task or runtime
receipt. Existing API behavior is specified; no backend change is approved.

| Template file | Filled spec |
| --- | --- |
| task-contract | [Business outcome, actors, UC and acceptance](task-contract.md) |
| reuse-decision | [Existing components and choices](reuse-decision.md) |
| architecture-spec | [Boundaries and allowed paths](architecture-spec.md) |
| interface-contract | [Existing types, functions and call graph](interface-contract.md) |
| backend-spec | [Existing HTTP/registry contract](backend-spec.md) |
| frontend-spec | [Per-screen layout, state and interactions](frontend-spec.md) |
| test-spec | [Independent cases, expected effects and evidence](test-spec.md) |

Do not mark this snapshot APPROVED yourself. Review against the source
baseline and obtain an explicit owner/file scope first. Then follow the
[local pipeline guide](../../guides/agent-pipeline.md) and copy the seven
approved files into a newly initialized task run; keep receipts in that run.
