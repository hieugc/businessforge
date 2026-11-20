# BusinessForge · Bản bàn giao cho Merlin

**Điểm bắt đầu:** tiếp tục **F-04**, sau đó **F-05**. Hệ thống đã có Control API, auth, metadata job store ban đầu và pipeline sinh kiểu C#/TypeScript từ ba manifest. Mục tiêu kế tiếp có thể nghiệm thu là người dùng đăng nhập, tạo một job thuộc workspace cho revision CRM, worker nhận đúng một lần và Studio/API đọc được kết quả gắn với chính job đó.

| Thước đo | Kết quả trong bản đính kèm |
|---|---|
| Registry chính | 78 task. 14 DONE, 2 IN_PROGRESS, 62 TODO, 0 BLOCKED. 14/78 ≈ 17,9% theo số task; không phải ước lượng công sức. |
| Phát triển sản phẩm | 69 task. 6 DONE, 2 IN_PROGRESS, 61 TODO. |
| Bootstrap | 9 task. 8 DONE, BOOT-03 TODO. config/connected-projects.json đang rỗng. |
| Checklist Spec Kit của F-04 | 53/53 đánh dấu hoàn tất, gồm T022 được thay thế. Đây là mục con của F-04. |
| Lượt kiểm tra khi đóng gói | 22/22 test Python PASS. scripts/verify.sh dừng ở dotnet test vì môi trường đóng gói thiếu dotnet (exit 127). .NET, PG, MSBuild, frontend và API smoke chưa được kiểm lại trong lượt này. |
| Định danh nguồn | ZIP nguồn có Git archive comment `16b7b573592ee6d197c95768f553a9dd23440297`. Kết quả ghi ở đây chỉ áp dụng cho snapshot đính kèm. |

## Cách đọc ít context

1. Chạy `python3 scripts/taskctl.py summary`, rồi `python3 scripts/taskctl.py show F-04` hoặc đổi mã task. Field `merlin.blueprint` trỏ tới một phiếu độc lập.
2. Đọc phiếu, mục tương ứng trong [hợp đồng kỹ thuật](CONTRACTS.md), rồi đọc đúng class/entry và test được dẫn. Có [bản đồ class và hàm trong source](SOURCE-MAP.md) để tra chữ ký khi sửa code đã có.
3. Với auth dùng [53 mục kiểm tra chi tiết](AUTH-CHECKLIST.md); với hai task đang làm dùng [hướng dẫn đóng F-04/F-05](ACTIVE-WORK.md). Catalog này giữ task status gốc; source và test có quyền quyết định khi dòng hoặc tên trong đặc tả cũ đã thay đổi.

## Tiến độ theo phase

| Phase | Tổng | DONE | IN_PROGRESS | TODO | BLOCKED |
|---|---:|---:|---:|---:|---:|
| P0 | 7 | 4 | 2 | 1 | 0 |
| P1 | 8 | 2 | 0 | 6 | 0 |
| P2 | 5 | 0 | 0 | 5 | 0 |
| P3 | 7 | 0 | 0 | 7 | 0 |
| P4 | 5 | 0 | 0 | 5 | 0 |
| P5 | 6 | 0 | 0 | 6 | 0 |
| P6 | 5 | 0 | 0 | 5 | 0 |
| P7 | 6 | 0 | 0 | 6 | 0 |
| P8 | 7 | 0 | 0 | 7 | 0 |
| P9 | 6 | 0 | 0 | 6 | 0 |
| EX | 7 | 0 | 0 | 7 | 0 |
| BOOT | 9 | 8 | 0 | 1 | 0 |

## Kế hoạch thi công theo đầu ra

Mỗi dòng dưới đây sắp các task còn mở theo thứ tự đề xuất, đã kiểm các dependency khai báo trong registry. Hoàn thành phần độc lập của task nhiều đợt; chỉ đóng khi các điểm tích hợp trong tiêu chí nghiệm thu đều có bằng chứng.

### 0 · Hai task đang triển khai và bootstrap máy đích

Lấy token đúng scope, tạo job versioned, claim, lưu kết quả và đọc lại sau restart. BOOT-03 có thể chạy độc lập khi xác định repo ngoài.

[F-04](tasks/F-04.md) → [F-05](tasks/F-05.md) → [F-06](tasks/F-06.md) → [BOOT-03](tasks/BOOT-03.md)

### M1 · Business IR → DB → API

Đi từ CRM Lead/Contact tới migration và REST thực, sau đó lặp cùng pipeline cho Inventory và HRM. Compile Release, PostgreSQL integration, sinh lặp giữ custom-owned source.

