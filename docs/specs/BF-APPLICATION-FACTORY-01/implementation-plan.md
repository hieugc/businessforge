# Dependency DAG và trình tự triển khai

Registry `tasks/tasks.json` lưu trạng thái và dependencies. Tài liệu này nói thứ tự và điều kiện ghép từng lát cắt. Mỗi BUILD dùng exact contract, kiểm shared owner/path, `ready`, RED/GREEN và independent review. Tiến trình nhỏ có thể đi song song khi scope và inputs rời nhau. [Task registry](../../../tasks/tasks.json) · [Pipeline guide](../../guides/agent-pipeline.md)

```mermaid
flowchart TD
  ZIP["P0 ZIP intake"] --> CR["P0 clean-room runtime"]
  DATA["P0 DB lineage"] --> ON["P0 Onboarding"]
  DATA --> FORMS["P0 Business Designer"]
  FORMS --> FLOW["P0 Flow MVP"]
  FORMS --> GEN["P0 Generated app core"]
  FENCE["P0 Job attempt fencing"] --> STAGE["P0 Stage receipts"]
  ON --> CR
  STAGE --> CR
  GEN --> CR
  DS["P1 Studio UI system"] --> AD["P1 App Designer"]
  GEN --> AD
  DS --> METRICS["P1 Dashboard / admin"]
  STAGE --> METRICS
  SPEC["P1 approved SpecRef"] --> RESUME["P1 Resume and ownership"]
  RESUME --> AW["P1 Agent Workbench"]
  DS --> AW
  RESUME --> EVAL["P1 Evaluation / Independent review"]
  CR --> OPS["P2 Ecosystem and recovery"]
  SPEC --> OPS
```

| Wave | Slices, inputs và cửa vào |
|---|---|
| P0 registry | `BF-FACTORY-REGISTRY-GATE-01` cho phép backlog hợp lệ đi qua gate, kiểm graph và đường dẫn hợp đồng. |
| P0 archive | `BF-FACTORY-ZIP-INTAKE-01` thực hiện CLI nhỏ theo ZI-01–05. `BF-FACTORY-CLEANROOM-RUNTIME-01` nối runner canonical, verified job artifact và isolation PostgreSQL. |
| P0 DB/worker | `BF-FACTORY-DB-LINEAGE-01` giữ source-of-truth DB và chọn compatibility sau kiểm thử. `BF-FACTORY-JOB-FENCE-01` cần hai worker fixture PostgreSQL. `BF-FACTORY-STAGE-RECEIPTS-01` nối receipts theo attempt và truthful UI. |
| P0 Studio-to-app | `BF-FACTORY-ONBOARDING-JOURNEY-01`, `BF-FACTORY-BUSINESS-FORMS-01`, `BF-FACTORY-FLOW-MVP-01`, `BF-FACTORY-GENERATED-CORE-01` giữ forms, Flow capabilities và typed generation. Ownership existing dirty files phải chuyển giao trước BUILD. Review hợp đồng identifier, create/detail/list, error và authoring ngay trước code. |
| P1 Studio / app design | `BF-FACTORY-UI-SYSTEM-01` mở các task contrast/component nhỏ. `BF-FACTORY-APP-DESIGNER-01` và `BF-FACTORY-STUDIO-METRICS-01` cần prototype, dữ liệu thật và capability gating. Chia owned paths trong ready gate, ban đầu bảng registry chỉ ghi vùng sở hữu dự kiến. |
| P1 Agent platform | `BF-AGENT-SPECREF-01`, `BF-AGENT-RESUME-01`, `BF-AGENT-WORKBENCH-01`, `BF-AGENT-EVALUATION-01`. Push source candidate cần scope, provenance, review và test thực. Workbench nhớ decisions/steps/evidence, giữ evaluation lane tách release. |
| P2 Ops / ecosystem | `BF-FACTORY-OPS-ECOSYSTEM-01` là mốc tích hợp. Tách GitHub App, MCP write, multi-profile, plugin, advanced telemetry và recovery thành các task riêng có quyền, concrete tests và release approvals. |

## Các gate chặn nâng trạng thái

- Hợp đồng `CR-LIB-03` cần source ZIP đúng revision và job với PostgreSQL cô lập. Local stack hiện chưa cung cấp hai prerequisite này. Build pass chỉ đủ cho build stage.
- Chọn chính sách identifier phải dùng canonical specification, giữ tương thích dữ liệu đã lưu và thử migration/rename nếu thực sự cần. Không đẩy một quy tắc slug mới vào riêng UI hoặc emitter.
- `@xyflow/react` hiện có trong manifest và lockfile Studio. Giữ profile hiện hữu và xác minh license/pin, keyboard, touch và capability per operator trước khi đổi kiến trúc. Child spec sở hữu từng operator.
- Spec approval cần exact artifact/AC, reviewer và role. Material mismatch tạo Spec Change Request trước chỗ cần xử lý. GitHub/MCP writes, rollout và recovery đi qua quyền riêng.
- Nhận từ [historical verification](historical-verification.md): giữ 84 task lịch sử, bổ sung remediation liên kết source và test. Khi evidence thiếu, classification ở capability/backlog mới ghi chỗ cần kiểm tiếp.

[Feature map](feature-inventory.md) · [Spec review và verification](testing-and-traceability.md) · [Observed delivery](delivery-evidence.md)
