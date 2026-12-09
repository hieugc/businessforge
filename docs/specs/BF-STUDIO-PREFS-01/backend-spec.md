# Backend Technical Specification — BF-STUDIO-PREFS-01

## 1. Runtime and architecture context
Không đổi backend. API vẫn cùng origin thông qua Studio proxy, JSON và auth hiện có giữ nguyên.

## 2. API contract
Không thêm route, header locale bắt buộc, field JWT hoặc DB. Bản dịch lỗi map theo code ở [BF-API-RESPONSE-01](../BF-API-RESPONSE-01/README.md). Trước rollout code lỗi chuẩn thì client dùng fallback phù hợp.

## 3. Typed interfaces and functions
Không thêm C# type. UI chỉ tiêu thụ ApiError tại client boundary.

## 4. Actual call graph
Theme/locale controls → PreferencesProvider → browser only.

## 5. Data model and database effects
Không thay data model, schema hay migration.

## 6. Validation, authorization and transaction sequence
Chỉ validate giá trị lưu trên client, không thay các policy hiện hành.

## 7. Test-first specification
P-01/P-03 xác nhận toggle không gửi request hoặc đổi phiên.

## 8. Tool plan
Kiểm Git diff scope và browser network; không chạy full backend suite cho phần UI riêng này.

## 9. Generated/custom ownership
Không thay generator.

## 10. Observability and security
Không lưu token hoặc identity vào preference key.

## 11. Non-goals and unresolved questions
Không làm bản dịch server, thay DB hoặc phụ thuộc CDN.