[B-08](tasks/B-08.md) → [B-03](tasks/B-03.md) → [B-04](tasks/B-04.md) → [B-05](tasks/B-05.md) → [B-06](tasks/B-06.md) → [B-07](tasks/B-07.md) → [D-01](tasks/D-01.md) → [D-02](tasks/D-02.md) → [D-03](tasks/D-03.md) → [D-04](tasks/D-04.md) → [D-05](tasks/D-05.md) → [BE-01](tasks/BE-01.md) → [BE-02](tasks/BE-02.md) → [BE-03](tasks/BE-03.md) → [BE-04](tasks/BE-04.md) → [BE-05](tasks/BE-05.md) → [BE-06](tasks/BE-06.md) → [BE-07](tasks/BE-07.md) → [T-03](tasks/T-03.md)

### M2 · API → ứng dụng React

OpenAPI phát typed client; Editor tạo bản ghi qua UI, Viewer chỉ đọc, refresh giữ đúng dữ liệu. ST-01 có phần binding chờ G-02; C-03 hoàn thiện test profiles khi T-05 sẵn sàng.

[FE-01](tasks/FE-01.md) → [FE-02](tasks/FE-02.md) → [FE-03](tasks/FE-03.md) → [FE-04](tasks/FE-04.md) → [FE-05](tasks/FE-05.md) → [ST-01](tasks/ST-01.md) → [ST-02](tasks/ST-02.md) → [C-01](tasks/C-01.md) → [C-03](tasks/C-03.md)

### M3 · Rule, trace, Studio và tests

CRM.LEADS.ASSIGN nối được từ rule đến client HRM, commit, outbox và source span tại đúng SHA. Simulation, xUnit, Testcontainers, Playwright và regen gate xuất evidence riêng.

[EX-01](tasks/EX-01.md) → [EX-02](tasks/EX-02.md) → [EX-03](tasks/EX-03.md) → [EX-05](tasks/EX-05.md) → [EX-06](tasks/EX-06.md) → [EX-04](tasks/EX-04.md) → [EX-07](tasks/EX-07.md) → [V-01](tasks/V-01.md) → [V-02](tasks/V-02.md) → [V-03](tasks/V-03.md) → [V-04](tasks/V-04.md) → [V-05](tasks/V-05.md) → [T-01](tasks/T-01.md) → [T-02](tasks/T-02.md) → [T-04](tasks/T-04.md) → [T-05](tasks/T-05.md) → [T-06](tasks/T-06.md) → [ST-03](tasks/ST-03.md) → [ST-04](tasks/ST-04.md) → [ST-05](tasks/ST-05.md) → [ST-06](tasks/ST-06.md)

### M4 · Xưởng ứng dụng và phát hành

Repo binding → job giữ lease → snapshot đúng main → generated diff → quality gate → FF push → remote SHA receipt. Chạy được bản demo từ gói Release.

[G-01](tasks/G-01.md) → [G-02](tasks/G-02.md) → [G-03](tasks/G-03.md) → [G-04](tasks/G-04.md) → [G-05](tasks/G-05.md) → [G-06](tasks/G-06.md) → [G-07](tasks/G-07.md) → [C-02](tasks/C-02.md) → [C-04](tasks/C-04.md) → [C-05](tasks/C-05.md) → [C-06](tasks/C-06.md)

### Các điểm tích hợp cần chờ

| Consumer | Có thể làm trước | Đủ điều kiện nghiệm thu tích hợp khi |
|---|---|---|
| F-05 / F-06 | API nhận job và test bằng artifact fixture do test tạo | Worker thực tạo artifact có hash từ đúng manifest revision. Có thể đóng F-05 bằng vertical slice dùng generator model đã có; F-06 tiếp tục daemon, lease recovery và telemetry. |
| ST-01 ↔ G-02 | Danh sách project, login, settings và binding state chưa cấu hình | Binding connection dùng repositoryId của GitHub App. Nếu muốn hoàn tất ST-01 ngay tại M2, kéo G-01 → G-02 lên trước phần Save binding. |
| ST-02 ↔ B-08 | Form field/relationship với v1 | Lưu revision có conflict handling và stableId; API ghi draft phải được thêm trong ST-02. |
| BE-07 ↔ FE-05 | Ownership cho C# trước, dùng lại khi tích hợp frontend | Regenerate bảo toàn custom C# lẫn TS trong test hai project. |
| V-03 ↔ V-02 | Graph backend có thể gắn partial | Full-stack graph có source index TS cùng SHA. |
| C-03 ↔ T-05 | Build Release và chạy test suites hiện có | CLI dùng profile/gate report chung của T-05. |
| C-06 | Có thể chuẩn bị release manifest và fixtures sớm | M1–M4 đạt trên CRM, HRM, Inventory và chạy từ gói đã build. |

## Bằng chứng đã có trong repo

