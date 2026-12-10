# Baseline repository

| Hạng mục | Quan sát ngày 10/12/2026, giờ Việt Nam |
|---|---|
| Root | `git rev-parse --show-toplevel` → `/Users/phamminhhieu/Projects/main_projects/businessforge` |
| Local Git | `main`, HEAD `ce2a0ca8842a4ba6ea18c660e3682796853b158c`, commit `BF-AGENT-WORKFLOW-01 enable local auto triage and engineering skills` |
| Remote Git | `git ls-remote origin refs/heads/main` trả đúng SHA trên. [GitHub CI của SHA](https://github.com/hieugc/businessforge/actions/runs/48469557266) |
| Shared candidate lúc mở audit | Triage đếm 35 dòng unstaged, 29 mục untracked, 0 staged/unmerged, cached ahead/behind 0/0. `git ls-files --others --exclude-standard` đếm 43 file lẻ, do triage nhóm thư mục untracked. Thư mục audit và 14 tệp báo cáo đã có từ đầu phiên. |
| Mode trên HEAD | `git ls-files` không có `.agents/skills/businessforge-{spec,build}/` và `docs/guides/agent-workflow-modes.md`. Các tệp này có trên worktree đang audit. `.agents/workflows/` có hai tệp `.bak`. |
| Queue | `triage` và `triage --mode auto` cùng báo 84 tổng, 0 mở, 0 dependency-ready, `LOCAL_WORK_REVIEW`. |
| specReviews | Review 12 mục, hiển thị 8. Auto 24 mục, hiển thị 8. Danh sách review và Git được báo độc lập với queue. |
| Worktrees | `git worktree list --porcelain` thấy checkout chính và một entry `prunable` cũ. Phép thử hai worktree dùng bản clone tạm ngoài repo. |
| Gate remote | GitHub Actions báo success cho HEAD. API branch báo `protected: false`. Endpoint rules trả 403 theo giới hạn gói/quyền, nên chưa xác minh các rule khác. Một bước Studio scope trên CI được ghi là skipped. |

Đối chiếu [AGENTS](../../../AGENTS.md), [README](../../../README.md), [agent context](../../guides/agent-context.md), [pipeline](../../guides/agent-pipeline.md), [kiến trúc](../../architecture/engine-blueprint.md), [hợp đồng](../../contracts/README.md), [skill router](../../engineering-guidelines/README.md) và các source seam nêu trong từng báo cáo. Lệnh kiểm tra dùng toolchain và dependency đã có. Fixture, bộ nhớ thực thi thử nghiệm và build Studio tạm nằm ngoài checkout. Công việc trong repo giới hạn ở 14 báo cáo.
