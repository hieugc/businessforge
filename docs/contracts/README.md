# Hợp đồng triển khai cho 48 task BusinessForge

Mốc kiểm kê: backlog tại commit `3693f5e`, ngày 2026-12-09:
31 `IN_PROGRESS` và 17 `TODO`. Bộ này chứa hợp đồng giao tiếp và khai báo
có kiểu trong source; chưa triển khai API, lệnh, adapter hoặc bước sinh artifact
được đề xuất. Trạng thái thực tế đọc từ [task registry](../../tasks/tasks.json).

## Cách đọc và triển khai

- **Có sẵn / tái dùng**: đã kiểm tra điểm vào trong source. Hành vi đang chạy
  phải được bảo toàn khi thêm phần mới.
- **Đề xuất**: chữ ký xác định ranh giới cho đợt cài đặt. Không đăng ký adapter
  giả, không tạo DTO trùng, không bật endpoint hoặc bước publish trước khi có
  triển khai thật và kiểm thử.
- Với task về test, sinh code hay tích hợp CLI, contract là input/output,
  exit code, artifact hoặc điều kiện nghiệm thu. Không ép mọi task thành
  `interface` C#.
- Trước khi implement, xem contract cùng blueprint tương ứng. Nếu cần đổi chữ ký
  hoặc policy, ghi lý do và cập nhật caller, contract test và tài liệu cùng lúc.
- BE-01 vẫn giữ tiêu chí hiện tại trong backlog. Starter SDK đã có không được
  xem là thay thế được phê duyệt cho template upstream chỉ vì đã build thành công.

## Khai báo trong source

Các chữ ký giờ có khai báo biên dịch được; `// Tasks:` hoặc `# Tasks:` nối
từng khai báo với ID trong bảng bên dưới. Phần nghiệp vụ còn mở vẫn là
hợp đồng, chưa có adapter mới, đăng ký DI hay thay đổi luồng runtime.

| Nhóm | File khai báo |
| --- | --- |
| BE/AR | [Backend emitter](../../src/BusinessForge.ModelGen/Emitters/BackendEmissionPorts.cs), [generation runner](../../src/BusinessForge.ModelGen/Execution/BackendGenerationPorts.cs), [quyền sở hữu output](../../src/BusinessForge.ModelGen/Output/GenerationOwnershipPorts.cs), [Application ports](../../src/BusinessForge.Application/Abstractions/Generation/GeneratedBackendPorts.cs) |
| FE/ST | [Frontend sinh tự động](../../src/BusinessForge.Studio/src/shared/contracts/generated-frontend.ts), [Studio authoring](../../src/BusinessForge.Studio/src/shared/contracts/studio-authoring.ts) |
| V | [Source-analysis ports](../../src/BusinessForge.Application/Abstractions/SourceAnalysis/SourceAnalysisContracts.cs) |
| EX/T | [Compiler contracts](../../src/BusinessForge.ModelGen/Execution/Contracts/ExecutionCompilerContracts.cs), [execution ports](../../src/BusinessForge.Application/Abstractions/Execution/ExecutionRuntimePorts.cs), [test ports](../../src/BusinessForge.Application/Abstractions/Execution/TestingPorts.cs) |
| G/C | [Repository ports](../../src/BusinessForge.Application/Abstractions/Git/RepositoryPublicationPorts.cs), [CLI Protocols](../../scripts/contracts/git_cli.py) |

## Ranh giới dùng chung

| Khái niệm | Hợp đồng và nguồn hiện có |
| --- | --- |
| Workspace/project | `workspaceId` đến từ phiên đã xác thực, không tin tenant do client truyền. `ProjectSummary`, `ProjectSettings` và `ManifestSnapshot` dùng từ [Application project contracts](../../src/BusinessForge.Application/Features/Projects/ProjectContracts.cs). |
| Revision/digest | `revisionId` xác định snapshot bất biến. Một lần review/save/generate chỉ áp dụng cho SHA-256 của chính snapshot đã đọc. CAS/ETag phải chặn thao tác stale trước khi ghi; không ghi đè draft hay sửa digest để đi qua cổng. |
| Job/artifact | Dùng [GenerationJobResponse và GenerationArtifactResponse](../../src/BusinessForge.ControlApi/Contracts/GenerationContracts.cs). Metadata/pointer và digest, không đưa token, đường dẫn host hoặc raw secret vào receipt. |
| Stable ID | Giữ `projectId`/revision/feature/rule/callable ID khi đổi tên hiển thị. `Flow` chạy lúc runtime, `Workflow` là vòng đời entity, `GenerationPlan` là đồ thị build-time; không dùng lẫn. |
| Phân quyền | UI chỉ dùng capability do server trả để ẩn/hiện; API kiểm lại actor, capability và workspace. Ngoài phạm vi thì không lộ dữ liệu. Test ghi dữ liệu dùng fixture/DB tạm; preview không phát sinh ghi hoặc gọi hệ thống thật. |
| Retry/idempotency | Chỉ retry tác vụ được phép retry; key giữ nguyên cho cùng intent, payload/digest khác phải báo conflict hoặc yêu cầu duyệt lại. Publish không force-push và không trả thành công trước khi kiểm remote SHA. |
| Lỗi | Giữ payload/lỗi hiện có khi mở rộng. Thiết kế mới chỉ rõ validation, stale/conflict, denied/not found và unavailable; lỗi nghiệp vụ có code ổn định và không lộ nội bộ. Phân biệt `PASS`, `FAILED`, `UNSUPPORTED` và `NOT RUN`. |
| Nghiệm thu | Dùng test có input thực, kết quả mong đợi, phạm vi side effect và bằng chứng. Mã sinh, schema, client và tài liệu phải khớp. Giữ hồi quy toàn bộ tới cuối đợt thay vì báo DONE từ preview/smoke riêng lẻ. |