- **F-01/F-02/F-03.** Registry nêu các run M3 43150429989 và 43151371815; có solution, project registry file-based và Studio. UI ở `studio/src/main.tsx` dùng fetch trực tiếp, cần wiring bearer cho API đã bảo vệ.
- **B-01/B-02.** Registry ghi các run 43352023445 và 43380772419. ZIP chứa schema v1, semantic validator, model emitter, mẫu Lead/Contact, Employee/LeaveRequest, Product/StockItem và generated C#/TS. B-02 có metadata quan hệ; EF persistence cho app đích thuộc D-01 và D-02.
- **F-05.** Note của registry ghi 84 test .NET, gồm 2 PostgreSQL, 22 Python và API smoke đã pass ở lượt trước. Test nguồn dùng PostgreSQL 17 Alpine, kiểm idempotency theo workspace và 8 claim song song. Không có route job thực tế trong Program.cs của snapshot.
- **F-04.** Mục T200 ghi full verify từng vướng thư viện simdjson của Node ở máy chạy cũ. Đối chiếu lại bằng log cùng SHA. Nguyên nhân dừng ở môi trường đóng gói lần này là thiếu dotnet.
- **Build.** Build.proj có 5 target: ValidateBusiness, GenerateModels, BuildBackend, BuildFrontend và FullBuild. CLI businessforge, CompileBusinessIR, generate EF/API/client/tests và full factory được mô tả ở các phiếu tương lai.

## Prompt giao Merlin

> Làm việc trong bản clone BusinessForge trên MacBook và kiểm tra origin/main trước khi sửa. Mở docs/merlin/README.md cùng tasks/tasks.json. Tiếp tục F-04, F-05, sau đó theo thứ tự trong kế hoạch. Với mỗi task chỉ nạp phiếu của nó, hợp đồng liên quan, class/entry và test cần cho thay đổi. Tái dùng framework/package/generator theo AGENTS.md. Kiểm tra hành vi đã có, hiện thực phần còn thiếu qua entry thật, giữ schema tương thích, source custom và workspace isolation. Chạy ca nghiệm thu riêng cùng bash scripts/verify.sh; đối với bản phát hành chạy Release tường minh. Ghi mã task, file, test, kết quả, artifact và commit trong registry/biên bản. Thiếu dependency, Docker, quyền GitHub hoặc môi trường xác minh thì ghi đúng phần đang chờ, tiếp tục phần độc lập. Chỉ chuyển DONE khi dependency và evidence đạt, commit có task ID và khi được giao publish thì push main fast-forward và xác minh SHA.

## Task registry

