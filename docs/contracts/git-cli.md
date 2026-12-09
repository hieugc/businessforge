# Interface Git, CLI, demo và phát hành

Đây là hợp đồng triển khai; mục **Đề xuất** không phải API/lệnh đã có. `Sha256` là 64 chữ số hex thường; `CommitSha` là object ID đầy đủ đã xác minh là commit. `Result<T>` là kết quả phân biệt success và lỗi có `code`, `message`, `retryable`, không trả credential, môi trường tiến trình hay đường dẫn máy chủ ra ngoài scope. `ct` là `CancellationToken`. Workspace/actor lấy từ session đã xác thực; ID dự án không cấp quyền. Mọi thao tác remote ghi dùng chính commit đã duyệt, không tự publish từ lớp đọc, build hay generate.

## G-01

**Đề xuất** · [Blueprint](../merlin/tasks/G-01.md). Chưa có adapter GitHub App; adapter Git local không cung cấp credential installation.

- `BindAsync(workspace: WorkspaceId, request: {installationId: long, secretRef: SecretRef}, actor: AdminContext, ct) → Result<ConnectionSummary>`; summary gồm `connectionId, installationId, account, workspaceId, state`, không có secret/token.
- `LeaseTokenAsync(connectionId, repositoryId: long, permissions: ContentsRead | ContentsWrite, ct) → Result<ScopedTokenLease>`; chỉ caller backend được cấp token tạm trong RAM và hạn dùng, lấy đúng installation/repo/quyền. Làm mới trước expiry, dedupe đồng thời theo cả workspace, installation, repo và quyền.
- Lỗi: `Forbidden, NotConfigured, InstallationRevoked, RepositoryNotGranted, RateLimited`. Không tự mở rộng quyền hoặc dùng credential dự phòng. Nghiệm thu: thu hồi installation chặn job mới; hai workspace không dùng chung token, log không lộ bí mật.

## G-02

**Đề xuất** · [Blueprint](../merlin/tasks/G-02.md). [Script link dự án local](../../scripts/link-project.sh) không phải binding có thẩm quyền.

- `BindAsync(project: ScopedProjectId, request: {connectionId, repositoryId: long, expectedVersion: long?}, actor: AdminContext, ct) → Result<RepositoryBinding>`; binding gồm workspace, project, connection, repo ID, tên hiển thị, `main`, revision của mapping.
- `ResolveAsync(project: ScopedProjectId, ct) → Result<RepositoryTarget>`; trả repo ID, tên remote đã xác minh, `refs/heads/main`, connection ID và binding revision; không trả token. Đối chiếu lại installation hoạt động; không tin URL do client gửi.
- Lỗi: `MissingBinding, Forbidden, InstallationRevoked, RevisionConflict, RepositoryAlreadyBound`. Nghiệm thu: repo đổi tên không đổi ID; tranh chấp mapping bị chặn atomically; project ngoài workspace không lộ mapping.

## G-03

**Đề xuất** · [Blueprint](../merlin/tasks/G-03.md). Tận dụng nguyên tắc fencing của [GenerationJobRegistry](../../src/BusinessForge.ControlApi/Persistence/GenerationJobRegistry.cs), không đánh đồng lease của job với lease theo repo.

- `AcquireAsync(target: RepositoryTarget, jobId: Guid, ttl: TimeSpan, ct) → Result<RepositoryLease>`; khóa atomic theo repository ID và ref, đính workspace/job, expiry và fencing token tăng dần. `RenewAsync(lease, ttl, ct) → Result<RepositoryLease>`; `ReleaseAsync(lease, ct) → Result<Unit>`, chỉ holder đúng fence được đổi.
- `FetchBaseAsync(lease, target, ct) → Result<PinnedBase>`; fetch chính xác ref, xác minh object commit, ghi `{repositoryId, bindingRevision, ref, baseSha, workspaceId, jobId, fence}` vào job chỉ nếu lease còn hiệu lực. Giữ base cũ khi retry cùng request.
- Lỗi: `Busy, LeaseLost, MainNotFound, BindingChanged, CredentialUnavailable, RemoteUnavailable`. Nghiệm thu: hai job tranh cùng repo/ref chỉ một holder; holder hết hạn không được ghi hoặc publish, kể cả fetch vừa thành công.

## G-04

**Có một phần** · [Blueprint](../merlin/tasks/G-04.md), [snapshot_workspace.py](../../scripts/snapshot_workspace.py).

