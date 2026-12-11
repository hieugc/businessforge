import { useEffect, useState } from 'react';
import type { Project, Session } from '../../shared/api/session-api';
import { FactoryViewsInventory } from '../../features/factory-views/FactoryViewsInventory';
import { TemplateCatalogPanel } from '../../features/template-catalog/TemplateCatalogPanel';
import { AgentWorkbench } from '../../features/agent-workbench/AgentWorkbench';
import { AgentEvaluationPanel } from '../../features/agent-evaluation/AgentEvaluationPanel';
import { OperationsPanel } from '../../features/operations/OperationsPanel';
import { ProjectWorkbench } from '../../features/business-definition/ProjectWorkbench';
import { UserGuideWorkbench } from '../../features/guide/UserGuideWorkbench';
import { describeRepositoryBinding } from '../../features/projects/project-catalog';
import { useProjectCatalog } from '../../features/projects/useProjectCatalog';
import { OnboardingModal } from '../../features/onboarding/OnboardingModal';
import { ProjectCatalogView } from '../../features/projects/ProjectCatalogView';
import { AppShell } from '../../shared/ui/AppShell';
import type { StudioSection } from '../../shared/ui/AppShell';
import { DraftDiscardDialog } from '../../features/business-definition/DraftDiscardDialog';
import { GuideModal } from '../../features/guide/GuideModal';
import { startOnboardingTour, stopOnboardingTour } from '../../features/guide/onboarding-tour';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import { Button } from '../../shared/ui/Button';
import { EmptyState } from '../../shared/ui/EmptyState';
import { Icon } from '../../shared/ui/Icon';
import { PageHeader } from '../../shared/ui/PageHeader';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import type { ThemeMode } from '../../shared/ui/theme';

type WorkbenchTab = 'model' | 'json' | 'features' | 'graph' | 'testing' | 'generation';

export interface WorkspaceDashboardProps {
  session: Session;
  onSignOut: () => void;
  theme: ThemeMode;
  onThemeChange: (theme: ThemeMode) => void;
}

