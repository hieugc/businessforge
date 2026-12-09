# Bàn giao tích hợp AR-03 và EX-03/05/07

## Điểm nối giữa các nhóm

| Từ | Đến | Contract cần bàn giao |
| --- | --- | --- |
| Dot | Antigravity | Dùng [OpenAPI CRM Lead](crm-lead-crud.openapi.json) và [ví dụ request/response](crm-lead-crud.md) cho mock. Giữ `operationId`, schema, mã lỗi và `ETag`/`If-Match` khi chuyển sang API thật. |
| Codex | Hiếu | Registry AR-03 và các adapter EX-03/05/07. Dùng các điểm nối bên dưới để ghép từng phần vào đường chạy đã chọn. |
| Dot | Codex | Contract backend đã duyệt, danh sách output sinh và thư mục `Custom/` được hỗ trợ. Dùng để nghiệm thu BE-07, AR-04 và AR-05 trên cùng bản starter. |

## AR-03 · Starter registry

Trong [generator do Dot quản lý](../../scripts/generate_application.py), thay đoạn
đăng ký callback và gọi orchestrator bằng lời gọi sau. Giữ phần staging,
xử lý lỗi và công bố thư mục output tại điểm gọi hiện tại.

```python
from starter_adapter_registry import StarterAdapters, execute_starter_plan

receipts = execute_starter_plan(
    plan,
    stage,
    profile=json.loads(profile_snapshot),
    toolchain=TOOLCHAIN_SNAPSHOT,
    adapters=StarterAdapters(
        scaffold=scaffold_adapter,
        models=models_adapter,
        database=database_adapter,
        backend=backend_adapter,
        frontend=frontend_adapter,
        inspection=inspection_adapter,
        verify=verify_adapter,
    ),
)
```

