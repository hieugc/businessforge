# Wireframe Specification — `FE-SUP-07`: Full-Screen Dual-Mode Designer (Draw.io + Mermaid Live)

**Mục tiêu:** Thiết kế không gian **toàn màn hình (`100vw × 100dvh`)** lấy Canvas lưới làm trung tâm. Toàn bộ các panel tạo/sửa Entity, Field, Relationship, Execution Flow và khung nhập **Mã kỹ thuật (Mermaid / Business IR JSON)** đều nổi (floating/dockable) ngay bên trong Canvas.

**Bản xem trước HTML tương tác:** [`docs/technical-audit/wireframe-designer.html`](../../technical-audit/wireframe-designer.html)
*(Host local: `npx --yes serve docs/technical-audit -l 4173` → mở `/wireframe-designer.html`)*

---

## 1. Bố cục tổng thể (Full-Screen Canvas `1440×900`)

```text
+---------------------------------------------------------------------------------------------------------------+
| [← Studio] [CRM · rev_42] | [ERD (Dữ liệu) | Flow (Luồng)] | [↶][↷] [84% v][+][-][Fit] [# Grid][↗][Save] |
+---------------------------------------------------------------------------------------------------------------+
|                                                                                                               |
|  +---------------------------+                                              +------------------------------+  |
|  | [Kéo thả] [Mã kỹ thuật]   |                                              | [Thuộc tính] [Hiển thị]      |  |
|  |---------------------------|                                              |------------------------------|  |
|  | (Tab Kéo thả - Draw.io)   |        +--------------------+                | Entity đang chọn: Customer   |  |
|  | [🔍 Tìm entity / mẫu...]  |        | Customer    4 flds |                | [+ Thêm trường mới]          |  |
|  |                           |        |--------------------|                | - Id: uuid [REQ]             |  |
|  | ▾ Thực thể trong sơ đồ    |        | 🔑 Id         uuid |                | - Name: string [REQ]         |  |
|  |  [Customer (4)] [Order]   |        | Name        string |-----+          | - Email: string [REQ][UQ]    |  |
|  |                           |        | Email  string [UQ] |     |          |                              |  |
|  | ▾ Kéo thả mẫu (Shapes)    |        +--------------------+     |          | ▾ Quan hệ (1)                |  |
|  |  [+ Thực thể trống]       |                                   v          |  Customer -> Order (1:N)     |  |
|  |  [+ Tài khoản/Khách hàng] |                          +----------------+  |  FK: CustomerId              |  |
|  |  [+ Đơn / Giao dịch]      |                          | Order   3 flds |  |  [+ Tạo quan hệ mới]         |  |
|  |                           |                          |----------------|  |                              |  |
|  | (Tab Mã kỹ thuật - Mermaid|                          | 🔑 Id     uuid |  | (Tab Hiển thị - Style)       |  |
|  |  [Mermaid] [IR JSON]      |                          | CustomerId uuid|  | [x] Grid (18px) [x] Snap     |  |
|  |  erDiagram                |                          | Total  decimal |  | [x] Nhãn mũi tên quan hệ     |  |
|  |    Customer ||--o{ Order  |                          +----------------+  | [Auto Layout] [Xuất Mermaid] |  |
|  |  [Áp dụng] [Sync từ Canvas|                                              +------------------------------+  |
|  +---------------------------+                                                                                |
|                                                                              [MiniMap]  [+][-][Fit][Lock]     |
+---------------------------------------------------------------------------------------------------------------+
```

---

## 2. Hợp đồng thành phần cần port vào Code

1. **Top Floating Toolbar (`48px`):**
   - Trái: Nút `← Quay lại Studio` (đóng full-screen về `ProjectWorkbench`), tên Project + badge `Revision` + trạng thái `Đã lưu` / `Chưa lưu`.
   - Giữa: Segmented switcher **`ERD (Dữ liệu)`** | **`Flow (Luồng thực thi)`** (chuyển tức thì giữa `EntityDesigner` và `FlowCanvas` ngay trong cùng không gian toàn màn hình).
   - Phải: `Hoàn tác (Undo)` / `Làm lại (Redo)`, `Zoom %` / `Fit View`, `Bật/tắt Grid & Snap`, `Bật/tắt Nhãn quan hệ`, `Lưu Revision`, `Light/Dark`.
2. **Left Floating Drawer (`320px`, có nút thu gọn):**
   - **Tab 1 — `Kéo thả` (Draw.io-style):** Ô tìm kiếm, danh sách Entity/Node hiện có trong sơ đồ (*In This Diagram*), và các mẫu kéo thả (*Shapes / Templates* + nút `+ Tạo mới` trực tiếp).
   - **Tab 2 — `Mã kỹ thuật` (Mermaid Live-style):**
     - 2 sub-tab: **`Mermaid`** (`erDiagram` khi ở ERD, `flowchart TD` khi ở Flow) và **`IR JSON`** (canonical Business Definition).
     - Nút **`Áp dụng vào Canvas`** (parse Mermaid/JSON -> cập nhật `draft`), **`Sync từ Canvas`**, và **`Mẫu nhanh` (CRM / HRM / Order Flow)**.
3. **Center Interactive Grid Canvas (`100%` nền):**
   - Nền lưới chấm/ô vuông (`radial-gradient` / `@xyflow/react` `<Background>`), hỗ trợ kéo thả mượt (`useNodesState`), nối handle trực tiếp để tạo Relationship / Flow edge, MiniMap + Controls góc dưới.
4. **Right Floating Inspector (`320px`, có nút thu gọn):**
   - **Tab 1 — `Thuộc tính`:** Tạo/sửa Entity, thêm/sửa/xóa Field (type, required, unique), tạo/sửa Relationship (FK, cardinality) hoặc cấu hình Node/Branch khi ở chế độ `Flow`.
   - **Tab 2 — `Hiển thị`:** Tùy chọn Grid, Snap-to-Grid, kích thước lưới (`10pt`/`18px`), hiện nhãn cạnh, `Sắp xếp tự động (Auto Layout)`, `Xuất Mermaid / JSON`.
