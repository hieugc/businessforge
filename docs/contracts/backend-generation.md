# Hợp đồng backend và thực thi bộ sinh

Phạm vi: 9 phiếu BE/AR chưa DONE trong [registry](../../tasks/tasks.json). **Đang có**
chỉ API hoặc điểm tích hợp đã tồn tại; **Đề xuất** là chữ ký để triển khai,
không phải chức năng đã chạy. Căn cứ: [blueprint kiến trúc](../14-architecture-engine-blueprint.md)
và [quy trình dependency-first](../13-dependency-first-code-generation.md).

### Kiểu dùng chung

Tái sử dụng `GenerationPlan` hiện hành, không thêm bản sao: bước có ID, adapter
ID/version, dependencies và input/output refs; output do bước sở hữu phải nằm
trong root của project. Ở các chữ ký đề xuất, `StagingWorkspace` chỉ chứa root
của lần chạy, không phải đường dẫn người gọi tùy chọn; `Diagnostic` có
`Code, Severity, Message, RelativePath?, BusinessId?`. SHA-256 bên dưới là 64
ký tự hex thường và tính trên byte thực tế hoặc canonical JSON được xác định
trong hợp đồng liên quan. Các operation bất đồng bộ nhận `CancellationToken ct`;
lỗi/cancel không chuyển kết quả thành `Passed`.

## BE-01

[preflight đang có](../../scripts/scaffold_preflight.py).
**Đang có:** `new-generated-app.sh SLUG --preflight` kiểm archive chính thức,
license và layout trong staging; khi policy chặn, không restore/build/publish.
`--businessforge-starter` là nhánh riêng, không phải template upstream đã chuẩn hóa.

**Đề xuất:** `ScaffoldAsync(ScaffoldRequest request, StagingWorkspace stage, CancellationToken ct) → ScaffoldReceipt`;
`VerifyTemplateAsync(ScaffoldReceipt scaffold, StagingWorkspace stage, CancellationToken ct) → ScaffoldVerification`.
Request gồm slug, profile, template ID/version/SHA và các output đã khai báo.
Receipt gồm origin, template pin, layout digest, file generator sở hữu, và
chẩn đoán. Verification tách locked restore, license graph trực tiếp/transitive,
Release build và health smoke, mỗi kết quả có trạng thái riêng.

Archive không khớp, đích đã tồn tại, package ngoài chính sách hoặc gate chưa
chạy đều chặn publish. Chuẩn hóa AutoMapper/MediatR bị chặn theo chính sách
sang Mapster/direct DI, không cấp phép ngầm. **Nghiệm thu:** hai lần chạy cùng
fixture cho cùng layout; không đổi một byte custom trong root đã có; báo cáo
dependency tree xác nhận không kéo package bị chặn.

### Opt-in normalized Clean Architecture starter

```bash
bash scripts/new-generated-app.sh crm --normalized-cleanarchitecture
python3 tests/Integration/normalized_scaffold_smoke.py
```

The opt-in uses the MIT 10.8.0 package digest and projects its four core
project shells into the versioned GenerationPlan. It carries no upstream
runtime packages, AppHost/Shared/ServiceDefaults project, targets, post-actions,
or application source. BusinessForge emits the typed handlers and exposes
explicit DI registrations. Generated read DTOs use pinned Mapster 10.0.14
(MIT) with explicit field maps; navigation properties cannot leak into them.

A starter can leave staging only after locked NuGet restore, dependency
license checks for NuGet and installed npm packages, backend and frontend
Release builds, and a bounded loopback health probe. Architecture report
records source digests, removed references, audit counts and verification.
The original upstream preflight and separate SDK starter remain unchanged.
No already-existing destination is overwritten; this is not deployment or
a production-ready business app.

## BE-02

[runtime](../../scripts/runtime_generation.py) ·
[POST](../../scripts/validated_creation.py) · [PUT](../../scripts/validated_update.py).
**Đang có:** bộ sinh ASP.NET Core/EF cho các shape được hỗ trợ; PUT Catalog
dùng `If-Match`, kiểm tra atomic và trả 412 khi ETag cũ. Không suy từ slice
này rằng mọi entity đều có đủ CRUD.

