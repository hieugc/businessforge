# Hợp đồng Execution và Testing

> Historical implementation notes below may refer to retired Python tools. Use the current [CLI reference](../guides/cli.md) and check source before running older examples.

Các chữ ký **đề xuất** là biên giữa các module, không phải API đã có. ID là stable ID phân biệt chữ hoa/thường; revision tham chiếu digest Business IR bất biến. Lỗi kiểm tra có dạng `Diagnostic(code, refId, sourcePath?, details?)`; không đưa secret vào diagnostic hay artifact. Các ca nghiệm thu dưới đây là yêu cầu, không phải kết quả test mới.

## EX-02

- **Đang có:** `FlowContractBinder.Bind(JsonElement manifest, FeatureMethodRegistry registry) → IReadOnlyList<BusinessFlow>?`; Flow v1 có input/output có kiểu, node/edge, callable version chính xác và legacy preview opt-in; dùng lại [binder](../../src/BusinessForge.ModelGen/Binding/Flows/FlowContractBinder.cs), [Flow IR](../../src/BusinessForge.ModelGen/IR/Flows/FlowContracts.cs).
- **Đề xuất:** `ExecutionGraphValidator.Validate(BusinessFlow flow) → Result<ValidatedGraph, Diagnostic[]>`. Output gồm `orderedNodeIds, dependenciesByNode, resolvedInputPorts, writeSetsByNode`, thứ tự ổn định theo ID. Không emit nếu thấy node không tới được, cycle, đọc output không chi phối consumer, write-set song song trùng/không xác định; cycle kèm đầy đủ đường đi. Legacy preview không được truyền sang runtime.
- **Nghiệm thu:** graph hợp lệ cho cùng thứ tự qua lần compile lặp; test dangling/unreachable node, cycle, read-before-write, hai nhánh ghi cùng resource.

## EX-03

- **Đang có:** `AsyncPipelineEmitter.Partition(IReadOnlyList<AsyncPipelineNode> graph, int maxDegree = 4)` và `EmitAwaitedHandler(string handlerName, IReadOnlyList<AsyncPipelineNode> graph, int maxDegree = 4) → string`; dùng lại [emitter](../../src/BusinessForge.ModelGen/Emitters/AsyncPipelineEmitter.cs) và [executor](../../src/BusinessForge.ModelGen/Execution/AsyncPipeline/AsyncPipelineExecutor.cs).
- **Đề xuất:** `AsyncFlowMapper.Map(ValidatedGraph graph, PipelineLimits limits) → Result<AsyncPipelineNode[], Diagnostic[]>`; limits gồm số tác vụ đồng thời và ngân sách node/kết quả. Chỉ stage song song cho node độc lập; không chia sẻ DbContext giữa nhánh; gom kết quả theo node ID; propagate CancellationToken và chặn stage ghi sau lỗi/hủy. Node không có mapper trả `UNSUPPORTED_NODE`, không sinh mã placeholder.
- **Nghiệm thu:** build mã sinh Release; chạy tuần tự/parallel từ Flow IR, đo concurrency, kiểm kết quả không đổi khi thứ tự hoàn thành đảo, không ghi sau lỗi/hủy.

### Kiểm chứng runtime từ Business IR

`AsyncFlowCompiler` lấy snapshot từ `ManifestCompiler`, dùng lại `ExecutionGraphValidator`, `IAsyncFlowMapper` và `AsyncPipelineExecutor`. `CompiledAsyncFlow` bind callable theo ID, version và contract trong scope do consumer cung cấp. Giữ phụ thuộc dữ liệu qua các điểm fork/join. Hàm `pure` độc lập được chạy song song, các read có thể dùng cùng DbContext chạy tuần tự. Runtime hỗ trợ Flow tuyến tính và fork/join, báo lỗi với `if`, `switch` và legacy preview.

Không thêm package hay sửa generated output. Test `CompiledAsyncFlowTests` dùng manifest thư viện qua compiler thật, kiểm giới hạn song song, kết quả theo node ID, lỗi/hủy chặn ghi, callable thiếu và ngân sách kết quả. Bộ Release EX-02/03 đạt 16/16. Starter độc lập đã nối đường sinh này. Dùng `dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --filter FullyQualifiedName~CompiledAsyncFlowTests` cho test compiler/runtime trong repo. Smoke app độc lập cũ nằm trong [lịch sử](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/contracts/execution-testing.md). Caller
truyền resolver theo scope; không tự bật HTTP, background hay external Flow.

