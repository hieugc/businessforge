# BusinessForge Studio — Canvas-First UX/UI Architecture

**Trạng thái:** Owner-approved UX/UI direction (2026-12-20)
**Prototype HTML tương tác:** [`docs/technical-audit/wireframe-studio-canvas.html`](../../technical-audit/wireframe-studio-canvas.html)

## 1. 5 Quyết định kiến trúc UX/UI đã chốt

1. **Canvas-First Toàn Màn Hình (`100vw × 100dvh`):**
   - Toàn bộ Studio lấy **Canvas lưới tương tác** làm trung tâm, không nhồi các màn thiết kế vào khung thẻ chật hẹp hay giữ các bảng biểu quản trị nặng nề.
   - Mọi panel tạo/sửa Entity, Field, Flow, App UI và khung nhập **Mã kỹ thuật** đều là panel nổi (floating/dockable, có thể thu gọn) nằm ngay trong Canvas.
2. **Điều hướng tối giản (1-Row Topbar `48px` + Stage Switcher + Admin Drawer):**
   - **Bỏ Sidebar 10 nhóm cồng kềnh** khỏi không gian thiết kế chính.
   - **Topbar 1 dòng (`48px`):** `[Logo + Project Switcher ▾]` · `[ERD | Flow | Lifecycle | App UI | Build & ZIP | Agent]` · `[Undo/Redo] [Zoom/Grid] [Quản trị ⚙] [☀/☾] [Lưu Revision]`.
   - **Admin & Ops Drawer (Slide-over):** Gom toàn bộ `Workspaces`, `Users & Roles`, `Repositories`, `Operations / Logs / Health`, `MCP Host`, `Settings (VI/EN)` và `Hướng dẫn / Tour` vào 1 Drawer/Modal gọn khi bấm `⚙ Quản trị`.
3. **Entry Experience (Vào thẳng Canvas):**
   - Sau khi đăng nhập, Studio mở thẳng **Canvas của Project gần nhất** (giống Figma / Draw.io), không bắt người dùng đi qua trang Overview nhiều KPI trước.
   - Bấm **Project Switcher** ở góc trên trái để đổi Project hoặc khởi tạo nhanh từ mẫu (`CRM`, `HRM`, `Inventory`, `Empty`).
4. **Design System 100% Tailwind v4 + Dark-First:**
   - Chuẩn hóa toàn bộ **78 file `.tsx`** về **Tailwind v4 + `tokens.css`**, xóa dần **10 file CSS thủ công (1,002 dòng)** và **79 thẻ HTML native** trong `studio-ui-reuse-baseline.json`.
   - Mặc định **Dark Mode** chuẩn Draw.io / Mermaid Live (nền `#0f172a` / `#111827`), có nút chuyển Light/Dark tức thì.
5. **Dual-Mode Designer (Kéo thả + Mã kỹ thuật):**
   - Cột trái nổi có 2 tab: **`Kéo thả` (Draw.io Shapes/Templates)** và **`Mã kỹ thuật` (`Mermaid DSL` | `Business IR JSON`)** đồng bộ 2 chiều với Canvas.
   - Cột phải nổi có 2 tab: **`Thuộc tính` (Properties)** và **`Hiển thị` (Grid/Snap/Layout)**.

---

## 2. Ánh xạ các công đoạn trên Canvas Stage Switcher

| Công đoạn trên Topbar | Chức năng chính | Chế độ hiển thị |
| --- | --- | --- |
| **ERD** | Entities, Fields, FK, Relationships | Full-screen `@xyflow/react` Canvas + Floating Palette/Code & Inspector |
| **Flow** | Execution Flow (`Start`, `If`, `Loop`, `Parallel`, `Return`) + Simulate | Full-screen `@xyflow/react` Flow Canvas + Floating Node/Mermaid Code & Trace |
| **Lifecycle** | Entity State Machine (`Draft → Active → Closed`) | State Graph Canvas + Transition Inspector |
| **App UI** | `AP-01..08` (Pages, Forms, Tables, Theme, Bindings) | Live Responsive App Preview Canvas + Component/Slot Floating Panel |
| **Build & ZIP** | Chạy Generation Pipeline, xem Build/Test checks & tải ZIP độc lập | Pipeline Stage Canvas + Live Logs / Artifact Preview |
| **Agent** | Specification Factory, Implementation Factory, Evaluation | Kanban / Agent Graph + Spec/Task Detail Drawer |
