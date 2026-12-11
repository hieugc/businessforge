# CRM-PENCIL-01 · Lead List (standalone)

**DRAFT cho Pencil và reviewer, chưa READY_FOR_IMPLEMENTATION.** [BF-CAP-13/14/16](../../specs/BF-APPLICATION-FACTORY-01/business-spec-coverage.md) · [CRM business/API](../../specs/BF-FACTORY-CRM/backend-spec.md) · [OpenPencil spike](../../specs/BF-GENERATED-APP-DESIGNER-01/openpencil-integration-spike.md). Đây là màn người dùng xem lead trong app sinh ra, không phải trình thiết kế bảng AP-04 hay một trang Studio.

## Business, dữ liệu và quyền

- [CRM manifest](../../../business/projects/crm.json): `CRM.LEADS.LIST`, operation `crm_leads_list`, `GET /api/leads`. Viewer có grant List trong workspace; Editor kế thừa Viewer trên manifest. Quyền chạy thật lấy từ generated capability và API; không suy quyền Admin hay lấy token Studio.
- [QueryShell](../../../src/BusinessForge.ModelGen/templates/frontend/QueryShell.tsx) → generated typed client → [query emitter](../../../src/BusinessForge.Engine/Generation/Emitters/RuntimeHttp.cs) → PostgreSQL **của app độc lập**. Response `items/total/page/pageSize`, đọc không ghi. Pilot giữ 25/page; Prev disabled ở page 1, Next disabled ở cuối. Không render data của workspace/role trước khi đổi identity; bỏ response cũ khi query/route đổi.
- Cột frame đề xuất **Tên / Name**, **Trạng thái / Status**, **Số tiền / Amount**. Khóa casing, nullability, enum và nguồn cột theo OpenAPI/client **của candidate đã sinh** trước BUILD. Không tự thêm đơn vị tiền, dữ liệu thu gọn kiểu PII, detail, search/sort/filter, Create/Edit/Delete, Assign/Qualify/Convert. Mỗi action thêm cần capability và spec riêng.
- Visual component chỉ nhận rows/columns/page/total của generated list extension. QueryShell vẫn giữ auth, error và paging. Không import nội bộ Studio/OpenPencil vào app sinh, không sửa custom extension người dùng.

## Frame cho Pencil

[Showcase](concepts/factory-06-showcase.png) lấy riêng vùng generated app; [UI kit](concepts/factory-07-ui-kit.png) và [semantic tokens](screen-specs/shared-ui-contract.md) là tham chiếu, không phải frame đã duyệt.
- Desktop 1440×900: header standalone x0/y0/w1440/h64; navigation x0/y64/w232; content x256/y88/w1160, gutter 24. H1 28/700; subtitle 14/400 cách 8. Status/count 14/600 trên bảng. Cột 14/600, body 14/400; row cao tối thiểu 48, cell pad 12. Pager cách bảng 16, thứ tự Prev → page label → Next. Không rải trạng thái vào nhiều card.
- Tablet 1024×768: gutter 20, nav thu khi thiếu chỗ. Mobile 390×844: header 56, gutter 16, menu tối thiểu 44×44; luồng một cột. Bảng cuộn trong panel và pager wrap. 320px/zoom 200% không tràn toàn trang. Focus hiện rõ; menu đóng trả focus trigger; table name/column headers/status đọc được, không chỉ dựa màu.
- Font Inter/system sans. Ánh xạ semantic bg/surface/text/border/primary/focus từ app standalone. Màu frame đề xuất Light #F5F7FB/#FFFFFF/#162239; Dark #0B1120/#131C31/#F1F5F9. VI và Dark là đích thiết kế, chưa chứng minh runtime. Không cần logo/ảnh mới; dùng menu/chevron có accessible name.
- Đề nghị frame Desktop và Mobile cho Success, Loading, Empty, Denied, Unavailable; thêm biến thể SessionExpired. Dữ liệu giả: hai tên, một null nếu contract cho phép; thêm 26 dòng cho test phân trang, không dùng dữ liệu khách hàng. Khi chốt frame ghi viewport, mode, AC, frame ID, FIG/export SHA.

| State | Copy VI / EN cần review | Hành vi |
|---|---|---|
| Title | Danh sách lead / Lead list | Một H1 với vùng điều hướng standalone. |
| Loading | Đang tải danh sách lead… / Loading leads… | Status busy; chưa gọi dữ liệu là rỗng. |
| Success | {total} lead / {total} leads | Hiện cột schema cho phép; Trang trước / Previous, Trang sau / Next, Trang {page} / Page {page}. |
| Empty 200 | Chưa có lead / No leads yet | Không có rows; không hiển thị nút tạo mới. |
| 401 | Phiên đã hết hạn. Kết nối lại. / Session expired. Connect again. | Xóa dữ liệu hiển thị; focus form kết nối lại. |
| Denied / 403 | Tài khoản không có quyền xem danh sách lead. / Your account cannot view the lead list. | Không hiện rows/count/cột; không tiết lộ workspace khác. |
| Unavailable / 5xx | Không tải được danh sách lead. / Could not load the lead list. | Alert khác empty. Chỉ vẽ Thử lại / Retry nếu có hợp đồng read retry và handler; không thêm nút chết. |

| AC | Given → When → Then | Test / tình trạng |
|---|---|---|
| CRM-PENCIL-AC01 | Viewer cùng workspace với ZIP đã pin mở List → HTTP 200, hai tên giả đúng thứ tự ID, count đúng, reload vẫn đọc được, không thấy action ghi. | CRM-LIST-E2E-01 đề xuất. Anchor setup: `node tests/E2E/multi-profile-acceptance-e2e.cjs --profile crm`, không phải PASS AC này. |
| CRM-PENCIL-AC02 | Fixture rỗng, 26 rows, anonymous/foreign, lỗi 5xx → empty khác alert, 25+1 trang, 401/403 không có rows/count, không ghi DB. | CRM-LIST-E2E-02 đề xuất; cần fixture, assertion và trace thực. |
| CRM-PENCIL-AC03 | 1440 Light, 390/320 và theme/locale được duyệt → đúng token/thứ tự vùng; table/columns đọc được, điều khiển đạt 44px mobile, không tràn toàn trang. | CRM-LIST-VIS-01 đề xuất; frame/export hash và visual review còn thiếu. |
| CRM-PENCIL-AC04 | Tắt Pencil/Studio, giải nén gói đúng SHA ra thư mục sạch → Release build và React→API→PG fixture chạy được; Custom giữ bytes, không gọi provider. | CRM-LIST-ZIP-01 đề xuất; dùng runner clean-room hiện có khi đã chốt. |

**NotRun cả bốn AC.** Pin business revision/digest, spec hash, exact generated API/client artifact, provider version, frame đã review và SHA export trước BUILD.
