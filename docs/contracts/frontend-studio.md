# Interface cho frontend sinh tự động và BusinessForge Studio

Frontend trong starter React/Vite (`FE`) khác Studio điều khiển (`ST`). **Hiện có** là chữ ký hoặc hành vi trong source; **Đề xuất** chỉ là interface để triển khai, không phải endpoint hoặc package đã có. `ManifestV1` bên dưới là alias tài liệu cho [schema nguồn](../../business/schema/project-manifest-v1.schema.json); không tạo DTO thứ hai. Với Studio, dùng lại các kiểu `Session`, `Project`, `ProjectManifest`, `ProjectRevision`, `GenerationJob` và `ArtifactRef` từ [session-api.ts](../../src/BusinessForge.Studio/src/shared/session-api.ts). Request mạng nhận `AbortSignal`; không cập nhật UI bằng response của phiên/workspace đã đổi. Quyền ghi luôn do server kiểm tra.

## FE-01

[Blueprint](../merlin/tasks/FE-01.md) · [QueryShell](../../src/BusinessForge.ModelGen/templates/frontend/QueryShell.tsx) · [Frontend emitter](../../scripts/frontend_generation.py).

- **Hiện có:** `readRoute(): Route | null`, `resourceUrl(featureId: string, id?: string, edit?: boolean): string`. URL fragment theo feature ID: list, `/new`, `/<uuid>`, `/<uuid>/edit`; chỉ sinh màn hình ghi nếu manifest có operation và API xác nhận quyền ghi.
- **Đề xuất:** `buildRoutes(resources: readonly ResourceDescriptor[], capabilities: CapabilitySnapshot): RouteTable`; `AppShell(props: {routes: RouteTable; auth: AuthProvider}): ReactElement`. `AuthProvider.check(signal): Promise<SessionState>`, `beginSignIn(returnRoute: Route): Promise<void>`; return route là route nội bộ đã chuẩn hóa, không nhận URL ngoài. Tái dùng `ResourceDescriptor` từ metadata đã sinh; không tạo thêm nguồn route.
- **Lỗi & nghiệm thu:** route trùng bị chặn lúc sinh; URL/UUID hoặc operation không hợp lệ → NotFound; 401 giữ return route, 403 không mount màn hình ghi; kiểm cold detail qua login, Back/Forward, mobile menu đóng/trả focus, route không khai báo trả NotFound. Đánh giá Refine/React Router trước khi thay phần hiện có; không giả định đã cài. OIDC chưa hoàn tất.

## FE-02

[Blueprint](../merlin/tasks/FE-02.md) · [OpenAPI/TS emitter](../../scripts/runtime_api_contracts.py) · [Unit tests](../../tests/Unit/test_openapi_client.py).

- **Hiện có:** `emit_openapi_spec(ir, queries, details=()) -> dict`, `emit_typescript_client(ir, queries, details=(), creates=(), updates=()) -> str`; generator gắn thêm schema Create/Update từ emitter tương ứng. `createApiClient(baseUrl, getAccessToken, fetchImpl?).request<T>(path, init?, signal?): Promise<T>`, `ApiError(status, message, body)`. Không coi generic `request<T>` là SDK operation được sinh bởi NSwag.
- **Đề xuất:** `GenerateClient(OpenApiArtifact source, NswagConfig config, OutputPath output, CancellationToken ct) -> ClientGenerationResult`. Input gồm OpenAPI JSON đã parse, digest, cấu hình công cụ pin trong repo; output gồm files TS đã sinh, digest nguồn/đầu ra và diagnostics. `ApiTransport.fetch(input: RequestInfo | URL, init?: RequestInit, signal?: AbortSignal): Promise<Response>` là seam dùng lại; giữ bearer, cancellation, HTTP status, ProblemDetails và correlation ID khi server có trả.
- **Lỗi & nghiệm thu:** hợp đồng không hợp lệ, `operationId` trùng, tool sai phiên bản hoặc file đích không hợp lệ → không publish. Cùng spec/config sinh file giống nhau; contract test kiểm method, DTO, bearer, abort, ETag/If-Match và lỗi field; không hand-code DTO song song với OpenAPI.

## FE-03

