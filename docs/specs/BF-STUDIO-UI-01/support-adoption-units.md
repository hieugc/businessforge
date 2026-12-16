# BF-STUDIO-UI-01 · Verifiable implementation units

**BUILD theo từng unit.** Base `5ee0f961bda5f75145e0020eb4f2788e173b2c70`, Support `aa3172134644e29f2a4c09d5a335e7585cda9f1c`. Mỗi unit dùng [mẫu verifiable unit](../../../config/agent-pipeline/templates/verifiable-unit.md) và [bảng AC](support-adoption-verification.md). Các path dưới đây là ranh giới đề xuất. Recorder BUILD phải pin danh sách file thực tế, hash spec và owner trong evidence hiện có, xác minh ownership, có review cần thiết và chạy `ready` trước khi sửa. Unit chỉ dùng trong bundle này, không thêm task registry và không mở lại DONE.

| Unit | Exit predicates | Điều kiện vào |
| --- | --- | --- |
| U01 | DS-01, AC-ST-06, AC-ST-16 | Spec và design review |
| U02 | NAV-01–04, AC-ST-01 | U01, review shell |
| U03 | AC-ST-02, ST-07, ST-09, ST-10 | U02 |
| U04 | AC-ST-08 | U03 |
| U05 | AC-ST-12 | U04, scope/persistence disposition đã review |
| U06 | AC-AW-01–05 và AW-09 | U02; đứng sau U05 trong thứ tự rollout |
| U07 | AC-ST-17–20 | U03; đứng sau U06 trong thứ tự rollout |
| U08 | AC-ST-15, ST-22–25, AW-08, AW-10, AUTH-01, DLG-01, COMP-LIB | U01; đứng sau U07 trong thứ tự rollout |
| U09 | Remaining gap/external cases | Kiểm absence sau khi menu mục tiêu ổn định; runtime riêng theo owner contract |

Ở mỗi unit, lệnh chuẩn gồm lệnh nhóm Studio tương ứng và lệnh AC từng surface trong [kế hoạch kiểm](support-adoption-verification.md). Với unit sửa source, chạy thêm `bash scripts/quality/frontend-lint.sh`, `bash scripts/quality/architecture-check.sh all` và `pnpm --dir src/BusinessForge.Studio run build`. Case mất hoặc chọn 0 test là BLOCKED. U09 kiểm absence trên production menu sau migration, chưa có scope sửa backend.

## U01

**Shared design system.** Path dưới `src/BusinessForge.Studio`: `src/shared/design-system/`, `src/shared/ui/`, `src/shared/preferences/` và `tests/shared-ui/`. Giữ public component props và token namespace, dựng candidate palette semantic với theme System theo OS. DS-01 yêu cầu cặp màu contrast đạt, không phát sinh primitive song song và không có màu hardcode mới trong vùng touched; các ví dụ button/badge/field/table/modal dùng một bộ components. Chạy `bash scripts/quality/studio-tests.sh shared-ui,auth,guide`, `node tests/E2E/studio-contrast-browser.cjs`, `node tests/E2E/studio-preferences-browser-smoke.cjs`. Tách CSS/props thành checkpoint nhỏ. Chưa đổi tổ chức navigation trong unit này.

## U02

**AppShell và navigation.** Path dưới Studio: `src/app/shell/`, `src/shared/ui/AppShell.tsx`, các phần presentation mà shell sở hữu, `src/features/guide/onboarding-tour.ts`, và tests/E2E liên quan. Dùng fixtures hai workspace, Editor/Viewer, một project dirty và một target không được cấp. Pin NAV-01 state/menu; NAV-02 keyboard/drawer/palette; NAV-03 context/draft; NAV-04 tour/theme/locale. Chạy `bash scripts/quality/studio-tests.sh shared-ui,auth,projects,guide`, `node tests/E2E/studio-a11y-browser.cjs`, `node tests/E2E/studio-workbench-guard-browser-smoke.cjs`, `node tests/E2E/studio-onboarding-tour-browser.cjs`. Chốt app selector/inbox/diagnostics theo capability và ghi BLOCKED cho phần thiếu. Chưa đổi feature editors.

## U03

**Projects rồi Business Workbench.** Tách checkpoint Projects trước, Workbench sau; mỗi checkpoint chạy AC của màn đang sửa. Paths `src/features/projects/`, `src/features/onboarding/`, `src/features/business-definition/`, `src/features/review/`, `src/features/testing/` trong Studio. Fixture dùng project real DB, hai Editor trên cùng base, Viewer, Admin và revision có permission diff. Chạy `bash scripts/quality/studio-tests.sh projects,workbench,auth`, `node tests/E2E/studio-project-process-browser.cjs`, `node tests/E2E/studio-revision-real-browser-smoke.cjs`. Giữ JSON/rules/permission/scenario/lifecycle declarations trong model hiện tại và action policies.

## U04

