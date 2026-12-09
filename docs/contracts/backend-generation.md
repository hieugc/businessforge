# Hợp đồng backend và thực thi bộ sinh

> Historical implementation notes below may refer to retired Python tools. Use the current [CLI reference](../guides/cli.md) and check source before running older examples.

Phạm vi: 9 phiếu BE/AR chưa DONE trong [registry](../../tasks/tasks.json). **Đang có**
chỉ API hoặc điểm tích hợp đã tồn tại; **Đề xuất** là chữ ký để triển khai,
không phải chức năng đã chạy. Căn cứ: [blueprint kiến trúc](../architecture/engine-blueprint.md)
và [quy trình dependency-first](../architecture/generation/dependency-and-generation-policy.md).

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

preflight đang có.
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

The [normalized export and its probe](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/contracts/backend-generation.md) are historical. For a supported SDK starter, use `bash scripts/run-feature.sh business/projects/crm.json --output /tmp/bf-crm-starter`.

The opt-in uses the MIT 10.8.0 package digest and projects its four core
project shells into the versioned GenerationPlan. It carries no upstream
runtime packages, AppHost/Shared/ServiceDefaults project, targets, post-actions,
or application source. BusinessForge emits the typed handlers and exposes
explicit DI registrations. Generated read DTOs use pinned Mapster 10.0.14
(MIT) with explicit field maps; navigation properties cannot leak into them.

A starter can leave staging only after locked NuGet restore, dependency
license checks for NuGet and installed npm-registry packages, backend and frontend
Release builds, and a bounded loopback health probe. Architecture report
records source digests, removed references, audit counts and verification.
The original upstream preflight and separate SDK starter remain unchanged.
No already-existing destination is overwritten; this is not deployment or
a production-ready business app.

## BE-02

[runtime](../../src/BusinessForge.Engine/Generation/Emitters/RuntimeGeneration.cs) ·
[POST](../../src/BusinessForge.Engine/Generation/Emitters/ValidatedCreateEmitter.cs) · [PUT](../../src/BusinessForge.Engine/Generation/Emitters/ValidatedUpdateDeleteEmitter.cs).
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

The [historical Delete probe](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/contracts/backend-generation.md) verified HTTP
authentication, cross-workspace and role rejection, missing/stale If-Match,
two competing deletes, and 404 after the winner. No DELETE is inferred for
existing manifests, and this slice alone does not complete broader CRUD.

## BE-03

[compile/emitter đang có](../../src/BusinessForge.Engine/Generation/Emitters/RuntimeGeneration.cs).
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

### HTTP adapter opt-in

Use `--enable-http-action FEATURE_ID` (repeat to select multiple actions)
or `generate(..., http_action_ids=[...])`. The generated App.Web Program
registers and maps only these adapters at startup; without explicit selection,
no custom action is mapped. The developer supplies the implementation of
`BusinessActionEndpoints.RegisterCustomHandlers(IServiceCollection services)`
as an optional partial method in `src/App.Web/Custom/`. The generated preflight
refuses to start with a missing or inconsistent handler/invariant registration.
Use `dotnet run --project src/App.Web -- --verify-actions` in the generated
directory to run this same startup check without listening on a port or
executing handlers. A startup check validates mappings and DI; it does not
exercise an external API or prove the business action is production-ready.
One workspace `Execute` grant, a unique POST/opId, a URL UUID key and an
allow-listed JSON body of required UUID/string fields are required. The URL
is the only source of the entity key. The adapter rejects missing or extra
properties, checks workspace and role before invoking an action, and returns
canonical rule IDs and codes on validation failure. All DI checks run before
the first route is mapped. `customActionHttpAdapters` reports what generated
startup is configured to map, not a running deployment.

The Release TestServer fixture maps two actions to one shared service,
checks route names, authentication/workspace/role and negative JSON cases,
proves missing registration prevents any route from mapping, and verifies
the carried custom implementation is unchanged after regeneration.
`CRM.LEADS.ASSIGN` is not opted in; `Update` does not imply `Execute`,
and this adapter does not register HRM, Notify or transaction-owned invariants.

The [historical probes](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/contracts/backend-generation.md) are evidence for an earlier revision, not commands for this checkout.

### Chính sách người nhận AssignLead

