import { Button } from '../../shared/ui/Button';
import { EmptyState } from '../../shared/ui/EmptyState';

export function MissingProjectContextView({
  onSelectProjects,
}: {
  onSelectProjects: () => void;
}) {
  return (
    <EmptyState
      illustration="projects"
      title="Chọn project để tiếp tục"
      description="Business Workbench, Entity Designer và Graph/ERD cần một Business Definition thuộc workspace hiện tại."
      action={<Button label="Mở danh sách Projects" onActivate={onSelectProjects} />}
    />
  );
}

export function PermissionDeniedView({
  role,
  onBack,
}: {
  role: string;
  onBack: () => void;
}) {
  return (
    <EmptyState
      illustration="projects"
      title="Không đủ quyền truy cập"
      description={`Vai trò hiện tại (${role}) không có quyền mở màn hình quản trị này.`}
      action={<Button label="Quay lại" onActivate={onBack} />}
    />
  );
}
