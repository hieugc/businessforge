import { useEffect, useRef, useState } from 'react';
import type { Project, Session } from '../../shared/api/session-api';
import { GenerationExplorer } from '../../features/generation/GenerationExplorer';
import { FactoryViewsInventory } from '../../features/factory-views/FactoryViewsInventory';
import { TemplateCatalogPanel } from '../../features/template-catalog/TemplateCatalogPanel';
import { ProjectWorkbench } from '../../features/business-definition/ProjectWorkbench';
import { UserGuideWorkbench } from '../../features/guide/UserGuideWorkbench';
import { describeRepositoryBinding } from '../../features/projects/project-catalog';
import { useProjectCatalog } from '../../features/projects/useProjectCatalog';
import { ProjectCreateForm } from '../../features/projects/ProjectCreateForm';
import { OnboardingWizard } from '../../features/onboarding/OnboardingWizard';
import { ProjectCatalogView } from '../../features/projects/ProjectCatalogView';
import { AppShell } from '../../shared/ui/AppShell';
import type { StudioSection } from '../../shared/ui/AppShell';
import { Button } from '../../shared/ui/Button';
import { EmptyState } from '../../shared/ui/EmptyState';
import { Icon } from '../../shared/ui/Icon';
import { PageHeader } from '../../shared/ui/PageHeader';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import type { ThemeMode } from '../../shared/ui/theme';

type WorkbenchTab = 'model' | 'json' | 'features' | 'graph' | 'testing';

export interface WorkspaceDashboardProps {
  session: Session;
  onSignOut: () => void;
  theme: ThemeMode;
  onThemeChange: (theme: ThemeMode) => void;
}

