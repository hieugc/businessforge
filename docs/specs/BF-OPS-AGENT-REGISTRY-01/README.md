# BF-OPS-AGENT-REGISTRY-01 · Operations Audit Feed & Agent Registry

**DRAFT.** Mở rộng các màn quản trị vận hành và registry của Agent Workbench còn thiếu backend capability (`ST-24` audit feed, `AW-06` skills registry, `AW-07` tool registry, `AW-08` memory/context).

- [Task contract](task-contract.md)
- [Reuse decision](reuse-decision.md)
- [Architecture and ownership](architecture-spec.md)
- [Interfaces and call graph](interface-contract.md)
- [Backend and API matrix](backend-spec.md)
- [Frontend and UX states](frontend-spec.md)
- [Tests and acceptance](test-spec.md)

## Phân chia unit kiểm chứng
- **Unit E1 (`ST-24` Security Audit Feed)**: Bổ sung `GET /api/operations/audit-events` đọc audit log theo `workspace_id` + UI bảng/lọc audit events trong `OperationsPanel` (giữ nguyên `/api/operations/policies`).
- **Unit E2 (`AW-06` Skills Registry)**: Bổ sung `GET/POST/PUT/DELETE /api/agent/skills` + UI `SkillsRegistryView` (tách biệt với `GET /api/evaluation/skills`).
- **Unit E3 (`AW-07` Tool Registry)**: Bổ sung `GET/POST/PUT /api/operations/tools` gắn với `/api/operations/policies` đang có + UI `ToolRegistryView`.
- **Unit E4 (`AW-08` Memory & Context)**: Bổ sung `GET/PUT/DELETE /api/operations/memory-entries` (optimistic concurrency) bên cạnh `checkpoints` đang có + UI `MemoryContextView`.