- Lệnh hiện có: `python3 scripts/snapshot_workspace.py --origin URI --base COMMIT --checkout NEW_DIR --source STARTER --destination generated-apps/SLUG --generation-id ID`; tạo candidate local, trả JSON `CandidateCreated {generationId, baseSha, commitSha, diffSha256, pushed:false}`. Chỉ tạo app mới trong checkout riêng detached từ base; chỉ stage file thêm trong một app subtree, không cập nhật/xóa custom.
- **Đề xuất:** `CreateAsync(base: PinnedBase, jobId, attemptId, ct) → Result<SnapshotHandle>`; `StageGeneratedAsync(handle, changes: VerifiedChangeSet, ct) → Result<StagedChangeSet>`. Handle do server xác định chứa base/fence/path, change set chứa path+owner+SHA; stage theo danh sách đã duyệt, kiểm containment, symlink, clean base và hash. Không chọn path/binary Git từ dữ liệu manifest.
- Lỗi: `UnsafePath, DirtySnapshot, BaseMismatch, OwnershipViolation, HashMismatch, LeaseLost`. Nghiệm thu: hai checkout độc lập; abort chỉ dọn checkout của attempt đó, không stage custom, cache, secret.

## G-05

**Có một phần** · [Blueprint](../merlin/tasks/G-05.md), [commit_candidate](../../scripts/snapshot_workspace.py). Candidate hiện có trailer `BusinessForge-Generation-ID` và hash diff; chưa cấp ID/audit bền vững.

- **Đề xuất:** `ReserveIdAsync(jobId, idempotencyKey, fingerprint: Sha256, ct) → Result<GenerationId>`; ID dạng `BF-<scope>-<6+ digits>`, key cùng fingerprint trả ID cũ, khác fingerprint trả `IdempotencyConflict`.
- `CommitVerifiedAsync(staged: StagedChangeSet, generationId, gate: QualityEvidence, ct) → Result<CommitReceipt | NoChanges>`; commit đúng patch đã duyệt, parent == base. Receipt gồm job, workspace, repo, ID, base, candidate SHA, diff hash, gate reference, actor/time. Bằng chứng checkout được ghi cho candidate cụ thể trước G-06; không dùng kết quả checkout khác.
- Lỗi: `DiffChanged, GateMissing, LeaseLost, AuditUnavailable`. Nghiệm thu: retry sau crash trả đúng commit/ID đã ghi; diff rỗng không tạo commit; tra cứu job, patch, artifact và gate theo ID.

## G-06

**Có adapter local** · [Blueprint](../merlin/tasks/G-06.md), [main_publication.py](../../scripts/main_publication.py).

- Lệnh hiện có: `python3 scripts/main_publication.py REPO --base BASE --candidate COMMIT [--publish --verified-commit COMMIT]` → JSON `{status, baseSha, commitSha, observedMainSha}`. Mặc định chỉ inspect; `--publish` yêu cầu verified SHA đúng candidate và origin fetch/push URL giống nhau; adapter không xác nhận độc lập nguồn gốc bằng chứng đó.
- **Đề xuất:** `CheckBaseAsync(receipt: CommitReceipt, target: RepositoryTarget, lease: RepositoryLease, gate: QualityEvidence, ct) → Result<PublishPermit>`; kiểm scope/fence/binding, remote main == base, ancestor và gate đúng candidate. `PushAsync(permit, actor: PublisherContext, ct) → Result<Submitted | Conflict | Unknown>`; permit ràng buộc repo/ref/base/candidate/fence và hết hạn.
- Chỉ normal push đến `refs/heads/main`; không force, rebase, merge hay đổi candidate. Xác minh remote sau submit hoặc timeout trước retry; không gọi thành công khi chưa xác minh. Nghiệm thu: bare origin tiến lên giữa kiểm tra và push, remote không bị ghi đè và giao diện báo conflict.

## G-07

**Có một phần** · [Blueprint](../merlin/tasks/G-07.md), [inspect/publish_verified](../../scripts/main_publication.py). Adapter local đã phân biệt `Ready, VerifiedAtHead, VerifiedThenAdvanced, Conflict, Unknown, NotPublished`; chưa có audit/retry bền vững.

