# Workflow 02 · Implementation Factory

**PARTIAL.** [BUILD skill](../../../.agents/skills/businessforge-build/SKILL.md) yêu cầu exact spec, reuse, claim, typed interface, RED/GREEN, kiểm runtime/review và handoff. Codex agent mới phục hồi theo artifact trong dry-run. Điều kiện bảo vệ khi tự chạy vẫn nằm một phần trong chỉ dẫn.

| Năng lực | Phân loại và bằng chứng |
|---|---|
| Context Loader, codebase analysis và reuse | **PARTIAL.** `Discover` chạy `git grep -ilz -F` và giới hạn kết quả. `ready` cần discovery và một giá trị reuse enum, chưa xác minh dependency hoặc duplicate implementation theo task |
| Spec Resolver, Validator, interface consistency | **PARTIAL.** `RequiredTemplates` và local template placeholder kiểm cơ bản. Fixture cho thấy vài dòng placeholder-free và marker APPROVED giả lập qua `ready`. Không khóa SPEC đã duyệt, không xác minh chữ ký/AC |
| Planner và scheduler | **PARTIAL.** `TaskQueue` kiểm dependency-ready và skip. Không có execution DAG từ spec gắn bước, artifact và receipts. Agent BUILD tự lập DAG thử nghiệm |
| Assignment, ownership, worktree | **PARTIAL.** Owner name và overlap cùng checkout được test. Hai worktree chấp nhận cùng reserved path. Fresh validate vẫn pass cho thay đổi ngoài path nếu rerun check |
| TDD và phạm vi case | **DOCUMENTED_ONLY** ở gate. `RunCheck` dùng argv cố định và receipt không có số test hoặc ID RED/GREEN. Setup RED hoặc zero case chưa có ca từ chối theo AC ở pipeline |
| Backend/frontend/migrations | **PARTIAL.** CI và source có định hướng generated output, migration preview/review và typed clients. Tsc, Vite build, lint, API Flow in-process đã chạy. Integration PostgreSQL bị chặn trong setup |
| Lint/build/test/browser | **IMPLEMENTED_AND_VERIFIED** trong phạm vi test ghi nhận. 16 Engine, 14 gate. Node 8/9 với lỗi contrast. Chrome chạy focus/click trên HTML fixture. Quy trình app từ ZIP cần artifact và DB riêng |
| Candidate SHA, stale receipt | **IMPLEMENTED_AND_VERIFIED** cho HEAD, tracked/untracked trong `InputRoots` và local specs. Fixture đổi file và test đổi spec đều làm receipt hết hạn |
| Independent review | **DOCUMENTED_ONLY** ở pipeline. Policy cần review và xác minh candidate. `Validate` không kiểm reviewer độc lập, identity hay review receipt |
| Release gate | **PARTIAL.** Local receipt luôn `releaseEligible: false`. Hook, CI và thao tác release tách riêng. Source ZIP và clean-room evidence chưa đủ, GitHub rules endpoint bị 403 |
| Spec Change Request | **DOCUMENTED_ONLY.** BUILD instruction trả affected AC về SPEC. Pilot ghi mismatch. Không có request/status/approval transition được CLI lưu và thực thi |

[Pipeline CLI](../../../src/BusinessForge.Engine/Quality/AgentPipelineCli.cs) · [Candidate và owner state](../../../src/BusinessForge.Engine/Quality/AgentPipelineState.cs) · [Technical acceptance](../../operations/acceptance.md) · [Verification](VERIFICATION-RESULTS.md)

FG-02 và FG-08 ưu tiên chứng cứ approved spec ref, typed boundary, touched files và RED/GREEN gắn candidate. FG-01 yêu cầu runtime trên đúng ZIP. FG-09 xử lý phối hợp worktree trước khi hứa chạy song song. [10 việc tiếp theo](REMAINING-TASKS.md)
