# Frontend Technical Specification — BF-OPS-AGENT-REGISTRY-01

## 1. Screen and route
- App: BusinessForge Studio (`src/BusinessForge.Studio`)
- Route and route params: Tích hợp vào các tab của `OperationsPanel` và `AgentWorkbench`:
  - `ST-24` Security Audit tab trong `OperationsPanel`
  - `AW-06` Skills Registry tab trong `AgentWorkbench`
  - `AW-07` Tool Registry tab trong `OperationsPanel` / `AgentWorkbench`
  - `AW-08` Memory & Context tab trong `OperationsPanel` / `AgentWorkbench`
- Entry point and owning feature folder: `src/BusinessForge.Studio/src/features/operations/`, `src/BusinessForge.Studio/src/features/agent-workbench/`.
- Existing screen/component to reuse: `PageHeader`, `DataTable`, `Panel`, `Modal`, `FormField`, `Badge`, `Button`, `StatusMessage`, `Tabs`.
- Supported viewport sizes: `1440x900` (desktop) và `390x844` (mobile).

- Surface and state of evidence: Support prototype (`ST-24`, `AW-06`, `AW-07`, `AW-08`).
- Layout preset, dimensions and semantic tokens: Theo `tokens.css` của Studio.
- Exact baseline revision and one proposed visual test/fixture ID: Support `@aa317213` — `tests/E2E/studio-support-ops-registry.cjs` (`PROPOSED`).

### UI design handoff (OpenPencil route only)

- Route: Direct BUILD from approved Support visual handoff (`BF-STUDIO-UI-01` pinned screenshots). OpenPencil fields N/A.
- Revision binding: `aa3172134644e29f2a4c09d5a335e7585cda9f1c` (`ST-24`, `AW-06`, `AW-07`, `AW-08`).
- Frames:
  - `ST-24`: `references/support_businessforge/docs/frontend/acceptance/screenshots/ST-24/desktop-1440x900.png` & `mobile-390x844.png`
  - `AW-06`: `references/support_businessforge/docs/frontend/acceptance/screenshots/AW-06/desktop-1440x900.png` & `mobile-390x844.png`
  - `AW-07`: `references/support_businessforge/docs/frontend/acceptance/screenshots/AW-07/desktop-1440x900.png` & `mobile-390x844.png`
  - `AW-08`: `references/support_businessforge/docs/frontend/acceptance/screenshots/AW-08/desktop-1440x900.png` & `mobile-390x844.png`
- Existing token/component mapping and reusable assets: `DataTable`, `Panel`, `Modal`, `FormField`, `Badge`, `Button`, `StatusMessage` từ `src/BusinessForge.Studio/src/shared/ui/`.
- Review and fallback: Fallback local screenshots tại `references/support_businessforge/docs/frontend/acceptance/screenshots/`.
- Verification: `AC-OP-01` .. `AC-OP-04` kiểm bằng Playwright thật ở `1440x900` và `390x844` kèm a11y.

## 2. Component tree
```text
WorkspaceDashboard
├── OperationsPanel
│   ├── SecurityAuditView (ST-24, PROPOSED) — filter bar + DataTable + cursor pagination
│   ├── ToolRegistryView (AW-07, PROPOSED) — tool inventory + linked policy DataTable + Modal
│   └── MemoryContextView (AW-08, PROPOSED) — checkpoints (EXISTING) + memory entries DataTable + Modal
└── AgentWorkbench
    └── SkillsRegistryView (AW-06, PROPOSED) — skills DataTable + Create/Edit Modal
```

## 3. State ownership
| State | Type | Owner | Source | Lifetime | Update function | Reset condition |
|---|---|---|---|---|---|---|
| `auditFeed` | Server/query | `SecurityAuditView` | `GET /api/operations/audit-events` | Active tab | `loadMoreAudit()` | Filter change / sign-out |
| `skills` | Server/query | `SkillsRegistryView` | `GET /api/agent/skills` | Active tab | `refreshSkills()` | Sign-out |
| `tools` | Server/query | `ToolRegistryView` | `GET /api/operations/tools` | Active tab | `refreshTools()` | Sign-out |
| `memoryEntries` | Server/query | `MemoryContextView` | `GET /api/operations/memory-entries` | Active tab | `upsertMemoryEntry()` | Sign-out |

