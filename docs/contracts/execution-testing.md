# Hợp đồng Execution và Testing

Các chữ ký **đề xuất** là biên giữa các module, không phải API đã có. ID là stable ID phân biệt chữ hoa/thường; revision tham chiếu digest Business IR bất biến. Lỗi kiểm tra có dạng `Diagnostic(code, refId, sourcePath?, details?)`; không đưa secret vào diagnostic hay artifact. Các ca nghiệm thu dưới đây là yêu cầu, không phải kết quả test mới.

## EX-02

- **Đang có:** `FlowContractBinder.Bind(JsonElement manifest, FeatureMethodRegistry registry) → IReadOnlyList<BusinessFlow>?`; Flow v1 có input/output có kiểu, node/edge, callable version chính xác và legacy preview opt-in; dùng lại [binder](../../src/BusinessForge.ModelGen/Binding/Flows/FlowContractBinder.cs), [Flow IR](../../src/BusinessForge.ModelGen/IR/Flows/FlowContracts.cs).
- **Đề xuất:** `ExecutionGraphValidator.Validate(BusinessFlow flow) → Result<ValidatedGraph, Diagnostic[]>`. Output gồm `orderedNodeIds, dependenciesByNode, resolvedInputPorts, writeSetsByNode`, thứ tự ổn định theo ID. Không emit nếu thấy node không tới được, cycle, đọc output không chi phối consumer, write-set song song trùng/không xác định; cycle kèm đầy đủ đường đi. Legacy preview không được truyền sang runtime.
- **Nghiệm thu:** graph hợp lệ cho cùng thứ tự qua lần compile lặp; test dangling/unreachable node, cycle, read-before-write, hai nhánh ghi cùng resource. [Blueprint](../merlin/tasks/EX-02.md)

## EX-03

- **Đang có:** `AsyncPipelineEmitter.Partition(IReadOnlyList<AsyncPipelineNode> graph, int maxDegree = 4)` và `EmitAwaitedHandler(string handlerName, IReadOnlyList<AsyncPipelineNode> graph, int maxDegree = 4) → string`; dùng lại [emitter](../../src/BusinessForge.ModelGen/Emitters/AsyncPipelineEmitter.cs) và [executor](../../src/BusinessForge.ModelGen/Execution/AsyncPipeline/AsyncPipelineExecutor.cs).
- **Đề xuất:** `AsyncFlowMapper.Map(ValidatedGraph graph, PipelineLimits limits) → Result<AsyncPipelineNode[], Diagnostic[]>`; limits gồm số tác vụ đồng thời và ngân sách node/kết quả. Chỉ stage song song cho node độc lập; không chia sẻ DbContext giữa nhánh; gom kết quả theo node ID; propagate CancellationToken và chặn stage ghi sau lỗi/hủy. Node không có mapper trả `UNSUPPORTED_NODE`, không sinh mã placeholder.
- **Nghiệm thu:** build mã sinh Release; chạy tuần tự/parallel từ Flow IR, đo concurrency, kiểm kết quả không đổi khi thứ tự hoàn thành đảo, không ghi sau lỗi/hủy. [Blueprint](../merlin/tasks/EX-03.md)

## EX-04

- **Đã triển khai:** `EnqueueAsync(JobScheduleRef schedule, DateTimeOffset fireTimeUtc, ScheduledJobPayload payload, CancellationToken ct) → Task<ContractResult<ScheduledJobId>>`; `ClaimAsync(WorkerId worker, TimeSpan lease, CancellationToken ct) → Task<JobClaim?>`; `RunAsync(JobClaim claim, CancellationToken ct) → Task<JobOutcome>`. Payload chứa workspace/project, handler ID/version và revision; claim mang `jobId, attempt, fence, leaseUntilUtc`; outcome `Completed | RetryScheduled(nextAtUtc) | DeadLetter(code)`.
- Giữ khóa idempotency unique theo workspace/project/schedule/occurrence UTC; lần enqueue lặp trả job ID cũ nếu payload giống, từ chối nếu khác. Worker không được ghi outcome nếu lease/fence cũ; backoff và số lần thử hữu hạn. Scheduler chỉ phát occurrence, không lưu job trong RAM.
- **Nghiệm thu:** restart vẫn thấy job; hai worker không có hai claim hợp lệ đồng thời; lease hết hạn được thu hồi, worker cũ bị từ chối; retry/dead-letter kiểm bằng clock giả. [Blueprint](../merlin/tasks/EX-04.md)

## EX-05