| Task | Trạng thái | Outcome |
|---|---|---|
| [F-01](tasks/F-01.md) | DONE | Khởi tạo solution .NET và React Studio |
| [F-02](tasks/F-02.md) | DONE | Pin version template và các package |
| [F-03](tasks/F-03.md) | DONE | Project registry, isolation và project settings |
| [F-04](tasks/F-04.md) | IN_PROGRESS | Workspace auth và role permissions |
| [F-05](tasks/F-05.md) | IN_PROGRESS | Metadata DB và generation job registry |
| [F-06](tasks/F-06.md) | TODO | CI, logging, worker runtime |
| [F-07](tasks/F-07.md) | DONE | OSS-first architecture, repository and license decision |
| [B-01](tasks/B-01.md) | DONE | Parser DSL, schema validator và contract tests |
| [B-02](tasks/B-02.md) | DONE | Entities, fields, datatypes, relationships |
| [B-03](tasks/B-03.md) | TODO | Status representations: enum/constants/struct/class/lookup |
| [B-04](tasks/B-04.md) | TODO | CRUD và feature input/output contracts |
| [B-05](tasks/B-05.md) | TODO | Workflow/transitions/errors |
| [B-06](tasks/B-06.md) | TODO | Roles/permissions/scopes |
| [B-07](tasks/B-07.md) | TODO | Field/database/business validators |
| [B-08](tasks/B-08.md) | TODO | IR, revisioning, stable IDs, typed diff |
| [D-01](tasks/D-01.md) | TODO | IR to EF Core entity model |
| [D-02](tasks/D-02.md) | TODO | PK/FK/index/constraints generation |
| [D-03](tasks/D-03.md) | TODO | Schema diff và migrations |
| [D-04](tasks/D-04.md) | TODO | Seed data và demo fixtures |
| [D-05](tasks/D-05.md) | TODO | Migration safety/dry-run approval |
| [BE-01](tasks/BE-01.md) | TODO | Clean Architecture project scaffolding |
| [BE-02](tasks/BE-02.md) | TODO | CRUD commands/queries/DTOs/endpoints |
| [BE-03](tasks/BE-03.md) | TODO | Business action custom API/handler extension |
| [BE-04](tasks/BE-04.md) | TODO | Business validations và domain invariants |
| [BE-05](tasks/BE-05.md) | TODO | Workflow to typed C# state transitions |
| [BE-06](tasks/BE-06.md) | TODO | Authorization and resource scope policies |
| [BE-07](tasks/BE-07.md) | TODO | Incremental generation, custom code ownership |
| [FE-01](tasks/FE-01.md) | TODO | React template with routing and layouts |
| [FE-02](tasks/FE-02.md) | TODO | OpenAPI TypeScript client generation |
| [FE-03](tasks/FE-03.md) | TODO | CRUD List/Create/Edit/Detail templates |
| [FE-04](tasks/FE-04.md) | TODO | Role-based navigation and workflow actions |
| [FE-05](tasks/FE-05.md) | TODO | Custom UI extensions, regenerate protection |
| [ST-01](tasks/ST-01.md) | TODO | Multi-project dashboard and repository binding |
| [ST-02](tasks/ST-02.md) | TODO | Entity/field/relation graphical editor |
| [ST-03](tasks/ST-03.md) | TODO | Feature and Business Rule editor |
| [ST-04](tasks/ST-04.md) | TODO | API and validation designer |
| [ST-05](tasks/ST-05.md) | TODO | Permissions and revision diff reviewer |
| [ST-06](tasks/ST-06.md) | TODO | Code explorer and build/test result views |
| [V-01](tasks/V-01.md) | TODO | MSBuild/Roslyn C# symbol index |
| [V-02](tasks/V-02.md) | TODO | React/TypeScript source mapping |
| [V-03](tasks/V-03.md) | TODO | Unified business-to-code graph |
| [V-04](tasks/V-04.md) | TODO | React Flow, ERD, Mermaid sequence views |
| [V-05](tasks/V-05.md) | TODO | Click to source and impact analysis |
| [T-01](tasks/T-01.md) | TODO | Rule Test Case Designer + simulation |
| [T-02](tasks/T-02.md) | TODO | Generate NUnit domain/unit tests |
| [T-03](tasks/T-03.md) | TODO | Testcontainers PostgreSQL integration |
| [T-04](tasks/T-04.md) | TODO | Playwright end-to-end tests |
| [T-05](tasks/T-05.md) | TODO | Test profile switching and quality gates |
| [T-06](tasks/T-06.md) | TODO | Regression, concurrency and regen tests |
| [G-01](tasks/G-01.md) | TODO | GitHub App connections and scoped tokens |
| [G-02](tasks/G-02.md) | TODO | Project-to-repository mapping |
| [G-03](tasks/G-03.md) | TODO | Fetch main and generation job lock |
| [G-04](tasks/G-04.md) | TODO | Isolated snapshot generation from main |
| [G-05](tasks/G-05.md) | TODO | Generation ID, commit and audit metadata |
| [G-06](tasks/G-06.md) | TODO | Push main fast-forward only, conflict handling |
| [G-07](tasks/G-07.md) | TODO | Remote SHA verification/retry/status |
| [C-01](tasks/C-01.md) | TODO | CLI create/import multiple projects |
| [C-02](tasks/C-02.md) | TODO | CLI generate/diff/apply |
| [C-03](tasks/C-03.md) | TODO | CLI build and test |
| [C-04](tasks/C-04.md) | TODO | Aspire demo, seed and artifacts |
| [C-05](tasks/C-05.md) | TODO | MacbookLocal MCP adapter |
| [C-06](tasks/C-06.md) | TODO | Acceptance tests across CRM, Inventory, HRM and release |
| [EX-01](tasks/EX-01.md) | TODO | Reusable feature/method registry |
| [EX-02](tasks/EX-02.md) | TODO | Execution graph DSL/dependency validation |
| [EX-03](tasks/EX-03.md) | TODO | Async/await/parallel C# mapping |
| [EX-04](tasks/EX-04.md) | TODO | Durable background jobs and scheduling |
| [EX-05](tasks/EX-05.md) | TODO | Typed external API client/resilience policies |
| [EX-06](tasks/EX-06.md) | TODO | Custom handler/validator registry |
| [EX-07](tasks/EX-07.md) | TODO | Outbox/idempotency/execution trace tests |
| [BOOT-01](tasks/BOOT-01.md) | DONE | Clone reference repositories |
| [BOOT-02](tasks/BOOT-02.md) | DONE | Create source workspace skeleton |
| [BOOT-03](tasks/BOOT-03.md) | TODO | Link an existing external project |
| [BOOT-04](tasks/BOOT-04.md) | DONE | Package task registry and roadmap |
| [BOOT-05](tasks/BOOT-05.md) | DONE | Package documentation |
| [BOOT-06](tasks/BOOT-06.md) | DONE | Write model generator and MSBuild target |
| [BOOT-07](tasks/BOOT-07.md) | DONE | Implement task status CLI |
| [BOOT-08](tasks/BOOT-08.md) | DONE | Initialize GitHub remote |
| [BOOT-09](tasks/BOOT-09.md) | DONE | Push initial source to main |
