# Memory, context và phục hồi

| Năng lực | Phân loại và bằng chứng |
|---|---|
| Project và decision memory | **PARTIAL.** `docs/guides/agent-context.md` trỏ đến manifest, contract, registry, ADR và quy tắc handoff. Discovery là literal `git grep`, chưa có bằng chứng recall theo ngữ nghĩa hoặc tự chọn quyết định còn hiệu lực. |
| Task và execution memory | **IMPLEMENTED_AND_VERIFIED** trong một checkout. `AgentPipelineState` ghi task metadata, claims, discovery và check JSON tại `.businessforge/pipeline-runs/`. Phép thử A/B và test `ClaimsRejectOtherOwnerAndOverlappingPaths` chặn reservation trùng trong cùng workspace. |
| Candidate và receipts | **IMPLEMENTED_AND_VERIFIED** trong phạm vi `InputRoots`. `Snapshot` kết hợp HEAD, patch, untracked input và local contract hash. Test `PreparedTaskPassesAndChangingSpecInvalidatesRealReceipt` phát hiện local spec đổi. Fixture `AUDIT-A` phát hiện file untracked ngoài reservation vừa thêm, khiến receipt hết hạn ở lần validate tiếp theo. |
| Checkpoint và tiếp tục qua phiên | **PARTIAL.** Mode guide quy định lưu owner, mode, step, hash, bằng chứng, bước kế tiếp. Hai phiên Codex với ngữ cảnh tách biệt thử chuyển checkpoint bằng tệp. CLI từ chối verb `resume`; máy chưa suy ra bước kế tiếp từ state. |
| Cross-model và cross-machine | **IMPLEMENTED_NOT_VERIFIED** đối với chuyển bộ artifact theo tài liệu, **MISSING** đối với đồng bộ tự động. `.gitignore` bỏ qua run directory. Không có thử nghiệm model khác hoặc máy khác. |
| Worktree coordination và distributed locking | **PARTIAL** cho điều phối cục bộ, **MISSING** cho khóa chung giữa worktree. Fixture tạo hai linked worktree có cùng HEAD. Cả hai reserve cùng `docs/audit-reserved.md` thành công, và worktree thứ hai không thấy task A. Thay đổi file ở worktree thứ nhất không xuất hiện ở thứ hai. |
| Recovery sau side effect | **DOCUMENTED_ONLY.** Mode guide yêu cầu kiểm tra fixture trước retry. Pilot dừng ở lập kế hoạch, chưa chạy mutation hoặc thử exactly-once sau khi đóng tiến trình. |

Các quan sát đi vào FG-04 và FG-09. Checkpoint pilot chỉ lưu quyết định, trạng thái, artifact, digest, bằng chứng và bước tiếp theo. [Biên bản thử](VERIFICATION-RESULTS.md) · [Điều kiện đóng finding](REMAINING-TASKS.md)
