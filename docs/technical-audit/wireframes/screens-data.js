export const NAV_GROUPS = [
  { id: 'workspace', vi: 'Không gian làm việc', en: 'Workspace', ids: ['overview', 'projects', 'workspaces'] },
  { id: 'business-design', vi: 'Thiết kế nghiệp vụ', en: 'Business Design', ids: ['workbench', 'entities', 'graph', 'execution-flow', 'architecture-profiles'] },
  { id: 'spec-factory', vi: 'Xưởng đặc tả', en: 'Specification Factory', ids: ['spec-factory'] },
  { id: 'impl-factory', vi: 'Xưởng triển khai', en: 'Implementation Factory', ids: ['impl-factory', 'generation', 'releases'] },
  { id: 'agent-workbench', vi: 'Điều phối Agent', en: 'Agent Workbench', ids: ['agent-workbench'] },
  { id: 'evaluation', vi: 'Đánh giá & Benchmark', en: 'Evaluation', ids: ['agent-evaluation'] },
  { id: 'app-designer', vi: 'Thiết kế ứng dụng', en: 'Application Designer', ids: ['app-designer', 'templates', 'component-catalog', 'design-system'] },
  { id: 'operations', vi: 'Vận hành & Giám sát', en: 'Operations', ids: ['operations', 'factory'] },
  { id: 'administration', vi: 'Quản trị hệ thống', en: 'Administration', ids: ['repositories', 'users', 'settings'] },
  { id: 'surfaces', vi: 'Bề mặt mở rộng', en: 'Platform Surfaces', ids: ['mcp-host', 'guide'] }
];