**Đề xuất:** `CrudEmission Emit(FeatureContract feature, BoundEntity entity, OutputPlan outputs)`
→ DTO allow-list, handlers DI, minimal endpoints và OpenAPI operation ổn định.
`ICrudHandler<TRequest,TResult>.HandleAsync(TRequest request, ActorScope actor, CancellationToken ct) → Task<CrudResult<TResult>>`.
Binding tách DTO Create/Get/List/Update/Delete; request ghi chỉ nhận field
được khai báo, URL là nguồn khóa; list có limit/order ổn định và cursor hoặc
paging đã khai báo. Handler lọc workspace/quyền trước count và paging, không
trả resource ngoài scope. Điều kiện phiên bản được kiểm ở EF write, không
chỉ kiểm trong bộ nhớ. Duy trì 412 cho HTTP precondition ở Catalog; các
phiên bản domain conflict nếu không dùng HTTP precondition theo contract
endpoint. **Nghiệm thu:** tạo Lead, list ổn định, hai update dùng cùng version
chỉ một thành công; workspace khác không fetch được Lead.

### Explicit optimistic DELETE

A generated DELETE requires a declared workspace write and its own Delete
grant. It reuses the corresponding GET/PUT route and ETag, accepts just
the UUID route key, and will not generate deletes for mapped relationships.
The final PostgreSQL delete compares the original candidate fields, so
concurrent attempts cannot both delete the same row. Old/wildcard versions
cannot skip checks. Like the existing PUT this is content-based versioning,
not a monotonic database revision token.

`python3 tests/Integration/generated_delete_smoke.py` verifies HTTP
authentication, cross-workspace and role rejection, missing/stale If-Match,
two competing deletes, and 404 after the winner. No DELETE is inferred for
existing manifests, and this slice alone does not complete broader CRUD.

## BE-03

[compile/emitter đang có](../../scripts/runtime_generation.py).
**Đang có:** `compile_actions(ir)` và `emit_action_contracts(ir, actions)`,
request records, `IBusinessActionHandler<TRequest,TResponse>` và các interface
theo feature được sinh. Không coi declaration là endpoint đã hoạt động.

**Đề xuất:** `ActionBinding Bind(CustomFeature feature, BoundIo inputOutput, HandlerKey handler)`;
`Task<ActionResult<TResponse>> HandleAsync(TRequest input, BusinessActionContext context, CancellationToken ct)`
là chữ ký đích tại boundary handler; nếu interface sinh hiện tại khác kiểu
return, dùng adapter và không phá extension hiện có. Binding gồm feature ID,
opId, route/method, kiểu request/response, permission và DI key. Resolver
`VerifyBindings(bindings, services) → Diagnostic[]` chạy trước phát hành;
thiếu/trùng implementation hoặc opId chặn phát hành. Handler kiểm quyền,
validate, nạp resource trong scope, commit side effects theo transaction
của use case; không sinh logic tùy tiện hoặc ghi đè lớp developer-owned.
**Nghiệm thu:** hai feature dùng cùng service vẫn giữ hai opId chính xác;
regenerate giữ nguyên custom handler; bỏ registration khiến verify thất bại.

### Handler readiness preflight

For each typed generated action the registration extension exposes a
`Demand<Action>Handler(IServiceProvider)` method. It resolves the handler
and all required invariant descriptors in a fresh DI scope without invoking
the action. Missing or inconsistent registrations reject readiness. The
runtime-capabilities report names the verifier. The generated scoped DI smoke
checks both an installed fixture action and an uninstalled AssignLead.
This does not expose a public action route or complete AssignLead behaviors.

## BE-04

[FluentValidation emitter](../../scripts/fluent_validation_emitter.py) ·
[HTTP/PostgreSQL smoke](../../tests/Integration/generated_unique_validation_smoke.py).
**Đang có:** `emit_fluent_validator(entity_type, method, rules)`, kiểm tra
required/email và ánh xạ vi phạm unique trong các write shape được hỗ trợ.

**Đề xuất:** `ValidationEmission Emit(BoundRuleSet rules, FeatureContract target)` tạo
`IValidator<TCommand>`, danh sách dependency và mã lỗi ổn định theo rule ID.
`ICustomValidationRule<TCommand>.EvaluateAsync(TCommand command, ValidationContext context, CancellationToken ct) → Task<IReadOnlyList<RuleViolation>>`;
violation gồm rule ID, field, code, message an toàn. Handler chạy FluentValidation
`ValidateAsync` trước ghi, giữ domain invariants trong domain và kiểm lại
trên aggregate trước commit; vi phạm unique do cạnh tranh ánh xạ cùng mã
lỗi nghiệp vụ, không lộ lỗi DB. Thiếu custom binding hoặc mapping không hỗ
trợ không được làm thành validator bỏ qua lỗi. **Nghiệm thu:** email sai
và field required rỗng trả đúng hai lỗi, không có row; tranh chấp unique
trả cùng business code đã công bố.

### Stored entity validation by action