## EX-04

- **Đã triển khai:** `EnqueueAsync(JobScheduleRef schedule, DateTimeOffset fireTimeUtc, ScheduledJobPayload payload, CancellationToken ct) → Task<ContractResult<ScheduledJobId>>`; `ClaimAsync(WorkerId worker, TimeSpan lease, CancellationToken ct) → Task<JobClaim?>`; `RunAsync(JobClaim claim, CancellationToken ct) → Task<JobOutcome>`. Payload chứa workspace/project, handler ID/version và revision; claim mang `jobId, attempt, fence, leaseUntilUtc`; outcome `Completed | RetryScheduled(nextAtUtc) | DeadLetter(code)`.
- Giữ khóa idempotency unique theo workspace/project/schedule/occurrence UTC; lần enqueue lặp trả job ID cũ nếu payload giống, từ chối nếu khác. Worker không được ghi outcome nếu lease/fence cũ; backoff và số lần thử hữu hạn. Scheduler chỉ phát occurrence, không lưu job trong RAM.
- **Nghiệm thu:** restart vẫn thấy job; hai worker không có hai claim hợp lệ đồng thời; lease hết hạn được thu hồi, worker cũ bị từ chối; retry/dead-letter kiểm bằng clock giả.

### Opt-in recurring runtime