## Danh mục theo task

| Task | Tên backlog | Hợp đồng | Blueprint |
| --- | --- | --- | --- |
| BE-01 | Clean Architecture project scaffolding | [Chữ ký và nghiệm thu](backend-generation.md#be-01) | [Blueprint](../merlin/tasks/BE-01.md) |
| BE-02 | CRUD commands/queries/DTOs/endpoints | [Chữ ký và nghiệm thu](backend-generation.md#be-02) | [Blueprint](../merlin/tasks/BE-02.md) |
| BE-03 | Business action custom API/handler extension | [Chữ ký và nghiệm thu](backend-generation.md#be-03) | [Blueprint](../merlin/tasks/BE-03.md) |
| BE-04 | Business validations và domain invariants | [Chữ ký và nghiệm thu](backend-generation.md#be-04) | [Blueprint](../merlin/tasks/BE-04.md) |
| BE-05 | Workflow to typed C# state transitions | [Chữ ký và nghiệm thu](backend-generation.md#be-05) | [Blueprint](../merlin/tasks/BE-05.md) |
| BE-07 | Incremental generation, custom code ownership | [Chữ ký và nghiệm thu](backend-generation.md#be-07) | [Blueprint](../merlin/tasks/BE-07.md) |
| AR-03 | OSS-first generator adapter registry and orchestration | [Chữ ký và nghiệm thu](backend-generation.md#ar-03) | [Blueprint](../merlin/tasks/AR-03.md) |
| AR-04 | Architecture conformance and generated-project validation | [Chữ ký và nghiệm thu](backend-generation.md#ar-04) | [Blueprint](../merlin/tasks/AR-04.md) |
| AR-05 | Connect application-generation pipeline to GenerationWorker | [Chữ ký và nghiệm thu](backend-generation.md#ar-05) | [Blueprint](../merlin/tasks/AR-05.md) |
| FE-01 | React template with routing and layouts | [Chữ ký và nghiệm thu](frontend-studio.md#fe-01) | [Blueprint](../merlin/tasks/FE-01.md) |
| FE-02 | OpenAPI TypeScript client generation | [Chữ ký và nghiệm thu](frontend-studio.md#fe-02) | [Blueprint](../merlin/tasks/FE-02.md) |
| FE-03 | CRUD List/Create/Edit/Detail templates | [Chữ ký và nghiệm thu](frontend-studio.md#fe-03) | [Blueprint](../merlin/tasks/FE-03.md) |
| FE-04 | Role-based navigation and workflow actions | [Chữ ký và nghiệm thu](frontend-studio.md#fe-04) | [Blueprint](../merlin/tasks/FE-04.md) |
| FE-05 | Custom UI extensions, regenerate protection | [Chữ ký và nghiệm thu](frontend-studio.md#fe-05) | [Blueprint](../merlin/tasks/FE-05.md) |
| ST-01 | Multi-project dashboard and repository binding | [Chữ ký và nghiệm thu](frontend-studio.md#st-01) | [Blueprint](../merlin/tasks/ST-01.md) |
| ST-03 | Feature and Business Rule editor | [Chữ ký và nghiệm thu](frontend-studio.md#st-03) | [Blueprint](../merlin/tasks/ST-03.md) |
| ST-04 | API and validation designer | [Chữ ký và nghiệm thu](frontend-studio.md#st-04) | [Blueprint](../merlin/tasks/ST-04.md) |
| ST-05 | Permissions and revision diff reviewer | [Chữ ký và nghiệm thu](frontend-studio.md#st-05) | [Blueprint](../merlin/tasks/ST-05.md) |
| ST-06 | Code explorer and build/test result views | [Chữ ký và nghiệm thu](frontend-studio.md#st-06) | [Blueprint](../merlin/tasks/ST-06.md) |
| V-01 | MSBuild/Roslyn C# symbol index | [Chữ ký và nghiệm thu](code-visualization.md#v-01) | [Blueprint](../merlin/tasks/V-01.md) |
| V-02 | React/TypeScript source mapping | [Chữ ký và nghiệm thu](code-visualization.md#v-02) | [Blueprint](../merlin/tasks/V-02.md) |
| V-03 | Unified business-to-code graph | [Chữ ký và nghiệm thu](code-visualization.md#v-03) | [Blueprint](../merlin/tasks/V-03.md) |
| V-04 | React Flow, ERD, Mermaid sequence views | [Chữ ký và nghiệm thu](code-visualization.md#v-04) | [Blueprint](../merlin/tasks/V-04.md) |
| V-05 | Click to source and impact analysis | [Chữ ký và nghiệm thu](code-visualization.md#v-05) | [Blueprint](../merlin/tasks/V-05.md) |
| T-01 | Rule Test Case Designer + simulation | [Chữ ký và nghiệm thu](execution-testing.md#t-01) | [Blueprint](../merlin/tasks/T-01.md) |
| T-02 | Generate NUnit domain/unit tests | [Chữ ký và nghiệm thu](execution-testing.md#t-02) | [Blueprint](../merlin/tasks/T-02.md) |
| T-04 | Playwright end-to-end tests | [Chữ ký và nghiệm thu](execution-testing.md#t-04) | [Blueprint](../merlin/tasks/T-04.md) |
| T-05 | Test profile switching and quality gates | [Chữ ký và nghiệm thu](execution-testing.md#t-05) | [Blueprint](../merlin/tasks/T-05.md) |
| T-06 | Regression, concurrency and regen tests | [Chữ ký và nghiệm thu](execution-testing.md#t-06) | [Blueprint](../merlin/tasks/T-06.md) |
| G-01 | GitHub App connections and scoped tokens | [Chữ ký và nghiệm thu](git-cli.md#g-01) | [Blueprint](../merlin/tasks/G-01.md) |
| G-02 | Project-to-repository mapping | [Chữ ký và nghiệm thu](git-cli.md#g-02) | [Blueprint](../merlin/tasks/G-02.md) |
| G-03 | Fetch main and generation job lock | [Chữ ký và nghiệm thu](git-cli.md#g-03) | [Blueprint](../merlin/tasks/G-03.md) |
| G-04 | Isolated snapshot generation from main | [Chữ ký và nghiệm thu](git-cli.md#g-04) | [Blueprint](../merlin/tasks/G-04.md) |
| G-05 | Generation ID, commit and audit metadata | [Chữ ký và nghiệm thu](git-cli.md#g-05) | [Blueprint](../merlin/tasks/G-05.md) |
| G-06 | Push main fast-forward only, conflict handling | [Chữ ký và nghiệm thu](git-cli.md#g-06) | [Blueprint](../merlin/tasks/G-06.md) |
| G-07 | Remote SHA verification/retry/status | [Chữ ký và nghiệm thu](git-cli.md#g-07) | [Blueprint](../merlin/tasks/G-07.md) |
| C-01 | CLI create/import multiple projects | [Chữ ký và nghiệm thu](git-cli.md#c-01) | [Blueprint](../merlin/tasks/C-01.md) |
| C-02 | CLI generate/diff/apply | [Chữ ký và nghiệm thu](git-cli.md#c-02) | [Blueprint](../merlin/tasks/C-02.md) |
| C-03 | CLI build and test | [Chữ ký và nghiệm thu](git-cli.md#c-03) | [Blueprint](../merlin/tasks/C-03.md) |
| C-04 | Aspire demo, seed and artifacts | [Chữ ký và nghiệm thu](git-cli.md#c-04) | [Blueprint](../merlin/tasks/C-04.md) |
| C-05 | MacbookLocal MCP adapter | [Chữ ký và nghiệm thu](git-cli.md#c-05) | [Blueprint](../merlin/tasks/C-05.md) |
| C-06 | Acceptance tests across CRM, Inventory, HRM and release | [Chữ ký và nghiệm thu](git-cli.md#c-06) | [Blueprint](../merlin/tasks/C-06.md) |
| EX-02 | Execution graph DSL/dependency validation | [Chữ ký và nghiệm thu](execution-testing.md#ex-02) | [Blueprint](../merlin/tasks/EX-02.md) |
| EX-03 | Async/await/parallel C# mapping | [Chữ ký và nghiệm thu](execution-testing.md#ex-03) | [Blueprint](../merlin/tasks/EX-03.md) |
| EX-04 | Durable background jobs and scheduling | [Chữ ký và nghiệm thu](execution-testing.md#ex-04) | [Blueprint](../merlin/tasks/EX-04.md) |
| EX-05 | Typed external API client/resilience policies | [Chữ ký và nghiệm thu](execution-testing.md#ex-05) | [Blueprint](../merlin/tasks/EX-05.md) |
| EX-06 | Custom handler/validator registry | [Chữ ký và nghiệm thu](execution-testing.md#ex-06) | [Blueprint](../merlin/tasks/EX-06.md) |
| EX-07 | Outbox/idempotency/execution trace tests | [Chữ ký và nghiệm thu](execution-testing.md#ex-07) | [Blueprint](../merlin/tasks/EX-07.md) |
