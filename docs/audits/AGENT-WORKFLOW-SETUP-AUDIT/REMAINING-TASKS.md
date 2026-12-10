# Mười công việc tiếp theo

Danh sách đề xuất, chưa tạo bản ghi task hay thay trạng thái registry. Hai P0 có thể bắt đầu độc lập. Kiểm môi trường cần cho ca ZIP nằm ngay trong FG-01, còn FG-06 đưa phép kiểm vào công cụ dùng lại. Thứ tự các việc còn lại theo dependency và rủi ro.

## 1. FG-02 · P0 · Ràng buộc approval vào đúng SPEC trước BUILD

- **Hiện trạng** · PARTIAL. Endpoint ready dựa vào marker APPROVED và đủ file, discovery, reuse, claim.
- **Bằng chứng** · AgentPipelineCli.Validate; fixture AUDIT-A trả READY_FOR_IMPLEMENTATION dù bản giả lập chỉ có 3 tệp văn bản tối thiểu, chưa pin approved SPEC.
- **Kỳ vọng** · BUILD chỉ dùng đúng bundle/version, approval và phạm vi được duyệt trước edits.
- **Khoảng trống** · Không có kiểm revision, identity của người duyệt hoặc binding vào bản spec đã review.
- **Cách sửa** · Thêm SpecRef bất biến gồm SHA, digest, scope, AC map, quyết định review và owner. Buộc ready kiểm trạng thái artifact.
- **Phụ thuộc** · Nguồn thẩm quyền approval và template hiện có.
- **Nghiệm thu** · Thiếu, stale, sai scope hoặc chưa phê duyệt đều bị chặn. Fixture hợp lệ đi tiếp.
- **Cách kiểm** · Integration test ready với bản đúng và các biến thể của revision/approval/scope.

## 2. FG-01 · P0 · Chứng minh CR-LIB-03 từ source ZIP đã pin

- **Hiện trạng** · BLOCKED. CR-LIB-03 chưa chạy trên source ZIP đã pin.
- **Bằng chứng** · Kho local có 5 JSON, zero ZIP. Docker/Testcontainers không kết nối. cleanroom-accept.sh giải nén trước rồi mới kiểm sha256sums.txt nếu có, kết thúc ở build/test.
- **Kỳ vọng** · React create/reload, HTTP và đúng một row DB trên app dựng từ chính ZIP được verify.
- **Khoảng trống** · Thiếu artifact, fixture DB và receipt runtime. Banner build của script không chứa kết quả browser/API/DB.
- **Cách sửa** · Xác định job đúng mode starter-release và pin project/revision/job/artifact/SHA/size. Kiểm archive trước extraction, cô lập DB, lưu chứng cứ riêng.
- **Phụ thuộc** · Artifact thật, SDK/Node tương thích, Docker hoặc PostgreSQL disposable được cấp.
- **Nghiệm thu** · Dữ liệu hợp lệ tạo đúng một row sau reload. ZIP sai pin dừng trước giải nén. Build và business acceptance được ghi riêng.
- **Cách kiểm** · Pinned ZIP negative/positive, Playwright, HTTP và truy vấn PostgreSQL.

## 3. FG-06 · P1 · Kiểm toolchain và fixture trước khi chạy

- **Hiện trạng** · CONFIGURED_NOT_WORKING. Default wrapper gặp SDK không khớp. Node có hai runtime và một invocation bị dylib.
- **Bằng chứng** · global.json; wrapper exit 155. .NET 10.0.404 ở ~/.dotnet chạy. Node 22 chạy, Node 26 Homebrew lỗi DYLD. Docker socket không phản hồi.
- **Kỳ vọng** · Preflight chọn hoặc báo đúng toolchain, pin DB/browser trước khi chạy check cần chúng.
- **Khoảng trống** · doctor chỉ kiểm file, flags READY có thể xuất hiện khi dependency ngoài CLI thiếu.
- **Cách sửa** · Tái dùng các selector/pin đã có. Báo từng tool và điều kiện fixture bằng exit rõ.
- **Phụ thuộc** · SDK/Node đã có, fixture DB riêng cho ca yêu cầu.
- **Nghiệm thu** · Sai SDK/Node dừng trước workflow, triage chỉ cần tool hẹp, DB thiếu báo cụ thể ở gate runtime.
- **Cách kiểm** · Smoke với PATH đúng và sai, daemon không sẵn sàng.

