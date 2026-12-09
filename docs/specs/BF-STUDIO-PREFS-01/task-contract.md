# Task Contract — BF-STUDIO-PREFS-01

## 1. Metadata
Status: DRAFT

- Kind: fullstack; owner đề xuất Dot. Thay đổi Studio, không đổi Business IR.
- Khác [BF-THEME-01](../BF-THEME-01/README.md): task này thêm lựa chọn cá nhân Studio, không sinh theme cho app độc lập.

## 2. Business outcome
Người dùng chọn Tiếng Việt hoặc English và Sáng, Tối hoặc Theo hệ thống. Đổi ngay, không mất input/phiên, giữ lựa chọn khi reload. Giao diện đăng nhập và shell gọn, rõ tương phản, không làm lại nghiệp vụ.

## 3. Actors and permissions
Khách trước đăng nhập và thành viên có cùng quyền chọn. Sở thích thuộc trình duyệt, không đổi quyền, workspace hay tài khoản.

## 4. Use cases and business rules
UC-PREF-01: chọn VI/EN, cập nhật nội dung và html lang. UC-PREF-02: chọn Light/Dark/System, áp dụng token ngay. Mặc định VI + System. UC-PREF-03: tải lại và khôi phục sở thích hợp lệ.

## 5. Invariants and data effects
Không ghi DB, không đổi API hay secret. Locale và theme không ảnh hưởng quyền hoặc giá trị nghiệp vụ. Chỉ lưu hai lựa chọn đã xác thực vào localStorage.

## 6. Error and edge cases
Giá trị lưu hỏng hoặc storage bị chặn: fallback VI/System và không crash. System phản ứng khi OS đổi; Light/Dark không bị OS ghi đè. Lỗi auth được dịch từ mã, có fallback an toàn.

## 7. Scope and non-goals
Phạm vi đầu: SignIn, App và WorkspaceDashboard chrome/navigation/feedback; chỉnh khoảng cách, typography và surface token. Không tuyên bố toàn bộ nội dung feature đã dịch; không framework CSS mới, ảnh nền bắt buộc hay theme riêng theo tenant.

## 8. Independent acceptance criteria
| AC ID | Given | When | Then | Test ID | Evidence |
|---|---|---|---|---|---|
| PREF-01 | Khách hoặc thành viên | Chọn VI hoặc EN | Text scope và html lang đổi ngay, giữ input | P-01 | NotRun |
| PREF-02 | OS Dark/Light | Chọn System rồi đổi OS | UI đổi đúng, explicit override không đổi | P-02 | NotRun |
| PREF-03 | Có cấu hình hoặc storage lỗi | Reload | Giữ lựa chọn hợp lệ hoặc fallback an toàn | P-03 | NotRun |
| PREF-04 | API trả lỗi đã biết hoặc lạ | SignIn thất bại | Hiện bản dịch theo code/fallback, không in lỗi thô | P-04 | NotRun |
| PREF-05 | Keyboard hoặc viewport hẹp | Đổi lựa chọn | Focus rõ, đủ tương phản và không tràn | P-05 | NotRun |

## 9. Approved assumptions and open questions
Không bao gồm dịch nội dung project. Không triển khai code trước khi spec được review và ready.

## 10. Traceability
UC-PREF-01..03 → [typed contracts](interface-contract.md) → App/SignIn/Shell → browser storage → [P-01..05](test-spec.md).
