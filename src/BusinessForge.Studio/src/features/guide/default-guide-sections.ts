import type { GuideSection } from './guide-schema';

export const DEFAULT_GUIDE_SECTIONS: GuideSection[] = [
  {
    id: 'overview-5-layer',
    order: 1,
    title: 'Tổng quan & Kiến trúc 5 lớp',
    category: 'Kiến trúc',
    summary:
      'BusinessForge sinh ứng dụng .NET 10 + React từ Business Definition / Business IR theo kiến trúc 5 lớp tách biệt.',
    targetTab: 'projects',
    scenePreset: 'architecture-layers',
    nodes: [
      { id: 'n-studio', label: 'Studio / UI', color: '#38bdf8', position: [0, 2.2, 0], description: 'React Studio & generated frontend' },
      { id: 'n-api', label: 'API Layer', color: '#818cf8', position: [0, 1.1, 0], description: 'ASP.NET Core endpoints & composition' },
      { id: 'n-app', label: 'Application', color: '#a78bfa', position: [0, 0, 0], description: 'Use cases, handlers & ports' },
      { id: 'n-domain', label: 'Domain', color: '#f472b6', position: [0, -1.1, 0], description: 'Business invariants & entities' },
      { id: 'n-infra', label: 'Infrastructure', color: '#34d399', position: [0, -2.2, 0], description: 'PostgreSQL, EF Core & adapters' },
    ],
    steps: [
      { id: 's-1', title: 'Studio & Frontend', detail: 'Giao diện quản lý manifest, entity, rule, flow và preview ứng dụng sinh ra.', focusNodeId: 'n-studio' },
      { id: 's-2', title: 'API & Application', detail: 'Nhận request, xác thực quyền, điều phối use case và port.', focusNodeId: 'n-api' },
      { id: 's-3', title: 'Domain & Infrastructure', detail: 'Giữ bất biến nghiệp vụ và lưu trữ qua EF Core / PostgreSQL.', focusNodeId: 'n-domain' },
    ],
  },
  {
    id: 'projects-workspace',
    order: 2,
    title: 'Quản lý Project & Workspace',
    category: 'Khởi tạo',
    summary: 'Tạo project mới, gắn repository và quản lý danh sách dự án trong Workspace.',
    targetTab: 'projects',
    scenePreset: 'workspace-hub',
    nodes: [
      { id: 'n-ws', label: 'Workspace', color: '#60a5fa', position: [-2, 0.5, 0], description: 'Không gian làm việc theo vai trò' },
      { id: 'n-proj', label: 'Project', color: '#34d399', position: [0, 0.5, 0], description: 'Slug, tên và mô tả dự án' },
      { id: 'n-repo', label: 'Git Binding', color: '#fbbf24', position: [2, 0.5, 0], description: 'Liên kết nhánh & repo nguồn' },
    ],
    steps: [
      { id: 's-1', title: 'Chọn hoặc tạo Project', detail: 'Nhập slug, tên dự án và mô tả để khởi tạo project mới.', focusNodeId: 'n-proj', targetSelector: '[data-guide-id="create-project"]' },
      { id: 's-2', title: 'Mở Project Workbench', detail: 'Click vào project để vào màn hình thiết kế nghiệp vụ.', focusNodeId: 'n-ws', targetSelector: '[data-guide-id="refresh-projects"]' },
    ],
  },
  {
    id: 'business-definition',
    order: 3,
    title: 'Business Definition & Manifest/IR',
    category: 'Thiết kế',
    summary: 'Khai báo Business Definition chuẩn, validate bản nháp và lưu revision.',
    targetTab: 'business-definition',
    scenePreset: 'entity-flow',
    nodes: [
      { id: 'n-manifest', label: 'Manifest JSON', color: '#38bdf8', position: [-2.2, 0, 0], description: 'Nguồn chuẩn cho toàn bộ hệ thống' },
      { id: 'n-ir', label: 'Business IR', color: '#a78bfa', position: [0, 0.8, 0], description: 'Intermediate Representation đã chuẩn hoá' },
      { id: 'n-rev', label: 'Revision', color: '#34d399', position: [2.2, 0, 0], description: 'Phiên bản bất biến đã kiểm tra' },
    ],
    steps: [
      { id: 's-1', title: 'Chỉnh sửa Manifest', detail: 'Cập nhật thông tin nghiệp vụ, giữ nguyên stable ID.', focusNodeId: 'n-manifest', targetSelector: '[data-guide-id="workbench-tabs"]' },
      { id: 's-2', title: 'Validate Draft', detail: 'Kiểm tra hợp lệ trước khi lưu revision.', focusNodeId: 'n-ir', targetSelector: '[data-guide-id="save-revision"]' },
    ],
  },
  {
    id: 'entity-rule-designer',
    order: 4,
    title: 'Entity & Feature Rule Designer',
    category: 'Thiết kế',
    summary: 'Thiết kế Entity, trường dữ liệu và Feature Rule với kiểm tra kiểu chặt chẽ.',
    targetTab: 'entity-designer',
    scenePreset: 'entity-flow',
    nodes: [
      { id: 'n-entity', label: 'Entity', color: '#f472b6', position: [-2, 0.4, 0], description: 'Thực thể & thuộc tính' },
      { id: 'n-rule', label: 'Feature Rule', color: '#fb923c', position: [0, -0.4, 0], description: 'Điều kiện & kiểm tra kiểu operand' },
      { id: 'n-val', label: 'FluentValidation', color: '#34d399', position: [2, 0.4, 0], description: 'Validator C# sinh tự động' },
    ],
    steps: [
      { id: 's-1', title: 'Khai báo Entity & Field', detail: 'Xác định kiểu dữ liệu, khoá chính và quan hệ.', focusNodeId: 'n-entity' },
      { id: 's-2', title: 'Gắn Feature Rule', detail: 'Tạo rule trỏ đúng feature/field và đúng kiểu operand.', focusNodeId: 'n-rule' },
    ],
  },
  {
    id: 'workflow-flow',
    order: 5,
    title: 'Workflow & Execution Flow',
    category: 'Thiết kế',
    summary: 'Tách biệt Entity Lifecycle Workflow và Execution Flow, kiểm tra dependency và xung đột ghi.',
    targetTab: 'workflow-designer',
    scenePreset: 'pipeline-stages',
    nodes: [
      { id: 'n-trigger', label: 'Trigger', color: '#38bdf8', position: [-2.4, 0, 0], description: 'Sự kiện hoặc API kích hoạt' },
      { id: 'n-flow', label: 'Execution Flow', color: '#818cf8', position: [0, 0, 0], description: 'Chuỗi bước xử lý & kiểm tra xung đột' },
      { id: 'n-handler', label: '.NET Handler', color: '#34d399', position: [2.4, 0, 0], description: 'Async handler sinh từ IR' },
    ],
    steps: [
      { id: 's-1', title: 'Thiết kế Flow', detail: 'Khai báo các bước xử lý và dữ liệu đọc/ghi.', focusNodeId: 'n-flow' },
      { id: 's-2', title: 'Kiểm tra xung đột', detail: 'Phát hiện dependency cycle hoặc write conflict trước khi sinh code.', focusNodeId: 'n-handler' },
    ],
  },
  {
    id: 'generation-templates',
    order: 6,
    title: 'Template Catalog & Code Generation',
    category: 'Sinh code',
    summary: 'Chọn template chuẩn trong Catalog và sinh đồng bộ Backend .NET + Frontend React.',
    targetTab: 'generation',
    scenePreset: 'pipeline-stages',
    nodes: [
      { id: 'n-tpl', label: 'Template Catalog', color: '#fbbf24', position: [-2.2, 0, 0], description: 'Template phiên bản hoá' },
      { id: 'n-gen', label: 'BusinessForge.Engine', color: '#818cf8', position: [0, 0, 0], description: 'Compiler .NET 10 sinh code' },
      { id: 'n-out', label: 'Generated App', color: '#34d399', position: [2.2, 0, 0], description: 'Output deterministic' },
    ],
    steps: [
      { id: 's-1', title: 'Chọn Template', detail: 'Duyệt các template hỗ trợ profile kiến trúc.', focusNodeId: 'n-tpl' },
      { id: 's-2', title: 'Chạy Generation', detail: 'Sinh model, API, validator, client và UI đồng bộ.', focusNodeId: 'n-gen' },
    ],
  },
  {
    id: 'testing-review-publish',
    order: 7,
    title: 'Testing, Review & Publish',
    category: 'Vận hành',
    summary: 'Chạy kiểm thử tự động, review diff/kiến trúc và đóng gói phát hành.',
    targetTab: 'review',
    scenePreset: 'pipeline-stages',
    nodes: [
      { id: 'n-test', label: 'Business Tests', color: '#38bdf8', position: [-2.2, 0, 0], description: 'Unit, integration & Playwright' },
      { id: 'n-arch', label: 'Architecture Gate', color: '#f472b6', position: [0, 0, 0], description: 'Kiểm tra ranh giới 5 lớp' },
      { id: 'n-pub', label: 'Publish ZIP', color: '#34d399', position: [2.2, 0, 0], description: 'Đóng gói artifact sạch' },
    ],
    steps: [
      { id: 's-1', title: 'Chạy Test & Architecture Gate', detail: 'Đảm bảo tất cả test và rule kiến trúc đều pass.', focusNodeId: 'n-test' },
      { id: 's-2', title: 'Review & Publish', detail: 'Kiểm tra hash và xuất gói phát hành.', focusNodeId: 'n-pub' },
    ],
  },
];