## 4. FG-05 · P1 · Kiểm traceability, typed signatures và spec gap

- **Hiện trạng** · PARTIAL. Outline spec và templatized interface hiện diện.
- **Bằng chứng** · PipelineTriage.ValidateSpec; full bundle và interface chỉ còn headings cùng trả NEEDS_SPEC_REVIEW. [TODO] làm exit 2.
- **Kỳ vọng** · Mỗi AC nối được requirement, use case, rule, architecture, interface, API/UI, DB, test và evidence.
- **Khoảng trống** · Còn lỗ semantic validation, drift typed contract và phê duyệt câu hỏi còn mở.
- **Cách sửa** · Dùng typed AC/ref và compile/source parity sau schema check. Review nghiệp vụ và phân biệt N/A có lý do.
- **Phụ thuộc** · FG-02.
- **Nghiệm thu** · Thiếu liên kết, sai signature và contract drift bị từ chối hoặc mở Spec Change Request. Bao phủ exception quan trọng.
- **Cách kiểm** · Fixture hợp lệ, interface rỗng, chữ ký lệch, AC không có test, architecture incompatible.

## 5. FG-08 · P1 · Chặn scope drift, kiểm RED/GREEN và review độc lập

- **Hiện trạng** · PARTIAL. Local receipts gắn candidate và tái chạy được. Studio lint/tsc/build qua, một test contrast fail.
- **Bằng chứng** · AgentPipelineCli.Validate, AUDIT-A recheck qua sau file ngoài reservation; Node CT-T02 = 3,7769 < 4,5.
- **Kỳ vọng** · Gate reject ngoài scope, test rỗng, setup RED và sửa ngưỡng test. Review trên candidate đúng.
- **Khoảng trống** · Receipt không lưu selected cases, business RED hay tính độc lập reviewer. Typecheck không chặn lỗi token ratio.
- **Cách sửa** · Kiểm touched paths so ownership, chạy AC-mapped regressions theo profile, gắn RED/GREEN và review độc lập với SHA.
- **Phụ thuộc** · FG-02, FG-05, FG-06.
- **Nghiệm thu** · Ca scope drift, 0 test, wrong RED, stale SHA đều fail. CT-T02 xác nhận ratio đúng sau sửa theo task riêng.
- **Cách kiểm** · Dùng fixture negative và rerun independent; chạy contrast token test khi CSS/token thay đổi.

## 6. FG-03 · P1 · Ràng buộc mode, playbook và chọn task

- **Hiện trạng** · PARTIAL. CLI triage có queue/index/Git. Agent chọn mode bằng hướng dẫn.
- **Bằng chứng** · PipelineTriage.Read; 10 CLI probes và corpus native, route và resume unknown, CR-LIB bundle không có trong registry lookup.
- **Kỳ vọng** · Explicit intent trước generic auto, dữ liệu mode và Playbook ID rõ, không chuyển quyền giữa hai workflow.
- **Khoảng trống** · Mode chưa cưỡng chế, named index không đầy đủ, thiếu step plan và reasons.
- **Cách sửa** · Mở rộng seam triage với explicit mode và có read-only route. Dùng versioned playbook/step records, acceptance queue riêng.
- **Phụ thuộc** · FG-02.
- **Nghiệm thu** · SPEC/status/continue chọn đúng không đi auto. Kiểm pending acceptance dù task DONE, báo steps skip có lý do.
- **Cách kiểm** · Corpus 10 prompt theo client, configured/unconfigured lookup, mode misuse.

## 7. FG-04 · P1 · Phục hồi theo checkpoint gắn candidate

