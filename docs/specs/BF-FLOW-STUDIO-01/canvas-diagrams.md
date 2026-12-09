# Sơ đồ khối và tương tác canvas

Scope: BF-FLOW-STUDIO-01. Các sơ đồ là thiết kế cần triển khai, không phải ảnh runtime. Màu và typography lấy token Studio; nút/cổng có nhãn, không phân biệt chỉ bằng màu.

## D01 · Bố cục màn hình

```text
┌─ Project / Flow / revision ── Hoàn tác ─ Kiểm tra ─ Chạy thử ─ Lưu ┐
│ Kho khối           │ Canvas: pan, zoom, fit      │ Inspector     │
│ Tìm kiếm           │                            │ Loại khối     │
│ Start / End        │ [Start] → [If] ┬ → [End A]  │ Input/case    │
│ If / Switch        │                └ → [End B]  │ Cổng vào/ra    │
│ Vòng lặp (pha C)   │                            │ Lỗi khối      │
├────────────────────┴────────────────────────────┴───────────────┤
│ Diagnostics | Trace chạy thử | Chọn mục → focus khối hoặc dây   │
└─────────────────────────────────────────────────────────────────┘
```

Desktop: palette khoảng 240 px, inspector khoảng 320 px, canvas chiếm phần còn lại; resize chỉ đổi layout. Ở 360 px: toolbar xuống hàng, palette/inspector mở bằng nút, có chế độ danh sách khối và nút Nối thay kéo-thả. Empty state: một nút **Thêm bước đầu tiên**; project chưa có Flow không tự tạo draft cho đến khi người dùng chọn **Tạo luồng**. Header luôn hiển thị **Chưa lưu / Đã lưu / Xung đột** và revision.

## D02 · If/Else là hai cổng, không phải hai khối điều kiện

```mermaid
flowchart LR
  S(["Start"]) -->|next| I{"If: needsReview?"}
  I -->|true - Dung| T(["End: nhan nhanh duyet"])
  I -->|false - Sai / Else| F(["End: nhan nhanh khong duyet"])
```

| Khối | Cổng vào | Cổng ra | Inspector |
|---|---|---|---|
| Start | Không; đúng một Start mỗi graph | Một `next` | Đầu vào của Flow hiển thị riêng |
| If | Cổng điều khiển vào | Một `true`, một `false` | Pha B chọn input boolean đã khai báo; không ép string "true" thành true |
| Switch | Cổng điều khiển vào | Nhiều `case` có giá trị chuỗi khác nhau, một `default` | Pha B chọn input string; bảng case; so sánh ordinal phân biệt hoa thường |
| End | Cổng điều khiển vào | Không | Nhãn mô tả và vị trí kết thúc; không tự gọi chức năng khác |

Thêm dây: chọn cổng ra → hover cổng vào hợp lệ → thả; khi dùng bàn phím/chạm thì mở menu đích. Cổng đang có dây chỉ thay khi người dùng chọn **Đổi đích**; hủy/đích sai giữ dây cũ. Kiểm type, cardinality, edge trùng, tự nối và cycle trước khi nhận vào draft. Hai end trong sơ đồ chỉ là kết quả mô phỏng: không gửi duyệt hay ghi dữ liệu.

## D03 · Switch và nhánh mặc định

```mermaid
flowchart LR
  S(["Start"]) --> W{"Switch: channel"}
  W -->|case: web| A(["End Web"])
  W -->|case: store| B(["End Store"])
  W -->|default| C(["End Other"])
```

Đổi giá trị case giữ edge ID nếu chỉ đổi điều kiện. Xóa case có dây: xác nhận, một thao tác undo khôi phục case và dây. Nếu thiếu default, giữ bản nháp nhưng không kiểm qua để chạy/lưu. Không lấy cổng đầu tiên làm fallback.

## D04 · Hành trình UI, API và trạng thái lỗi

```mermaid
flowchart TD
  P["Mo project va lay manifest"] --> D["Chinh canvas tren draft"]
  D --> V["Kiem tra candidate hien tai"]
  V -->|400, 422| N["Gan diagnostic vao khoi hoac day"]
  N --> D
  V -->|401, 403, 404, 503| H["Bao loi dung nguyen nhan; giu draft"]
  V -->|200| X{"Tiep theo"}
  X --> T["Chay thu fixture"]
  X --> S["Luu revision"]
  T --> A["Trace theo digest; khong ghi DB"]
  A --> D
  S -->|201| C["Da luu revision bat bien"]
  S -->|409| K["Doc head moi; doi chieu; khong ghi de"]
  K --> D
  C --> G["Sang buoc dong goi neu profile support"]
```

Kéo node chỉ lưu layout local; thêm/xóa/nối/config sửa draft, không gọi API. Ctrl/⌘+Z ngay sau xóa node khôi phục node và các dây của một lệnh. Chỉ ba nút Validate/Chạy thử/Lưu phát request nghiệp vụ; mở/tải lại project dùng API đọc. Mỗi request có generation token nội bộ của editor + project + digest để bỏ phản hồi khi draft đổi hoặc người dùng rời project.

## D05 · Lỗi có điểm quay lại

- Lỗi của cổng/case: danh sách cho tên node/edge, nhấn mục lỗi cuộn và focus đúng khối/dây; thông báo aria-live không cướp focus khi không có hành động.
- 409: show bản đang sửa và head mới; chọn so sánh hoặc tải mới sau khi bảo toàn draft; không tự retry POST.
- 503: thông báo dịch vụ lỗi, cho thử lại thao tác tương ứng; không đặt lại mật khẩu hoặc làm mất draft.
- Nếu phân quyền thu hồi, khóa thao tác ghi và giữ bản nháp trong phiên, không hiển thị payload chưa được phép.

Xem [toán tử và vòng lặp](operators-and-loops.md), [luồng đóng gói](packaging-journey.md) và [hợp đồng component](component-kit.md).
