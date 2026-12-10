# Đối chiếu nguyên tắc Poteto

Áp dụng từng nguyên tắc như một tiêu chí kỹ thuật cho BusinessForge. Chứng cứ về ý định, chọn playbook và thiết kế có trong tài liệu pstack. Chứng cứ về deterministic checks, runtime verification và độ tin cậy đến từ bài nói của Lauren Tan. [Hướng dẫn pstack](https://github.com/lgs/lauren-plugins/blob/main/pstack/docs/guide/README.md) · [Playbook feature](https://github.com/cursor/plugins/blob/main/pstack/skills/poteto-mode/playbooks/feature.md) · [Bài nói tại AI Engineer](https://ai.engineer/talks/O_zcc6Xl12g-all-code-is-slop-except-mine)

| Nguyên tắc | Trạng thái | Source/vận hành đã thấy và khoảng trống |
|---|---|---|
| Intent before implementation | PARTIAL | SPEC steps 1–2; agent định tuyến 10 tình huống, chưa có intent máy và chặn nhầm mode |
| Research before design | PARTIAL | `Discover`, source-first SPEC; agent đọc emitter trước khi chốt fixture. Không có evidence requirement cho mọi design decision |
| How / Why / Recall | PARTIAL | Git discovery cho How, ADR/reuse cho Why, checkpoint thủ công cho Recall. Chưa có recall theo lịch sử hoặc quyết định hiệu lực |
| Reframe and sharpen | DOCUMENTED_ONLY | Product Design và task contract yêu cầu yêu cầu rõ hơn. Chưa đo độ đúng của việc diễn giải lại intent |
| Architecture Arena | DOCUMENTED_ONLY | SPEC yêu cầu cân nhắc 2 phương án, fixture có ADR. Chưa chạy thiết kế độc lập cùng brief và đánh giá Arena |
| Usage Sketches | PARTIAL | Frontend spec/fixture có create/reload, khách quan hóa path người dùng. Chưa visual check app |
| Core Types | PARTIAL | Business IR và ownership; fixture nêu DTO/port types. Chưa compile fixture |
| Function Signatures | PARTIAL | Interface template, fixture chữ ký có input/output/cancellation. `ready` không kiểm source parity |
| Interface Depth | DOCUMENTED_ONLY | Boundary 5 lớp và typed port có hướng dẫn. Chưa có baseline phân tích độ sâu interface |
| Failure Modes | PARTIAL | Fixture có deny/invalid, Control API Flow chọn một test thực thi. Acceptance PostgreSQL dừng ở setup |
| Cross-model Judging | MISSING | Pilot hai phiên trong cùng runtime. Antigravity guided eval trong repo dùng câu hỏi khác |
| Prototype before commitment | DOCUMENTED_ONLY | SPEC cho prototype trong fixture; chưa dựng nguyên mẫu cho quyết định Library |
| Empirical Verification | PARTIAL | .NET/Node/browser, test reservation và stale receipt đã chạy. CR-LIB-03 runtime blocked |
| Teach and Prove | PARTIAL | Giải thích đi cùng trace và evidence tại `VERIFICATION-RESULTS.md`; chưa có gate hoặc eval để đòi tái hiện trên app |
| Inverse Pyramid of Trust | PARTIAL | ModelGen/schema, architecture tests và lint có kết quả. Approval/scope chỗ quan trọng còn dựa văn bản |
| Todo List from Playbooks | MISSING | Queue gồm task dependency và `--skip`, không dựng Todo theo playbook hay ghi lý do bỏ bước |
| Fresh Context for Retries | PARTIAL | Agent mới chỉ nhận artifact, phát hiện mismatch. Không có fresh retry sau runtime fail/side effect |
| Small Independently Verifiable Changes | PARTIAL | Scoped checks và candidate receipts chạy. Rerun check chấp nhận file ngoài reservation |
| Verification before Autonomy | PARTIAL | `releaseEligible: false`, CI và track acceptance tách tốt. READY gate vẫn thiếu khóa spec, ZIP runtime chưa chạy |
| Encode corrections into deterministic constraints | PARTIAL | Claim overlap, stale receipt có regression. SpecRef, test rỗng, scope drift và state transition chưa mã hóa |

FG-03/04/08 chuyển lỗi đã quan sát thành các test từ chối có expected result. FG-01/02 đi trước mở rộng mức tự chủ. [Router](ROUTER-AUDIT.md) · [Verification](VERIFICATION-RESULTS.md) · [10 việc tiếp theo](REMAINING-TASKS.md)