Thay bước kiểm điều kiện bằng HRM bằng danh sách thành viên đang hoạt động
của cùng workspace. Chỉ actor có vai trò `Editor` hiện tại được gán Lead;
token cũ không đủ. Người nhận cần cả tài khoản lẫn membership đang hoạt
động trong workspace đó. Không cần vai trò Editor cho người nhận.

ControlApi cung cấp một phép kiểm chỉ đọc trên danh bạ hiện có:

`GET /api/workspace/members/{memberId}/assignment-eligibility`

Trả `204` nếu đủ điều kiện; người nhận không tồn tại, đã ngừng hoạt động
hoặc thuộc workspace khác đều trả cùng `404`. Caller chưa đăng nhập nhận
`401`; caller không còn là Editor trong workspace nhận `403`. Endpoint
không trả hồ sơ người dùng và không cache kết quả.

CRM độc lập dùng đường dẫn HTTPS ControlApi đã cấu hình trước, không đọc
file identity hoặc giữ khóa ký của ControlApi. Hai route nhận bearer dành
cho ControlApi và xác nhận lại với API danh bạ. Quyền và workspace lấy từ
kết quả đã xác thực, không lấy từ header do người gọi gửi. Không theo chuyển
hướng và không coi timeout hay lỗi danh bạ là đủ điều kiện.

```bash
bash scripts/run-feature.sh business/projects/crm.json \
  --output /tmp/bf-crm-assignment \
  --http-action CRM.LEADS.ASSIGN
```

App sinh ra đọc `Auth__ControlApiBaseUrl` (HTTPS, kết thúc bằng `/`),
`Auth__WorkspaceId` và connection string PostgreSQL của workspace. Các route
query hiện có vẫn dùng cấu hình issuer riêng. Trước khi triển khai, review
và áp dụng migration cộng thêm
[`001_execution_outbox.sql`](../../src/BusinessForge.Infrastructure/Persistence/Outbox/Migrations/001_execution_outbox.sql)
vào schema CRM của workspace; generator không áp migration tự động.

1. `GET /api/leads/{leadId}/assignment-version?ownerId={ownerId}`
   lấy ETag sau khi xác thực quyền và người nhận.
2. `POST /api/leads/{leadId}/assign` với JSON `{"ownerId":"…"}`, bearer
   ControlApi và `If-Match` từ GET. Trả `204` và ETag mới, hoặc `412` khi cũ.
3. Lưu Lead và ghi `crm.lead.assigned` vào outbox EX-07 trong cùng giao dịch.
   Lỗi ghi outbox rollback Lead; xuất sự kiện và gửi thông báo là việc của
   worker, không chạy trong request.

