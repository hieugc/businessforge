# BusinessForge Studio — Technical UI/UX, Tailwind & Wireframe Audit

**Ngày kiểm tra:** 2026-12-20
**Commit baseline:** `dee40f9` (`[REM-UI-02] feat: complete Studio wireframe parity, fullscreen designers, and P0/P1/P2 remediation`)
**Nguồn đối chiếu:** [`references/support_businessforge`](../../references/support_businessforge/README.md) · [`docs/specs/BF-STUDIO-UI-01/support-adoption-mapping.md`](../specs/BF-STUDIO-UI-01/support-adoption-mapping.md) · `src/BusinessForge.Studio/src/` · `quality/frontend/studio-ui-reuse-baseline.json`

## Xem tài liệu kỹ thuật cục bộ (Self-hosted Mermaid)

Mermaid.js đã được tải sẵn về [`vendor/mermaid.min.js`](vendor/mermaid.min.js) (không phụ thuộc Internet/CDN). Để host local:

```bash
npx --yes serve docs/technical-audit -l 4173
# Mở trình duyệt tại http://localhost:4173
```

---

## 1. Tổng quan kiến trúc & Khoảng trống giao diện / chức năng

```mermaid
flowchart LR
  S["Support Reference (48 surfaces)"] --> R["R: 7 surfaces (UI + API day du)"]
  S --> P["P: 19 surfaces (API/UI mot phan)"]
  S --> G["G: 18 surfaces (Thieu capability / endpoint day du)"]
  S --> L["L: 6 surfaces (Local browser)"]
  S --> X["X: 2 surfaces (Standalone app)"]
  S --> A["A: 2 surfaces (API co san, chua mount day du)"]

  G --> GAP1["Thieu URL Routing that (/w/*, /p/*, /a/*), dang dung hash #section=..."]
  G --> GAP2["Thieu man hinh ST-06 Workspace Settings (/w/settings)"]
  G --> GAP3["2 thu muc rong: code-explorer/ va workflow-designer/"]
  G --> GAP4["Man hinh gop tab: ST-15/16 trong templates, MCP-01 & OpsRegistry trong operations"]
```

### Danh sách giao diện & chức năng chưa có / chưa hoàn chỉnh
1. **Browser URL Routing thật (`/w/...`, `/p/...`, `/a/...`):** `support_businessforge` định nghĩa 48 route URL độc lập; Studio production hiện dùng hash state (`#section=...&tab=...&project=...` tại `src/app/shell/useDashboardHashSync.ts`).
2. **Màn hình `ST-06` Workspace Settings (`/w/settings`):** Chưa có trang Settings riêng cho workspace; hiện chỉ có `PreferencesControls` (VI/EN, Light/Dark/System) trên header và SignIn.
3. **2 thư mục feature trống (chỉ có `.gitkeep`):**
   - `src/BusinessForge.Studio/src/features/code-explorer/`
   - `src/BusinessForge.Studio/src/features/workflow-designer/`
4. **Màn hình gộp tab thay vì route/nav riêng:**
   - `ST-15` (Component Catalog) & `ST-16` (Design System) đang gộp chung trong tab `templates` (`ComponentCatalogPanel` + `DesignSystemShowcase`).
   - `MCP-01` (`McpHostView`) và `AW-06/07/08` (`OpsRegistryView`) đang gộp làm tab con trong `OperationsPanel`.
5. **Phân bổ 48 surfaces theo `support-adoption-mapping.md`:** `7 R`, `19 P`, `18 G`, `6 L`, `2 X`, `2 A` (lưu ý một số dòng trong mapping có 2 tag ví dụ `P` + `L`). Dù các commit `REM-*` đã bổ sung UI cho nhiều surface (`WorkspacesView`, `UsersAdminView`, `RepositoryConnectionsView`, `ReleasesView`, `OpsRegistryView`, `McpHostView`, `AppDesignerHubView`, `LifecycleDesignerView`, `ArchitectureProfilesView`, `TaskKanbanBoard`), phần lớn các màn nhóm `G` vẫn hoạt động ở mức manifest/local preview hoặc giới hạn quyền/endpoint so với prototype Support.

---

## 2. Thống kê Tailwind CSS vs Custom CSS (78 file `.tsx`)

