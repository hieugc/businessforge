# Independent Test Specification — BF-GENERATED-APP-DESIGNER-01

## Source of expected behavior
- Approved Business Definition revision/SHA: `1bd30f8504fa31c9d290aa92fbe97124fe49f69a`
- UC IDs: `UC-GD-01` .. `UC-GD-03`
- Rule IDs: `R-GD-01` .. `R-GD-03`
- Permission IDs: `RequireViewer`, `RequireEditor`
- API/UI contract revision: `docs/specs/BF-GENERATED-APP-DESIGNER-01/backend-spec.md` & `frontend-spec.md`

## Test matrix
| ID | Layer | Scenario | Given | When | Expected result | Expected persisted state |
|---|---|---|---|---|---|---|
| GAD-T01 | Unit | Entity with `List` only | Không có `Create` feature | Generate routes & screens | Không emit Create button/route | No change |
| GAD-T02 | Unit | Custom slot preservation | Custom slot `crm.leads.summary` | Regenerate app | Custom component bytes preserved | No change |
| GAD-T03 | Integration | Invalid field in `AP-04` | `uiDesign` trỏ field lạ | `POST /revisions/validate` | `422 Unprocessable Entity` | No change |
| GAD-T04 | Integration | Invalid contrast in `AP-06` | `uiDesign` token contrast < 4.5 | `POST /revisions/validate` | `422 Unprocessable Entity` | No change |
| GAD-T05 | E2E | Studio `ST-14` & `AP-01..08` 1440 & 390 + a11y | ControlApi + PostgreSQL thật | Editor chỉnh, commit, reload và chạy generation | UI giữ cấu hình; Studio theme không đổi; a11y pass | Đúng revision & job DB |

## Original reproduction / exit predicate
- Exact command, fixture and expected observable outcome:
  - Unit: `bash scripts/quality/studio-tests.sh generated-app`
  - E2E: Chạy `tests/E2E/studio-support-app-designer.cjs` ở `1440x900` và `390x844`.
- Repeat the original verification after the smallest change; unrelated green tests or mocks do not substitute for a required real runtime path.

## RED proof
- Test file and test name: `tests/BusinessForge.ControlApi.Tests` (`UiDesignValidationTests`) & `tests/E2E/studio-support-app-designer.cjs` (`PROPOSED`).
- Command and receipt: Chạy ở GIAI ĐOẠN 2.
- Expected failing assertion: Validator chưa kiểm `uiDesign` hoặc tab `ST-14` chưa mount.
- Observed failure proves intended business rule: Pending BUILD.

## GREEN proof
- Same test file and expected values: Pending BUILD.
- Command and receipt: Pending BUILD.
- No expected assertion weakened/deleted: Pending BUILD.

## Regression and independence
- Existing affected tests: `src/BusinessForge.Studio/tests/generated-app/generated-app-designer.test.mjs`, `fe02-05-contracts.test.mjs`
- Cross-feature tests: `bash scripts/verify.sh`
- Browser/API/DB tests: Playwright + real ControlApi + PostgreSQL + ModelGen.
- Deterministic regeneration: `verify.sh` + `GAD-T02` pass.
- Explain why expected values come from the approved business definition, not the implementation under test: Mọi màn hình và action sinh ra chỉ được phép ánh xạ từ Business IR đã kiểm hợp lệ, không tạo schema hay compiler thứ hai.

### Nghiệm thu phạm vi bổ sung

Các ca dưới đây là `NotRun`. Dùng Business Definition có truy vấn danh sách, CRUD và workflow được khai báo, hai người dùng cùng workspace, một vai trò bị từ chối và một workspace khác. Ghim snapshot, revision, quyền, dữ liệu thử và bằng chứng API/DB trước khi chạy.

| ID | Ca kiểm | Điều kiện đạt |
|---|---|---|
| GAD-T06 | Dựng bản nháp toàn app và chỉnh grid | Có trang/điều hướng và binding đúng capability. Cùng ID component và nguồn dữ liệu qua desktop/tablet/mobile. Grid 4/2/1, thao tác bàn phím và bố cục lưu đúng sau khi mở lại. |
| GAD-T07 | Business Definition đổi tên, thêm field rồi xóa operation đang dùng | Studio đồng bộ theo ID và giữ cấu hình layout. Component cũ giữ vị trí, hiện diagnostic và dẫn về đúng bước khai báo. Preview phần hợp lệ còn hoạt động, component lỗi gửi 0 request tới operation đã xóa. |
| GAD-T08 | Hai designer cùng mở Preview từ snapshot bản nháp | Cùng thấy bản ghi thử và kết quả workflow qua API thật. Workspace khác và role thiếu grant bị từ chối. Snapshot khác có dữ liệu riêng. DB vận hành giữ nguyên. |
| GAD-T09 | Yêu cầu release khi còn lỗi, rồi sửa và release đúng revision | UI và API cùng chặn revision lỗi hoặc receipt cũ. Sau khi sửa, kiểm lại binding, ghim revision, xác minh ZIP và chạy app độc lập với bố cục và thao tác đã chọn. |

Kiểm hợp đồng Studio bằng `bash scripts/quality/studio-tests.sh generated-app`. Chốt selector runtime cho GAD-T07–T09 trong technical review. Dùng luồng `node tests/E2E/p0-customer-management-e2e.cjs` làm điểm nối kiểm ZIP chạy độc lập khi fixture phù hợp. Kết quả của test hiện có chỉ bao phủ assertion thực sự chạy.