- **Đề xuất:** `VerifyAsync(receipt: CommitReceipt, ct) → Result<RemoteReceipt>`; receipt gồm repo/ref/base/candidate SHA, observed SHA hoặc null, timestamp, attempt và status. SHA bằng candidate → `VerifiedAtHead`; candidate là tổ tiên → `VerifiedThenAdvanced`; thấy base cũ → có thể retry; lịch sử khác → `Conflict`; mất truy cập → `Unknown`.
- `RetryAsync(jobId, actor: PublisherContext, ct) → Result<RemoteReceipt>`; đọc audit cố định, verify trước, chỉ retry đúng commit khi base và thẩm quyền/lease còn hợp lệ, backoff/attempt giới hạn; không tạo commit mới.
- Nghiệm thu: remote đã nhận commit nhưng mất reply thì chỉ đối soát, không tạo commit khác; remote lệch nhánh thì dừng. Không coi thiếu credential là publish xong.

## C-01

**Có một phần** · [Blueprint](../merlin/tasks/C-01.md), [businessforge_cli.py](../../scripts/businessforge_cli.py), [project_catalog_cli.py](../../scripts/project_catalog_cli.py). Các lệnh C-01–03 dưới đây dùng tiền tố `python3 scripts/businessforge_cli.py`.

- `projects list [--root DIR]` → danh sách `{project, description, entityCount, path}`; `projects create --slug SLUG --name NAME [--description TEXT] [--root DIR]` → `{path}`, không ghi đè.
- `projects import MANIFEST [--root DIR]` → `{path}` sau kiểm UTF-8 JSON v1, slug, entities và giới hạn 4 MiB. `projects import CHECKOUT [--root DIR] [--manifest-relative FILE] [--slug SLUG] [--openapi-relative FILE | --typescript-relative FILE | --ef-metadata-relative FILE] [--apply-sha256 HEX]` → preview manifest/projection, provenance, hash, số entity và destination; catalog đích ngoài checkout. Mặc định preview khi nhập checkout; apply cần hash đã duyệt. Cờ metadata chỉ cho checkout local; không chạy code hay tải remote.
- Kết quả: `Preview, MetadataPreview, MetadataSelectionRequired, NoSupportedEntities, Imported, Conflict`; exit 2 cho kết quả `Conflict`, lỗi kiểm tra/thực thi exit 1. Nghiệm thu: hash source checkout không đổi, tên trùng không overwrite, stale review không apply. **Còn lại:** chuẩn hóa catalog scope/multi-project và chứng minh semantic parity đầy đủ; metadata projection không phải reverse-engineering toàn bộ runtime.

## C-02

**Có một phần** · [Blueprint](../merlin/tasks/C-02.md), [businessforge_cli.py](../../scripts/businessforge_cli.py).

- `generate MANIFEST --output NEW_DIR [--previous-source DIR] [--seed-fixture FILE] [--verify]` → `{status:"Generated", output, stdout}`; validate/compile/generate; `--verify` kiểm build, không đồng nghĩa tất cả business tests đã chạy.
- `diff PREVIOUS CURRENT [--receipt NEW_FILE]` → `{added[], removed[], modified[], unchanged[]}`; chọn receipt thì ghi ngoài hai cây nguồn. `apply SOURCE TARGET --expected-inventory-sha256 HEX [--previous DIR --review FILE --expected-review-sha256 HEX]` → `{path}`, fail closed nếu receipt/source/base drift, target phải mới; không sửa tại chỗ hoặc gọi Git publish.
- **Đề xuất:** `ApplyReviewedAsync(changeSetId, targetId, expectedBaseHash, idempotencyKey, ct) → Result<Applied | AlreadyApplied>` cho state bền vững; cùng key/fingerprint trả lại kết quả, đổi input → `IdempotencyConflict`. Nghiệm thu: sửa custom hoặc manifest sau review thì không publish một phần; CRM/HRM độc lập, diff không sửa source và giữ file custom.

## C-03

**Có một phần** · [Blueprint](../merlin/tasks/C-03.md), [businessforge_cli.py](../../scripts/businessforge_cli.py).

