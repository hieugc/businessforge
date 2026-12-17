# Task Contract — BF-RELEASE-01

## 1. Metadata
- Title: Product Release & Promotion Console (ST-21)
- Kind: fullstack
- Owner: antigravity
- Source task: `docs/specs/BF-STUDIO-UI-01/support-adoption-contracts.md` / `BF-RELEASE-01`
- Approved Business Definition revision/SHA: `1bd30f8504fa31c9d290aa92fbe97124fe49f69a` (main)
- Contract revision/SHA: `aa3172134644e29f2a4c09d5a335e7585cda9f1c` (support_businessforge)

Status: DRAFT

- Shared context index: `docs/guides/agent-context.md`
- Canonical manifest and current acceptance evidence: `docs/specs/BF-STUDIO-UI-01/support-adoption-mapping.md` (`ST-21` Absence PASS)

## 2. Business outcome
- Phân biệt rõ 3 khái niệm không thể trộn lẫn:
  1. **Task Release**: Chuyển trạng thái task `Accepted` → `Released` trên `/api/agent/implementations/{id}/transition` (`AgentWorkbenchEndpoints.cs:192`).
  2. **ZIP Artifact**: Gói tải xuống từ `GenerationEndpoints.cs:129-144` theo `jobId` + `attempt`; có ZIP KHÔNG đồng nghĩa đã duyệt phát hành hoặc đã push.
  3. **Product Release / Publish (`ST-21`)**: Bản phát hành sản phẩm có số phiên bản (`tag`/`version`), gắn với `revisionId`, `generationJobId`, `artifactSha256`, và trạng thái publish thật (`Draft` / `PermitIssued` / `Published` / `Failed`) từ `IMainPublisherPort`.
- Không cho phép publish nếu thiếu generation verification receipt hợp lệ, thiếu repository binding, hoặc user không phải `Admin`.

## 3. Actors and permissions
| Actor/Role | Allowed actions | Denied actions | Scope boundary |
|---|---|---|---|
| Admin | Xem danh sách releases; tạo release candidate từ job đã pass; thực thi publish lên target | Publish khi thiếu receipt, thiếu repo binding, hoặc job thuộc workspace khác | Project trong workspace hiện tại |
| Editor | Xem danh sách releases; tạo release candidate (`Draft`) | Thực thi publish (`403 Forbidden`) | Project trong workspace hiện tại |
| Viewer | Xem danh sách releases và chi tiết receipt | Tạo release candidate hoặc publish (`403 Forbidden`) | Project trong workspace hiện tại |

## 4. Use cases and business rules
| UC ID | Trigger | Preconditions | Main result | Rule IDs | Permission |
|---|---|---|---|---|---|
| UC-RL-01 | Mở màn Releases (`ST-21`) | Project thuộc workspace hiện tại | `GET /api/projects/{projectId}/releases` trả danh sách release thật + linked job/artifact SHA | R-RL-01 | `RequireViewer` |
| UC-RL-02 | Editor/Admin tạo release candidate | `generationJobId` đạt `Completed` với verification receipt `Passed`; `versionTag` chưa trùng | Tạo record `project_releases` trạng thái `Candidate` | R-RL-02 | `RequireEditor` |
| UC-RL-03 | Admin bấm Publish | Release đang `Candidate`; project có `RepositoryBinding` hợp lệ; `IMainPublisherPort.CheckBaseAsync` + `PushAsync` thành công | Cập nhật trạng thái `Published`, lưu `PublishedCommitSha` và `PublishedAtUtc` | R-RL-03 | `RequireAdmin` |