- **Đề xuất:** `ExternalClientBinder.Bind(OperationRef op, ApiSpecSnapshot spec) → Result<ClientBinding, Diagnostic[]>`; `IExternalOperation<TRequest,TResponse>.InvokeAsync(TRequest input, InvocationScope scope, CancellationToken ct) → Task<Result<TResponse, ExternalFailure>>`. Binding gồm spec digest, operation ID, kiểu request/response, credential ref, timeout, chính sách retry/circuit; outcome lỗi `Timeout | CircuitOpen | RemoteRejected | Unavailable | InvalidResponse | MissingCredential`.
- Dùng transport/generated client có kiểu; lấy credential theo scope lúc chạy, không lưu vào source/trace/fixture. Retry có giới hạn, chỉ khi idempotent hoặc operation hỗ trợ khóa chống trùng; ct hủy ngay, không chuyển thành lỗi retry. Dùng fixture hoặc fake HTTP khi kiểm thử, không gọi dịch vụ thật.
- **Nghiệm thu:** operation/schema không khớp fail khi bind; kiểm timeout, 429, 5xx, circuit, credential vắng và thao tác không idempotent không retry. [Blueprint](../merlin/tasks/EX-05.md)

## EX-06

- **Tái sử dụng:** [callable registry](../../src/BusinessForge.ModelGen/Binding/FeatureMethodRegistry.cs) và [rule binder](../../src/BusinessForge.ModelGen/Binding/RuleBinder.cs) làm nguồn signature và validation metadata; không đồng nhất chúng với DI runtime.
- **Đề xuất:** `ExtensionBindingValidator.Resolve(ExtensionSlot slot, IReadOnlyList<ExtensionRegistration> registrations) → Result<ExtensionBinding, Diagnostic[]>`; `IExtensionHandler<TInput,TOutput>.InvokeAsync(TInput input, ExtensionContext context, CancellationToken ct) → Task<Result<TOutput, ExtensionFailure>>`. Slot yêu cầu stable ID/version, service key, chữ ký, scope và kind `method|validator`; context chứa workspace/project/actor và trace ID.
- Không tìm thấy/trùng binding, sai kiểu/scope/lifetime hoặc validator thiếu fixture (khi mô phỏng) là lỗi rõ; validator reject trả mã rule và chặn persist. Không resolve qua tên kiểu do manifest cung cấp.
- **Nghiệm thu:** resolve đúng một scoped handler, tách scope giữa workspace, validator lỗi không ghi DB; custom source còn nguyên qua regen. [Blueprint](../merlin/tasks/EX-06.md)

## EX-07

- **Đề xuất:** `IOutboxWriter.AppendAsync(OutboxEnvelope message, CancellationToken ct) → Task<AppendOutcome>` trong transaction nghiệp vụ của caller; `IOutboxDispatcher.DispatchAsync(OutboxClaim claim, CancellationToken ct) → Task<DispatchOutcome>`; `IInbox.TryRecordAsync(MessageId id, ConsumerId consumer, CancellationToken ct) → Task<bool>` dùng cùng transaction với hiệu ứng consumer.
- Envelope gồm message ID ổn định, workspace/project, command key, event type/version, payload, trace/correlation IDs. Unique key tenant + command; cùng key khác payload là conflict. Dispatcher chỉ ghi sent sau ACK và fence hợp lệ; chấp nhận gửi lại, consumer dedup; log transition/attempt không lưu payload nhạy cảm.
- **Nghiệm thu:** rollback không sinh outbox; request trùng không sinh event thứ hai; crash sau publish trước ACK dẫn tới redelivery nhưng chỉ một hiệu ứng consumer; assert trace và dead-letter. [Blueprint](../merlin/tasks/EX-07.md)

## T-01

- **Đang có:** [WorkflowScenarioSimulator](../../src/BusinessForge.ModelGen/Execution/Scenarios/WorkflowScenarioSimulator.cs), CLI `--validate-only true --workflow-scenario <case.json>`. Input `id, irDigest, workflowId, featureId, givenState, input, expected{state,errorCode}, fixtures[{featureId,version,allowed}]`; output `mode, caseId, status, expected, actual?, reason?, trace[]`. Preview chỉ đánh giá workflow; exit code 0 không đồng nghĩa case pass.
- **Đề xuất:** `SaveAsync(ScenarioDraft draft, RevisionDigest expectedRevision, CancellationToken ct) → Task<VersionedAcceptanceCase>`; `RuleSimulator.Run(VersionedAcceptanceCase testCase, BusinessIrSnapshot ir, FixtureSet fixtures) → SimulationResult`. Case bổ sung stable rule IDs, profile, fixture refs và Given/When/Then; trace so sánh expected/actual theo step. Revision xung đột hoặc rule/field ref sai fail trước lưu; thiếu fixture hoặc rule không hỗ trợ trả `unsupported`. Chạy fixture không có tác động bên ngoài.
- **Nghiệm thu:** Converted → AssignLead trả `LEAD_TERMINAL`; đổi rule không đổi expected, re-pin revision có chủ ý và thấy mismatch; UI lưu/chạy độc lập, focus lỗi; thiếu fixture không pass. [Blueprint](../merlin/tasks/T-01.md)