```mermaid
flowchart TD
  ALL["78 file .tsx trong BusinessForge.Studio/src"] --> PURE["14 file Pure Tailwind (khong .css rieng, khong inline style)"]
  ALL --> MIXED["23 file Mixed (Tailwind + .css rieng hoac inline style)"]
  ALL --> NOTW["41 file Chua dung Tailwind (CSS thu cong / wrapper / inline)"]

  NOTW --> SHARED["13/19 shared/ui primitives (DataTable, FormField, Modal, Panel, Tabs, StudioNavigation...)"]
  NOTW --> FEAT["28 file app/features (App.tsx, FlowCanvas, GraphViews, ReleasesView, OpsRegistryView, UsersAdminView, WorkspacesView...)"]
  NOTW --> CSS["10 file CSS thu cong: 1,002 dong (modern.css 317d, style.css 152d, flow-editor.css 126d...)"]
```

- **14 / 78** file dùng thuần Tailwind.
- **23 / 78** file dùng hỗn hợp Tailwind + import `.css` hoặc `style={{...}}`.
- **41 / 78** file **chưa dùng Tailwind utility class nào**, phụ thuộc vào **10 file `.css` thủ công (1,002 dòng)**:
  - `app/shell/modern.css` (317 dòng), `app/shell/style.css` (152 dòng), `app/shell/stitch-parity.css` (89 dòng)
  - `features/graph/flow-editor.css` (126 dòng), `features/graph/graph-views.css` (45 dòng)
  - `features/agent-workbench/implementation-factory.css` (99 dòng)
  - `features/generation/generation-explorer.css` (57 dòng)
  - `shared/ui/studio-shell/fullscreen-workspace.css` (44 dòng)
  - `features/entity-designer/erd-designer.css` (40 dòng)
  - `features/operations/operations.css` (33 dòng)

---

## 3. UX/UI chưa đạt & Nợ kỹ thuật

```mermaid
flowchart LR
  QG["UI Quality Gates (ui-quality-gates.sh)"] --> PASS["PASS: RC-01 Tokens, RC-02 Reuse/Arch, RC-06 Standalone App"]
  QG --> BLK["BLOCKED: RC-03 Browser E2E, RC-04 A11y & Responsive"]
  QG --> NOTRUN["NOTRUN: RC-05 Visual PNG Baseline (chua cau hinh runner)"]
  QG --> FAIL["FAIL: RC-07 MCP capability & UI correctness"]
```

1. **Quality Gates (`bash scripts/quality/ui-quality-gates.sh`):** `RC-01`, `RC-02`, `RC-06` đạt **PASS**; `RC-03` & `RC-04` đang **BLOCKED**; `RC-05` là **NOTRUN** (chưa có PNG baseline runner); `RC-07` (MCP) đang **FAIL**.
2. **Nợ tái sử dụng UI (`quality/frontend/studio-ui-reuse-baseline.json`):** Còn **20 file `.tsx`** dùng **79 thẻ HTML native** thay cho `shared/ui/` (`39 <button>`, `37 <input>`, `3 <dialog>`).
3. **Kích thước bundle build (`pnpm run build`):** `dist/assets/index-BtEt8aMF.js` đạt **875.76 kB** (gzip **276.48 kB**), vượt ngưỡng 500 kB của Vite do chưa code-split `three` (`GuideScene3D`) và `@xyflow/react`.

---

## 4. Thống kê Wireframe

- **48 surfaces của `support_businessforge`:** **100% đã có** bộ 3 ảnh (`reference-1440x900.png`, `desktop-1440x900.png`, `mobile-390x844.png`) tại `references/support_businessforge/docs/frontend/acceptance/screenshots/`.
- **8 giao diện riêng của production Studio chưa có wireframe trong `support_businessforge`:**
  1. `UserGuideWorkbench` + `GuideScene3D` + `GuideEditorPanel` + `GuideModal` (Hướng dẫn 3D Three.js)
  2. `ProductJourneyPanel` (4-step Product Journey trên Overview)
  3. `FactoryViewsInventory` (tab `factory`)
  4. `TemplateCatalogPanel` (danh sách Machine Templates)
  5. `RevisionComparison` (so sánh xung đột revision)
  6. `StoredRevisionReview` (duyệt revision lưu trữ)
  7. `ScenarioDesigner` (thiết kế test nghiệp vụ)
  8. `ImpactPanel` & `SequenceDiagramSvg` (trong `GraphViews`)
