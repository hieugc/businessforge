# CR-LIB-03 · Quyết định còn thiếu trước BUILD

**DRAFT, không thay spec đã lưu và không tự phê duyệt.** [CR-LIB-01–05](acceptance-handoff.md) · [mismatch generator/draft](../../audits/AGENT-WORKFLOW-SETUP-AUDIT/fixtures/library-book/build/SPEC-CHANGE-REQUEST.md) · [independent test spec](../../audits/AGENT-WORKFLOW-SETUP-AUDIT/fixtures/library-book/spec/test-spec.md).

**Outcome không đổi:** project mới từ Business Definition, không repo JSON fallback, không nhánh đặc biệt Library trong Engine. Tải ZIP đúng job/hash, unpack ngoài repo, build Release và chạy trên PostgreSQL disposable. Editor tạo Book hợp lệ qua React→API, reload đọc lại, SQL đúng một row; Viewer/no session không ghi, workspace khác không thấy dữ liệu và Custom giữ bytes khi regenerate.

| Quyết định | Hai hướng cần review | Bằng chứng cần |
|---|---|---|
| Companion List và route | Draft Create/detail-only khác generic Create cần List và hash route. Đề xuất fixture v2 ghi rõ List tối thiểu theo scope/grant và URL hiện hữu; nếu business không cho List hoặc cần exact path, giữ v1 và đề xuất thay generator có regression. | Emitted OpenAPI/grants/route + browser và HTTP. Không nới quyền để test qua. |
| Title validation và HTTP | Draft quy định trim U+0020, Unicode và ProblemDetails/Location riêng; source hiện tại khác. Chốt fixture v2 với exact mẫu biên và HTTP shape **được reviewer chấp nhận**, hoặc giữ v1 và bổ sung generator. Không ngầm đổi expected. | Test độc lập valid/invalid/denied/anonymous và DB không đổi khi bị chặn. |
| Auth/scope | Chốt issuer và claims của app sinh, scope negative case và chính xác status theo hợp đồng. Không dùng token Studio mặc định, không mock API để nghiệm thu. | Role/tenant matrix với status thật và kiểm SQL. |
| Pin và execution | Pin commit, business revision/digest, effective profile, job/attempt, ZIP SHA, fixture và spec hashes. Dùng runner hiện có làm nền; không nhận có lệnh Library E2E nếu runner hiện chỉ cover ba profile. | Mỗi CR-LIB có receipt và expected/actual. Không chạy khi chưa chốt spec/fixture/lệnh. |

**Khuyến nghị:** review fixture v2 trước vì ít đổi generator nhất. Không khẳng định đây là approval, không thay business invariants. Sau quyết định độc lập, sửa đồng bộ business, architecture, interface, backend, frontend và test thành một revision; mới giao BUILD. `CR-LIB-03` vẫn `NotRun`.
