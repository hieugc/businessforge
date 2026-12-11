# BusinessForge × EGM · audit trước tích hợp

**2026-12-11 · BusinessForge HEAD `83791b7526fc408862c8b145244143674355cf11` + docs local.** Đây là audit source và readiness, không phải release review. Không sửa production source, không chạy migration, không commit/push tài liệu. Không cấp access cho service ngoài.

- [Source map bảy module](source-map.md)
- [Drift và đề xuất ưu tiên](drift-and-readiness.md)
- [Handoff EGM trong pipeline hiện có](../../guides/businessforge-egm-spec-review.md)
- [Ma trận 34 nhóm nghiệp vụ ↔ 43 màn/vùng](../../specs/BF-APPLICATION-FACTORY-01/business-spec-coverage.md)
- [Library gate](../../specs/BF-CLEANROOM-ACCEPTANCE-01/library-spec-resolution.md) · [Pencil CRM pilot](../../design-handoff/businessforge-ai-factory/crm-lead-list-pencil-spec.md)

## Kiến trúc tích hợp đề xuất

`Business Definition → Elephant / SPEC → Goldfish độc lập → chủ sở hữu duyệt exact spec → ready → Engine / BUILD → verify + clean-room → release riêng`

Không thêm orchestrator, task registry, thư mục đặc tả song song hoặc copy thư viện UI. Giữ `tasks/tasks.json`, `docs/specs/`, `config/agent-pipeline/templates/`, architecture rules và hook kiểm tra hiện có. Business IR typed có nguồn là revision chuẩn, không dùng AI tự tạo hay thay business rules trong BUILD. Goldfish không thay TDD, JWT/RBAC, PostgreSQL, Playwright hoặc kết quả nghiệm thu standalone.

## Upstream và khả năng host

Đã đọc source công khai EGM pin [239a763](https://github.com/google/elephant-goldfish-model/tree/239a763c596f45c9365de702320c29ddf9ab71fd): Codex/marketplace manifests, `skills/`, `agents/`, `resources/`, tài liệu host/bootstrap/drift. Manifest Codex của revision được đọc khai báo `0.2.0`; không suy đó là phiên bản người dùng đã cài.
- [Codex preflight](https://github.com/google/elephant-goldfish-model/blob/239a763c596f45c9365de702320c29ddf9ab71fd/docs/codex.md): phân biệt plugin listing với native tool của **phiên đang chạy**. Cần skill và tài nguyên đi kèm hiện ra trong session mới; reviewer không nhận transcript cũ. Fresh conversation không đảm bảo cô lập filesystem/instruction files. Không dùng suite thủ công này để nhận vơ kết quả plugin.
- [Antigravity/host matrix](https://github.com/google/elephant-goldfish-model/blob/239a763c596f45c9365de702320c29ddf9ab71fd/docs/harnesses.md): tài liệu upstream phân biệt CLI agy, App/IDE và standalone IDE; standalone có thể nạp skill nhưng không có native reviewer cần thiết. Không khẳng định máy đang dùng host nào hoặc plugin đã hoạt động.
- [Bootstrap safety gate](https://github.com/google/elephant-goldfish-model/blob/239a763c596f45c9365de702320c29ddf9ab71fd/skills/egm-bootstrap/SKILL.md): official full-tree bootstrap khi vượt 15 subdirectories phải xin đồng ý. Chưa chạy bootstrap; chỉ chuẩn bị source map bảy module. Sau khi kiểm plugin ở client đúng, bắt đầu slice nhỏ như TestGen và ghi `target_filename=EGM.md`, không overwrite README viết tay. Tách Application/ControlApi/Studio theo vùng nhỏ; không tự chạy toàn cây để lấp tài liệu.
- Phiên này không thấy EGM trong inventory skill và không thấy khớp trong kết quả liệt kê local Codex đã kiểm. Không phủ nhận việc đã cài trong ChatGPT Desktop hay client khác. Đã dùng các phiên review riêng của Dot không nhận transcript cha để audit thủ công theo lens; không gọi upstream plugin, không kiểm cách host loại trừ instruction files, không ghi Goldfish chính thức PASS.
- `AGENTS.md` và skills repo không đổi trong đợt audit này. Đã bổ sung một liên kết từ pipeline guide sang hướng dẫn EGM. Sau khi audit được chấp thuận, có thể thêm **một** project context skill trỏ tới canonical docs và chỉ định thư mục audit này làm artifact dir theo preflight; không tạo workflow riêng.

## Kiểm chứng đợt này

Đọc source và liệt kê project references, review độc lập theo phạm vi, kiểm liên kết docs; ma trận mới khớp **34/34** ID Master Inventory và **43/43** backlink UI, nhãn DRAFT/NOTRUN giữ nguyên. Lint/tests đã qua của commit Studio trước và ba receipt profile là **bằng chứng lịch sử theo phạm vi**, không phải runtime rerun của audit. Không phát hành, không chạy EGM Bootstrap/Drift/Goldfish chính thức; bản drift bên cạnh là audit thủ công có nguồn đọc được.