Smoke trong [lịch sử BE-03](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/contracts/backend-generation.md#be-03) từng kiểm
app sinh ra, ControlApi với danh bạ fixture, xmin, outbox và rollback.
Mặc định dùng PostgreSQL 17 tạm. Khi chạy có chủ đích với `BF_ASSIGN_DEV_PG`,
probe chỉ chấp nhận database dev đã định danh trên loopback và tạo/xóa
schema test riêng. Không ghi bản ghi nghiệp vụ có sẵn.

## BE-04

FluentValidation emitter ·
HTTP/PostgreSQL smoke.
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

The opt-in CRM `AssignLead` route checks the actor and recipient through
ControlApi. The generated `AssignLeadPostgresStore` then checks xmin and
validates the current Lead with FluentValidation before any write. It
preserves rule ID, field and error code, and commits Notify in the same
transaction. Required/email and database-unique validation on supported
CRUD shapes, and exact async invariant registration on supported custom
actions, were exercised in Release. The active starter uses [BusinessValidationEmitter](../../src/BusinessForge.ModelGen/Emitters/BusinessValidationEmitter.cs). BE-08's emitter contract must be validated separately before switching implementations.

The [historical probes](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/contracts/backend-generation.md) are evidence for an earlier revision, not commands for this checkout.

The Release probe exercises the **generated store** with disposable
PostgreSQL 17. It checks workspace/actor denial, stale and concurrent xmin,
an unknown Lead, the original error for -1, eligibility denial, and a
forced rollback after writing the fixture Notify row. A zero amount
commits the owner change and one Notify row together. Unrelated CRUD
validation stays unchanged. No production HRM, outbox or main database
is used.

## BE-05

[transition emitter đang có](../../src/BusinessForge.Engine/Generation/Emitters/StatelessWorkflowEmitter.cs).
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

[inventory/carry-forward](../../src/BusinessForge.Engine/Generation/GenerationArtifacts.cs).
Sinh revision vào thư mục mới bằng generator chính thức. Nếu đã có bản
đang dùng, truyền `--previous-source <output-root>/<project>` để generator mang
theo mã `Custom/` và ghi SHA-256 của các byte đó vào biên nhận nguồn.

1. `BusinessForge.Cli diff-starter <project> <generated-root> <output-root> <plan-root>`
   đối chiếu ownership, SHA-256 và revision đang dùng; in changeSetId và baseDigest.
2. Sau khi duyệt, chạy `BusinessForge.Cli apply <plan-root> <changeSetId> <baseDigest> <key>`.
   Apply khóa theo project, kiểm lại baseline và staging rồi hoán đổi nguyên
   thư mục. Cùng key và change set trả `AlreadyApplied`; baseline sai hoặc
   staged file hỏng không thay bản đang dùng.

Không tự xóa file cũ, đổi quyền sở hữu file Custom hay sửa biên nhận
kiến trúc. Hoán đổi chạy trên macOS/Linux với filesystem hỗ trợ; nơi
không hỗ trợ thì từ chối thay vì cập nhật từng file.

Bằng chứng sinh lại và giữ Custom ở [lịch sử BE-07](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/contracts/backend-generation.md#be-07). CLI .NET có regression cho staging thiếu hoặc bị đổi: `dotnet run --project tools/BusinessForge.Cli -c Release -- --verify`.

## BE-08

[ModelGen validator emitter](../../src/BusinessForge.ModelGen/Emitters/ValidatorEmitter.cs)
implements `IGeneratedValidatorEmitter.Emit(FeatureContract, IReadOnlyList<RuleContract>, IReadOnlyList<PlannedOutput>) → BackendEmission`.
Its source-emission tests do not prove that a generated application uses
the output. The starter uses BusinessValidationEmitter; verify parity before switching it to another emitter.

- Bind to the actual generated request/entity types, assign a unique
  planned output to each validator, and reject missing bindings or collisions.
- Wire validation before writes, require executable async invariants, and
  keep PostgreSQL constraint names mapped to the existing stable wire errors.
- Build and run Release fixtures with C# output: required/email/min/max,
  duplicate unique values (including racing writes), and denied or
  unregistered async rules. Verify deterministic regeneration against the
  same canonical input and unchanged runtime behavior relative to BE-04.
  Switch the generator only after those checks; do not emit duplicate validators.

## AR-03

[registry/runner](../../src/BusinessForge.Engine/Generation/ExecutionGraph.cs) ·
async staging.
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

`StarterAdapterRegistry.ExecuteStarterPlan` nhận callbacks đã có, đối chiếu profile ID/version và digest của toolchain, rồi dùng `AdapterRegistry` và `GenerationOrchestrator` để thực thi đúng DAG. Mỗi step kiểm quyền sở hữu các output khai báo và trả SHA-256 cùng kích thước sau khi chạy. Không thêm dependency hay đăng ký capability thiếu emitter.

[ApplicationGenerator](../../src/BusinessForge.Engine/Generation/ApplicationGenerator.cs) gọi registry .NET với bảy adapter. Hai lượt Inventory cũ ở [lịch sử AR-03](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/contracts/backend-generation.md#ar-03); đó không phải kết quả hiện hành. Trước khi công bố, toàn bộ cây staging phải
khớp các output đã khai báo (kể cả output tùy chọn theo biến thể) hoặc
danh sách file Custom đã mang qua từ bản trước. File lạ hoặc đường dẫn
trùng khi không phân biệt hoa thường chặn publish; không đổi cây đang dùng.
Biên nhận của các bước đại diện cho thời điểm adapter hoàn thành; source
inventory là SHA-256 cuối sau khi các bước đã bổ sung project references.

## AR-04

[layout checker đang có](../../src/BusinessForge.Engine/Generation/GenerationArtifacts.cs).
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
