# Reuse Decision — BF-FLOW-STUDIO-01

Decision: EXTEND

## Search evidence
- `ProjectWorkbench.tsx` có Graph & impact, `GraphViews.tsx` là hiển thị, `RelationshipGraph.tsx` phục vụ quan hệ entity, không phải editor Execution Flow.
- `useProjectDraft.ts` có draft/undo/redo, revision CAS; `ProjectEndpoints.cs` có manifest/head/validate/commit; `FlowSimulator.cs` đã chạy nhánh trên fixture.
- Tham chiếu UX: [thêm node của n8n](https://docs.n8n.io/workflows/components/nodes/), [nối node](https://docs.n8n.io/workflows/components/connections/), [manual execution](https://docs.n8n.io/workflows/executions/manual-partial-and-production-executions/). Mượn mẫu thao tác, không clone editor hay kết nối hệ thống n8n.

## Decision rationale
Mở rộng Workbench và compiler hiện có, không tạo project API/DB thứ hai. Ưu tiên đánh giá [React Flow với keyboard accessibility](https://reactflow.dev/learn/advanced-use/accessibility) cho canvas nếu đáp ứng scope; trước khi thêm phải xác minh phiên bản, license và cập nhật dependency policy/pnpm lock. Graph adapter giữ UI độc lập với IR, có đường chỉnh sửa bằng danh sách/inspector.

## If creating a reusable tool/template
Reuse Studio owned adapters, không sinh một canvas riêng mỗi project. Template generator và MCP không đổi trong pha này.
