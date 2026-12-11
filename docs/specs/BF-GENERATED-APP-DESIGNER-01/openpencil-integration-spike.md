# BF-OPENPENCIL-SPIKE-01 · OpenPencil adapter, không tạo Factory thứ hai

**Kết luận:** kiến trúc đề xuất hợp lý ở biên thiết kế. Chấp nhận tiếp tục thử trên
một lát cắt, **chưa duyệt tích hợp production**. BusinessForge checkout `e9e630f`,
OpenPencil cài trên Mac `v0.18.0` / `f70c35a`; không dựa vào tên package ở
upstream mới hơn. ZSeven-W chỉ là hướng tham khảo workflow, không nhập source
hay trộn định dạng vào spike này.

## Trách nhiệm và quyết định

- Giữ [Studio React](../../../src/BusinessForge.Studio), ControlApi, ModelGen,
  GenerationPlan/Engine, và emitter [FrontendGeneration](../../../src/BusinessForge.Engine/Generation/Emitters/FrontendGeneration.cs).
  BusinessForge sở hữu workspace/project/revision, IR, OpenAPI, RBAC, persisted
  evidence, generation and release gates. Không thay generator hay dựng
  orchestration/MCP registry song song.
- OpenPencil sở hữu editable canvas, file thiết kế và export lớp trình bày.
  `@open-pencil/embed` là iframe protocol. Self-host editor sử dụng editor route
  và callback lưu của host; các Cloud share/view embeds chỉ xem, không dùng
  thay editor. `editor.export()` của embed trả **FIG**, không trả React.
  React/Tailwind là tool `export_code` hoặc CLI export riêng (CLI dùng
  `--format=react --css=tailwind`). Không execute/publish TSX nhận từ provider
  như code ứng dụng đã duyệt.
- Chưa tạo `IDesignProvider` tổng quát, worker production, package runtime,
  thư mục vendors hoặc API ghi MCP. Chỉ thêm adapter khi chứng minh consumer
  đầu tiên, vào feature generation/design hiện có; portable route/editor host
  cần quyết định riêng. Export nhận artifact trình bày; binding đi qua typed
  generated client và extension slots đã đăng ký, không sửa file generator-owned.
- Kiểm license khi chọn package/artifact phân phối. Kho local ghi MIT ở root và
  embed, Cloud có LICENSE Apache 2.0 riêng. Không suy transitive/commercial/font
  rights từ LICENSE root; chưa làm dependency audit đầy đủ.

## Spike đã chạy trên Mac (fixture tổng hợp, không phải CRM)

Lệnh chạy lại ở Mac:
```sh
"$HOME/.nvm/versions/node/v22.23.5/bin/node" "$HOME/Projects/OpenPencil/spikes/businessforge-embed/smoke.cjs"
```

Evidence local:
`~/Projects/OpenPencil/spikes/businessforge-embed/evidence/2026-12-10T18-56-53-886Z/`
(`checks.json`, `saved.fig`, `embed-fig-roundtrip.png` và hai export độc lập).
FIG SHA-256:
`9c0280ad81a7f76e8e494b89b1d9288078c631ab4800d55e48de210e49d94911`.
TSX SHA-256:
`0211e6efe27a4b15463581d90b09604612bca2b28b508917b1f38bdb79149be3`.

| Check | Kết quả và phạm vi |
| --- | --- |
| Embed official, 2 origin loopback | PASS. Chromium mở fixture upstream `.pen` và nhận sự kiện `opened`; test host là trang cách ly, **không phải Studio production**. |
| Lưu qua host, mở lại và export FIG | PASS. Callback lưu qua HTTP cục bộ; mở lại bytes đã lưu dưới tên khác; `editor.export()` trả FIG. Prototype không phải ControlApi revision store. |
| Request lưu sai origin | PASS với endpoint fixture (HTTP 403); chưa đánh giá auth/CSP/tenant production. |
| Import `.pen` | Fixture button mở và hiển thị; ảnh báo một font bị thiếu/thay. Không khẳng định fidelity layout hoặc import mọi file `.pen`. |
| React/Tailwind headless | PASS cho fixture: dừng Vite editor thử nghiệm rồi chạy CLI local-file; hai lượt có cùng tên file và SHA-256. Không chứng minh deterministic với mọi thiết kế/phiên bản. |
| Source riêng / dịch vụ | Vite thử nghiệm, browser và host loopback đóng sau test. Không dùng PostgreSQL, không thêm service lâu dài, không sửa OpenPencil upstream hoặc production source BusinessForge. |
| Studio embed thật, CRM .NET/API/DB/RBAC, visual diff, ZIP standalone, deployment | **NOT RUN**. Không có release receipt cho tích hợp. |

## Lát cắt tích hợp tiếp theo và acceptance

Chọn **một màn CRM Lead List** với đúng nghiệp vụ đã có trong manifest và một
spec/frame đã duyệt. Không thêm Assign/Qualify/Convert nếu capability tương ứng
chưa chứng minh. Giữ `docs/design-handoff` là chuẩn thiết kế và spec CRM là
chuẩn nghiệp vụ. Đừng dùng fixture button bên trên làm frame CRM.

1. **AC-01 · Open/save/reopen trong Studio:** Editor mở đúng project/revision và
   chỉ lưu một design revision bất biến; Viewer không thể ghi cả qua UI lẫn API.
   Reload đọc lại đúng bytes/hash; deny khi sai workspace hoặc stale revision.
   Dùng origin allowlist chính xác, không wildcard postMessage, không gửi
   bearer/session credential cho iframe, có file size limit và CSP rõ ràng.
2. **AC-02 · Export đúng revision:** pin workspace/project, business revision
   và digest, screen spec ref/hash, design revision/FIG SHA, frame ID, profile,
   provider version, target và options. Kết quả chỉ gồm path tương đối hợp lệ,
   loại file và SHA; reject traversal, link hoặc trùng path; lưu evidence không
   chứa bí mật. Missing/stale/unapproved → fail closed trước khi bind.
3. **AC-03 · Bind và kiểm:** chỉ visual component được đưa vào khu staging;
   endpoint/permission/validation lấy từ IR/OpenAPI/client thật. Kiểm Lead List
   với PostgreSQL fixture, Viewer/Editor và isolation, desktop/mobile Playwright,
   giữ custom extension không bị ghi đè. Không coi snapshot match thay cho RBAC.
4. **AC-04 · Standalone:** build Release và chạy ZIP đã hash sau khi tắt editor;
   output không tải OpenPencil, không gọi Studio và không cần provider credentials.
   Evidence theo candidate; logs có correlation nhưng không đẩy dữ liệu thật
   sang model. Check deployment/throughput/M3 RAM riêng trước phát hành.

Mở rộng provider/worker chỉ sau khi lát cắt này có receipt. Việc thử nghiệm
không tự động authorize commit, push, thêm dependency, hoặc deploy.