[Blueprint](../merlin/tasks/FE-03.md) · [CreateForm](../../src/BusinessForge.ModelGen/templates/frontend/CreateForm.tsx) · [EditForm](../../src/BusinessForge.ModelGen/templates/frontend/EditForm.tsx) · [Real browser smoke](../../tests/E2E/generated_create_real_smoke.py).

- **Hiện có:** list trả `Page<T>` (bao gồm `canCreate?` nếu capability hỗ trợ); detail `GET` trả row, ETag và `X-BusinessForge-Can-Update` khi có update; create `POST` → 201; edit `PUT` gửi `If-Match` → 200 + ETag mới. Request/response theo OpenAPI đã sinh, không tự đặt tên trường khác.
- **Đề xuất:** `buildFieldView(field: FieldMetadata, mode: 'list'|'create'|'edit'|'detail'): ColumnDef | FieldSpec` chiếu kiểu và writable/required từ model/contract; `ResourceForm(props: {resource: ResourceDescriptor; mode: 'create'} | {resource: ResourceDescriptor; mode: 'edit'; id: string}): ReactElement`; `list(options: {page:number; pageSize:number; filters?: readonly Filter[]; sort?: readonly Sort[]}, signal: AbortSignal): Promise<Page<Row>>` chỉ gửi filter/sort hỗ trợ trong spec. Tích hợp lookup giới hạn theo scope, đánh giá tái dùng Refine.
- **Lỗi & nghiệm thu:** 400 gắn lỗi đúng field, 403 không mở mutation trái quyền, 412 giữ draft và không tự retry PUT, 428 không lưu thiếu version. Kiểm cả danh sách/chi tiết thật, required/enum/lookup theo metadata và hành vi phân trang/empty/loading; flow cập nhật phải hiển thị phiên bản vừa lưu, không báo thành công nếu API thất bại.

## FE-04

[Blueprint](../merlin/tasks/FE-04.md) · [QueryShell](../../src/BusinessForge.ModelGen/templates/frontend/QueryShell.tsx) · [Generated HTTP policies](../../scripts/runtime_http.py).

- **Hiện có:** API xác thực workspace + grant cho list/detail/mutation. Có `canCreate` và header update ở FE-03; chưa phải snapshot quyền cho toàn bộ menu. Chưa mặc định điều hướng có workflow action.
- **Đề xuất:** `loadCapabilities(signal: AbortSignal): Promise<CapabilitySnapshot>`, với `CapabilitySnapshot = {workspaceId:string; revision:string; entries: readonly {featureId:string; action: GrantAction; allowed:boolean}[]}` (`GrantAction` lấy từ manifest). `visibleResources(resources: readonly ResourceDescriptor[], caps: CapabilitySnapshot): ResourceDescriptor[]`; `availableTransitions(record: WorkflowRecordRef, signal: AbortSignal): Promise<readonly TransitionCapability[]>`; `invokeTransition(command: {record: WorkflowRecordRef; transitionId:string; expectedVersion:string; idempotencyKey:string}, signal: AbortSignal): Promise<WorkflowTransitionResult>` chỉ khi backend publish operation từ workflow contract.
- **Lỗi & nghiệm thu:** default deny khi chưa nhận quyền; đổi workspace xóa cache cũ, 401 yêu cầu login, 403 refresh quyền, 409/412 yêu cầu nạp trạng thái mới; test hai vai trò/two workspaces và deep link trực tiếp không vượt quyền. Button workflow không tự suy diễn từ role hoặc trạng thái hiển thị.

## FE-05

[Blueprint](../merlin/tasks/FE-05.md) · [Extension contract](../../src/BusinessForge.ModelGen/templates/frontend/extension-contracts.ts) · [Inventory & carry-forward](../../scripts/generation_artifacts.py) · [Regeneration smoke](../../tests/Integration/frontend_extension_smoke.py).