Feature-scoped scalar rules no longer leak into the entity-wide CRUD validator.
A bound scalar rule for a supported custom action emits a FluentValidation
class behind `StoredBusinessActionValidation.Validate<Action>(entity)`.
The action must call it on the authoritative entity within the same
transaction as its mutation, after workspace and actor authorization. Rules
surface through the original stable ID, field, code and message.

The CRM assignment amount rule now has a real typed validator. Its generated
route and generic action registry remain fail-closed until the real BE-03
handler calls it; `storedActionValidators` reports what was emitted without
removing the unresolved runtime rule or claiming release readiness.

```bash
python3 -m unittest tests.Unit.test_backend_features tests.Unit.test_backend_feature_emitters
python3 tests/Integration/generated_stored_action_validation_smoke.py
```

The generated Release probe uses PostgreSQL 17 and a serializable fixture
transaction. It rejects -1 with LEAD_AMOUNT_MIN/AMOUNT_MIN without assigning,
accepts 0 and persists the authorized fixture mutation, and proves the rule
does not affect unrelated entity validation. It does not use the main DB,
expose a real route, or implement the HRM/background portions of AssignLead.

## BE-05

[transition emitter đang có](../../scripts/stateless_workflow_emitter.py).
**Đang có:** ModelGen sinh cấu hình Stateless và DOT. Guard async dùng adapter có kiểu do caller đăng ký theo stable ID. Store PostgreSQL sinh sẵn chỉ chạy khi host gọi rõ và cung cấp policy, workspace database và expected xmin; lưu state + audit trong cùng transaction.

**Đề xuất:** `WorkflowEmission Emit<TState,TTrigger>(BoundWorkflow workflow, GuardRegistry guards)`
tạo Stateless config/graph với state, trigger, guard và entry/exit được bind.
`Task<TransitionResult<TState>> FireAsync(TransitionCommand<TTrigger> command, ActorScope actor, CancellationToken ct)`
nhận entity ID, trigger, expected version; trả state/version mới hoặc lỗi
typed. Transition xử lý aggregate đã được authorize và load trong scope;
thiếu guard, trigger sai state hoặc guard từ chối không ghi. State/event
commit cùng transaction; stale version không phát event lần hai.
**Nghiệm thu:** Qualify đổi New → Qualified, không hợp lệ ở Converted; hai
request chạy đua chỉ có một lần đổi state.

## BE-07

[inventory/carry-forward](../../scripts/generation_artifacts.py).
**Đang có:** `inventory(root)`, `verify_inventory(root, record)`,
`carry_custom_source(previous, stage, project_id)`; tạo revision ở đích mới
và giữ original. Không đồng nghĩa có cập nhật in place an toàn.

**Đề xuất:** `ChangeSet Plan(OwnershipManifest previous, ProposedOutputs next, ActualInventory actual)`;
`Task<ApplyReceipt> ApplyAsync(ChangeSet changes, string expectedBaseDigest, CancellationToken ct)`.
ChangeSet ghi relative path, owner, expected/current/proposed digest, loại
Create/Update/Unchanged/Stale/Conflict. Apply lấy lock, kiểm lại baseline và
conflict, stage toàn revision và chỉ publish khi hoàn chỉnh; không ghi file
custom, không xóa stale ngoài ownership, không theo symlink. Receipt gồm
revision digest, applied paths và lỗi/chẩn đoán. **Nghiệm thu:** lần sinh
hai không có diff, file custom đã sửa giữ nguyên byte; lỗi giữa publish
chỉ để lại revision cũ hoặc mới đầy đủ.

## AR-03

[registry/runner](../../scripts/execution_graph.py) ·
[async staging](../../scripts/async_execution_graph.py).
**Đang có:** `AdapterRegistry`, `GenerationOrchestrator` và `ProcessRunner`;
starter đã có adapter cho các bước triển khai, không có nghĩa toàn bộ
adapter dưới đây đã hỗ trợ.

**Đề xuất:** `IGenerationAdapter.ExecuteAsync(GenerationStepContext context, CancellationToken ct) → Task<GenerationStepResult>`;
`Resolve(string adapterId, string version) → IGenerationAdapter`;
`ExecuteAsync(GenerationPlan plan, StagingWorkspace stage, CancellationToken ct) → Task<GenerationResult>`.
Context có pinned plan/step, staging root, input và output refs cho bước;
result trả file đã xác minh (path, SHA, size), diagnostics và exit outcome.
`RunAsync(CommandId id, IReadOnlyList<string> argv, RelativePath cwd, TimeSpan timeout, CancellationToken ct) → Task<ProcessResult>`
chỉ nhận allowlist, argv literal, cwd trong staging, log capped; không nối
shell. Resolve mọi adapter trước ghi, chạy DAG deterministic, cấm output
ngoài khai báo, chuyển apply sang BE-07. Các adapter mục tiêu tái sử dụng
dotnet templates, NJsonSchema, Scriban, EF/dotnet-ef, NSwag và toolchain đã
audit. **Nghiệm thu:** bước phụ thuộc chạy đúng thứ tự; thiếu adapter hoặc
lỗi/cancel không publish; metacharacter vẫn là argv literal.

