# Cổng đóng gói và ca kiểm — DRAFT

Bổ sung từ lượt Antigravity Hydrogen Low, đã đối chiếu hợp đồng hiện tại. Tất cả ca dưới đây **NotRun**. Không đổi mode executor, không chạy deployment.

- Đề xuất `IGenerationAdmissionGate.CheckAsync(ActorContext, GenerationCandidate, string idempotencyKey, CancellationToken)`: verify active workspace + grant, revision/hash/profile/mode; không giả vờ khóa bản DB nếu chỉ pin immutable revision. Candidate invalid, digest sai hoặc DB-only thiếu revision theo endpoint hiện tại là 422; cùng key khác payload là 409. Caller không có role là 403; project ngoài workspace không được tiết lộ. Không quy định 412 mới.
- Đề xuất `IPackagePreflight.ValidateAsync(StagingTree, SourceInventory, CancellationToken)`: kiểm path dưới staging root, không chứa .env thật, symlink/cache hoặc secrets. Gói full-stack cần backend/frontend được profile hỗ trợ, lockfile, README chạy và source inventory; manifest-only không được quảng bá là starter.
- Đề xuất `IStageEvidenceGate.Evaluate(CandidateFingerprint, BuildReceipt, ArchitectureReceipt, TestReceipt)`: đối chiếu cùng SHA và pinned inputs; không tính NotRun là Pass; starter chỉ mở ZIP khi có test dương tính và không lỗi theo contract hiện có.
- Stage failure ghi receipt với mã an toàn. Không auto-retry lỗi schema/quyền/deterministic; recovery theo lease và idempotency hiện hành, không áp dụng hay publish trên candidate stale. Chỉ dọn thư mục tạm do job sở hữu, giữ báo cáo lỗi và gói đã được xác minh.
- Không suy ra toàn hệ thống DB-only chỉ vì guard enqueue có ở một endpoint. Coverage các đường khác cần proof riêng.

| ID | Given / When | Then | Side effect | Evidence |
|---|---|---|---|---|
| PIP-G01 | Staging có .env thật hoặc symlink ngoài root; kiểm preflight | Publish ZIP bị chặn, báo nhóm nguyên nhân | Không tạo ZIP công bố | NotRun |
| PIP-G02 | Receipt thiếu/khác candidate hoặc không có test pass; kiểm proof | Gate Blocked, không gắn nhãn StarterVerified | Giữ diagnostics | NotRun |
| PIP-G03 | Replay cùng key/candidate rồi đổi digest với cùng key | Replay về cùng job; payload khác trả 409 theo contract | Không tạo job thứ hai | NotRun |
| PIP-G04 | DB-only thiếu revision, hoặc caller sai workspace | 422 RevisionRequired cho project được phép nhưng thiếu revision; không tiết lộ project ngoài workspace | Không enqueue | NotRun |
| PIP-G05 | Worker mất lease khi đang verify | Không công bố candidate từ lease hết hạn; giữ bản trước | Chỉ cleanup staging sở hữu | NotRun |
| PIP-G06 | Chọn manifest-only | Label và inventory chỉ phản ánh những artifact thực có | Không báo ZIP/UI runnable | NotRun |
