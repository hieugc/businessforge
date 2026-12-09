# Toán tử, điều kiện và vòng lặp có kiểu

## Hai lát cắt rõ ràng

- **Pha B / Flow 1.0:** sử dụng schema và compiler hiện có cho Start, End, If nhận boolean, Switch nhận string; UI editor, API và tests vẫn cần triển khai. Node callable đã có trong dữ liệu có thể xem; không mở live callable.
- **Pha C / Flow 1.2 đề xuất:** bổ sung condition AST có kiểu, biến cục bộ, Compare/Set và block While/Do While. Version của **Flow**, không nhất thiết đổi `schemaVersion` của cả project. Flow 1.0 và 1.1 giữ semantics/digest; không tự chuyển manifest. Không hiển thị khối mới như thao tác khả dụng trước khi schema, binder, simulator và capability support.

## D06 · While: kiểm trước, có thể chạy 0 lần

```mermaid
flowchart LR
  I(["Input va bien cuc bo"]) --> C{"Dieu kien dung?"}
  C -->|false| E(["Cong Done"])
  C -->|true va con budget| B["Than vong lap"]
  B --> C
  C -->|true nhung het budget| L["LoopLimitReached"]
```

## D07 · Do While: chạy thân trước, rồi mới kiểm

```mermaid
flowchart LR
  I(["Input va bien cuc bo"]) --> B["Than vong lap: lan 1"]
  B --> C{"Dieu kien dung?"}
  C -->|false| E(["Cong Done"])
  C -->|true va con budget| B
  C -->|true nhung het budget| L["LoopLimitReached"]
```

| Quy tắc | While | Do While |
|---|---|---|
| Điều kiện ban đầu sai | 0 lần | Một lượt thân, rồi kiểm điều kiện sau khi cập nhật biến |
| Điều kiện còn đúng ở giới hạn | Không khởi động lượt kế tiếp, trả `LoopLimitReached` | Như While |
| Điều kiện vừa sai ở lượt cuối hợp lệ | Thoát bình thường, không báo giới hạn | Như While |
| Khởi tạo/biến | Từ input hoặc literal có kiểu, chỉ thuộc lần mô phỏng | Như While |

Vòng lặp là **khối có body riêng**, không phải kéo dây ngược tự do. Canvas cha chỉ thấy Enter và Done; mở Body trong inspector/canvas con với breadcrumb. Body là graph có Start/End và không được nối dây sang canvas cha. Pha C đầu không nesting, break, continue, For/For Each, Try/Catch hoặc Parallel/Join; chúng cần đặc tả riêng. Body chỉ chứa Start/End, If/Switch đã hỗ trợ, Set/Compare thuần. Không cho body chạy shell, HTTP, timer dài, gọi DB, gửi thông báo hay tạo job. Nếu người dùng drag backward edge ngoài block, reject với hướng dẫn dùng Loop block, không tự suy diễn vòng lặp.

## Bộ toán tử kéo vào được và cách cấu hình

| Nhóm / ID | Kiểu hỗ trợ ban đầu | Kết quả và quy tắc |
|---|---|---|
| So sánh `eq, ne` | Cùng kiểu bool, int, string hoặc uuid | Bool; string ordinal, UUID so theo giá trị đã parse, không so lẫn kiểu |
| So sánh `gt, gte, lt, lte` | int với int | Bool; UI hiển thị >, ≥, <, ≤; không parse string thành số |
| Danh sách `in` | Một scalar so với danh sách literal cùng kiểu, có giới hạn | Bool; không xử lý array/object tùy ý |
| Logic `all, any, not` | Boolean expressions | AND/OR short-circuit từ trái qua phải; NOT một toán hạng. Không để trống nhóm |
| Phép tính `add, sub, mul, div, mod` | int32 trong pha C | Kiểm overflow; chia nguyên về 0, chia/mod 0 lỗi `DivisionByZero`; không dùng decimal ngầm |
| `set` | Biến đã khai báo và expression cùng kiểu | Cập nhật biến của lần chạy hiện tại; không sửa input, project hay DB |
| `compare` | Cấu hình biểu thức từ nhóm trên | Xuất boolean cho nhánh hợp lệ; không dùng kết quả từ node chưa chạy |

