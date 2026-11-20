# Task đang thi công

## F-06 · CI, logging, worker runtime — DONE

Đã triển khai `GenerationWorker` BackgroundService có scoped claim loop, pinned-manifest executor, lease renewal, shutdown cancellation/recovery, retry cap, stale-worker fencing và terminal failure. Thêm migration lease fields, OTLP ActivitySource tracing và safe structured diagnostics. Test evidence: PG17 runtime tests bao phủ expiry/reclaim, attempt fencing, retry cap, sanitized error, trace tags; full Release .NET suite **99/99 pass**, Python **22/22 pass**, FullBuild gồm model generation/backend/Studio TypeScript+Vite production build, schema smoke **9/9**, relationship smoke **15/15**, API smoke pass.

Full `bash scripts/verify.sh` pass bằng Node 22.23.5 với PATH override; Node 26 system link không bị thay đổi. Chi tiết và evidence trong [`F-06.md`](tasks/F-06.md).

## F-07 · OSS-first architecture, repository and license decision — DONE

Đã thêm policy/register dependency provenance và license gate cho direct + resolved NuGet/npm graph; policy audit và generated CleanArchitecture template probe được gọi trong `scripts/verify.sh`. Starter probe chứng minh `Microsoft.AspNetCore.Identity.EntityFrameworkCore@10.0.5` xuất hiện trong Web/Infrastructure, scope runtime, approved chỉ cho đánh giá template. Full verification pass: Python 29/29, .NET Release 99/99, dependency audit 22 direct + 84 NuGet + 69 npm licenses, FullBuild/Studio/schema/relationship/API smoke.

Lưu ý release: `dotnet restore` output của template 10.8.0 hiện fail NuGet advisories (AutoMapper, Microsoft.OpenApi, OpenTelemetry, crypto XML/PKCS); không suppress. BE-01 phải normalize/review trước khi phát hành generated project. Chi tiết: [`F-07.md`](tasks/F-07.md) và [`11-resources.md`](../11-resources.md).

## F-04 · Workspace auth và role permissions — DONE

Đã triển khai và xác minh trên clone sạch tại `bc56e25316534fcee13fad0b6f4c29696b63b663`. `bash scripts/verify.sh` pass: 22 Python tests, 92 .NET tests, model generation, FullBuild, Studio TypeScript/Vite build, schema/relationship smoke và API smoke. Studio dependencies được cài bằng `npm ci`; do Node 26 Homebrew thiếu `libsimdjson.34.dylib`, các lệnh npm chạy với Node 22.23.5 trong PATH. Không thay đổi cài đặt hệ thống.

| Điểm đọc trong source | Quan sát | Thay đổi nên thi công | Test / kết quả cần ghi |
|---|---|---|---|
| Auth/Endpoints/AuthEndpoints.cs, LoginResponse | Trước sửa LoginResponse nhận nguyên User IdentityUser. | Đã thay bằng DTO projection allowlist; role trả tên string, contract được cập nhật. | LoginEndpointTests parse raw JSON, kiểm đúng properties công khai và không lộ passwordHash/securityStamp/concurrencyStamp; suite pass. |
| AuthEndpoints.MapAuthEndpoints và contracts/auth-api.json | Register trước đây không bắt buộc Admin; contract khai báo auth none. | Đã đặt RequireAdmin, chặn numeric/undefined roles, cập nhật contract/spec và tests. Global username uniqueness được công bố theo behavior của file store. | Tests chứng minh anonymous 401, non-admin 403/no write, Admin success, duplicate 409 và invalid role 400; suite pass. |
| Program.cs, /api/auth/me | Claim names được token handler ánh xạ tùy cấu hình inbound. | Đã thêm raw/ASP.NET claim fallback; token validation kiểm user/workspace/role/membership đang hiệu lực. | Membership integration xác minh /me 200 với token role mới và 401 khi token không còn hợp lệ; suite pass. |
| Program.cs OnTokenValidated và role update | Callback trước chỉ kiểm membership tồn tại; role update chỉ cập nhật User. | Đã đối chiếu user/workspace/role hiện hành; role mutation ghi cả User và membership. | MembershipRevocationTest xác minh token role cũ 401, Viewer token mới được chấp nhận, membership revoke trả 401. Suite pass. |
| Auth/Services/IdentityService.cs và FileUserStore | Username lookup là global; login chỉ nhận username/password. | Giữ tương thích và ghi rõ username uniqueness toàn instance; workspace-scoped duplicate username cần API discriminator trong tương lai. | Duplicate username/login test và API contract xác nhận uniqueness global. |
| scripts/verify.sh | Script chạy Python/.NET tests, build và smoke theo cấu hình mặc định Debug. | Đã chạy full pipeline trên cùng clone; .NET Release test riêng cũng pass 92/92. | `bash scripts/verify.sh`: 22 Python, 92 .NET, FullBuild, Studio TS/Vite build, schema/relationship smoke, API smoke pass. Warning còn lại: NU1510. |

**Kết quả**: DTO/claim validation, admin policy/contract, role update User+membership và global username policy đã được kiểm chứng. Các acceptance cases được cover trong endpoint/integration tests; full verify pass. F-04 chuyển DONE.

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
