# Blank Project → ZIP → app chạy độc lập — DRAFT

Bổ sung từ lượt Antigravity Hydrogen Low, đã đối chiếu hợp đồng hiện tại. `Library / Book` là fixture tổng hợp cho project mới; CRM/HRM/Inventory là dữ liệu mẫu ngang hàng. Không giới hạn project ID thành enum, không có runtime mới.

- Đề xuất `CleanRoomCandidate { projectId, revisionId, jobId, sourceSha256, zipSha256, packageMode }`; phải pin candidate thực đã tải, không dùng checkout gốc thay gói.
- Đề xuất `Task<CleanRoomReceipt> VerifyAsync(CleanRoomCandidate, FixtureProfile, CancellationToken)`. Receipt riêng cho hash, extract, clean build, DB fixture, API, E2E, Custom và release; mỗi gate Pass/Fail/Blocked/NotRun, không gom thành một Boolean. Không lưu absolute dev path/credential trong report.
- Kiểm ZIP hash/size đúng metadata trước khi giải nén; từ chối entry trùng/thoát staging, symlink, archive quá giới hạn. Dựng app với lockfiles/verified commands của chính gói ở thư mục sạch, không import Studio, repo gốc hoặc node_modules bên ngoài. Chỉ migration trên PostgreSQL fixture disposable, không chạm DB dev.
- Sản phẩm clean-room phải chứng minh Browser UI → API → PostgreSQL cho operation đã khai báo. Preview không tạo bằng chứng ZIP. File Custom qua regenerate giữ đúng bytes, nhưng ZIP toàn thể chỉ đối chiếu tới checksum của từng candidate, không yêu cầu ZIP phải trùng khi đầu vào thay đổi.

| ID | Given / When | Then | Side effect | Evidence |
|---|---|---|---|---|
| CR-LIB-01 | Mở preview của project mới | Có preview; ZIP/runtime NotRun | Không phát hành gói | NotRun |
| CR-LIB-02 | Artifact metadata cung cấp hash; dùng ZIP khác checksum hoặc entry nguy hiểm | Từ chối trước bất kỳ bước build/run nào | Không ghi ngoài staging | NotRun |
| CR-LIB-03 | ZIP đã verify; giải nén/build độc lập rồi mở UI và thêm Book hợp lệ | React hiển thị kết quả API và đọc lại đúng row PostgreSQL sau reload | Một row trong DB fixture | NotRun |
| CR-LIB-04 | Viewer gọi thao tác tạo trực tiếp; request không có phiên; project ngoài workspace | 403, 401 và không tiết lộ dữ liệu scope khác theo từng hợp đồng | Không đổi DB | NotRun |
| CR-LIB-05 | Một extension Custom hợp lệ qua regenerate | Canary SHA khớp và file render ở output mới | Không ghi đè Custom | NotRun |

Build xanh, receipt local và job Completed không đủ mở ProductionReady; cần evidence từ đúng artifact và review riêng.