Registry tái sử dụng `AdapterRegistry` và `GenerationOrchestrator`. Đầu vào
là `GenerationPlan` do ModelGen biên dịch cùng profile và toolchain đã ghim.
Mỗi receipt ghi ID step, đường dẫn tương đối, SHA-256 và kích thước của output
do step sở hữu tại thời điểm step kết thúc. Một step sau có thể bổ sung package
vào `.csproj`. Dùng `reports/source-inventory.json` để kiểm hash của cây source
cuối. Kiểm tra mọi file phát sinh theo quyền sở hữu toàn cây thuộc BE-07.
[Registry](../../scripts/starter_adapter_registry.py) · [Hợp đồng AR-03](backend-generation.md#ar-03)

Smoke Inventory thay điểm gọi orchestrator trong process kiểm thử để dùng bảy
callback thật, độc lập với contract CRM Lead đang phát triển. Nó so cây source
với starter hiện tại, chạy registry hai lần và so khớp receipt. Cả ba lần build
.NET và frontend ở Release. Báo cáo generated tests giữ `NotRun`. Sau khi thay
điểm gọi chính thức, chuyển smoke sang gọi entry point trực tiếp và kiểm receipt
ở ranh giới tích hợp đã chọn.
[Smoke Inventory](../../tests/Integration/starter_adapter_registry_smoke.py)

## EX-03/05/07 · Điểm nối runtime

| Task | Đầu vào và cách ghép | Kiểm thử |
| --- | --- | --- |
| EX-03 | `AsyncFlowCompiler` dùng Business IR và callable registry hiện có. Gọi `CompiledAsyncFlow.ExecuteAsync` với `IAsyncFlowCallableResolver` trong scope của caller. Runtime kiểm giá trị `bool`, `string`, `uuid` và `int`. Adapter callable theo ID và version chịu trách nhiệm cho kiểu model phức hợp. | [CompiledAsyncFlowTests](../../tests/BusinessForge.ControlApi.Tests/Services/CompiledAsyncFlowTests.cs) |
| EX-05 | `ExternalClientEmitter.EmitAsync` nhận `ApiSpecSnapshot` có SHA-256 và `operationId` chính xác rồi sinh client C# bằng NSwag 14.7.1. Khi ghép host, dùng `AddExternalHttpClient` với HTTPS base URL, `IExternalCredentialProvider` theo scope và `IExternalOperation<TRequest,TResponse>` để gọi client. Chuyển lỗi giải mã của client sinh ra thành `InvalidDataException` tại callback để nhận kết quả `InvalidResponse`. Policy transport dùng `Microsoft.Extensions.Http.Resilience` 10.4.0. | [ExternalHttpOperationTests](../../tests/BusinessForge.ControlApi.Tests/Services/ExternalHttpOperationTests.cs) |
| EX-07 | Producer dùng `IOutboxWriter` trong cùng transaction với thay đổi nghiệp vụ. Consumer dùng `IInbox` trong cùng transaction với hiệu ứng xử lý. Host dùng `IOutboxClaimSource`, `IOutboxDispatcher` và publisher thật đã chọn, với cùng message ID khi retry. Apply migration additive sau khi review DB đích. | [OutboxDeliveryTests](../../tests/BusinessForge.ControlApi.Tests/Services/OutboxDeliveryTests.cs) · [Migration SQL](../../src/BusinessForge.Infrastructure/Persistence/Outbox/Migrations/001_execution_outbox.sql) |

## Ca nghiệm thu khi có contract backend

| Task | Ca kiểm sau khi ghép |
| --- | --- |
| BE-07 | Sinh cùng CRM Lead contract vào hai đích mới. So toàn bộ hash, mang theo file `Custom/` và kiểm byte. Sửa một output do generator sở hữu trong bản trước rồi kiểm lần apply bị từ chối trước khi cập nhật đích. |
| AR-04 | Kiểm starter hợp lệ rồi thêm tham chiếu trực tiếp `App.Web → App.Domain` vào fixture đang build được. Dự án vẫn build nhưng báo cáo conformance phải định vị reference ngoài plan và chặn release. |
| AR-05 | Enqueue starter với pinned inputs, kiểm build và test report cùng hash ZIP. Replay key và input trả cùng job, đổi digest trả `409`. Workspace khác nhận `404` khi tải artifact. Worker mất lease không được hoàn thành job. |

## Lệnh đối chiếu

```bash
python3 -m unittest tests.Unit.test_starter_adapter_registry tests.Unit.test_execution_graph \
  tests.Unit.test_async_execution_graph tests.Unit.test_generation_plan_outputs \
  tests.Unit.test_generation_artifacts tests.Architecture.test_scaffold tests.Architecture.test_task_contracts
bash -c 'source scripts/quality/node22.sh && bf_select_node22 && MSBUILDDISABLENODEREUSE=1 UseSharedCompilation=false python3 tests/Integration/starter_adapter_registry_smoke.py'
dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj \
  --configuration Release --no-restore -nodeReuse:false -p:UseSharedCompilation=false \
  --filter 'FullyQualifiedName~CompiledAsyncFlowTests|FullyQualifiedName~ExternalHttpOperationTests|FullyQualifiedName~OutboxDeliveryTests|FullyQualifiedName~ExecutionGraphValidatorTests|FullyQualifiedName~AsyncPipeline'
```

Smoke dùng Node 22 và source output trong thư mục tạm. EX-05 chạy qua HTTP
giả, EX-07 dùng PostgreSQL 17 qua Testcontainers.

Kết quả trên worktree ngày 2026-12-09 gồm 41 ca Python, 28 ca .NET Release
và 17 ca contract Flow đạt. Smoke Inventory build Release ba lần, cho cùng
cây source và receipt lặp lại. `crm_lead_crud_contract.py --check` và audit
dependency cũng đạt. Đóng task sau khi owner của điểm nối tích hợp và chạy lại
các ca nghiệm thu trên revision dự kiến phát hành.