## 4. User actions and function call graph
| Action ID | User action | Component handler | Function | API operation | Success state | Failure state |
|---|---|---|---|---|---|---|
| FE-OP-01 | Lọc audit events | `handleFilterAudit` | `operationsApi.listAuditEvents` | `GET /api/operations/audit-events` | Render rows thật | `StatusMessage` lỗi |
| FE-OP-02 | Editor tạo skill | `handleCreateSkill` | `agentWorkbenchApi.createSkill` | `POST /api/agent/skills` | Đóng modal, reload list | Inline error |
| FE-OP-03 | Admin tạo tool | `handleCreateTool` | `operationsApi.createTool` | `POST /api/operations/tools` | Đóng modal, reload list | Inline error |
| FE-OP-04 | Editor sửa memory | `handleSaveMemory` | `operationsApi.upsertMemoryEntry` | `PUT /api/operations/memory-entries/{key}` | Version mới hiển thị | 409 conflict giữ form |

```mermaid
flowchart TD
    USER["Operator action"] --> HANDLER["Operations / Workbench handler"]
    HANDLER --> API["operationsApi / agentWorkbenchApi"]
    API --> SERVER["ControlApi + PostgreSQL"]
    SERVER --> UI["DataTable / StatusMessage update"]
```

## 5. API contract
| Operation ID | Client function | Method/path | Request | Response | Permission |
|---|---|---|---|---|---|
| `Ops.AuditEvents.List` | `operationsApi.listAuditEvents` | `GET /api/operations/audit-events` | Query filters | `{ items, nextCursor }` | Viewer+ / Admin |
| `Agent.Skills.*` | `agentWorkbenchApi.{list,create,update,delete}Skill` | `/api/agent/skills` | `UpsertSkillRequest` | `AgentSkillSummary` | Editor / Admin |
| `Ops.Tools.*` | `operationsApi.{list,create,update}Tool` | `/api/operations/tools` | `UpsertToolInventoryRequest` | `ToolInventoryItem` | Admin |
| `Ops.Memory.*` | `operationsApi.{list,upsert,delete}Memory` | `/api/operations/memory-entries` | `UpsertMemoryRequest` | `MemoryEntrySummary` | Editor / Admin |

## 6. Permission matrix
| Role | View | Create | Edit | Delete | Action |
|---|---:|---:|---:|---:|---:|
| Admin | ST-24, AW-06..08 | Skill, Tool, Memory | Skill, Tool, Memory | Skill, Memory | Filter Audit |
| Editor | ST-24, AW-06..08 | Skill, Memory | Skill, Memory | None | Filter Audit |
| Viewer | ST-24, AW-06..08 | None | None | None | Filter Audit |

## 7. Required UI states
- Loading, Empty (`EmptyState` rõ ràng), Error / 403 / 409 (`StatusMessage role="alert"`).
- Không hiển thị badge tuân thủ giả (như Support's simulated compliance badge) ở `ST-24`, không hiển thị nút Install/Execute giả ở `AW-06`/`AW-07`.

## 8. Accessibility and interaction
- Keyboard order and focus return: Modal trả focus về nút mở; `DataTable` cuộn ngang bằng bàn phím ở 390px không làm tràn trang.
- Labels and screen-reader names: Đầy đủ `label` cho input filter, `skillKey`, `toolName`, `entryKey`, `valueJson`.
- Focus trap for modal: Dùng shared `Modal`.
- Error announcement: `StatusMessage` với `role="alert"`.
- Touch target, contrast and motion: Đạt WCAG 2.2 AA (`tokens.css`).

## 9. Browser acceptance
| Test ID | Role | Viewport | Action | Expected UI | Expected API/DB effect |
|---|---|---|---|---|---|
| FE-OP-01 | Admin | 1440 & 390 | Đổi policy → mở `ST-24` | Audit event thật hiện ra | Row trong `security_audit_events` |
| FE-OP-02 | Editor | 1440 & 390 | Tạo skill (`AW-06`), sửa memory (`AW-08`) | Cập nhật và giữ nguyên sau reload | Lưu PostgreSQL |
| FE-OP-03 | Viewer | 1440 | Kiểm tra `AW-06..08` | Nút ghi ẩn/khóa, API trả 403 | DB unchanged |

## 10. Reuse and ownership
| Component/client/hook | Existing path | Reuse or new | Reason | Owner |
|---|---|---|---|---|
| `DataTable`, `Panel`, `Modal`, `FormField`, `Badge`, `Button` | `src/BusinessForge.Studio/src/shared/ui/` | Reuse | Component catalog | Studio UI |
| `agent-platform-api.ts` | `src/BusinessForge.Studio/src/shared/api/agent-platform-api.ts` | Extend (`PROPOSED`) | Thêm client methods mới | Studio API |

## 11. Non-goals and unresolved questions
- Không port mocked compliance summary hoặc mocked tool discovery từ Support `OperationsScreens.tsx` / `AgentOpsScreens.tsx`.