export function WorkspaceDashboard({ session, onSignOut, theme, onThemeChange }: WorkspaceDashboardProps) {
  const { locale } = usePreferences();
  const { projects, loading, error, reload } = useProjectCatalog(session, onSignOut);
  const [selectedProject, setSelectedProject] = useState<Project | null>(null);
  const [section, setSection] = useState<StudioSection>('overview');
  const [guideOpen, setGuideOpen] = useState(false);
  const [wizardState, setWizardState] = useState<{ open: boolean; mode: 'create' | 'edit'; project?: Project }>({
    open: false,
    mode: 'create',
  });
  const [workbenchTab, setWorkbenchTab] = useState<WorkbenchTab>('model');
  const [workbenchNavigationRevision, setWorkbenchNavigationRevision] = useState(0);
  const [workbenchDirty, setWorkbenchDirty] = useState(false);
  const [pendingNavSection, setPendingNavSection] = useState<StudioSection | null>(null);
  const canCreate = ['admin', 'editor'].includes(session.role.toLowerCase());
  const bindingStatus = describeRepositoryBinding(null);
  const entityCount = projects.reduce((total, project) => total + (project.entityCount ?? 0), 0);
  const isWorkbenchSection = ['workbench','entities','graph','generation'].includes(section);

  useEffect(() => {
    setSelectedProject(null);
    setWorkbenchDirty(false);
  }, [session.workspaceId]);

  useEffect(()=>()=>stopOnboardingTour(),[section,selectedProject?.id]);

  function applyNavigate(next: StudioSection) {
    if (next === 'workbench' || next === 'entities') setWorkbenchTab('model');
    if (next === 'graph') setWorkbenchTab('graph');
    if (next === 'generation') setWorkbenchTab('generation');
    if (next === 'workbench' || next === 'entities' || next === 'graph' || next === 'generation') {
      setWorkbenchNavigationRevision(value => value + 1);
    }
    if (!['workbench', 'entities', 'graph', 'generation'].includes(next)) {
      setWorkbenchDirty(false);
    }
    setSection(['workbench','entities','graph','generation'].includes(next) && !selectedProject ? 'projects' : next);
  }

  function navigate(next: StudioSection) {
    if (isWorkbenchSection && selectedProject && workbenchDirty && !['workbench','entities','graph','generation'].includes(next)) {
      setPendingNavSection(next);
      return;
    }
    applyNavigate(next);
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
      onOpenGuide={() => setGuideOpen(true)}
      onStartTour={() => startOnboardingTour(locale)}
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
            action={canCreate ? <Button label="Tạo project" icon="plus" onActivate={() => setWizardState({ open: true, mode: 'create' })} /> : undefined}
          />
          <div data-tour="project-catalog"><ProjectCatalogView
            projects={projects}
            loading={loading}
            error={error?.message}
            bindingLabel={bindingStatus.configured ? bindingStatus.binding.value.remoteUrl : bindingStatus.message}
            onRetry={() => void reload()}
            onOpen={openProject}
            onEdit={canCreate ? project => setWizardState({ open: true, mode: 'edit', project }) : undefined}
            onCreate={canCreate ? () => setWizardState({ open: true, mode: 'create' }) : undefined}
          /></div>
          {canCreate && (
            <OnboardingModal
              open={wizardState.open}
              token={session.token}
              mode={wizardState.mode}
              initialProject={wizardState.project}
              onClose={() => setWizardState(s => ({ ...s, open: false }))}
              onCreated={signal => reload(signal)}
              onOpenStudio={openProject}
              onSignOut={onSignOut}
            />
          )}
        </>
      )}

      {isWorkbenchSection && selectedProject && (
        <ProjectWorkbench
          key={session.workspaceId + ':' + selectedProject.id}
          session={session}
          project={selectedProject}
          onBack={() => { setWorkbenchDirty(false); setSection('projects'); }}
          onSignOut={onSignOut}
          initialTab={workbenchTab}
          navigationRevision={workbenchNavigationRevision}
          onDirtyChange={setWorkbenchDirty}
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

      {section === 'templates' && (
        <>
          <PageHeader
            eyebrow="REUSABLE BUILDING BLOCKS"
            title="Template Catalog"
            description="Tra cứu template được bật cho workspace. Trạng thái rỗng chỉ hiển thị sau khi API tải thành công."
          />
          <div data-tour="template-catalog"><TemplateCatalogPanel token={session.token} /></div>
        </>
      )}

      {section === 'factory' && (
        <>
          <PageHeader
            eyebrow="READ-ONLY INVENTORY"
            title="Factory model / view inventory"
            description="Danh mục descriptor hiện có; các mục inventory không đồng nghĩa với route runtime đã được triển khai."
          />
          <div data-tour="factory-inventory"><FactoryViewsInventory defaultOpen /></div>
        </>
      )}

      {section === 'agent-workbench' && (
        <AgentWorkbench
          token={session.token}
          projectId={selectedProject?.id ?? projects[0]?.id ?? ''}
          role={session.role}
          onSignOut={onSignOut}
        />
      )}

      {section === 'agent-evaluation' && (
        <AgentEvaluationPanel token={session.token} role={session.role} onSignOut={onSignOut} />
      )}

      {section === 'operations' && (
        <OperationsPanel token={session.token} role={session.role} onSignOut={onSignOut} />
      )}

      {section === 'guide' && <div data-tour="feature-guide"><UserGuideWorkbench onBack={() => setSection('overview')} /></div>}
      <GuideModal open={guideOpen} contextTab={section} onClose={() => setGuideOpen(false)} />
      {pendingNavSection !== null ? (
        <DraftDiscardDialog
          action="back"
          onCancel={() => setPendingNavSection(null)}
          onDiscard={() => {
            const target = pendingNavSection;
            setPendingNavSection(null);
            applyNavigate(target);
          }}
        />
      ) : null}
    </AppShell>
  );
}
