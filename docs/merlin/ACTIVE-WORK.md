# Hai task đang thi công

## F-04 · Khóa hợp đồng auth rồi chạy verify cùng revision

53 mục Spec Kit đã tick. Phiếu này phân biệt phần có implementation, bất nhất nhìn thấy trong source, quyết định đề xuất và bằng chứng cần lấy. Đây là review tĩnh; chưa xác nhận hành vi trên host .NET trong lượt đóng gói.

| Điểm đọc trong source | Quan sát | Thay đổi nên thi công | Test / kết quả cần ghi |
|---|---|---|---|
| Auth/Endpoints/AuthEndpoints.cs, LoginResponse | LoginResponse nhận nguyên User kế thừa IdentityUser; code tạo new LoginResponse(token,user). Test hiện deserialize lại LoginResponse và kiểm UserName/Role. | Tạo DTO response với allowlist và explicit projection. Trước khi chốt string/enum cho role và userName/username, chụp shape công khai hiện hành từ fixture. Giữ tương thích caller hoặc version contract. | Test parse raw JSON, so đúng danh sách trường công khai, không chứa passwordHash, securityStamp, concurrencyStamp; test login và đọc project qua token vẫn pass. |
| AuthEndpoints.MapAuthEndpoints và contracts/auth-api.json | Register nhận role và endpoint dùng RequireAuthorization(); contract có summary admin-only nhưng auth “none required”. /api/users có policy Admin. | Đề xuất chốt register là thao tác tạo user trong workspace của Admin; áp RequireAdmin, kiểm Enum.TryParse cùng Enum.IsDefined, cập nhật cả spec/quickstart, contract và test. Nếu cần tự đăng ký workspace mới, đó là luồng onboarding riêng chưa có trong snapshot. | Anonymous 401, Viewer/Editor 403, Admin 201, duplicate 409, invalid role 400, kiểm không tạo membership khi bị từ chối. |
| Program.cs, /api/auth/me | JwtBearer.MapInboundClaims=false. TokenService phát sub và role. /me lại đọc ClaimTypes.NameIdentifier và ClaimTypes.Role. | Dùng cùng raw claim names và workspace accessor, assert response qua HTTP với token do chính TokenService ký. | /me trả userId, workspaceId, role đúng cho ba role. |
| Program.cs OnTokenValidated và role update | Callback kiểm có membership active. Chính sách role dùng giá trị token. | Khi role/workspace membership thay đổi, so dữ liệu hiện hành với principal. Chọn quy ước nhất quán: token có role/workspace cũ yêu cầu login lại (401), action vượt quyền của token hợp lệ trả 403. | Hạ Editor xuống Viewer, token cũ bị từ chối, token mới đọc được và write bị chặn; revoke toàn membership bị 401. |
| Auth/Services/IdentityService.cs và FileUserStore | Lookup username normalized qua FindByNameAsync không nhận workspace; spec mô tả uniqueness trong workspace; login chỉ có username/password. | Chốt hướng tương thích cho bootstrap: ghi rõ username duy nhất toàn instance nếu tiếp tục login hai trường. Nếu bắt buộc trùng username giữa workspace, bổ sung workspace discriminator vào login/version contract và lookup index theo cặp. Không âm thầm chọn user đầu khi trùng. | Hai workspace thử cùng username theo đúng quyết định; legacy login tiếp tục hoạt động với dữ liệu ban đầu. |
| scripts/verify.sh, Spec T200 | Có lệnh chạy .NET tests; tình trạng full verify gắn môi trường cũ. | Ghi output của suite, SDK, Node, Docker, architecture, commit đang kiểm. Kiểm Release riêng vì Build.proj mặc định Debug và Exec dotnet run của ModelGen chưa truyền -c. | Có kết quả Python, .NET/xUnit, PG container, TS build, schema/relationship và API smoke trên cùng checkout. |

**Thứ tự patch đề xuất**: sửa DTO và claim mapping → thống nhất policy và contract → kiểm downgrade/revoke và username policy → kiểm lại 53 mục → chạy verify. Bám [bản đồ checklist](AUTH-CHECKLIST.md) để tái sử dụng class/test hiện có. Với test mới, dùng WebApplicationFactory và thư mục identity tạm như các test đang có trong solution.

## F-05 · Vertical slice từ API đến artifact

### Sẵn có

[GenerationJobRegistry](../../src/BusinessForge.ControlApi/Persistence/GenerationJobRegistry.cs) đã có CreateAsync và ClaimNextAsync. [MetadataDbContext](../../src/BusinessForge.ControlApi/Persistence/MetadataDbContext.cs) map generation_jobs, index unique workspace_id + idempotency_key, index status + created_at. [PG integration tests](../../tests/BusinessForge.ControlApi.Tests/Services/GenerationJobPersistenceTests.cs) tạo schema bằng MigrateAsync trên DB test. [Program](../../src/BusinessForge.ControlApi/Program.cs) chỉ đăng ký context khi có ConnectionStrings:Metadata. Migrations cho DB nền tảng và D-03/D-05 cho DB của app đích có vòng đời riêng.

### Contract đề xuất, chưa có endpoint trong ZIP

