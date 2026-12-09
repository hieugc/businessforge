# Hợp đồng index và trực quan hóa code

Các chữ ký và artifact trên trang này là **đề xuất**, trừ dòng ghi rõ đã có. Phụ thuộc/trạng thái lấy từ [tasks.json](../../tasks/tasks.json), không cập nhật trạng thái ở đây. Các index chạy lúc build/kiểm tra, không tạo Control API thứ hai và không ghi vào source.

### Kiểu chung đề xuất (wire JSON)

- `RevisionRef = { projectId, repositoryId, commitSha, manifestSha256 }`. `projectId` là định danh trong workspace đã xác thực, không đủ để suy ra quyền đọc. `commitSha` là object ID đầy đủ đã xác minh; không dùng nhánh hoặc SHA viết tắt làm revision. `manifestSha256` là SHA-256 của snapshot canonical; không thay cho commit SHA.
- `SourceSpan = { path, startLine, startColumn, endLine, endColumn }`. Đường dẫn POSIX tương đối trong checkout; dòng/cột đánh số từ 1, cột tính theo UTF-16, cuối khoảng không bao gồm. Không chấp nhận đường dẫn tuyệt đối, symlink hoặc thoát khỏi cây nguồn; không trả đường dẫn máy.
- `SourceRef = { revision: RevisionRef, sourceSha256, span: SourceSpan, ownership }`; hash từ byte nguồn; `ownership` nhận `generated | custom-owned | scaffold | report | unknown`. Chỉ gán ownership dựa trên inventory/metadata đã kiểm, không suy từ tên file.
- `IndexDiagnostic = { code, severity, message, path?, symbolId? }`; `severity` là `warning | error`, nội dung không chứa secret hoặc đường dẫn tuyệt đối. Artifact có `schemaVersion: "1.0"`, revision, toolchain phiên bản ghim; serialize UTF-8, thứ tự ổn định theo ID rồi đường dẫn/span; không chứa giờ chạy hoặc thư mục tạm. Mã lỗi dưới đây là đề xuất.

## V-01

**Đề xuất:** `tools/BusinessForge.SymbolIndex/CSharpIndexer.cs`, tool build-time sau Release; đọc [BusinessForge.slnx](../../BusinessForge.slnx) bằng MSBuildWorkspace/Roslyn, không đoán symbol bằng regex. Phụ thuộc BE-01.

```text
IndexAsync(solutionPath: string, revision: RevisionRef, ct: CancellationToken)
    -> Task<CSharpSymbolIndex>
MapFeature(symbol: CSharpSymbolRef, mappings: OwnershipMap)
    -> FeatureBinding | Unmapped
CSharpSymbolIndex = { schemaVersion, revision, toolchain, status, symbols[], calls[], bindings[], diagnostics[] }
CSharpSymbolRef = { id, projectKey, kind, signature, declarations: SourceRef[] }
CallEdge = { callerId, calleeId?, at: SourceRef, resolution: resolved | ambiguous | unresolved }
FeatureBinding = { symbolId, stableFeatureId, operationId?, metadataSource }
```

Artifact `reports/csharp-symbol-index.json`. ID xác định từ ngôn ngữ, định danh project/assembly và canonical symbol signature của Roslyn: namespace, containing types, generic arity, thứ tự kiểu tham số, kiểu truyền `ref/out/in`; không dùng dòng hay tên hiển thị làm ID. Khai báo partial gom span; call không phân giải giữ diagnostic, không nối đoán. Binding chỉ nối bằng ID/ledger do generator cung cấp. Cây lệch revision trả `RevisionMismatch`; lỗi load project một phần trả `Partial` + `ProjectLoadFailed`, không coi như index đủ; hủy không công bố artifact hoàn chỉnh.

**Nghiệm thu:** hai overload cùng tên có ID/callee riêng; phân biệt generated và custom; hai lượt trên cùng snapshot/toolchain cho byte giống nhau; fixture thiếu tham chiếu hoặc project trả diagnostic có mã ổn định.

## V-02

**Đã có:** [TypeScript ghim ở Studio](../../src/BusinessForge.Studio/package.json). **Đề xuất:** `tools/BusinessForge.TypeScriptIndex/index.ts`, tái sử dụng TypeScript Compiler API, tôn trọng `tsconfig`, `paths`, project references; phụ thuộc FE-01.

