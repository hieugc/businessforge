# Pencil · nguồn chuẩn và cách mở đúng spec

Nguồn nhập: [chat Blueprint kiến trúc thư mục](https://chatgpt.com/c/6b1aee19-fe1c-83ec-bc3e-f4d83f7c7dc0).
Bản Blueprint gốc được giữ nguyên ở root dưới tên `BLUEPRINT.txt`; SHA-256
`7947321f9c2827ae4086a6efab032d3396a0e0b63df45e80b72c84063beec8e5`.
Đây là bản đồ nơi đọc tài liệu, không thay thế spec màn hình và không chứng minh
tính năng đã triển khai. Ảnh infographic Blueprint chỉ giải thích kiến trúc.

## Khi Pencil nhận một yêu cầu

1. Chọn đúng ID trong [43 spec màn/vùng](screen-specs/README.md),
   dùng [phụ lục](screen-specs/annex.md) để tìm tab/dialog/standalone/MCP.
   Đọc [chuẩn UI chung](screen-specs/shared-ui-contract.md) và spec riêng trước.
   ID đề xuất không phải route đang chạy.
2. **Hình thức:** chọn ảnh chủ đạo và đúng vùng trong [concepts/](concepts).
   Bộ Blueprint có ảnh gốc lưu riêng trên Mac tại
   `~/Projects/OpenPencil/designs/blueprint-reference/` kèm manifest byte và SHA-256.
   Các ảnh tổng/infographic/asset board không phải frame đã duyệt; dùng
   minh họa rời đúng ownership, không làm phẳng toàn screenshot thành layout.
3. **Hành vi:** lấy dữ liệu, điều kiện, quyền, state và khả năng thao tác từ
   business definition, hợp đồng hoặc source đã ghim. Ảnh runtime chỉ để so hành vi.
   Nếu mockup có nút hoặc số liệu chưa có API, đánh dấu PROPOSED hoặc bỏ khỏi frame
   triển khai; không thay API chỉ vì hình vẽ. Không gửi bí mật hay dữ liệu khách hàng vào Pencil.
4. Vẽ layer chỉnh sửa được, bố cục và semantic tokens theo spec. Giữ nháp cũ nếu
   đang đối chiếu. Xuất ảnh riêng theo viewport và trạng thái; ghi tên/ID frame,
   spec revision/hash, asset/hash, source revision, người duyệt và sai khác.
   Không tự gắn APPROVED.
5. Một bản đã duyệt cho cả Codex và Anti. BUILD nhận đúng spec/frame/export đã
   ghim; Playwright kiểm hành vi trên app thật riêng với kiểm visual.

`Requirement → Spec màn hình → Frame + export đã duyệt → Interface/API → Implementation → Test → Evidence`

## Đợt màn ưu tiên từ chat Blueprint

| Màn được nêu trong chat | Mở spec nào trước khi vẽ | Ranh giới cần giữ |
| --- | --- | --- |
| Business Design Workbench | [ST-07](screen-specs/st-07.md), [ST-08](screen-specs/st-08.md), [ST-09](screen-specs/st-09.md), [ST-10](screen-specs/st-10.md) | Không vẽ editor lưu khi source chỉ đọc hoặc chưa có API. |
| Workflow và Execution Flow | [ST-11](screen-specs/st-11.md), [ST-12](screen-specs/st-12.md) | Lifecycle, execution và generation DAG khác nhau; không gọi node đề xuất là chạy được. |
| Generation Pipeline | [ST-17](screen-specs/st-17.md) | Stage chưa có event không hiển thị Done. |
| Job Detail và Evidence | [ST-18](screen-specs/st-18.md), [ST-19](screen-specs/st-19.md), [ST-20](screen-specs/st-20.md) | Gắn đúng job/attempt/revision; manifest không thay source ZIP. |
| Agent Task Board | [AW-04](screen-specs/aw-04.md), [Chi tiết Task](task-detail-screen-spec.md) | Task Planned và agent Blocked có thể đồng thời; Viewer không có thao tác ghi. |
| Agent Run và Execution Trace | [AW-05](screen-specs/aw-05.md), [AW-08](screen-specs/aw-08.md) | History hiện có không chứng minh có run coordinator, cancel hay resume tùy ý. |
| Generated App Page Builder | [ST-14](screen-specs/st-14.md), [AP-01](screen-specs/ap-01.md), [AP-02](screen-specs/ap-02.md) | Design builder không phải giao diện app đã sinh. |
| Theme Editor và Design Tokens | [ST-16](screen-specs/st-16.md), [AP-06](screen-specs/ap-06.md) | Token Studio và token app standalone tách; không import nhầm runtime. |

Danh sách trên là thứ tự chuẩn bị thiết kế, không khẳng định có đúng tám
ảnh độc lập được duyệt hoặc rằng các nhóm còn lại đã đủ spec/visual.