### Registry theo profile và toolchain

`starter_adapter_registry.execute_starter_plan` nhận callbacks đã có, đối chiếu profile ID/version và digest của toolchain, rồi dùng `AdapterRegistry` và `GenerationOrchestrator` để thực thi đúng DAG. Mỗi step kiểm quyền sở hữu các output khai báo và trả SHA-256 cùng kích thước sau khi chạy. Không thêm dependency hay đăng ký capability thiếu emitter.

Điểm ghép trong `scripts/generate_application.py` thuộc Dot. Gọi `execute_starter_plan(plan, stage, profile=json.loads(profile_snapshot), toolchain=TOOLCHAIN_SNAPSHOT, adapters=StarterAdapters(...))` với bảy callbacks đang có. Phần kiểm toàn bộ file ngoài khai báo còn cần đồng bộ GenerationPlan và ownership với BE-07. `test_starter_adapter_registry`, `test_execution_graph` và `test_async_execution_graph` đạt 21/21. Smoke trên manifest thư viện qua điểm gọi tạm trong process chạy đủ bảy callback starter thật, so khớp SHA-256 của cây source và biên nhận giữa hai lần chạy.

## AR-04

[layout checker đang có](../../scripts/generation_artifacts.py).
**Đang có:** `check_layout(root, projects, references)` kiểm reference,
source boundary, imports/dependency cấm và phát report; không phải biên dịch
ngữ nghĩa MSBuild/Roslyn cho mọi rule.

**Đề xuất:** `Task<BuildReport> BuildAsync(GenerationPlan plan, StagingWorkspace stage, CancellationToken ct)`;
`Task<ArchitectureReport> ValidateAsync(GenerationPlan plan, StagingWorkspace stage, BuildReport build, CancellationToken ct)`.
BuildReport ghi cấu hình Release, target statuses, toolchain/exit diagnostics;
ArchitectureReport ghi profile/toolchain/plan digest, checked projects/rules
và diagnostics tương đối có file/line/column khi có. MSBuild cung cấp graph
thực; Roslyn kiểm namespace, source boundaries, bounded-context isolation,
project cycles, forbidden packages/platform references, và cấm endpoint tạo
DbContext trực tiếp. Nếu project/required analyzer không chạy, gate là
Failed/NotRun, không Passed; report tách khỏi kết quả build/test.
**Nghiệm thu:** fixture hợp lệ pass, thêm Domain → Infrastructure tạo
diagnostic ổn định và block publish ngay cả khi fixture compile được.

## AR-05

[worker/interface](../../src/BusinessForge.ControlApi/Workers/GenerationWorker.cs) ·
[starter executor](../../src/BusinessForge.ControlApi/Workers/ApplicationStarterGenerationExecutor.cs) ·
[artifact store](../../src/BusinessForge.ControlApi/Persistence/GenerationArtifactStore.cs).
**Đang có và phải giữ:** `Task<IReadOnlyCollection<GenerationArtifactInput>> IGenerationExecutor.GenerateAsync(GenerationJob job, CancellationToken cancellationToken)`.
Worker giữ claim, lease, fencing, retry và terminal state; executor starter
tùy chọn không tuyên bố production-ready khi generated tests NotRun.

**Đề xuất:** hoàn thiện executor qua cùng interface, không tạo worker mới.
`Task<IReadOnlyCollection<GenerationArtifactInput>> CollectAsync(GenerationResult result, StagingWorkspace stage, CancellationToken ct)`
chỉ công bố source thành công sau khi các gate bắt buộc pass. Đầu vào là
manifest/profile/toolchain/options snapshot đã pin trên job; stage tách theo
workspace/job/attempt; không đọc settings có thể đổi hoặc chạm production DB/GitHub.
Đầu ra gồm exact inputs, canonical plan, source ZIP, build/conformance/test
reports và generation result, kèm SHA/size. Lease loss/cancel/fence không
được Complete; store xác minh hash/size, không lộ secrets, workspace khác
nhận 404. **Nghiệm thu:** job CRM tạo source Release build và báo cáo thật;
artifact tải ra khớp SHA, khác workspace nhận 404; retry cùng key/input trả
cùng job, đổi input conflict, lần chạy mất lease không publish.