[Quartz 3.22.12](https://www.nuget.org/packages/Quartz/3.22.12) (Apache-2.0) calculates timezone-aware
cron fires. It does not own the queue or execute handlers. PostgreSQL persists
the last accepted occurrence for each immutable schedule. A poll catches up at
most 32 missed occurrences per schedule in UTC order; deployments with multiple
replicas and a crash between enqueue and cursor update safely replay the same
occurrence. Changing cron, zone, start, revision or input requires a new
schedule ID. Stop the old schedule first; already queued jobs are not removed.
Use the same schedule settings on replicas. This release implements ordered
catch-up, not a second misfire policy.

A separate .NET BackgroundService loop executes due jobs with a bounded lease.
The handler must deduplicate effects using the stable job ID. Dead letters
store a safe reason; the trace ID is that job GUID in compact form. The service
requires an explicit code-registered `IScheduledDomainJobHandler` per pinned
handler ID/version and will not start without the required migration. No
BackgroundJob Flow node, arbitrary handler resolution, default handler, or
public scheduling endpoint is enabled by this change.

Deployment (only against a reviewed target):
1. Supply `ConnectionStrings__DomainJobs` via the deployment secret store.
   Apply the EF-generated, additive migration explicitly from the Release
   artifact: `dotnet BusinessForge.ControlApi.dll --migrate-domain-jobs`.
   The context owns `__DomainJobMigrations`; it does not share migration history
   with metadata. Normal startup never modifies the schema.
2. Register an approved handler in the host, then set `DomainJobs:Enabled`
   and `DomainJobs:Schedules`. Each entry contains `WorkspaceId`, `ProjectId`,
   `ScheduleId`, `Cron` (Quartz syntax), `Zone` (e.g. `Asia/Ho_Chi_Minh`),
   `StartsAtUtc` (UTC at whole-second precision), `HandlerId`,
   `HandlerVersion`, `RevisionDigest` (SHA-256), and optional `PayloadJson`
   (object, no credentials). Absent settings leave the runtime off.

Verify in Release against a disposable PostgreSQL 17:

```bash
dotnet test tests/BusinessForge.ControlApi.Tests -c Release \
  --filter 'FullyQualifiedName~DomainScheduleWorkerTests|FullyQualifiedName~PostgresScheduledJobDispatcherTests'
```

The hosted-worker fixture installs the real migration idempotently, runs two
replicas, restarts past two local-time occurrences, and checks five distinct
completed jobs/effects. It rejects a mismatched schedule fingerprint and a
missing handler. It does not apply migrations to the development database.

## EX-05

- **Đề xuất:** `ExternalClientBinder.Bind(OperationRef op, ApiSpecSnapshot spec) → Result<ClientBinding, Diagnostic[]>`; `IExternalOperation<TRequest,TResponse>.InvokeAsync(TRequest input, InvocationScope scope, CancellationToken ct) → Task<Result<TResponse, ExternalFailure>>`. Binding gồm spec digest, operation ID, kiểu request/response, credential ref, timeout, chính sách retry/circuit; outcome lỗi `Timeout | CircuitOpen | RemoteRejected | Unavailable | InvalidResponse | MissingCredential`.
- Dùng transport/generated client có kiểu; lấy credential theo scope lúc chạy, không lưu vào source/trace/fixture. Retry có giới hạn, chỉ khi idempotent hoặc operation hỗ trợ khóa chống trùng; ct hủy ngay, không chuyển thành lỗi retry. Dùng fixture hoặc fake HTTP khi kiểm thử, không gọi dịch vụ thật.
- **Nghiệm thu:** operation/schema không khớp fail khi bind; kiểm timeout, 429, 5xx, circuit, credential vắng và thao tác không idempotent không retry.

### Kiểm chứng client và resilience

`ExternalClientEmitter` kiểm SHA-256 của JSON canonical, resolve đúng `operationId` trong OpenAPI 3.0 và dùng NSwag 14.7.1 sinh client C# và DTO. Slice hiện nhận schema JSON và một mã thành công cụ thể. Ownership phần sinh thuộc NSwag. Infrastructure dùng `HttpClientFactory` và `Microsoft.Extensions.Http.Resilience` 10.4.0. Logic BusinessForge giới hạn việc replay ghi qua giao kèo `x-businessforge-idempotency-key` và lấy credential theo invocation scope. Registry host cấu hình URL HTTPS và provider credential.

`ExternalHttpOperationTests` đạt Release 6/6 với HTTP giả. Một client NSwag sinh trong thư mục tạm đã compile Release và trả DTO có kiểu sau một lần 503 và một lần thành công. Audit dependency đạt. Còn ghép binding vào đường sinh app và map lỗi giải mã của adapter cụ thể.

## EX-06

- **Tái sử dụng:** [callable registry](../../src/BusinessForge.ModelGen/Binding/FeatureMethodRegistry.cs) và [rule binder](../../src/BusinessForge.ModelGen/Binding/RuleBinder.cs) làm nguồn signature và validation metadata; không đồng nhất chúng với DI runtime.
- **Đề xuất:** `ExtensionBindingValidator.Resolve(ExtensionSlot slot, IReadOnlyList<ExtensionRegistration> registrations) → Result<ExtensionBinding, Diagnostic[]>`; `IExtensionHandler<TInput,TOutput>.InvokeAsync(TInput input, ExtensionContext context, CancellationToken ct) → Task<Result<TOutput, ExtensionFailure>>`. Slot yêu cầu stable ID/version, service key, chữ ký, scope và kind `method|validator`; context chứa workspace/project/actor và trace ID.
- Không tìm thấy/trùng binding, sai kiểu/scope/lifetime hoặc validator thiếu fixture (khi mô phỏng) là lỗi rõ; validator reject trả mã rule và chặn persist. Không resolve qua tên kiểu do manifest cung cấp.
- **Nghiệm thu:** resolve đúng một scoped handler, tách scope giữa workspace, validator lỗi không ghi DB; custom source còn nguyên qua regen.

## EX-07

- **Đề xuất:** `IOutboxWriter.AppendAsync(OutboxEnvelope message, CancellationToken ct) → Task<AppendOutcome>` trong transaction nghiệp vụ của caller; `IOutboxDispatcher.DispatchAsync(OutboxClaim claim, CancellationToken ct) → Task<DispatchOutcome>`; `IInbox.TryRecordAsync(MessageId id, ConsumerId consumer, CancellationToken ct) → Task<bool>` dùng cùng transaction với hiệu ứng consumer.
- Envelope gồm message ID ổn định, workspace/project, command key, event type/version, payload, trace/correlation IDs. Unique key tenant + command; cùng key khác payload là conflict. Dispatcher chỉ ghi sent sau ACK và fence hợp lệ; chấp nhận gửi lại, consumer dedup; log transition/attempt không lưu payload nhạy cảm.
- **Nghiệm thu:** rollback không sinh outbox; request trùng không sinh event thứ hai; crash sau publish trước ACK dẫn tới redelivery nhưng chỉ một hiệu ứng consumer; assert trace và dead-letter.

### Kiểm chứng outbox/inbox trên PostgreSQL

`PostgresOutboxTransaction` dùng `DbTransaction` hiện có của producer hoặc consumer. PostgreSQL xử lý khóa unique theo scope và command, cùng inbox dedup theo scope, consumer và message ID. `PostgresOutboxDispatcher` claim bằng `FOR UPDATE SKIP LOCKED`, kiểm fence khi cập nhật và giữ nguyên message ID qua các lần giao. Trace activity mang message ID, trace/correlation ID và attempt. Dùng ADO.NET và Testcontainers PostgreSQL 4.10.0 đã có, vì cơ chế này cần dùng chung transaction nghiệp vụ và không yêu cầu thêm broker.

`OutboxDeliveryTests` đạt Release 3/3 với PostgreSQL 17 tạm. Ca kiểm gồm rollback producer và inbox, ghi lặp đồng thời, hai worker tranh claim, mất ACK, trace và dead-letter. Migration SQL additive được tách riêng và chỉ áp dụng trong fixture. Còn ghép publisher và dispatcher vào host đã chọn.

## T-01

- **Đang có:** [WorkflowScenarioSimulator](../../src/BusinessForge.ModelGen/Execution/Scenarios/WorkflowScenarioSimulator.cs), CLI `--validate-only true --workflow-scenario <case.json>`. Input `id, irDigest, workflowId, featureId, givenState, input, expected{state,errorCode}, fixtures[{featureId,version,allowed}]`; output `mode, caseId, status, expected, actual?, reason?, trace[]`. Preview chỉ đánh giá workflow; exit code 0 không đồng nghĩa case pass.
- **Đề xuất:** `SaveAsync(ScenarioDraft draft, RevisionDigest expectedRevision, CancellationToken ct) → Task<VersionedAcceptanceCase>`; `RuleSimulator.Run(VersionedAcceptanceCase testCase, BusinessIrSnapshot ir, FixtureSet fixtures) → SimulationResult`. Case bổ sung stable rule IDs, profile, fixture refs và Given/When/Then; trace so sánh expected/actual theo step. Revision xung đột hoặc rule/field ref sai fail trước lưu; thiếu fixture hoặc rule không hỗ trợ trả `unsupported`. Chạy fixture không có tác động bên ngoài.
- **Nghiệm thu:** Converted → AssignLead trả `LEAD_TERMINAL`; đổi rule không đổi expected, re-pin revision có chủ ý và thấy mismatch; UI lưu/chạy độc lập, focus lỗi; thiếu fixture không pass.

## T-02

- **Đề xuất:** `DomainTestEmitter.BindCases(IReadOnlyList<VersionedAcceptanceCase> cases, BusinessIrSnapshot ir) → Result<TestPlan, Diagnostic[]>`; `Emit(TestPlan plan, TestFramework framework) → GeneratedTestBundle`. Plan chứa caseId, digest, typed arrange/act/assert, rule/feature refs và fixture IDs; bundle gồm nguồn `.g.cs`, framework/package pin và index `caseId → testName/path`.
- Mục tiêu NUnit cho test sinh ra, không chuyển bộ [xUnit hiện tại](../../tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj). Chặn case trùng, thiếu expected, fixture không resolve hoặc kiểu lệch; fake clock/cancellation, không mở DB/mạng trong unit test; output ổn định theo ID.
- **Nghiệm thu:** build generated test project Release; ca hợp lệ pass và cố tình thay business rule làm đúng test fail; hai lần generation byte-identical.

## T-04

- **Đề xuất:** `JourneyFixture.ResetAsync(ProjectRevision project, TestRunId run, CancellationToken ct) → Task<JourneySession>`; `JourneyRunner.RunAsync(BrowserJourney journey, JourneySession session, CancellationToken ct) → Task<JourneyResult>`. Journey có role, fixture revision, step có stable ID và action có allowlist (`navigate/click/fill/assertText/assertHttp`); result chứa step expected/actual, duration, artifact ref khi fail.
- Tái sử dụng [browser smoke](../../tests/E2E/studio-revision-real-browser-smoke.cjs); mỗi journey dùng browser context và dữ liệu riêng, health/step timeout hữu hạn, không ghi password/token vào output. Không có browser khi suite bắt buộc thì gate không đạt.
- **Nghiệm thu:** chạy browser thật qua UI/API với role cho phép và role bị từ chối, cô lập workspace, lưu trace đã lọc khi fail.

## T-05

- **Đang có:** [verify.sh](../../scripts/verify.sh) và quality gate integration test là điểm tích hợp.
- **Đề xuất:** `TestProfileRunner.Resolve(TestProfile profile, CapabilitySnapshot capabilities) → SuitePlan`; `RunAsync(SuitePlan plan, CancellationToken ct) → Task<GateReport>`. Plan ghi profile/revision, SDK/Docker/browser, suite ID/command/timeout/required; report ghi verdict, suite `passed|failed|skipped|blocked|timedOut`, exit code và TRX/JSON artifact ref.
- Required skip/blocked/failed/timeout không đủ publish; optional được phép bỏ qua nhưng phải ghi lý do. Không chạy command tùy ý từ manifest; command resolve từ registry. Profile mặc định không im lặng hạ mức do thiếu capability.
- **Nghiệm thu:** chuyển 2 profile cho suite plan đúng, thiếu prerequisite bắt buộc bị chặn, lỗi/skip/timeout phản ánh trong report; profile full chỉ xanh khi tất cả required chạy thật.

### Runner thử nghiệm có report JSON

`TestProfileRunner` implements the existing Application port. It accepts only
three profiles and reconstructs plans before executing them. The command
adapter dispatches only repository-owned commands with fixed argument lists,
never commands from an input manifest. Cancellation stops only the launched
suite tree and preserves completed results in the report.

| Profile | Suite | Required capabilities | Release eligible? |
|---|---|---|---|
| `unit` | Engine ArchitectureAndContractTests and BackendGateTests | .NET 10 SDK | No |
| `integration` | Same suite plus scheduled-job PostgreSQL integration tests | Docker | No |
| `full` | Existing `scripts/quality/full.sh`, including required browser smoke | Docker, Playwright module/browser, clean Git checkout | Only if every required suite passes |

Invoke from the repository root using a project's stored workspace ID, revision
ID, and manifest digest. They identify the requested revision in the report;
the tool does not query the revision store or grant publication permission.

```bash
bash scripts/quality/run-profile.sh unit "$WORKSPACE_ID" crm "$REVISION_ID" "$MANIFEST_SHA256" > /tmp/bf-unit-report.json
# Same runner through MSBuild:
BF_TEST_PROFILE=unit BF_TEST_WORKSPACE_ID="$WORKSPACE_ID" BF_TEST_PROJECT_ID=crm \
  BF_TEST_REVISION_ID="$REVISION_ID" BF_TEST_MANIFEST_SHA256="$MANIFEST_SHA256" \
  dotnet msbuild BusinessForge.Build.proj -t:VerifyTestProfile -nodeReuse:false
```

For `full`, set `BF_SMOKE_PLAYWRIGHT_MODULE` to an absolute module path with
Chromium available. The release candidate must be a clean checkout of the
same commit before and after the suite. Missing capabilities, failed/omitted
required suites and cancellation cannot return an eligible report. Shell logs
go to stderr and the JSON report to stdout; redirect it outside the checkout.
Existing push/CI checks and generation-worker publication rules remain unchanged.

Verification at a011a1a: 10 runner tests, 38 architecture cases, 5 PostgreSQL
integration cases, and full with Docker/Chromium and 199 .NET tests passed.
A dirty checkout returned TEST_CLEAN_COMMIT_REQUIRED.

## T-06

- **Đề xuất:** `AssertRegenerationAsync(RegenerationCase fixture, CancellationToken ct) → Task<RegenerationReport>`; `RunConcurrentScenarioAsync(ConcurrencyCase scenario, CancellationToken ct) → Task<ConcurrencyReport>`. Regen input gồm snapshot, seed, một mutation và allowlist output; report ghi path, owner và hash trước/sau. Concurrency case gồm operation, worker count, barrier, revision/seed; report ghi committed/rejected/claimed, hiệu ứng và invariant violations.
- Regen lần hai không đổi byte; lần ba chỉ đổi generated paths cho phép, không sửa custom/handwritten. Concurrency dùng kết nối/context riêng, barrier có timeout, kiểm bằng context mới sau commit và dữ liệu cô lập. Làm nền trên [quality gate](../operations/quality-gates.md) và [PostgreSQL fixture](../operations/authorization-and-test-profiles.md), không chạy vào DB dev.
- **Nghiệm thu:** xác minh hash qua ba lần generate; ghi lặp/claim cạnh tranh không nhân hiệu ứng; conflict có mã dự kiến; report đủ seed và thao tác để tái hiện.