## 5. Invariants and data effects
- Stable IDs to preserve: `WorkspaceId` (Guid), `ProjectId` (string), `ReleaseId` (Guid), `GenerationJobId` (Guid), `ArtifactId` (Guid), `RevisionId` (Guid).
- Data created/updated/deleted: Bảng mới `project_releases` trong PostgreSQL Metadata DB (`PROPOSED`).
- Transaction boundary: Tạo release hoặc cập nhật kết quả publish ghi trong transaction kèm audit event; push remote thực hiện qua `IMainPublisherPort` trước khi đánh dấu `Published`.
- Idempotency/concurrency behavior: `POST /api/projects/{projectId}/releases` dùng `Idempotency-Key` hoặc unique `(project_id, version_tag)` → trùng trả `409 Conflict`.
- Rejected/denied request leaves DB unchanged: YES — `403`/`409`/`422` không tạo hay đổi trạng thái `Published`.
- Audit/event side effects: Ghi audit event `Release.Created`, `Release.Published`, `Release.PublishFailed`.

## 6. Error and edge cases
| Case | Input/state | Expected status/error code | Expected DB state | Retry allowed? |
|---|---|---|---|---|
| Validation failure | `versionTag` trống hoặc job chưa `Completed` | `400`/`422` (`ProblemDetails`) | Unchanged | Yes after job pass |
| Permission denied | Viewer tạo release; Editor/Viewer gọi `/publish` | `403 Forbidden` | Unchanged | No |
| Stale revision/concurrency | `versionTag` đã tồn tại hoặc `expectedVersion` lệch | `409 Conflict` | Unchanged | No |
| Remote/binding missing | Chưa cấu hình repo binding (`ST-05`) hoặc `MainPublisher` báo `MAIN_CONFLICT` / `REMOTE_UNAVAILABLE` | `409` / `503` (`ProblemDetails`), release giữ `Failed` hoặc `Candidate` | Không đánh dấu `Published` | Yes |

## 7. Scope and non-goals
- In scope: `ST-21` Release registry, liên kết rõ Task Release / ZIP Artifact / Product Publish, gắn `IMainPublisherPort` có sẵn.
- Explicitly out of scope: Triển khai hạ tầng Kubernetes/Docker runtime hosting; tự động chạy CI ngoài repo; thay đổi luồng `AgentWorkbenchEndpoints` (`Task Release`).

## 8. Independent acceptance criteria
| AC ID | Given | When | Then | Test ID | Evidence |
|---|---|---|---|---|---|
| AC-RL-01 | Generation job đã `Completed` nhưng chưa tạo release | Mở `ST-21` | Hiển thị ZIP artifact là chưa publish, không hiện badge `Published`/`Approved` giả | `T-RL-01` | Playwright + Integration |
| AC-RL-02 | Editor tạo release candidate `v1.0.0` | Admin bấm Publish khi chưa có repo binding | Server fail-closed (`422`/`409`), trạng thái không chuyển `Published` | `T-RL-02`, `T-RL-03` | Integration + Playwright |
| AC-RL-03 | Editor gọi `POST .../publish` | Gửi request publish | Server trả `403`, DB unchanged | `T-RL-04` | Integration |
| AC-RL-04 | Admin publish release hợp lệ (test fake remote/bare git repo thật) | Reload `ST-21` | Release hiện `Published` với `commitSha` thật | `T-RL-05` | Integration + Playwright |

## 9. Approved assumptions and open questions
- Approved assumptions: `MainPublisher.cs` (`IMainPublisherPort`) và `GenerationEndpoints.cs` là hợp đồng đang chạy.
- Blocking questions:
  1. `ST-21`: Publish sản phẩm bắt buộc đi qua `MainPublisher.PushAsync` lên Git repository đã bind (`ST-05`) hay cần thêm chế độ "Local Release Sign-off" (ký nhận ZIP artifact nội bộ khi chưa bind Git)?
  2. `ST-21`: Quy tắc đặt `versionTag` theo SemVer (`v1.2.3`) hay tự do theo workspace?
- Behavior changes requiring approval: Thêm `ReleaseEndpoints` (`GET/POST /api/projects/{projectId}/releases`, `POST .../publish`), bảng `project_releases` + EF migration.

## 10. Traceability
`Support ST-21 → UC-RL-01..03 → ReleaseEndpoints (PROPOSED) → IMainPublisherPort (MainPublisher.cs) → project_releases → T-RL-01..05`