- **Hiện có:** `defineExtensions<T extends ExtensionRegistry>(value: T & Record<Exclude<keyof T, Slot>, never>): ExtensionRegistry` kiểm slot type; `resolveExtension<K extends SlotKind>(registry, featureId, kind)` trả component phù hợp hoặc `undefined`. Slot hiện có `<featureId>.list/.detail`, dùng props trong source. Một entrypoint `frontend/src/Custom/extensions.ts[x]` export `extensions`; regen yêu cầu `--previous-source` và `--verify`.
- **Đề xuất:** `validateExtensions(previous: SlotInventory, next: SlotInventory, bindings: ExtensionRegistry): ExtensionValidation`, với danh mục slot key + version props, diagnostics theo key, và phân loại removed/added/incompatible. Slot create/edit/field chỉ thêm khi kiểu props FE-03 được chốt. Fallback mặc định khi không bind hoặc render lỗi; không gọi slot phụ thuộc app khác.
- **Lỗi & nghiệm thu:** key không tồn tại hoặc props sai → fail verified build; sửa đè generated owner, entrypoint trùng hoặc path ngoài allowlist → từ chối trước publish. Kiểm bytes Custom giữ nguyên qua lần regen, slot bị xóa không publish và custom component lỗi render có fallback. Render boundary không bao phủ module evaluation/async handler.

## ST-01

[Blueprint](../merlin/tasks/ST-01.md) · [Studio session API](../../src/BusinessForge.Studio/src/shared/session-api.ts) · [Project endpoints](../../src/BusinessForge.ControlApi/Endpoints/ProjectEndpoints.cs) · [Settings contract](../../src/BusinessForge.Application/Features/Projects/ProjectContracts.cs).

- **Hiện có:** `login(username, password, signal?, fetcher?): Promise<Session>`, `listProjects(token, signal?, fetcher?): Promise<Project[]>`, `createProject(token, draft, signal?, fetcher?): Promise<Project>`. Settings `GET/PUT /api/projects/{projectId}/settings` dùng `ProjectSettings`; settings này chưa chứa repository binding hoặc CAS.
- **Đề xuất:** `useProjectCatalog(session: Session, signal?: AbortSignal): ProjectCatalogState` gồm projects, loading, lỗi, reload; `loadRepositoryBinding(projectId: string, signal): Promise<Versioned<RepositoryBinding> | null>`; `saveRepositoryBinding(projectId: string, binding: RepositoryBinding, expectedVersion: string, signal): Promise<Versioned<RepositoryBinding>>`. Binding tái dùng contract Git của G-02; không lưu token trong project settings.
- **Lỗi & nghiệm thu:** 401 kết thúc phiên, 403 không sửa, 404 không tiết lộ project khác scope, 409 giữ input và tải phiên bản mới để so sánh; khi chưa có binding hiển thị trạng thái riêng. Kiểm hai workspace không thấy chéo, abort khi đổi workspace, mở project hợp lệ và cập nhật binding theo phiên bản.

## ST-03

[Blueprint](../merlin/tasks/ST-03.md) · [Revision gateway](../../src/BusinessForge.Studio/src/features/business-definition/project-revision-gateway.ts) · [Compiler](../../src/BusinessForge.ModelGen/Compilation/ManifestCompiler.cs).

- **Hiện có, dùng lại:** `ProjectRevisionGateway.load(token, projectId, signal): Promise<ProjectManifest>` và `commit(token, projectId, baseRevisionId, canonicalSnapshot, digest, signal): Promise<ProjectRevision>`. Server kiểm semantic trước khi commit. Không thêm endpoint chỉ để lưu riêng một rule.
- **Đề xuất:** `buildRuleDraft(model: ManifestV1, proposed: RuleSelection): Result<ManifestV1['rules'][number], readonly Diagnostic[]>`; selection gồm `featureId`, target field ID, operator và operand. `applyFeatureRuleEdit(model: ManifestV1, change: FeatureRuleEdit): Result<ManifestV1, readonly Diagnostic[]>`; command phân biệt upsert/remove theo ID, giữ selection và mọi ID không sửa. Operand theo wire type/schema, không ép chuỗi locale thành kiểu số ngầm.
- **Lỗi & nghiệm thu:** ID/dependency không tồn tại, toán tử/operand sai type hoặc trùng ID → diagnostic theo path; server 422 hiển thị theo field, 409 giữ draft, 503 không ghi revision. Kiểm một rule sai bị chặn và một rule đúng round-trip thành cùng feature ID qua revision mới.

## ST-04

[Blueprint](../merlin/tasks/ST-04.md) · [Manifest schema](../../business/schema/project-manifest-v1.schema.json) · [Project revision endpoints](../../src/BusinessForge.ControlApi/Endpoints/ProjectEndpoints.cs) · [OpenAPI emitter](../../scripts/runtime_api_contracts.py).