export const SCREENS = {
  overview: {
    vi: 'Tổng quan', en: 'Overview', kind: 'dashboard',
    desc: 'Bảng điều khiển trạng thái workspace, 4 thẻ số liệu, danh sách dự án gần đây và thao tác nhanh.',
    metrics: [['Projects', '6'], ['Entities', '24'], ['Releases', '12'], ['API Health', 'Online']],
    rows: [['crm', 'Customer & Lead CRM', 'v3 · Ready'], ['erp', 'Core ERP Ledger', 'v2 · Ready'], ['hrm', 'People & Payroll', 'v1 · Draft']],
    actions: ['Tạo dự án', 'Mở Workbench', 'Sinh ứng dụng']
  },
  projects: {
    vi: 'Danh sách Dự án', en: 'Projects', kind: 'table',
    desc: 'Quản lý danh sách project thuộc workspace hiện tại, tìm kiếm, tạo mới và mở Studio.',
    cols: ['Project', 'Domain', 'Revision', 'Trạng thái', 'Thao tác'],
    rows: [
      ['crm', 'CRM / Sales', 'rev-104 (saved)', 'Ready', 'Mở Studio'],
      ['inventory', 'Warehouse', 'rev-088 (saved)', 'Ready', 'Mở Studio'],
      ['hrm', 'HR & Attendance', 'rev-041 (draft)', 'Draft', 'Tiếp tục']
    ],
    actions: ['+ Tạo project mới', 'Lọc theo trạng thái']
  },
  workspaces: {
    vi: 'Quản lý Workspaces', en: 'Workspaces', kind: 'table',
    desc: 'Chuyển đổi workspace đang hoạt động, xem vai trò và tạo workspace tách biệt.',
    cols: ['Workspace ID', 'Tên', 'Vai trò', 'Thành viên', 'Thao tác'],
    rows: [
      ['ws-default', 'Default Workspace', 'Admin', '4', 'Đang chọn'],
      ['ws-enterprise', 'Enterprise Demo', 'Editor', '2', 'Chuyển sang']
    ],
    actions: ['+ Tạo workspace', 'Làm mới']
  },
  workbench: {
    vi: 'Business Workbench', en: 'Business Workbench', kind: 'workbench',
    desc: 'Trung tâm 3 giai đoạn (Thiết kế → Đối chiếu mô hình → Sinh & tải) với 6 tab chi tiết.',
    tabs: ['Data model', 'Features & rules', 'Lifecycle', 'App designer', 'Rule tests', 'JSON source'],
    entities: ['Lead (8 fields)', 'Customer (6 fields)', 'Order (9 fields)'],
    actions: ['Validate Draft', 'Lưu Revision', 'Sinh ứng dụng']
  },
  entities: {
    vi: 'Entity & ERD Designer', en: 'Entity Designer', kind: 'canvas',
    desc: 'Canvas thiết kế thực thể kiểu Draw.io + Mermaid ERD đồng bộ 2 chiều và thanh thuộc tính.',
    nodes: ['Lead (Id, Email, Amount)', 'Customer (Id, Name, Tier)', 'Activity (Id, LeadId, DueAt)'],
    edges: ['Lead 1..* Activity', 'Customer 1..* Lead'],
    actions: ['+ Thêm Entity', 'Auto Layout', 'Xuất Mermaid']
  },
  graph: {
    vi: 'Business Graph & Impact', en: 'Business Graph', kind: 'canvas',
    desc: 'Đồ thị phụ thuộc Feature → Handler → Entity → DB và phân tích tác động ngược.',
    nodes: ['Feature: CreateLead', 'Rule: LEAD_AMOUNT_MIN', 'Endpoint: POST /leads', 'Table: leads'],
    edges: ['CreateLead → LEAD_AMOUNT_MIN', 'CreateLead → POST /leads', 'POST /leads → leads'],
    actions: ['Focus Node', 'Impact Tab', 'Source Span']
  },
  'execution-flow': {
    vi: 'Execution Flow Designer', en: 'Execution Flow', kind: 'canvas',
    desc: 'Thiết kế luồng thực thi async, kiểm tra dependency cycle, write conflict và simulate.',
    nodes: ['Trigger: LeadCreated', 'Step 1: ScoreLead', 'Step 2: AssignOwner', 'Outbox: NotifySales'],
    edges: ['Trigger → Step 1', 'Step 1 → Step 2', 'Step 2 → Outbox'],
    actions: ['Validate Flow', 'Simulate Run', '+ Thêm bước']
  },
  'architecture-profiles': {
    vi: 'Architecture Profiles', en: 'Architecture Profiles', kind: 'cards',
    desc: 'Chọn hồ sơ kiến trúc đích (.NET 10 5-layer + React Refine/Tailwind) và phiên bản template.',
    cards: [
      ['clean-5layer-v2', 'ASP.NET Core 10 + EF Core + React 19', 'Recommended'],
      ['modular-monolith-v1', 'Multi-module Vertical Slice + Outbox', 'Verified'],
      ['minimal-api-starter', 'Lightweight CRUD + NSwag Client', 'Preview']
    ],
    actions: ['Áp dụng Profile', 'Xem Dependency Matrix']
  },
  'spec-factory': {
    vi: 'Xưởng đặc tả (Spec Factory)', en: 'Specification Factory', kind: 'kanban',
    desc: 'Quản lý vòng đời đặc tả kỹ thuật: Draft → Reviewed → Approved trước khi đưa vào BUILD.',
    lanes: [
      ['Draft', ['BF-CRM-01: Lead Scoring', 'BF-INV-04: Stock Transfer']],
      ['In Review', ['BF-ERP-02: Invoice Posting']],
      ['Approved', ['BF-STUDIO-UI-01', 'BF-DESIGN-TOOLS-01']]
    ],
    actions: ['+ Tạo Specification', 'Chuyển trạng thái']
  },
  'impl-factory': {
    vi: 'Xưởng triển khai (Impl Factory)', en: 'Implementation Factory', kind: 'kanban',
    desc: 'Theo dõi các đơn vị thực thi BUILD gắn với spec đã duyệt, ownership và bằng chứng kiểm thử.',
    lanes: [
      ['Queued', ['FE-SUP-04: Tailwind Migration']],
      ['Running', ['Unit-03: Shared UI Primitives']],
      ['Verified', ['REM-GH-01: GitHub App Client', 'FE-SUP-07: Draw.io ERD']]
    ],
    actions: ['+ Giao Implementation Unit', 'Xem Receipts']
  },
  generation: {
    vi: 'Generation Explorer', en: 'Generation Explorer', kind: 'table',
    desc: 'Khởi chạy job sinh code từ revision đã lưu, xem tiến trình, preview artifact và tải ZIP.',
    cols: ['Job ID', 'Project / Rev', 'Profile', 'Trạng thái', 'Artifact'],
    rows: [
      ['job-91a2', 'crm @ rev-104', 'clean-5layer-v2', 'Succeeded', 'Tải ZIP (2.4 MB)'],
      ['job-88c1', 'erp @ rev-088', 'clean-5layer-v2', 'Succeeded', 'Xem Diff']
    ],
    actions: ['Chạy Generation Job', 'So sánh Snapshot']
  },
  releases: {
    vi: 'Releases & Publish', en: 'Releases', kind: 'table',
    desc: 'Đóng gói bản phát hành từ generation job đã kiểm chứng và đẩy fast-forward lên nhánh main.',
    cols: ['Release', 'Generation Job', 'Target Repo', 'Main SHA', 'Trạng thái'],
    rows: [
      ['v1.4.0', 'job-91a2', 'hieugc/businessforge-target-test', 'cb99543', 'Published'],
      ['v1.4.1-rc', 'job-88c1', 'hieugc/businessforge-target-test', 'pending', 'Ready to Publish']
    ],
    actions: ['+ Tạo Release', 'Publish Fast-Forward']
  },
  'agent-workbench': {
    vi: 'Điều phối Agent', en: 'Agent Workbench', kind: 'table',
    desc: 'Quản lý danh sách agent, lịch sử chạy, phân công task và trạng thái hàng đợi.',
    cols: ['Agent Key', 'Vai trò', 'Model', 'Trạng thái', 'Lịch sử'],
    rows: [
      ['bf-spec-agent', 'Specification Writer', 'gemini-3.5-flash', 'Idle', '14 runs'],
      ['bf-build-agent', 'Dotnet + React Builder', 'gemini-3.5-pro', 'Active', '38 runs']
    ],
    actions: ['+ Đăng ký Agent', 'Xem Kanban']
  },
  'agent-evaluation': {
    vi: 'Đánh giá & Benchmark', en: 'Agent Evaluation', kind: 'dashboard',
    desc: 'Chấm điểm năng lực agent theo kịch bản chuẩn, so sánh mô hình và kiểm tra hồi quy.',
    metrics: [['Scenarios', '5'], ['Gemini Live', '15/15 PASS'], ['Avg Latency', '1.8s'], ['Pass Rate', '100%']],
    rows: [['SC-01', 'Entity + Rule Spec', '100% PASS'], ['SC-02', 'EF Core Migration', '100% PASS']],
    actions: ['Chạy Live Benchmark', 'So sánh Skill Mode']
  },
  'app-designer': {
    vi: 'Application Designer Hub', en: 'App Designer', kind: 'workbench',
    desc: 'Thiết kế giao diện ứng dụng đích (AP-01..AP-08): Layout, Menu, Bảng dữ liệu và Preview trực tiếp.',
    tabs: ['Layout Shell', 'Navigation', 'CRUD Screens', 'Theme Tokens', 'Live Preview'],
    entities: ['Dashboard Page', 'Lead List (DataTable)', 'Lead Detail Drawer'],
    actions: ['Mở Visual Preview', 'Xuất UI Spec']
  },
  templates: {
    vi: 'Template Catalog', en: 'Template Catalog', kind: 'cards',
    desc: 'Danh mục template sinh code đã kiểm duyệt (Backend .NET, Frontend React, Test Fixtures).',
    cards: [
      ['bf-dotnet-crud-v2', 'Controllers + FluentValidation + EF Core', 'Verified'],
      ['bf-react-refine-v2', 'Tailwind + Typed NSwag Client + Auth', 'Verified'],
      ['bf-xunit-acceptance-v1', 'Testcontainers + Integration Suite', 'Verified']
    ],
    actions: ['+ Đăng ký Template', 'Kiểm tra Output']
  },
  'component-catalog': {
    vi: 'Component Catalog', en: 'Component Catalog', kind: 'cards',
    desc: 'Thư viện 14 primitive UI chuẩn trong shared/ui/ kèm contract props và quy tắc tái sử dụng.',
    cards: [
      ['Button', 'Primary / Secondary / Danger / Ghost · 40px target', 'shared/ui/Button.tsx'],
      ['FormField', 'Label + Hint + aria-describedby Error', 'shared/ui/FormField.tsx'],
      ['DataTable & Modal', 'Keyboard sort, focus trap, Escape return', 'shared/ui/DataTable.tsx']
    ],
    actions: ['Kiểm tra Lint Baseline', 'Xem Props']
  },
  'design-system': {
    vi: 'Design System & Tokens', en: 'Design System', kind: 'cards',
    desc: 'Bảng màu semantic Light/Dark/System từ tokens.css, typography và kiểm định tương phản WCAG 2.2.',
    cards: [
      ['Surface & Canvas', '--bf-bg, --bf-surface, --bf-border', 'Contrast ≥ 4.5:1'],
      ['Brand & Semantic', '--bf-accent, --bf-success, --bf-danger', 'CT-T02 PASS'],
      ['Spacing & Radius', '4px scale · 6px/10px/14px radius', 'Tailwind v4']
    ],
    actions: ['Chuyển Light/Dark', 'Chạy WCAG Check']
  },
  operations: {
    vi: 'Vận hành & Checkpoints', en: 'Operations', kind: 'table',
    desc: 'Giám sát sức khoẻ hệ thống, checkpoint khôi phục tiến trình bị gián đoạn và nhật ký audit.',
    cols: ['Checkpoint', 'Task / Run', 'Thời điểm', 'Trạng thái', 'Thao tác'],
    rows: [
      ['chk-772', 'FE-SUP-04 Build', '2 phút trước', 'Paused', 'Resume'],
      ['chk-771', 'REM-GH-01 Verify', '15 phút trước', 'Completed', 'Xem Log']
    ],
    actions: ['+ Tạo Checkpoint', 'Health Check']
  },
  factory: {
    vi: 'Factory Views Inventory', en: 'Factory Inventory', kind: 'table',
    desc: 'Danh mục các view/ứng dụng đã đăng ký trong Factory cùng descriptor và liên kết runtime.',
    cols: ['View ID', 'Loại', 'Hỗ trợ', 'Artifact / URL', 'Trạng thái'],
    rows: [
      ['crm-app', 'Generated Fullstack', 'Verified', 'job-91a2.zip', 'Ready'],
      ['erp-admin', 'Generated Fullstack', 'Preview', 'localhost:5180', 'Running']
    ],
    actions: ['Làm mới Inventory', 'Mở Explorer']
  },
  repositories: {
    vi: 'Kết nối Repository (GitHub)', en: 'Repositories', kind: 'table',
    desc: 'Quản lý kết nối GitHub App Installation, quyền ghi nhánh main và kiểm tra trạng thái binding.',
    cols: ['Project', 'Repository', 'Installation ID', 'Nhánh mặc định', 'Trạng thái'],
    rows: [
      ['crm', 'hieugc/businessforge-target-test', 'App #6302941', 'refs/heads/main', 'Active (200)'],
      ['erp', 'hieugc/erp-generated', 'App #6302941', 'refs/heads/main', 'Bound']
    ],
    actions: ['+ Bind Repository', 'Verify Token']
  },
  users: {
    vi: 'Quản trị Người dùng', en: 'Users Admin', kind: 'table',
    desc: 'Quản lý tài khoản trong workspace, phân quyền Admin / Editor / Viewer và thu hồi truy cập.',
    cols: ['Username', 'Email / Định danh', 'Vai trò', 'Trạng thái', 'Thao tác'],
    rows: [
      ['admin', 'Bootstrap Admin', 'Admin', 'Active', 'Đổi Role'],
      ['reviewer01', 'QA Reviewer', 'Viewer', 'Active', 'Thu hồi']
    ],
    actions: ['+ Thêm người dùng', 'Lọc theo Role']
  },
  settings: {
    vi: 'Cài đặt Workspace & Cá nhân', en: 'Settings', kind: 'form',
    desc: 'Tuỳ chỉnh ngôn ngữ (VI/EN), giao diện (Light/Dark/System) và cấu hình workspace mặc định.',
    fields: [
      ['Ngôn ngữ mặc định', 'Tiếng Việt (VI)'],
      ['Giao diện', 'System / Dark / Light'],
      ['Default Architecture Profile', 'clean-5layer-v2'],
      ['Require Saved Revision Before Build', 'Enabled']
    ],
    actions: ['Lưu cài đặt', 'Khôi phục mặc định']
  },
  'mcp-host': {
    vi: 'MCP Host Bridge', en: 'MCP Host', kind: 'table',
    desc: 'Giao diện gọi và kiểm thử 8 công cụ MCP của BusinessForge.Engine trực tiếp từ Studio.',
    cols: ['Tool Name', 'Phạm vi', 'Quyền', 'Trạng thái', 'Thao tác'],
    rows: [
      ['describe_project', 'Manifest + Entities', 'Read', 'Online', 'Chạy thử'],
      ['list_project_tasks', 'tasks/tasks.json', 'Read', 'Online', 'Chạy thử'],
      ['get_spec', 'docs/specs/*', 'Read', 'Online', 'Chạy thử']
    ],
    actions: ['Kiểm tra MCP Catalog', 'Xem Log JSON-RPC']
  },
  guide: {
    vi: 'Hướng dẫn sử dụng & 3D Tour', en: 'User Guide', kind: 'workbench',
    desc: 'Tài liệu tương tác 7 phần kèm mô hình 3D kiến trúc 5 lớp và trình hướng dẫn từng bước.',
    tabs: ['1. Kiến trúc 5 lớp', '2. Project', '3. Entity & Rule', '4. Flow', '5. Generation', '6. GitHub'],
    entities: ['Interactive 3D Scene (Three.js)', 'Step-by-Step Tour (driver.js)', 'Guide Editor'],
    actions: ['Bắt đầu Onboarding Tour', 'Mở Guide Modal']
  }
};