| Operation | Input | Xử lý | Output |
|---|---|---|---|
| POST /api/projects/{projectId}/generation-jobs | Bearer Editor, Idempotency-Key (1–200 ký tự sau trim), body {manifestVersion}. Validate projectId theo registry. | Resolve workspace từ principal; load project scoped, resolve immutable snapshot và SHA-256, tính fingerprint(proj,revision,options). Giữ unique(workspace,key); xử lý cả nhánh normal và nhánh concurrent unique violation. | 202 {id,status,projectId,manifestVersion}, Location tới detail. Repeat giống hệt trả 200 cùng id. Khác fingerprint 409; unknown revision 422; ngoài scope 404; Metadata chưa bật 503 có mã lỗi. |
| GET /api/generation-jobs/{jobId} | Bearer Viewer; Guid hợp lệ | Query bằng workspace + jobId, AsNoTracking, project DTO, không mở file trước check scope. | 200 {id,status,projectId,attemptCount,createdAt,claimedAt,completedAt,artifactRefs}; unknown/out-of-scope 404. |
| GET /api/generation-jobs/{jobId}/artifacts/{artifactId} | Bearer Viewer; id opaque | Tra job và artifact trong cùng scope, resolve file từ root riêng của job, kiểm size/hash theo chính sách; thiếu file báo unavailable. | Stream content đúng metadata; 404 khi thiếu/ngoài scope, lỗi integrity có mã riêng và log correlationId. |
| Complete job qua service nội bộ | jobId,workerId,attempt,artifact descriptors,ct | Validate output thành công, lấy SHA256 trên file thật, ghi artifact rows và chuyển job terminal trong cùng DB transaction, condition current owner/attempt/Running. Khi crash giữa ghi file và commit, reconcile theo ownership. | Job completed có artifact reference hợp lệ hoặc failed/cancelled, không public partial output. |

### Model và nơi sửa

| Model / path | Field | Quy ước |
|---|---|---|
| GenerationJob (hiện hữu) | Id Guid, WorkspaceId Guid; IdempotencyKey ≤200, ProjectId/ManifestVersion ≤100, Status ≤32, WorkerId ≤200 nullable, AttemptCount int, CreatedAt/ClaimedAt?/CompletedAt? DateTimeOffset | Pending → Running đang có trong code. Dùng UTC và phép chuyển trạng thái có điều kiện cho phần hoàn tất đề xuất. |
| GenerationJob (thêm khi migrate) | ManifestDigest char(64), RequestFingerprint char(64); có thể thêm SnapshotRef nullable trong giai đoạn chuyển đổi | Row cũ thiếu fingerprint: so trường cũ nếu chứng minh cùng request; nếu không đủ căn cứ trả conflict/unknown theo contract. Migration có lộ trình backfill. |
| GenerationArtifact (mới) | Id Guid PK, JobId Guid FK, Kind string, RelativePath string, Sha256 char(64), SizeBytes long ≥0, CreatedAt UTC | unique(JobId,RelativePath); đường dẫn tương đối do hệ thống cấp, không nhận absolute path từ request. Quyền đọc kế thừa workspace qua job. |
| Persistence/GenerationJobEndpoints.cs (đề xuất) | MapGenerationJobs(routes), CreateAsync, GetAsync, OpenArtifactAsync | Minimal API mỏng: validate, WorkspaceAccessor, ProjectRegistry, registry scoped DI. Tách mapping result→status khỏi SQL. Kiểm cả host không cấu hình Metadata để auth/project routes hiện hữu tiếp tục hoạt động. |

### Lát cắt chạy end-to-end đầu tiên

1. Dùng CRM workspace project fixture, chụp bytes manifest bất biến lúc enqueue. Producer gửi cùng key hai lần bằng hai context riêng. Assert một job, một snapshot và 202/200.
2. Một worker thử/fixture kiểm soát gọi ClaimNextAsync, chạy ModelGen đang có trên snapshot vào output riêng của job. Lưu reference đến file C# hoặc TS thực và recompute SHA. F-05 có thể chứng minh vòng đời bằng worker một lượt; F-06 chịu trách nhiệm chạy dịch vụ liên tục.
3. Đóng context/khởi động lại API, đọc job và artifact bằng token của workspace ban đầu, assert SHA. Workspace khác nhận 404. Cùng key nhưng đổi project hoặc manifestVersion trả 409. Completion từ attempt cũ không được ghi đè.
4. Chạy migration platform trên PostgreSQL test mới rồi verify lại trên DB đã có initial migration. Tài liệu operator nêu rõ khi chạy migration và cách nhận biết lỗi thiếu schema. FullBuild tiếp tục chỉ build.
5. Khi chạy actual PG concurrency, lưu version image, số worker, số job distinct, số lần cấp cùng key; phân biệt receipt từ registry và việc đã chạy build/đã publish mã nguồn.

### Lệnh xác minh trên MacBook từ root repo

```bash
dotnet --info
node --version
docker info --format '{{.ServerVersion}}'
npm --prefix studio ci
dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release
dotnet msbuild BusinessForge.Build.proj -t:FullBuild -p:Configuration=Release
bash scripts/verify.sh
```

Dùng cấu hình bootstrap test và workspace tạm theo tests/api_smoke.py cho lượt API smoke. Đối với yêu cầu Release-only trọn chuỗi, cập nhật cả Exec dotnet run trong Build.proj và dotnet test trong verify.sh khi thi công F-06. Sau đó kiểm lệnh thực trong log, vì -p:Configuration=Release ở target ngoài hiện chưa tự truyền xuống mọi lệnh con.