- **Hiện trạng** · PARTIAL. Có checkpoint hướng dẫn và local JSON. Agent mới đọc và lập kế hoạch từ artifact.
- **Bằng chứng** · AgentPipelineState; pilot A→B, SHA tiếp tục được, CLI resume unknown. Candidate file/spec thay đổi làm stale local receipt.
- **Kỳ vọng** · Đổi phiên lấy đúng task, owner, spec/candidate, checkpoint và next action.
- **Khoảng trống** · Thiếu transition state và resume automatic. Chưa chứng minh tránh lặp side effect.
- **Cách sửa** · Lưu transition, artifact refs và completion receipt có version. Resume xác minh scope/candidate và bảo toàn việc đã hoàn thành.
- **Phụ thuộc** · FG-02, FG-03 và fixture FG-01 để thử G1–G9 end-to-end.
- **Nghiệm thu** · Phiên mới bỏ bước đã có proof, phục hồi đúng bước. Byte/HEAD drift chặn. Retry không tạo thêm row.
- **Cách kiểm** · Agent A đóng giữa run; Agent B mở mới, sửa scratch digest/candidate và kiểm idempotency.

## 8. FG-09 · P1 · Phối hợp quyền và worktree an toàn

- **Hiện trạng** · PARTIAL. Claim overlap chặn trong checkout, role ownership dựa label.
- **Bằng chứng** · AgentPipelineState.SetClaim; cloned linked worktrees cùng reserve một file; task state không xuất hiện lẫn nhau.
- **Kỳ vọng** · Agent chạy song song chỉ khi ownership và quyền được phối hợp rõ.
- **Khoảng trống** · Thiếu lock giữa worktree và handoff identity. Git cô lập file nhưng không hòa giải quyết định.
- **Cách sửa** · Ràng buộc reservation với workspace/candidate chung, phân tách review/release, chuyển owner có record.
- **Phụ thuộc** · FG-04, FG-08.
- **Nghiệm thu** · Disjoint claims được phép; duplicate scope bị từ chối giữa worktree; transfer không bỏ rơi receipt.
- **Cách kiểm** · Hai owner/same & disjoint paths, two worktrees và handoff về shared candidate.

## 9. FG-07 · P1 · Kiểm activation độc lập theo client

- **Hiện trạng** · IMPLEMENTED_NOT_VERIFIED. Project skill pack có cấu trúc và guided routing.
- **Bằng chứng** · verify-skill-pack.sh PASS; 28 repo entries; 10 intent prompts chung một phiên. Antigravity guided smoke có trong skill-evaluation.md.
- **Kỳ vọng** · Mỗi client được hỗ trợ tự discovery đúng skill và dùng đúng workflow.
- **Khoảng trống** · Chưa có isolated activation eval và regression cho xung đột skill/authority.
- **Cách sửa** · Chạy evaluation mười phiên tách và nhiều client, mock source/data công khai khi cần. Ghi kỹ năng đã kích hoạt và lỗi.
- **Phụ thuộc** · FG-03, FG-04.
- **Nghiệm thu** · Không kích hoạt code trên SPEC/status. Router chọn đúng 1 primary per concern và các giới hạn bị tôn trọng.
- **Cách kiểm** · Blind prompt suite và regression so baseline không nạp skill.

## 10. FG-10 · P2 · Benchmark model nhẹ, cross-model review và release

- **Hiện trạng** · IMPLEMENTED_NOT_VERIFIED. Cùng runtime pilot lập kế hoạch được. Chưa có bằng chứng model nhẹ triển khai, cross-model judge hay release proof.
- **Bằng chứng** · VERIFICATION-RESULTS.md; skill-evaluation.md; acceptance.md; CI success và rules API 403.
- **Kỳ vọng** · So trên cùng approved spec và artifact, đánh giá AC và review tách độc lập.
- **Khoảng trống** · Không có benchmark cho vận hành song song, cross-machine hoặc quyền review/release.
- **Cách sửa** · Dùng fixture đã nghiệm thu để lặp qua model/client khác. Ghi AC đạt, spec edits, retry, thời gian/chi phí và release decision.
- **Phụ thuộc** · FG-01 đến FG-09.
- **Nghiệm thu** · Không tự đổi contract. Outcome và evidence tái hiện trên cùng candidate, quyền release rõ và test critical được review độc lập.
- **Cách kiểm** · Cross-model judging, run weakest model và dựa acceptance oracle riêng.