- `build APPLICATION [--report NEW_JSON]` → `{status, command, exitCode, stdout, stderr, steps[]}`; lệnh hiện có chạy `dotnet build App.slnx --configuration Release`, có frontend thì `npm ci` + `npm run build`. `test APPLICATION [--profile all|unit|integration] [--report NEW_JSON]` trả cùng cấu trúc, step có `tests:{total,executed,passed}` khi có TRX. Exit code tiến trình được giữ; thiếu test/TRX hợp lệ, zero tests, required skip hoặc không pass tất cả → thất bại.
- **Đề xuất:** `RunAsync(app: VerifiedSnapshot, profile: TestProfile, policy: ExecutionPolicy, ct) → Result<BuildReceipt | GateReport>`; timeout/hủy process tree, log redacted, artifact/binlog có hash, report tách required suite với suite không cấu hình; không nâng report lên Passed khi test không chạy.
- Nghiệm thu: compile lỗi → exit khác 0/report thật, required skip fail, đường dẫn có space truyền nguyên argv, cancellation không để tiến trình con sống.

## C-04

**Đề xuất** · [Blueprint](../merlin/tasks/C-04.md). [run-demo.sh](../../scripts/run-demo.sh) hiện là demo local, không phải Aspire AppHost đóng gói.

- `ComposeDemo(project: ScopedProjectId, snapshot: VerifiedSnapshot, options: {profile, seedRef, retention: Keep | ResetDisposable}, ct) → Result<DemoHandle>`; trả `{demoId, apiUrl, studioUrl, resourceIds, status}`. Cấp riêng Postgres/API/UI theo demo, chỉ loopback mặc định; đợi readiness và seed fixture đúng workspace, không dùng DB thật hoặc trả mật khẩu.
- `VerifyDemoAsync(handle, ct) → Result<DemoReceipt>`; lưu health, phiên bản/seed digest, kết quả login và CRUD thật, artifact; `StopAsync(handle, ct) → Result<Unit>` chỉ dừng tài nguyên nó sở hữu, không xóa dữ liệu giữ lại.
- Lỗi: `PrerequisiteMissing, HealthTimeout, SeedFailed, JourneyFailed`. Nghiệm thu: CRM và Inventory chạy song song, dừng một không chạm bên kia, retention/reset chỉ đúng tài nguyên dùng thử.

## C-05

**Đề xuất** · [Blueprint](../merlin/tasks/C-05.md). Tái dùng service/job đã xác thực của Control API, không thiết lập một API thứ hai hay cho agent chạy shell tự do.

- `describe_project({projectId}, session) → Result<ProjectDescriptor>`; trả scoped ID, revision/manifest digest, tóm tắt IR và task theo mức quyền, không trả source tree toàn bộ, secret hoặc host path.
- `run_generation({projectId, revisionId, manifestSha256, idempotencyKey, profileId?, profileVersion?}, session) → Result<JobHandle>`; gọi cùng enqueue service, trả `jobId, status`, dùng đúng scope và quyền. `review_diff({jobId}, session) → Result<ChangeReview>`; `apply_reviewed({jobId, reviewSha256, expectedBaseSha, idempotencyKey}, session) → Result<ApplyReceipt>` chỉ khi quyền và review hợp lệ. Local apply không đồng nghĩa push main.
- Lỗi: `Forbidden, NotFound, InvalidArguments, IdempotencyConflict, MissingReviewedDigest, LeaseLost`. Nghiệm thu: trùng key đúng request chỉ một job; không đọc project ngoài workspace, không thực thi arbitrary command hay lộ secret.

## C-06

**Đề xuất** · [Blueprint](../merlin/tasks/C-06.md). [verify.sh](../../scripts/verify.sh) và [worker smoke](../../tests/E2E/starter_worker_smoke.py) cung cấp từng bước Release, chưa phải release package cho cả ba domain.

- `RunMatrixAsync(candidate: CommitSha, projects: [crm, inventory, hrm], profiles: TestProfile[], ct) → Result<AcceptanceMatrix>`; một hàng/project+profile gồm input/plan/toolchain hash, validate/generate/Release backend + frontend, kết quả unit/integration/E2E thật, diff tái sinh và bằng chứng giữ file custom. `NotRun`/required skip/thiếu evidence làm gate fail.
- `PackageAsync(matrix: AcceptanceMatrix, version, output: NewDirectory, ct) → Result<ReleaseManifest>`; chỉ khi cùng pinned SHA và tất cả required gate pass. Receipt ghi version, commit, schema/profile/tool versions, artifact kind/path/size/SHA và chứng minh chạy từ package sạch; không cần source checkout.
- Lỗi: `GateFailed, MatrixIncomplete, CandidateMismatch, ArtifactHashMismatch, CleanStartFailed`. Nghiệm thu: cả ba domain chạy CRUD và business tests độc lập; một domain fail chặn package và chỉ đúng domain/step; package sạch chạy được.