**Inspector:** chọn **Trường/biến → Toán tử → Giá trị hoặc trường cùng kiểu**. Thêm nhóm AND/OR và nút NOT, hiển thị cấu trúc nhóm thay vì dựa vào chuỗi ưu tiên toán tử. Ví dụ `amount > 10_000_000 AND approved = true` dùng field phải đã khai báo `int` và `bool`. Không pin quy tắc này cho CRM hay project nào. Tiền thập phân/currency, date, regex và null semantics nằm ngoài pha C đầu; không tự ép kiểu. Lưu mã enum wire bằng tiếng Anh, label dịch VI/EN.

## Mô hình kỹ thuật đề xuất

- `ValueRef = input(id) | local(id) | literal(type,value)`; `Expr = compare(op,left,right) | logical(op,args) | arithmetic(op,left,right) | membership(left,literals)`; schema giới hạn nhóm expression depth 8 và tối đa 64 node AST/condition.
- `LoopNode = {id, operator: "while"|"doWhile", condition, maxIterations, body}`; `LoopFrame` tại runtime giữ counter local, variables, deadline và step budget.
- `EvaluateAsync(expr, state, ct)` chỉ dùng typed AST; không eval, không nhúng C#/JS. `RunLoopAsync(node, frame, ct)` dùng cùng bộ đếm tổng bước với graph cha; kiểm cancellation/deadline trước điều kiện và mỗi node.
- `maxIterations` bắt buộc 1–100, UI đề xuất 10; giới hạn tổng bước mặc định 256 toàn run, mô phỏng tối đa 5 s theo spec backend, request không được nâng trần. Mỗi lần đánh giá condition và mỗi lần thực thi node tiêu tốn một bước. Trace gồm loopId, iteration (1-based cho body), condition outcome, node/edge ID, termination status; không ghi giá trị dữ liệu nhạy cảm. Giới hạn bước trước giới hạn vòng được báo `StepLimitReached`, không overwrite.
- Nếu lỗi type/binding/div-zero/overflow hoặc hết budget: dừng trace tại lỗi, không trả Completed, không gọi bước sau, không ghi DB. Chỉ receipt mô phỏng; runtime/standalone emitter còn unsupported phải từ chối rõ.

## Ca kiểm bắt buộc riêng cho pha C (chưa chạy)

| Case | Input/graph | Expected |
|---|---|---|
| OP-01 | While condition false lúc đầu | Body 0 lượt, Done và counter giữ nguyên |
| OP-02 | Do While condition false sau thân lần đầu | Body 1 lượt, Done |
| OP-03 | counter=0; condition <3; Set counter +1 | Trace 1,2,3; counter=3; Done |
| OP-04 | Giá trị condition luôn true, maxIterations=3 | Đúng 3 lượt, LoopLimitReached, không chạy lượt 4/DONE |
| OP-05 | Condition false đúng sau lượt thứ max | Done, không báo limit |
| OP-06 | Nhóm AND có vế sau chia 0 nhưng vế đầu false | Short-circuit đúng; kiểm thêm case vế đầu true thì lỗi |
| OP-07 | So int với string; chia 0; int32 overflow; thiếu input | Diagnostic đúng node/field, không tự ép kiểu, không chạy thành công |
| OP-08 | Cycle nối tự do, body vượt scope, hết step/time, cancel | Từ chối graph hoặc dừng có mã chính xác; không side effect |
| OP-09 | Manifest 1.0/1.1 đối chứng và Flow 1.2 chưa được hỗ trợ | 1.0 và 1.1 giữ digest và behavior; 1.2 bị từ chối rõ trên engine chỉ hiểu 1.0/1.1 |

Xem [sơ đồ canvas](canvas-diagrams.md).

### Ranh giới đã kiểm nguồn
[Flow 1.1 hiện hành](../../architecture/platform/v2-flow-upgrade.md#flow-11-validation-only-parallel-groups) dành cho parallel/join có kiểm cấu trúc. Simulator trả `ParallelExecutionNotSupported` trước khi chạy nhánh; không gắn While/Do While vào version này. Callable trong mô phỏng chỉ dùng typed fixture khi cung cấp, không gọi handler hoặc tích hợp thật; pha 1.2 phải giữ điều kiện này.