- **Hiện có, dùng lại:** định nghĩa `feature.api`, input/output và rules từ schema; revision POST gọi validator phía server. OpenAPI emitter tổng hợp operation đã hỗ trợ; giao diện designer/preview trực tiếp chưa có.
- **Đề xuất:** `buildOperationPreview(model: ManifestV1, featureId: string): Result<OperationPreview, readonly Diagnostic[]>` gồm method/path/operationId, binding path/query/body, response và rule mapping; đối chiếu với OpenAPI của cùng digest, phân biệt preview cục bộ với kết quả compiler. `validateDraft(request: {projectId:string; baseRevisionId:string|null; canonicalSnapshot:string; digest:string}, signal: AbortSignal): Promise<ValidationResult>` chỉ đọc, không commit; Save gọi gateway revision hiện có.
- **Lỗi & nghiệm thu:** route+method/operationId trùng, path param không khai báo, mapping field/rule lỗi → diagnostic đúng path; validation không khả dụng không được coi pass. Kiểm preview khớp OpenAPI, validate không ghi revision, và lưu không ghi đè khi base revision đã đổi.

## ST-05

[Blueprint](../merlin/tasks/ST-05.md) · [RevisionComparison](../../src/BusinessForge.Studio/src/features/business-definition/RevisionComparison.tsx) · [History endpoints](../../src/BusinessForge.ControlApi/Endpoints/ProjectEndpoints.cs).

- **Hiện có:** draft/head comparison khi stale và lịch sử revision theo project. `GET /api/projects/{projectId}/revisions/{revisionId}` trả `ProjectRevision`, dùng chính sách Editor và scope project/workspace. Chưa có quyền phê duyệt revision trong UI này.
- **Đề xuất:** `buildPermissionDiff(before: ManifestV1, after: ManifestV1): PermissionDiff`; khóa row gồm roleId, featureId, action, scopeKind và scopeFieldId khi có; trả before/after, nhóm thêm/bớt/mở rộng/thu hẹp và role inheritance ảnh hưởng. `approveRevision(request: {projectId:string; revisionId:string; digest:string; expectedHeadRevisionId:string}, signal: AbortSignal): Promise<ApprovalReceipt>`; actor lấy từ phiên server và receipt có revision/digest/actor/thời điểm. Xem diff không đồng nghĩa approve.
- **Lỗi & nghiệm thu:** 403 actor không có quyền, 404 lịch sử sai scope, 409 digest/head đã đổi thì mở lại diff và không ghi audit phê duyệt nhầm. Kiểm thay scope và role inheritance hiện đúng; revision đúng được audit theo digest, Viewer/cross-workspace không đọc được lịch sử.

## ST-06

[Blueprint](../merlin/tasks/ST-06.md) · [GenerationExplorer](../../src/BusinessForge.Studio/src/features/generation/GenerationExplorer.tsx) · [Generation endpoints](../../src/BusinessForge.ControlApi/Endpoints/GenerationEndpoints.cs).

- **Hiện có:** `getGenerationJob(token, jobId, signal?, fetcher?): Promise<GenerationJob>`, `getArtifactJson(token, jobId, artifactId, signal?, fetcher?): Promise<unknown>`, `artifactDownload(...): Promise<Blob>`. Explorer đọc metadata, JSON preview và tải file từ API; không lấy đường dẫn phía server làm input. Hiện tại không tự poll liên tục hay dựng source tree từ mọi file.
- **Đề xuất:** `useGenerationJob(session: Session, jobId: string, options?: {pollMs:number}): JobViewState`; trả phase thực, status terminal, artifactRefs đã publish. `openArtifact(request: {jobId:string; artifactId:string; expectedSha256:string; view:'json'|'text'|'download'}, signal: AbortSignal): Promise<ArtifactPreview>`; view kết quả build/test đọc report theo schema, giữ NotRun khác Failed và không suy diễn từ stdout.
- **Lỗi & nghiệm thu:** 401 sign-out, 403/404 scope/artifact, SHA khác → stale, preview quá ngưỡng hoặc binary → chỉ tải có kiểm quyền. Kiểm polling hủy khi đổi job hoặc terminal, chạy hai workspace không cross-read, render report không thực thi code và link source line chỉ hiện khi artifact có mapping thật.
