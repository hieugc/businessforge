# BF-APPLICATION-FACTORY-01 · Master specification

**DRAFT đang được triển khai theo từng hợp đồng nhỏ.** Baseline ngày 10/12/2026 là `main` và `origin/main` cùng SHA `ce2a0ca8842a4ba6ea18c660e3682796853b158c`. Source hiện hành có thay đổi local đã tồn tại trước lượt này. [Baseline và evidence](delivery-evidence.md) · [CI của baseline](https://github.com/hieugc/businessforge/actions/runs/48469557266)

BusinessForge cần cho Editor đi từ Business Definition có revision đến backend .NET, React app, DB migrations và source ZIP chạy độc lập. Studio thiết kế và quan sát pipeline. Agent Workbench xử lý SPEC → BUILD và review. Ứng dụng sinh ra chạy bằng API, auth và PostgreSQL của chính nó. Kiến trúc hiện tại tiếp tục là điểm xuất phát.

## Nguồn canonical và phạm vi

| Quyết định | Nguồn |
|---|---|
| Business semantics, actors, state, DB | [Business and data](business-and-data.md) · [Business baseline](../../architecture/business-baseline.md) |
| System layers, deployment, security và observability | [Architecture](architecture-spec.md) · [Runtime contracts](runtime-contracts.md) · [Engine blueprint](../../architecture/engine-blueprint.md) |
| Source/API/UI/DB, trạng thái và khoảng trống | [Feature Inventory, 34 nhóm](feature-inventory.md) · [Đối chiếu business → specs → source/test](business-spec-coverage.md) |
| Navigation, màn hình, component, design system | [Studio, Generated App Designer và Agent Workbench](studio-information-architecture.md) · [STUDIO UI visual system](../BF-STUDIO-UI-01/visual-system.md) |
| Interface, functions, data và events | [Runtime contracts](runtime-contracts.md) · [Contract index](../../contracts/README.md) |
| Test IDs và nghiệm thu | [Testing and traceability](testing-and-traceability.md) · [Factory acceptance](../factory-acceptance.md) · [Clean-room](../BF-CLEANROOM-ACCEPTANCE-01/acceptance-handoff.md) |
| Thứ tự, quyền, backlog | [Implementation plan](implementation-plan.md) · [Task registry](../../../tasks/tasks.json) · [Historical verification review](historical-verification.md) |
| Kiểm backlog hợp lệ và dependency DAG | [Registry gate](registry-validation.md) |
| Lát cắt ZIP intake | [Archive intake](archive-intake.md) · [Delivery evidence](delivery-evidence.md) |

Các child specs tiếp tục sở hữu business contracts của từng module. Các mô tả readiness từ baseline `11a11b98` và task breakdown cũ được giữ làm lịch sử ở [implementation handoff](implementation-handoff.md). Đọc trạng thái thực thi và dependency trong registry cho công việc mới.

## Child specifications

- [Onboarding](../BF-ONBOARDING-01/README.md) · [Business Designer](../BF-BUSINESS-DESIGNER-01/README.md) · [Flow Studio](../BF-FLOW-STUDIO-01/README.md)
- [Component Catalog](../BF-COMPONENT-CATALOG-01/README.md) · [Generated App Designer](../BF-GENERATED-APP-DESIGNER-01/README.md) · [Accessibility](../BF-UI-ACCESSIBILITY-01/README.md)
- [Generation Pipeline](../BF-FACTORY-PIPELINE-01/README.md) · [Clean-Room Acceptance](../BF-CLEANROOM-ACCEPTANCE-01/README.md) · [Agent Workflow](../BF-AGENT-WORKFLOW-01/README.md)
