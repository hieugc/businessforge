# System architecture — BF-APPLICATION-FACTORY-01

## Context và containers

```mermaid
flowchart LR
  editor["Viewer / Editor / Admin"] --> studio["React Studio"]
  engineer["Spec author / Builder / Reviewer"] --> workbench["Agent Workbench · proposed"]
  user["Generated app user"] --> app["Standalone React app"]
  studio -->|"Bearer + workspace"| api["ASP.NET Control API"]
  workbench -. "Future scoped read model" .-> api
  api --> pg[("Workspace PostgreSQL")]
  api --> worker["Generation Worker"]
  worker -->|"Pinned revision, profile, toolchain"| engine["Engine / ModelGen"]
  worker --> artifacts[("Source and evidence store")]
  runtime["Standalone ASP.NET API"] --> appdb[("App PostgreSQL")]
  app --> runtime
  artifacts -->|"Verified ZIP"| runtime
  cli["CLI / MCP host"] --> engine
```

Agent Workbench có boundary UI riêng. Studio có thể liên kết đến Workbench khi có nguồn run, permission và evidence; mỗi app chạy trong API và DB riêng. Source ZIP chứa app có thể build, dữ liệu triển khai và evidence tùy theo contract từng profile. [Engine blueprint](../../architecture/engine-blueprint.md) · [Business and data](business-and-data.md)

## Components và dependency

```mermaid
flowchart TD
  studio["Studio authoring and review"] --> cp["ControlApi endpoints/composition"]
  cp --> application["Application use cases and ports"]
  application --> domain["Domain invariants"]
  cp --> infra["Infrastructure adapters"]
  infra --> application
  infra --> domain
  cp --> gen["Engine orchestration"]
  gen --> mg["ModelGen typed IR + emitters"]
  mg --> gp["Generated models and app output"]
  standalone["Standalone application"] --> appcontract["Derived OpenAPI and EF artifacts"]
```

- **Authoring.** Project endpoints scope by workspace membership. Đọc revision qua `ProjectRevisionStore`. Manifest đã validate đi vào typed IR. Business Execution Flow, entity lifecycle và GenerationPlan có contract khác nhau.
- **Generation.** Worker phân biệt manifest export mặc định và profile starter được cấu hình. Pinned job giữ revision/manifest, seed, profile, toolchain và options. Starter executor đối chiếu receipts trước packaging. Current branch chưa có runtime stage receipts đủ để quảng bá toàn bộ pipeline qua UI.
- **Standalone.** Generated server, client, migration và Custom extension là một boundary riêng. Browser → API → DB có independent oracle; preserve Custom bytes. Gói từ worker phải qua verify identity và extract trước runtime.
- **Agent platform.** `AgentPipelineCli` quản lý task metadata, claim và scoped receipt cục bộ. Proposal SpecRef/run timeline sẽ mở rộng seam này sau khi kiểm pilot. Workbench không suy trạng thái sống từ file claim. Chữ ký, data ownership và effects nằm trong [runtime contract](runtime-contracts.md).
- **Security/deployment.** Giữ role scope, trusted origin và storage boundaries, đi qua CORS/auth canonical. App DB cô lập với DB metadata; migration và release tách bước. Managed MCP write, GitHub app install và deployment cần quyền riêng. [Security](../../engineering-guidelines/security-guidelines.md) · [Acceptance gate](../../operations/acceptance.md)
- **Observability.** Dùng job, attempt, revision, artifact digest và trace correlation. Health liveness hiện có khác readiness. Job timeline, failed stages và review receipts hiển thị khi có source thực; không suy upstream status từ mốc local.

## Quyết định và thử nghiệm

| Decision | Phương án đã cân nhắc | Chọn hoặc điều kiện quyết định |
|---|---|---|
| ZIP intake | Shell preflight rồi mở lại ZIP, so với .NET extraction từ snapshot đã pin | ADR local giữ .NET và ZIP format producer. Test pass/fail và cross-model review cho một slice. [Archive intake](archive-intake.md) |
| Product surfaces | Mở rộng một Workbench, so với ba boundary với shared tokens/contracts | Giữ platform, chọn thiết kế ba boundary ở cấp draft. Prototypes Studio/Workbench chưa chạy, giữ nav gating. [Studio IA](studio-information-architecture.md) |
| Execution and resume | Dựng agent orchestration riêng, so với mở rộng candidate receipts và transitions hiện tại | Mở rộng seam pipeline ưu tiên. Cần prototype khóa SpecRef và proof handoff trên hai session. [Agent workflow contract](../BF-AGENT-WORKFLOW-01/README.md) |
| Worker finalization | Đọc entity rồi update, so với DB predicate khóa lease/attempt | Review chỗ update/fence và transaction. Thử stale worker sau reclaim trong PostgreSQL trước khi vào code. [Runtime contracts](runtime-contracts.md) |

Phương pháp tham chiếu: điều tra source trước thiết kế, test oracle độc lập và chuyển các lỗi lặp lại sang gate có thể chạy. [pstack guide](https://github.com/lgs/lauren-plugins/blob/main/pstack/docs/guide/README.md) · [Lauren Tan tại AI Engineer](https://ai.engineer/talks/O_zcc6Xl12g-all-code-is-slop-except-mine)
