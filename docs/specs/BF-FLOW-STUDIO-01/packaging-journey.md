# Quy trình đóng gói cho người dùng Studio

Thiết kế một lối vào trong Studio, không yêu cầu người dùng biết terminal, cổng backend, hoặc tên script. CLI còn làm công cụ cho dev/test. Dùng chung quy trình cho **mọi project hợp lệ**; CRM/HRM/Inventory chỉ là dữ liệu mẫu.

## D08 · Từ lần đầu mở đến tải gói

```mermaid
flowchart LR
  N["Tao / nhap project"] --> M["Mo hinh va man hinh"]
  M --> V["Kiem tra nghiep vu"]
  V --> R["Luu revision"]
  R --> P["Chon loai goi va profile"]
  P --> F{"Tien kiem dat?"}
  F -->|khong| B["Chi ro viec can sua; quay ve dung buoc"]
  B --> F
  F -->|dat| J["Gui job va theo doi build / test / package"]
  J -->|that bai| E["Xem bao cao; sua roi chay luot moi"]
  J -->|co bang chung| A["Danh sach file / SHA / Download"]
  A --> C["Chay thu doc lap tu ZIP"]
  C --> D["Phat hanh rieng neu duoc duyet"]
```

## Stepper và nút tiếp theo

| Bước | Người dùng thấy/làm | Điều kiện qua bước | Không đạt thì |
|---|---|---|---|
| PK01 Bắt đầu | Workspace trống có nút Tạo project / Nhập Business Definition. Chọn ví dụ là tùy chọn | Project có ID ổn định và quyền Edit | Hoàn thành form/đăng nhập; không đề nghị chọn CRM bắt buộc |
| PK02 Mô hình | Thêm entity, operation/quyền, màn hình; Flow tùy nhu cầu | Kiểm schema + nghiệp vụ; màn cần API có binding | Nhảy đến node/field/operation lỗi; trình bày launch checklist |
| PK03 Chốt revision | So sánh draft; nút Lưu; thấy revision/digest | API trả 201 với snapshot; không stale | 409 giữ draft; Không gói từ draft chưa lưu |
| PK04 Chọn gói | Nút **Đóng gói** từ project đã lưu; lựa chọn manifest hoặc full-stack theo capability | Profile, toolchain, revision, UI kit nếu cần và executor đã cấu hình | Option không hỗ trợ bị khóa và giải thích điều kiện, không tự downgrade |
| PK05 Chạy | Tóm tắt artifact sẽ nhận; nhấn **Bắt đầu**; tiến độ theo receipt | Job có ID, trạng thái terminal và chứng cứ build/test/package tương ứng | Lỗi có mã hỗ trợ và báo cáo; browser reload không tạo job khác |
| PK06 Tải và chạy thử | Liệt kê file, kích thước, SHA, hướng dẫn chạy; nút tải từng artifact | Metadata và content cùng đạt; full-stack có frontend/backend/lockfile/docs | 503 hiển thị file thiếu/hỏng; không báo tải thành công hoặc tự sinh lại |
| PK07 Phát hành | Reviewed source/bản build; phát hành riêng nếu người dùng yêu cầu | Clean-room từ đúng gói và approval đúng revision | Mở lại phần bằng chứng; không tự push, deploy hoặc migrate DB đang dùng |

Không bắt người dùng lặp qua nút đã đạt nếu quay lại same revision/options. Draft mới sau job không thay gói cũ: hiển thị rõ gói A thuộc revision X, bản nháp Y chưa đóng gói. CTA đầu tiên duy nhất ở mỗi bước; hướng dẫn xuất hiện bên cạnh bước đang chặn.

## Loại gói và trạng thái adapter

| Người dùng chọn | Hiện tại / đề xuất | Thành phần phải có |
|---|---|---|
| **Manifest / định nghĩa** | Executor mặc định có đường manifest-only | Manifest, snapshot/hash, báo cáo phù hợp; **không có backend/frontend chạy độc lập** |
| **Starter full-stack** | Engine có đường sinh starter .NET + React; Studio chỉ được bật khi trusted starter executor và profile/toolchain phù hợp | Backend + frontend hoàn chỉnh theo feature được duyệt, OpenAPI + typed client, hồ sơ build/test/ownership, hướng dẫn chạy và source ZIP khi thực sự có |
| **API-only** | Đề xuất profile riêng nếu được duyệt; không mặc định suy là có | Backend/API + contract + test; rõ nhãn không có UI |

Mô phỏng của Flow 1.0 và kiểm cấu trúc parallel/join của Flow 1.1 không tự chứng minh executable source; While/Do While trong Flow 1.2 vẫn chỉ là đề xuất. Nếu emitter chưa hỗ trợ flow/operator, preflight full-stack chặn rõ lý do; vẫn cho export manifest theo quyền nếu phù hợp. Không được bỏ Flow khỏi gói rồi báo thành công.

## Hợp đồng kỹ thuật

- Dùng A02–A05 cho load/validate/save và A07–A08 cho job/artifacts trong [API matrix](backend-spec.md). Một `PackagingIntent {revisionId,manifestSha256,profileId,profileVersion,packageKind,uiKitVersion?}` là đề xuất UI/contract; gửi fields hiện được endpoint hỗ trợ, không tự giả param đã có. Server kiểm lại capability theo pinned revision và quyền.
- Tái dùng idempotency key cho cùng submit/candidate sau lỗi mạng; đổi candidate/options phải có key mới. Không auto retry sau 403/409. Poll đọc theo job id khi view active; stop khi terminal, logout hoặc unmount. Không fake tiến độ phần trăm nếu worker không phát stage events; hiển thị stage evidence hoặc “đang xử lý”.
- Metadata 200 không đủ: download qua client có bearer, check response status/content, đối chiếu SHA/size khi có; không điều hướng người dùng vào URL /api trần. Chỉ báo “starter đã kiểm” khi báo cáo đúng candidate có kết quả thực; NotRun khác Pass.
- Bố cục đề xuất: stepper bên trái hoặc đầu trang, panel chính ở giữa, summary phải với profile/revision/loại gói/file; màn hẹp dùng stepper dạng accordion. User có thể quay lại chỗ lỗi mà không rơi ra shell.

## PK-T01..07 · Ca nghiệm thu

1. Project mới chưa dùng dữ liệu mẫu vẫn đi được từ PK01 đến PK03; Browser phải thấy CTA đúng thứ tự.
2. Thiếu operation/binding khiến preflight chỉ đúng field/step, không tạo job. User Viewer không có CTA writer; gọi API trực tiếp bị chặn.
3. Manifest-only tải được và hiển thị **không có frontend**; không gắn nút “Chạy app”.
4. Nhấn hai lần hoặc reload chỉ thấy một job; đổi revision cho job/candidate khác.
5. Full-stack trên fixture được hỗ trợ: ZIP có backend, frontend, lockfiles, instructions, typed contract và reports; giải nén thật ngoài repo, dựng app, mở UI và thực hiện một thao tác API/DB đã khai báo.
6. Completed + metadata 200 + content 503 cho cảnh báo tải lỗi; digest mismatch chặn chấp nhận. Kiểm lại ZIP cùng hash sau khi kho file phục hồi.
7. Flow/operator chưa được emitter hỗ trợ bị chặn full-stack; không tự publish/deploy/migrate.

Tách scope test theo [factory acceptance](../factory-acceptance.md). Tất cả ca mới ở trang này là NotRun.