**Entities & ERD.** Paths dưới Studio `src/features/entity-designer/`, phần ERD của `src/features/graph/`, Workbench composition và tests cùng nhóm. Fixture hai entity có quan hệ hợp lệ và một FK sai; Editor lưu, Viewer read-only; graph/bảng tương ứng cùng stable IDs sau reload. Chạy `bash scripts/quality/studio-tests.sh workbench,graph`, `node tests/E2E/studio-model-draft-browser-smoke.cjs`, `node tests/E2E/studio-revision-real-browser-smoke.cjs` và AC-ST-08. Chưa chỉnh semantics Flow hoặc lifecycle editor.

## U05

**Execution Flow hiện có.** Paths dưới Studio `src/features/graph/` và composition Flow hiện có của `ProjectWorkbench`. Fixture Start/branch/End, 422 và real ordered trace theo các node types được contract hỗ trợ, Viewer bị từ chối. Chạy `bash scripts/quality/studio-tests.sh graph` và `dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~FlowEndpointsTests' -nodeReuse:false`, cùng AC-ST-12. Scope đích là appearance của dialog/canvas và trace; Studio lưu/tải Start/End và If boolean qua Project revision. Graph ngoài phạm vi giữ trong phiên hoặc chỉnh qua canonical JSON. Điểm vào riêng vẫn BLOCKED.

## U06

**Agent Workbench.** Paths dưới Studio `src/features/agent-workbench/`, tests `agent-platform` và browser smoke hiện có. Đi theo SPEC → Implementation → Agent/Task/History → Review, giữ selection, task association, event provenance và role server. Chạy `bash scripts/quality/studio-tests.sh agent-platform`, `node tests/E2E/agent-platform-browser-smoke.cjs`, `dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~AgentPlatformIntegrationTests' -nodeReuse:false`. Fixture có spec draft, approved và approval state đã đổi; Editor, Admin, Viewer; SHA lock của đường HTTP nằm trong khoảng trống hợp đồng. [Handoff Chi tiết Task](../../design-handoff/businessforge-ai-factory/task-detail-screen-spec.md)

## U07

**Generation, jobs, checks, artifacts.** Paths dưới Studio `src/features/generation/`, Workbench generation composition và test nhóm generation. Cases queued, terminal fail, succeeded, absent/skipped vs passed, artifact stale và hai workspace. Chạy `bash scripts/quality/studio-tests.sh generation,generated-app`, `node tests/E2E/starter-worker-browser-smoke.cjs` và `dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~GenerationJobRoutesIntegrationTests' -nodeReuse:false`. Kiểm ZIP thật và digest, không mở Jobs history, cancel UI hoặc deploy mới trong unit này.

## U08

**Các capability đã có còn lại.** Checkpoint tách riêng Auth + dialogs, catalog, Operations + checkpoint, rồi Evaluation. Paths dưới Studio `src/features/auth/`, `src/features/onboarding/`, `src/features/operations/`, `src/features/agent-evaluation/`, `src/features/template-catalog/`, `src/features/guide/`; shared UI chạm qua U01. Chạy `bash scripts/quality/studio-tests.sh auth,shared-ui,agent-platform,guide`, `node tests/E2E/studio-a11y-browser.cjs`, `node tests/E2E/agent-platform-browser-smoke.cjs` và filtered `AgentPlatformIntegrationTests` ở U06. Fixture dùng user thực trong DB cô lập và page auth errors, workspace events, healthy/degraded, Viewer/Editor/Admin, checkpoint hết hạn. Catalog dùng một bộ descriptor. Missing API cho audit/feed và workspace administration không làm phát sinh destination.

## U09

**Capability gaps và external handoffs.** Chạy AC absence cho mọi dòng G/A sau U02–U08; scope ở spec và assertions menu, không reserve backend. APP-01 chạy `node tests/E2E/p0-customer-management-e2e.cjs` trong [fixture clean-room](../factory-acceptance.md) khi được cấp môi trường cô lập. MCP acceptance theo [BF-MCP-READ-01](../BF-MCP-READ-01/README.md); UI bridge giữ BLOCKED. User administration, registries, app design, releases và các API thiếu tiếp tục theo owner contract đã review nếu mở scope sau này.

## Nhật ký từng vòng

Ghi task/spec pin và candidate trước attempt. Append một dòng mỗi vòng với observed failure, falsifiable hypothesis, smallest owned change, lệnh ban đầu chạy lại và actual result, evidence link/candidate, next action. Khi đạt predicate dừng unit. Hai thất bại giống nhau thiếu chứng cứ mới thì dừng hướng đó và ghi blocker; giữ giới hạn ba attempt theo repo. Bug fix tái hiện đúng đường cũ và chứng minh lỗi ban đầu trước khi patch; review độc lập kiểm một candidate và trả verdict theo AC, không lấy self-review làm xác nhận. [Autonomous](../../../.agents/skills/businessforge-pipeline/playbooks/autonomous-run.md) · [Bug fix](../../../.agents/skills/businessforge-pipeline/playbooks/bug-fix.md) · [Independent review](../../../.agents/skills/businessforge-pipeline/playbooks/independent-review.md)
