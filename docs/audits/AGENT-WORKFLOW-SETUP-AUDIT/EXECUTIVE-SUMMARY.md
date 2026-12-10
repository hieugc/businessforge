# Audit hai workflow agent của BusinessForge

**C. NOT_READY cho vận hành độc lập.** SPEC có thể nhận yêu cầu thực tế để tạo bản nháp có người review. BUILD có thể lập kế hoạch từ bundle đã pin và thực hiện công việc cục bộ có giám sát. Việc cho BUILD tự vào code, phối hợp nhiều worktree hoặc xác nhận phát hành còn thiếu các gate quyết định.

- **P0 · FG-02.** Trong fixture cô lập, `ready` trả `READY_FOR_IMPLEMENTATION` với dòng `Status: APPROVED` tự khai, không có revision SPEC đã duyệt, chữ ký interface hay ca nghiệm thu. BUILD cần kiểm được phê duyệt dành cho đúng bundle và phạm vi trước khi vào code.
- **P0 · FG-01.** Chưa có chứng cứ CR-LIB-03 chạy trên source ZIP đã pin. Kho artifact local có năm JSON, không thấy ZIP. Docker socket không phản hồi, và ca Testcontainers dừng ở khởi tạo fixture. Trình duyệt và Control API đã chạy trong các phép thử riêng.
- **P1 · FG-08/09.** Hai worktree độc lập cùng giữ reservation một đường dẫn. Trong một worktree, thay đổi ngoài reservation làm receipt cũ hết hạn, nhưng chạy lại check cho candidate mới vẫn trả `LOCAL_CHECKS_PASS`.
- **P1 · FG-06/08.** Studio lint, typecheck và build chạy được với Node 22 đã cài. Phép thử tương phản trên worktree hiện tại báo **3,78:1** cho cặp chữ/nền ở dark mode, dưới ngưỡng **4,5:1**. GitHub ghi nhận CI xanh cho commit đã push `ce2a0ca`, một phạm vi chứng cứ riêng.

| Câu hỏi | Kết luận |
|---|---|
| Có thể giao yêu cầu thật cho SPEC? | **Có**, khi gọi SPEC tường minh, yêu cầu draft và có người review những quyết định còn mở. |
| Specs đủ cho model nhẹ tự implement? | **Chưa chứng minh.** Fixture Library/Book kiểm bàn giao lập kế hoạch. Chưa benchmark model nhẹ hoặc triển khai chỉ từ một spec đã duyệt. |
| BUILD có thể chạy độc lập? | **Chưa.** Gate approval chưa pin đúng SPEC và phạm vi thay đổi, nghiệm thu ZIP còn mở. |
| Đổi phiên hoặc đổi model có mất context? | Agent mới có thể đọc checkpoint và bundle đã chuyển. Chưa chứng minh tự resume, đổi model hoặc qua máy. State cục bộ bị Git ignore. |
| Hai agent có thể làm song song an toàn? | Có thể điều phối thủ công với quyền và phạm vi rời nhau. Reservation chặn trùng trong cùng checkout. Phép thử hai worktree tái hiện trùng quyền. |
| Có tự kiểm code và UI? | Code có lint, typecheck và test chạy thật. Playwright xác minh focus, click và screenshot trên fixture HTML. Luồng UI của app Library/Book còn chờ. |
| Có bằng chứng app chạy thực tế? | Control API chạy trong test host cho Flow. Source ZIP Library/Book với React → API → PostgreSQL vẫn **BLOCKED**. |

[Baseline](REPOSITORY-BASELINE.md) · [Phép thử và dry-run](VERIFICATION-RESULTS.md) · [Scorecard](IMPLEMENTATION-READINESS.md) · [10 việc tiếp theo](REMAINING-TASKS.md)