## T-02

- **Đề xuất:** `DomainTestEmitter.BindCases(IReadOnlyList<VersionedAcceptanceCase> cases, BusinessIrSnapshot ir) → Result<TestPlan, Diagnostic[]>`; `Emit(TestPlan plan, TestFramework framework) → GeneratedTestBundle`. Plan chứa caseId, digest, typed arrange/act/assert, rule/feature refs và fixture IDs; bundle gồm nguồn `.g.cs`, framework/package pin và index `caseId → testName/path`.
- Mục tiêu NUnit cho test sinh ra, không chuyển bộ [xUnit hiện tại](../../tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj). Chặn case trùng, thiếu expected, fixture không resolve hoặc kiểu lệch; fake clock/cancellation, không mở DB/mạng trong unit test; output ổn định theo ID.
- **Nghiệm thu:** build generated test project Release; ca hợp lệ pass và cố tình thay business rule làm đúng test fail; hai lần generation byte-identical. [Blueprint](../merlin/tasks/T-02.md)

## T-04

- **Đề xuất:** `JourneyFixture.ResetAsync(ProjectRevision project, TestRunId run, CancellationToken ct) → Task<JourneySession>`; `JourneyRunner.RunAsync(BrowserJourney journey, JourneySession session, CancellationToken ct) → Task<JourneyResult>`. Journey có role, fixture revision, step có stable ID và action có allowlist (`navigate/click/fill/assertText/assertHttp`); result chứa step expected/actual, duration, artifact ref khi fail.
- Tái sử dụng [browser smoke](../../tests/E2E/studio-revision-real-browser-smoke.cjs); mỗi journey dùng browser context và dữ liệu riêng, health/step timeout hữu hạn, không ghi password/token vào output. Không có browser khi suite bắt buộc thì gate không đạt.
- **Nghiệm thu:** chạy browser thật qua UI/API với role cho phép và role bị từ chối, cô lập workspace, lưu trace đã lọc khi fail. [Blueprint](../merlin/tasks/T-04.md)

## T-05

- **Đang có:** [verify.sh](../../scripts/verify.sh) và [quality gate integration test](../../tests/Integration/test_quality_gate.py) là điểm tích hợp.
- **Đề xuất:** `TestProfileRunner.Resolve(TestProfile profile, CapabilitySnapshot capabilities) → SuitePlan`; `RunAsync(SuitePlan plan, CancellationToken ct) → Task<GateReport>`. Plan ghi profile/revision, SDK/Docker/browser, suite ID/command/timeout/required; report ghi verdict, suite `passed|failed|skipped|blocked|timedOut`, exit code và TRX/JSON artifact ref.
- Required skip/blocked/failed/timeout không đủ publish; optional được phép bỏ qua nhưng phải ghi lý do. Không chạy command tùy ý từ manifest; command resolve từ registry. Profile mặc định không im lặng hạ mức do thiếu capability.
- **Nghiệm thu:** chuyển 2 profile cho suite plan đúng, thiếu prerequisite bắt buộc bị chặn, lỗi/skip/timeout phản ánh trong report; profile full chỉ xanh khi tất cả required chạy thật. [Blueprint](../merlin/tasks/T-05.md)

## T-06

- **Đề xuất:** `AssertRegenerationAsync(RegenerationCase fixture, CancellationToken ct) → Task<RegenerationReport>`; `RunConcurrentScenarioAsync(ConcurrencyCase scenario, CancellationToken ct) → Task<ConcurrencyReport>`. Regen input gồm snapshot, seed, một mutation và allowlist output; report ghi path, owner và hash trước/sau. Concurrency case gồm operation, worker count, barrier, revision/seed; report ghi committed/rejected/claimed, hiệu ứng và invariant violations.
- Regen lần hai không đổi byte; lần ba chỉ đổi generated paths cho phép, không sửa custom/handwritten. Concurrency dùng kết nối/context riêng, barrier có timeout, kiểm bằng context mới sau commit và dữ liệu cô lập. Làm nền trên [quality gate](../../docs/15-quality-gates.md) và [PostgreSQL fixture của T-03](../merlin/tasks/T-03.md), không chạy vào DB dev.
- **Nghiệm thu:** xác minh hash qua ba lần generate; ghi lặp/claim cạnh tranh không nhân hiệu ứng; conflict có mã dự kiến; report đủ seed và thao tác để tái hiện. [Blueprint](../merlin/tasks/T-06.md)
