# Product re-specification và delivery evidence

**Readiness · PARTIAL, chưa đạt Application Factory.** Tại baseline ngày 10/12/2026, local `main` và `origin/main` cùng `ce2a0ca8842a4ba6ea18c660e3682796853b158c`. Worktree ban đầu có 35 mục tracked chưa commit, 29 mục untracked theo triage, 0 staged. Có claim Studio 17 paths cần giữ riêng. Tài liệu và source lát cắt dưới đây ở working candidate, chưa có commit mới. [GitHub CI baseline](https://github.com/hieugc/businessforge/actions/runs/48469557266)

## Phạm vi sản phẩm

| Hiện tại | Điều kiện còn thiếu |
|---|---|
| Workspace auth, Project CRUD metadata, immutable revision, permission review, typed Business IR, Entity/ERD và các lớp API | Kiểm onboarding tạo project → lưu canonical revision/profile → enqueue đúng attempt. Xác minh source-of-truth của discovery ở môi trường cấu hình và thống nhất project ID compatibility. |
| Business Designer, Flow validator/simulation, generated .NET/React/EF starter và ZIP producer theo profile | Hoàn thiện forms phổ biến, editor state, supported graph operators, app core screen và independent browser+DB results. Flow runtime theo capability đang hỗ trợ. |
| Job detail, stored artifacts, lint/build/test và Engineer CLI | Scope theo attempt khi worker reclaim, Stage receipts cho Generation Explorer, DB/provenance evidence và runner canonical. |
| Studio Overview, Projects, Designer, Graph, Generation, template catalog, light/dark/system và guide | Navigation/data integration cho App Designer và Agent Workbench, workspace admin, dashboard metrics nguồn thật và a11y. |
| SPEC/BUILD instruction, CLI triage, local claims và candidate receipt | Phê duyệt SpecRef theo đúng revision, khôi phục đúng bước/cross-worktree, tool/skill evaluation và independent release evidence. |

[34 capability groups](feature-inventory.md) · [Business/data](business-and-data.md) · [Architecture](architecture-spec.md) · [Interfaces and function inventory](runtime-contracts.md) · [Screens and IA](studio-information-architecture.md) · [Tests and traceability](testing-and-traceability.md)

Registry giữ nguyên 84 task lịch sử. Bổ sung 18 remediation với sources, dependencies, test cases và bằng chứng cần có, gồm 2 task đã có code cục bộ và 16 task còn lại. [Historical review](historical-verification.md) · [Registry](../../../tasks/tasks.json) · [DAG](implementation-plan.md)

## Hai lát cắt có code và review

| Task | RED | GREEN, review và giới hạn |
|---|---|---|
| BF-FACTORY-ZIP-INTAKE-01 | Positive fixture exit 1 vì CLI cũ chưa có lệnh. Sau lượt review giới hạn tài nguyên, thêm hai ca path depth/implicit directories, phương án ban đầu sai vì vẫn exit 0. | **20/20** xUnit trên candidate có bounds. CLI process thật xuất `ZipExtracted`, cùng SHA/size, 1 file 16 bytes; digest sai exit nonzero và không có output. Cross-model reviewer độc lập đã đọc spec, phản biện limits, sau đó review lại source và approve slice. Runner shell và worker E2E còn ở backlog. [Spec](archive-intake.md) · [Implementation](../../../src/BusinessForge.Engine/Quality/CleanRoomArchive.cs) · [Tests](../../../tests/BusinessForge.Engine.Tests/CleanRoomArchiveTests.cs) |
| BF-FACTORY-REGISTRY-GATE-01 | Legacy architecture test fail khi remediation hợp lệ có `IN_PROGRESS`, do test cũ buộc toàn bộ registry DONE. | **4/4** test gate và queue, architecture suite pass. Reviewer độc lập đối chiếu 84 records với HEAD, dependency graph và file refs. Current gate kiểm contract, states, dependency existence và DAG. [Spec](registry-validation.md) · [Test](../../../tests/BusinessForge.Engine.Tests/ArchitectureAndContractTests.cs) |

Working candidate identifiers khi chạy scoped tests: HEAD `ce2a0ca8842a4ba6ea18c660e3682796853b158c`. SHA-256 của `CleanRoomArchive.cs` là `67fcf5ad6ca9113408409894a73fc050fea5ebede6198c7612a2fe27beedf883`, `CleanRoomArchiveTests.cs` là `e4d0ea849cd6b8ceabce77319dd693988c89d3d2f9b46264a650a25e17a9d688` và `ArchitectureAndContractTests.cs` là `0b52e1bf35066e9a316295130ad3a04eeb8edafb7e431d5fbcd90f73bc3a799a`. Reviewed scope includes the current shared dirty checkout.

## Verification và release

| Command hoặc phép thử | Kết quả |
|---|---|
| `dotnet test tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj -c Release --no-restore -nodeReuse:false --filter FullyQualifiedName~CleanRoomArchiveTests` | PASS 20/20, SDK `10.0.404`. |
| Engine Release filter `TaskRegistry_UsesValidContractsAndAcyclicDependencies` hoặc `TaskQueueTests` | PASS 4/4. |
| `dotnet test tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj -c Release --no-restore -nodeReuse:false` | PASS 78/78 sau khi sửa registry gate và ZIP resource limits. |
| `bash scripts/quality/architecture-check.sh all` | PASS DevOps 16/16, backend/architecture 9/9, Control API Release build. |
| `bash scripts/verify.sh` | FAIL tại Control API. Restore, source-size, lint, Engine suite in-flight 75/75, dependency audit và fixture generation qua. Control API 216 pass, 37 fail, có `DockerUnavailableException` trong setup DB. Bước FullBuild phía sau và outgoing release chưa được chứng minh. |
| Studio `tsc --noEmit`, `vite build` | PASS. Vite build tạm riêng, warning bundle chunk > 500 kB. |
| `bash scripts/quality/studio-tests.sh all` | 92 PASS, 2 FAIL trên thay đổi Studio pre-existing: source-selector assertion trong onboarding tour và CT-T02 dark contrast 3,7769 < 4,5. |
| Chromium trên Studio bundle vừa build | PASS 8 ca: 1440×900, 1024×768, 390×844 và 320×780 với light/dark qua System. Màn đăng nhập render, Tab tới password, không horizontal overflow. Phục vụ static assets trong Playwright, chưa submit phiên hoặc gọi API. [1440 light](evidence/signin-1440-light.png) · [320 dark](evidence/signin-320-dark.png) |
| Library/Book clean-room và actor matrix | BLOCKED inputs, runtime NOTRUN. Chưa có source ZIP đã pin, PostgreSQL 127.0.0.1:5432 không response và Docker socket không kết nối. Browser E2E đã xác thực, roles Viewer/Editor/Admin, 200% browser zoom và review screen-reader còn NOTRUN. |
| Publication | NOTRUN. Full gate chưa qua và shared worktree có owned changes ngoài đợt này. Gate script stage toàn repo nên scope này không được gom để push. CI hiện hữu chỉ xác nhận baseline. |

## Việc còn lại

1. Chốt ownership của onboarding, Flow, UI tokens và clean-room runner trước khi sửa các tệp đã có thay đổi. Hai lỗi Studio được đưa vào remediation scope.
2. Cấp PostgreSQL disposable, dùng fixture candidate được pin và kiểm race của worker finalization. Giải quyết schema/identifier mismatch tại canonical contract rồi làm UI onboarding.
3. Nối trusted ZIP metadata vào runner. Chạy thật standalone app create/reload, HTTP response, một DB row, deny/invalid và Custom canary.
4. Review các prototype Studio, Flow, Generated App Designer và Agent Workbench đang proposed. Đo navigation, accessibility và role/async state bằng ứng dụng có dữ liệu thật.
5. Hoàn thiện bản đồ per-function ở các module còn thiếu và test-to-function locator. Rerun full gate trên exact outgoing SHA và ghi chủ thể release review.