```ts
function indexTypeScript(tsconfig: string, revision: RevisionRef, signal?: AbortSignal): Promise<TypeScriptIndex>;
function mapResource(resourceId: string, index: TypeScriptIndex, metadata: ResourceMetadata): ResourceBinding[];
type TypeScriptIndex = { schemaVersion: "1.0"; revision: RevisionRef; toolchain: string;
  status: "complete" | "partial"; symbols: TsSymbol[]; edges: TsEdge[]; bindings: ResourceBinding[]; diagnostics: IndexDiagnostic[] };
type TsSymbol = { id: string; modulePath: string; exportName?: string; qualifiedDeclaration: string;
  kind: "component" | "hook" | "operation" | "function" | "type"; source: SourceRef };
type TsEdge = { fromId: string; toId: string; kind: "imports" | "calls" | "renders"; at: SourceRef };
type ResourceBinding = { resourceId: string; componentId: string; operationId?: string; action: "list" | "detail" | "create" | "update" | "delete" };
```

Artifact `reports/typescript-symbol-index.json`. ID gồm project, đường dẫn module chuẩn hóa và declaration/export đã resolve alias; alias không nhân node, hai module có cùng tên không nhập một. Rename đổi module ID, nhưng mở code vẫn dùng `SourceRef` của revision được chọn. Nối CRUD page–generated client bằng stable resource/operation ID, không từ tên URL đoán. `InvalidTsConfig` chặn index; `UnresolvedModule` tạo partial; không crawl source ngoài project để bù type lỗi.

**Nghiệm thu:** resolve alias và phân biệt hai component trùng tên khác module; rename không làm link revision cũ trỏ sang revision mới; generated client map đúng CRUD page bằng operation ID.

## V-03

**Đã có:** [generator](../../src/BusinessForge.Engine/Generation/ApplicationGenerator.cs) ghi `reports/execution-graph.json` (các bước generation) và `reports/business-inspection.json` (khai báo/scenario); [worker](../../src/BusinessForge.ControlApi/Workers/ApplicationStarterGenerationExecutor.cs) đưa inspection vào artifacts. Không phải symbol index, runtime trace hay graph hợp nhất. **Đề xuất:** `tools/BusinessForge.SymbolIndex/BusinessGraphBuilder.cs`; B-04, V-01 bắt buộc; nếu thiếu index V-02, graph đánh dấu partial.

```text
Merge(ir: BusinessIr, ef: EfSourceMapping?, cs: CSharpSymbolIndex,
      ts: TypeScriptIndex?, traces: VerifiedTrace[], revision: RevisionRef) -> BusinessGraph
Subgraph(request: SubgraphRequest, scope: AuthorizedProjectScope, ct) -> Task<GraphSlice>
BusinessGraph = { schemaVersion, revision, partial, missingInputs[], nodes[], edges[], diagnostics[] }
GraphNode = { id, kind, label, stableId?, sourceRefs: SourceRef[] }
GraphEdge = { id, fromId, toId, kind, evidence: declared | static | runtime, evidenceRef }
SubgraphRequest = { revision, rootId, direction: in | out | both, maxDepth, maxNodes }
GraphSlice = { revision, nodes[], edges[], partial, truncated }
```

Artifact `reports/business-code-graph.json`. Namespace node theo repository/project/kind và stable business hoặc symbol ID; mọi input phải chứng minh cùng revision, lệch trả `RevisionMismatch`. Join bằng stable business ID hoặc OpenAPI operation ID; không join bằng label. Dedup theo hai đầu, loại quan hệ, provenance và evidenceRef; runtime chỉ khi có trace thật gắn revision, không nâng cạnh static/declared thành runtime. Query trong scope đã xác thực; BFS có giới hạn server và thứ tự ổn định, cạnh không được trỏ tới node không trả; thiếu dữ liệu biểu diễn partial khác truncated.

**Nghiệm thu:** AssignLead nối validator/persistence/external call/notification và nhãn evidence đúng; hai project dùng symbol cùng tên vẫn riêng; input lệch revision bị từ chối; không có runtime trace thì không sinh cạnh runtime.

