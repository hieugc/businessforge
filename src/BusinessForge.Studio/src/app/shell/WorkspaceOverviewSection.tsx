import type { Project } from '../../shared/api/session-api';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import type { StudioSection } from '../../shared/ui/AppShell';
import { Button } from '../../shared/ui/Button';
import { EmptyState } from '../../shared/ui/EmptyState';
import { Icon } from '../../shared/ui/Icon';
import { PageHeader } from '../../shared/ui/PageHeader';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { ProductJourneyPanel } from './ProductJourneyPanel';

export interface WorkspaceOverviewSectionProps {
  projects: readonly Project[];
  activeProject: Project | null;
  entityCount: number;
  role: string;
  loading: boolean;
  errorMessage?: string;
  createdJobId?: string;
  canCreate: boolean;
  onCreateProject: () => void;
  onOpenProject: (project: Project) => void;
  onNavigate: (section: StudioSection) => void;
  onOpenGuide: () => void;
  onStartTour: () => void;
}

export function WorkspaceOverviewSection({
  projects,
  activeProject,
  entityCount,
  role,
  loading,
  errorMessage,
  createdJobId,
  canCreate,
  onCreateProject,
  onOpenProject,
  onNavigate,
  onOpenGuide,
  onStartTour,
}: WorkspaceOverviewSectionProps) {
  const { locale } = usePreferences();
  const isVi = locale === 'vi';
  return (
    <>
      <PageHeader
        title={isVi ? 'Tổng quan' : 'Overview'}
        description={isVi ? 'Quản lý Business Definition, mô hình dữ liệu và quy trình tạo ứng dụng trong workspace.' : 'Manage Business Definitions, data models, and application generation in this workspace.'}
        action={canCreate ? <Button label={isVi ? 'Tạo project mới' : 'New project'} icon="plus" onActivate={onCreateProject} /> : undefined}
      />
      <div className="bf-stats-grid">
        <div className="bf-stat-card">
          <span className="bf-stat-card__icon"><Icon name="folder" size={20} /></span>
          <span className="bf-stat-card__label">{isVi ? 'Dự án trong workspace' : 'Projects in workspace'}</span>
          <strong>{loading ? '—' : projects.length}</strong>
        </div>
        <div className="bf-stat-card">
          <span className="bf-stat-card__icon"><Icon name="layers" size={20} /></span>
          <span className="bf-stat-card__label">{isVi ? 'Thực thể đã khai báo' : 'Declared entities'}</span>
          <strong>{loading ? '—' : entityCount}</strong>
        </div>
        <div className="bf-stat-card">
          <span className="bf-stat-card__icon"><Icon name="shield" size={20} /></span>
          <span className="bf-stat-card__label">{isVi ? 'Vai trò hiện tại' : 'Current role'}</span>
          <strong className="bf-stat-card__role">{role}</strong>
        </div>
        <div className="bf-stat-card" data-tone={errorMessage ? 'danger' : 'success'}>
          <span className="bf-stat-card__icon"><Icon name="check-circle" size={20} /></span>
          <span className="bf-stat-card__label">Control API · PostgreSQL</span>
          <strong>{errorMessage ? (isVi ? 'Lỗi kết nối' : 'Connection error') : loading ? (isVi ? 'Đang tải…' : 'Loading…') : (isVi ? 'Sẵn sàng' : 'Ready')}</strong>
        </div>
      </div>
      <StatusMessage kind="status" message={loading ? 'Đang tải danh sách project…' : ''} />
      <StatusMessage kind="error" message={errorMessage ?? ''} />
      <ProductJourneyPanel
        projectCount={projects.length}
        selectedProjectName={activeProject?.name || activeProject?.id}
        hasRevision={Boolean(activeProject)}
        hasJob={Boolean(createdJobId)}
        canCreate={canCreate}
        onCreateProject={onCreateProject}
        onNavigate={onNavigate}
        onOpenGuide={onOpenGuide}
        onStartTour={onStartTour}
      />
      <div className="bf-overview-grid">
        <Panel heading={isVi ? 'Dự án gần đây' : 'Recent projects'}>
          {projects.length > 0 ? (
            <div className="bf-recent-list">
              {projects.slice(0, 5).map((project) => {
                const count = project.entityCount ?? 0;
                const countText = isVi ? `${count} thực thể` : `${count} ${count === 1 ? 'entity' : 'entities'}`;
                return (
                  <Button
                    unstyled
                    className="bf-recent-item"
                    key={project.id}
                    icon="folder"
                    label={`${project.name || project.id} (${countText})`}
                    onActivate={() => onOpenProject(project)}
                  />
                );
              })}
            </div>
          ) : !loading && !errorMessage ? (
            <EmptyState
              illustration="projects"
              title={isVi ? 'Chưa có dự án' : 'No projects yet'}
              description={isVi ? 'Tạo dự án đầu tiên để bắt đầu định nghĩa nghiệp vụ và thiết kế ứng dụng.' : 'Create your first project to start modeling.'}
              action={canCreate ? <Button label={isVi ? 'Tạo dự án' : 'New project'} icon="plus" onActivate={onCreateProject} /> : undefined}
              compact
            />
          ) : null}
        </Panel>
        <Panel heading={isVi ? 'Thao tác nhanh' : 'Quick actions'}>
          <div className="bf-quick-actions">
            <Button unstyled className="bf-quick-action" icon="plus" label={isVi ? 'Quản lý dự án' : 'Manage Projects'} onActivate={() => onNavigate('projects')} />
            <Button unstyled className="bf-quick-action" icon="briefcase" label={isVi ? 'Mở Canvas thiết kế' : 'Open Design Canvas'} onActivate={() => onNavigate('workbench')} />
            <Button unstyled className="bf-quick-action" icon="play" label={isVi ? 'Sinh ứng dụng' : 'Generation Explorer'} onActivate={() => onNavigate('generation')} />
            <Button unstyled className="bf-quick-action" icon="package" label={isVi ? 'Danh mục mẫu' : 'Template Catalog'} onActivate={() => onNavigate('templates')} />
          </div>
        </Panel>
      </div>
    </>
  );
}
