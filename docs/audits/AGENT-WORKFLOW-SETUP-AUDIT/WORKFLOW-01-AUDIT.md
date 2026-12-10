# Workflow 01 · Specification Factory

**PARTIAL.** [SPEC skill](../../../.agents/skills/businessforge-spec/SKILL.md) yêu cầu đọc intent và source, dùng template, so phương án cho quyết định lớn, rồi bàn giao draft và hash. Quy trình agent làm được trên fixture. `PipelineTriage.ValidateSpec` chỉ so heading và placeholder. Gate chưa đo tuyên bố nghiệp vụ có đủ dữ liệu cho model kế tiếp.

| Nhóm | Năng lực có dấu vết | Kết luận và thiếu |
|---|---|---|
| Requirements | Task contract có outcome, scope, assumptions và criteria. Fixture ghi constraint, unknowns và câu hỏi về role/API | **PARTIAL.** Chưa có điều kiện máy chặn unknown chưa giải quyết, hoặc nối problem → outcome → AC |
| Business | Business Definition/IR quản lý actor, quyền, rule, workflow, state và typed input. Fixture có Editor/Reader, rule tạo/đọc và lỗi | **PARTIAL.** Checklist độc lập cho exception, data lifecycle/retention và state machine theo phạm vi chưa có |
| UX/UI | Frontend spec và Product/UI skill quy định route, navigation, user flow, state, route/API, tương tác, a11y và browser. Studio có tokens/catalog | **PARTIAL.** Fixture có desktop/mobile/focus, chưa thực hiện user research, visual reference review hoặc visual verification trên app Library |
| Architecture | 5 lớp và ADR versioned, architecture spec có dependency graph, ownership và impact graph. Backend template có security, transaction, diagnostics | **PARTIAL.** Fixture có 2 phương án và điều kiện chọn. Chưa có Architecture Arena nhiều phương án độc lập, prototype, deploy/observability/perf validation cho fixture |
| Technical contracts | Template có inventory, signatures, ownership, callers/callees, impacts, divergence. Fixture khóa input/output, ProblemDetails, HTTP, row và cancellation | **PARTIAL.** Template/ready chưa đối chiếu API/Event/DB và typed signatures với source. Side effects, rollback, cancellation cần ca phù hợp. Event ngoài phạm vi fixture được ghi N/A |
| Test | Test spec có độc lập, RED/GREEN, regression và command. Fixture có test data và expected results cho create/load, viewer denied và invalid input | **PARTIAL.** Thực thi test unit/integration/contract/E2E/security/perf từ acceptance IDs chưa được quy định bằng máy. DB và E2E fixture NotRun |
| Handoff | 7 template, scoped files, reuse choice, DAG, acceptance IDs và evidence lane | **PARTIAL.** Không có gate pin bundle đã duyệt với base SHA, approval và expected artifacts. Named triage không nhận mọi bundle hợp lệ trên disk |

[Templates](../../../config/agent-pipeline/templates) · [Business baseline](../../architecture/business-baseline.md) · [Interface index](../../contracts/README.md)

## Traceability và độ đủ của spec

Pilot diễn giải một ca trong [CR-LIB-03](../../specs/BF-CLEANROOM-ACCEPTANCE-01/acceptance-handoff.md). Chữ ký, route, migration và test của fixture là thiết kế minh họa, giữ tình trạng DRAFT. Trace đi từ yêu cầu tạo Book của Editor, use case create/reload, rule role/validation, ADR reuse, port/handler đã nêu, UI/API đã pin, hàng PostgreSQL, tới test IDs và receipt được yêu cầu. Bản build thật vẫn cần xác nhận contract ở candidate được chọn. [Bundle bảy tệp và checkpoint](fixtures/library-book/spec/CHECKPOINT.md) · [Bằng chứng bàn giao](VERIFICATION-RESULTS.md)

Trong source hiện tại, `ValidatedCreateEmitter.CompileCreates` ghép create với list theo route/grant và implementation đang emit dữ liệu JSON 201, còn fixture yêu cầu Location header, scoped detail và UI route cụ thể. Đây là chênh lệch làm thay đổi contract. Một coding agent đọc bộ spec có thể lập kế hoạch và xác định chỗ cần quyết định. Khả năng model nhẹ tự xử lý khoảng cách này và triển khai đúng chưa được chứng minh. FG-02 và FG-05 định nghĩa test fail-closed cho các khoảng trống. [Source emitter](../../../src/BusinessForge.Engine/Generation/Emitters/ValidatedCreateEmitter.cs) · [10 việc tiếp theo](REMAINING-TASKS.md)