export function WorkspaceDashboard({ session, onSignOut, theme, onThemeChange }: WorkspaceDashboardProps) {
  const { projects, loading, error, reload } = useProjectCatalog(session, onSignOut);
  const [selectedProject, setSelectedProject] = useState<Project | null>(null);
  const [section, setSection] = useState<StudioSection>('overview');
  const [workbenchTab, setWorkbenchTab] = useState<WorkbenchTab>('model');
  const [workbenchNavigationRevision, setWorkbenchNavigationRevision] = useState(0);
  const slugInputRef = useRef<HTMLInputElement | null>(null);
  const canCreate = ['admin', 'editor'].includes(session.role.toLowerCase());
  const bindingStatus = describeRepositoryBinding(null);
  const entityCount = projects.reduce((total, project) => total + (project.entityCount ?? 0), 0);
  const isWorkbenchSection = section === 'workbench' || section === 'entities' || section === 'graph';

  useEffect(() => {
    setSelectedProject(null);
  }, [session.workspaceId]);

  function navigate(next: StudioSection) {
    if (next === 'workbench' || next === 'entities') setWorkbenchTab('model');
    if (next === 'graph') setWorkbenchTab('graph');
    if (next === 'workbench' || next === 'entities' || next === 'graph') {
      setWorkbenchNavigationRevision(value => value + 1);
    }
    setSection(next);
  }

  function openProject(project: Project) {
    setSelectedProject(project);
    setWorkbenchTab('model');
    setWorkbenchNavigationRevision(value => value + 1);
    setSection('workbench');
  }

  const chooseProjectAction = (
    <Button label="Chọn project" variant="secondary" onActivate={() => setSection('projects')} />
  );

  return (
    <AppShell
      session={session}
      section={section}
      onNavigate={navigate}
      onSignOut={onSignOut}
      theme={theme}
      onThemeChange={onThemeChange}
    >
      {section === 'overview' && (
        <>
          <PageHeader
            eyebrow="WORKSPACE OVERVIEW"
            title="Tổng quan"
            description="Quản lý Business Definition, mô hình dữ liệu và quy trình tạo ứng dụng trong workspace."
            action={canCreate ? <Button label="Tạo project mới" icon="plus" onActivate={() => setSection('projects')} /> : undefined}
          />
          <div className="bf-stats-grid">
            <div className="bf-stat-card">
              <span className="bf-stat-card__icon"><Icon name="folder" size={20} /></span>
              <span className="bf-stat-card__label">Projects trong workspace</span>
              <strong>{loading ? '—' : projects.length}</strong>
            </div>
            <div className="bf-stat-card">
              <span className="bf-stat-card__icon"><Icon name="layers" size={20} /></span>
              <span className="bf-stat-card__label">Entities đã khai báo</span>
              <strong>{loading ? '—' : entityCount}</strong>
            </div>
            <div className="bf-stat-card">
              <span className="bf-stat-card__icon"><Icon name="shield" size={20} /></span>
              <span className="bf-stat-card__label">Vai trò hiện tại</span>
              <strong className="bf-stat-card__role">{session.role}</strong>
            </div>
          </div>
          <StatusMessage kind="status" message={loading ? 'Đang tải danh sách project…' : ''} />
          <StatusMessage kind="error" message={error?.message ?? ''} />
          <div className="bf-overview-grid">
            <Panel heading="Projects gần đây">
              {projects.length > 0 ? (
                <div className="bf-recent-list">
                  {projects.slice(0, 5).map(project => (
                    <button type="button" className="bf-recent-item" key={project.id} onClick={() => openProject(project)}>
                      <span className="bf-recent-item__identity">
                        <span className="bf-recent-item__icon"><Icon name="folder" size={18} /></span>
                        <span className="bf-recent-item__copy">
                          <strong>{project.name || project.id}</strong>
                          <small>{project.description || 'Business Definition project'}</small>
                        </span>
                      </span>
                      <span className="bf-recent-item__count">{project.entityCount ?? 0} entities</span>
                    </button>
                  ))}
                </div>
              ) : !loading && !error ? (
                <EmptyState
                  illustration="projects"
                  title="Chưa có project"
                  description="Tạo project đầu tiên để bắt đầu định nghĩa nghiệp vụ và thiết kế ứng dụng."
                  action={canCreate ? <Button label="Tạo project" icon="plus" onActivate={() => setSection('projects')} /> : undefined}
                  compact
                />
              ) : null}
            </Panel>
            <Panel heading="Thao tác nhanh">
              <div className="bf-quick-actions">
                <button type="button" className="bf-quick-action" onClick={() => setSection('projects')}>
                  <span className="bf-quick-action__label"><Icon name="plus" />Quản lý Projects</span>
                  <Icon name="chevron-right" size={17} />
                </button>
                <button type="button" className="bf-quick-action" onClick={() => navigate('workbench')}>
                  <span className="bf-quick-action__label"><Icon name="briefcase" />Mở Business Workbench</span>
                  <Icon name="chevron-right" size={17} />
                </button>
                <button type="button" className="bf-quick-action" onClick={() => navigate('generation')}>
                  <span className="bf-quick-action__label"><Icon name="play" />Generation Explorer</span>
                  <Icon name="chevron-right" size={17} />
                </button>
                <button type="button" className="bf-quick-action" onClick={() => navigate('templates')}>
                  <span className="bf-quick-action__label"><Icon name="package" />Template Catalog</span>
                  <Icon name="chevron-right" size={17} />
                </button>
              </div>
            </Panel>
          </div>
        </>
      )}

      {section === 'projects' && (
        <>
          <PageHeader
            eyebrow="WORKSPACE"
            title="Projects"
            description="Danh sách project thuộc workspace hiện tại. Quyền tạo project phụ thuộc vai trò được cấp."
            action={canCreate ? <Button label="Tạo project" icon="plus" onActivate={() => slugInputRef.current?.focus()} /> : undefined}
          />
          <ProjectCatalogView
            projects={projects}
            loading={loading}
            error={error?.message}
            bindingLabel={bindingStatus.configured ? bindingStatus.binding.value.remoteUrl : bindingStatus.message}
            onRetry={() => void reload()}
            onOpen={openProject}
            onCreate={canCreate ? () => slugInputRef.current?.focus() : undefined}
          />
          {canCreate && (
            <>
              <OnboardingWizard
                token={session.token}
                onCreated={signal => reload(signal)}
                onSignOut={onSignOut}
              />
              <ProjectCreateForm
                token={session.token}
                workspaceId={session.workspaceId}
                slugInputRef={slugInputRef}
                onCreated={signal => reload(signal)}
                onSignOut={onSignOut}
              />
            </>
          )}
        </>
      )}

      {isWorkbenchSection && selectedProject && (
        <ProjectWorkbench
          session={session}
          project={selectedProject}
          onBack={() => setSection('projects')}
          onSignOut={onSignOut}
          initialTab={workbenchTab}
          navigationRevision={workbenchNavigationRevision}
        />
      )}

      {isWorkbenchSection && !selectedProject && (
        <EmptyState
          illustration="projects"
          title="Chọn project để tiếp tục"
          description="Business Workbench, Entity Designer và Graph/ERD cần một Business Definition thuộc workspace hiện tại."
          action={chooseProjectAction}
        />
      )}

      {section === 'generation' && (
        <>
          <PageHeader
            eyebrow="APPLICATION FACTORY"
            title="Generation Explorer"
            description="Theo dõi generation job và kiểm tra artifact trong đúng workspace hiện tại."
          />
          <GenerationExplorer session={session} onSignOut={onSignOut} />
        </>
      )}

      {section === 'templates' && (
        <>
          <PageHeader
            eyebrow="REUSABLE BUILDING BLOCKS"
            title="Template Catalog"
            description="Tra cứu template được bật cho workspace. Trạng thái rỗng chỉ hiển thị sau khi API tải thành công."
          />
          <TemplateCatalogPanel token={session.token} />
        </>
      )}

      {section === 'factory' && (
        <>
          <PageHeader
            eyebrow="READ-ONLY INVENTORY"
            title="Factory model / view inventory"
            description="Danh mục descriptor hiện có; các mục inventory không đồng nghĩa với route runtime đã được triển khai."
          />
          <FactoryViewsInventory defaultOpen />
        </>
      )}

      {section === 'guide' && <UserGuideWorkbench onBack={() => setSection('overview')} />}
    </AppShell>
  );
}