## V-04

**Đã có:** [RelationshipGraph](../../src/BusinessForge.Studio/src/features/entity-designer/RelationshipGraph.tsx) là bề mặt hiện có, không phải bộ GraphViews V-04. **Đề xuất:** `src/BusinessForge.Studio/src/features/graph/GraphViews.tsx`; dùng React Flow thay canvas custom, ELK để layout và Mermaid để render sequence sau khi dependency được duyệt. Phụ thuộc V-03.

```ts
type GraphViewState = { view: "business" | "erd" | "sequence"; revision: RevisionRef;
  selectedId?: string; zoom: number; filters: string[] };
function toFlowGraph(graph: BusinessGraph, state: GraphViewState, signal: AbortSignal): Promise<VisualGraph>;
function renderSequence(featureId: string, graph: BusinessGraph): SequenceProjection;
type VisualGraph = { revision: RevisionRef; nodes: LayoutNode[]; edges: ViewEdge[] };
type LayoutNode = { id: string; label: string; x: number; y: number; width: number; height: number };
type ViewEdge = { id: string; source: string; target: string;
  cardinality?: "one-to-one" | "one-to-many" | "many-to-one" | "many-to-many"; fkFieldIds?: string[] };
type SequenceProjection = { revision: RevisionRef; mermaidText?: string; errorCode?: string; evidenceKinds: string[] };
```

Giữ selection theo graph node ID giữa tab ở cùng revision, kể cả khi tab không chiếu node; khi đổi revision chỉ tái chọn nếu ID còn hợp lệ. Layout cũ phải hủy hoặc bỏ kết quả. ERD lấy cardinality/FK từ metadata, không đoán từ label. Mermaid dùng ID sinh riêng, escape label, không render HTML/link/click từ dữ liệu; diagram lỗi còn danh sách keyboard có chung callback chọn node. Phân biệt loading/empty/error/forbidden và static/runtime; không thêm node/edge mới ở lớp trình bày.

**Nghiệm thu:** Lead–Contact hiện một-nhiều; đổi tab giữ selection; nhãn ký tự đặc biệt là văn bản; keyboard list mở cùng node như canvas, kết quả layout revision cũ không ghi đè.

## V-05

**Đề xuất:** `src/BusinessForge.Studio/src/features/graph/ImpactPanel.tsx` gọi service đã được Control API kiểm scope; không dùng trực tiếp đường dẫn người dùng gửi. Phụ thuộc V-03. Tham chiếu [quy tắc visualization hiện tại](../architecture/platform/visualization.md).

```text
GetImpactAsync(request: ImpactQuery, scope: AuthorizedProjectScope, ct) -> Task<ImpactSet>
OpenSpanAsync(sourceRef: SourceRef, scope: AuthorizedProjectScope, ct) -> Task<CodePreview>
ImpactQuery = { revision, rootId, maxDepth, maxNodes }
ImpactSet = { revision, rootId, affected: [{ featureId, paths: [{ nodeIds[], edgeIds[], evidenceKinds[] }] }],
              partial, truncated }
CodePreview = { revision, path, sourceSha256, text, language, activeRange: SourceSpan }
```

Duyệt cạnh ngược theo policy các quan hệ ảnh hưởng; visited theo node, giới hạn depth/node và số đường giải thích, giữ đường ngắn ổn định cho từng feature; đánh dấu `truncated` nếu chạm giới hạn. Không dùng thứ tự truy cập để suy ra execution. Source preview tra đúng repository/revision/path đã index và được cấp quyền, đọc immutable Git blob/artifact và đối chiếu hash + range; không dùng working tree, từ chối path traversal/symlink, binary, file quá giới hạn và đường dẫn ngoài danh sách cho phép. `SourceUnavailable` khi không còn blob, `ReindexRequired` khi hash/span lệch, `NotFound` cho tài nguyên ngoài scope để không tiết lộ dự án; chỉ hiển thị text readonly.

**Nghiệm thu:** validator dùng bởi hai feature trả đủ hai đường có evidence; graph có chu trình không treo và test giới hạn báo truncated; SHA cũ trả đúng file/range hoặc `SourceUnavailable`, tuyệt đối không rơi về đầu nhánh hiện tại.
