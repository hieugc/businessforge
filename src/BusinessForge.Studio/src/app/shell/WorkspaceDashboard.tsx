import { useEffect, useState } from 'react';
import type { Project, Session } from '../../shared/api/session-api';
import { FactoryViewsInventory } from '../../features/factory-views/FactoryViewsInventory';
import { TemplateCatalogPanel } from '../../features/template-catalog/TemplateCatalogPanel';
import { ComponentCatalogPanel } from '../../features/template-catalog/ComponentCatalogPanel';
import { AgentWorkbench } from '../../features/agent-workbench/AgentWorkbench';
import { AgentEvaluationPanel } from '../../features/agent-evaluation/AgentEvaluationPanel';
import { OperationsPanel } from '../../features/operations/OperationsPanel';
import { ProjectWorkbench } from '../../features/business-definition/ProjectWorkbench';
import { UserGuideWorkbench } from '../../features/guide/UserGuideWorkbench';
import { describeRepositoryBinding, loadRepositoryBinding } from '../../features/projects/project-catalog';
import type { RepositoryBinding, Versioned } from '../../shared/contracts/studio-authoring';
import { RepositoryConnectionsView } from '../../features/projects/RepositoryConnectionsView';
import { UsersAdminView } from '../../features/users/UsersAdminView';
import { WorkspacesView } from '../../features/workspaces/WorkspacesView';
import { ReleasesView } from '../../features/generation/ReleasesView';
import { ArchitectureProfilesView } from '../../features/architecture/ArchitectureProfilesView';
import { useProjectCatalog } from '../../features/projects/useProjectCatalog';
import { OnboardingModal } from '../../features/onboarding/OnboardingModal';
import { ProjectCatalogView } from '../../features/projects/ProjectCatalogView';
import { AppShell } from '../../shared/ui/AppShell';
import { ProductJourneyPanel } from './ProductJourneyPanel';
import { readInitialSection, readInitialWorkbenchTab, useDashboardHashSync } from './useDashboardHashSync';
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
type PendingNavigation = ({ section: StudioSection } | { project: Project }) & { returnFocus?: HTMLElement };
const workbenchSections: readonly StudioSection[] = ['workbench', 'entities', 'graph', 'execution-flow', 'generation'];

export interface WorkspaceDashboardProps {
  session: Session;
  onSessionChange?: (next: Session) => void;
  onSignOut: () => void;
  theme: ThemeMode;
  onThemeChange: (theme: ThemeMode) => void;
}

export function WorkspaceDashboard({ session, onSessionChange, onSignOut, theme, onThemeChange }: WorkspaceDashboardProps) {
  const { locale } = usePreferences();
  const { projects, loading, error, reload } = useProjectCatalog(session, onSignOut);
  const [selectedProject, setSelectedProject] = useState<Project | null>(null);
  const [section, setSection] = useState<StudioSection>(() => readInitialSection<StudioSection>('overview'));
  const [workbenchTab, setWorkbenchTab] = useState<WorkbenchTab>(() => readInitialWorkbenchTab<WorkbenchTab>('model'));
  useDashboardHashSync({
    section,
    setSection,
    workbenchTab,
    setWorkbenchTab,
    isWorkbenchSection: workbenchSections.includes(section),
    projects,
    selectedProject,
    setSelectedProject,
  });
  const [guideOpen, setGuideOpen] = useState(false);
  const [wizardState, setWizardState] = useState<{ open: boolean; mode: 'create' | 'edit'; project?: Project }>({
    open: false,
    mode: 'create',
  });
  const [workbenchNavigationRevision, setWorkbenchNavigationRevision] = useState(0);
  const [workbenchDirty, setWorkbenchDirty] = useState(false);
  const [pendingNavigation, setPendingNavigation] = useState<PendingNavigation | null>(null);
  const canCreate = ['admin', 'editor'].includes(session.role.toLowerCase());
  const [activeBinding, setActiveBinding] = useState<Versioned<RepositoryBinding> | null>(null);
  const bindingStatus = describeRepositoryBinding(activeBinding);
  const entityCount = projects.reduce((total, project) => total + (project.entityCount ?? 0), 0);
  const isWorkbenchSection = workbenchSections.includes(section);
  const catalogDenied = error?.code === 'FORBIDDEN' || error?.code === 'NOT_FOUND';
  const projectRevoked = selectedProject !== null &&
    (catalogDenied || (!loading && !error && !projects.some(row => row.id === selectedProject.id)));
  const activeProject = projectRevoked ? null : selectedProject;

  useEffect(() => {
    if (!activeProject) {
      setActiveBinding(null);
      return;
    }
    const controller = new AbortController();
    void loadRepositoryBinding(session, activeProject.id, controller.signal)
      .then(result => setActiveBinding(result))
      .catch(() => setActiveBinding(null));
    return () => controller.abort();
  }, [activeProject, session]);

  useEffect(() => {
    setSelectedProject(null);
    setWorkbenchDirty(false);
    setPendingNavigation(null);
  }, [session.workspaceId, session.userId]);

  useEffect(() => {
    if (!projectRevoked) return;
    setSelectedProject(null);
    setPendingNavigation(null);
    setWorkbenchDirty(false);
    if (isWorkbenchSection) setSection('projects');
  }, [projectRevoked, isWorkbenchSection]);

  useEffect(()=>()=>stopOnboardingTour(),[section,selectedProject?.id]);

  function applyNavigate(next: StudioSection) {
    if (next === 'workbench' || next === 'entities') setWorkbenchTab('model');
    if (next === 'graph' || next === 'execution-flow') setWorkbenchTab('graph');
    if (next === 'generation') setWorkbenchTab('generation');
    if (workbenchSections.includes(next)) {
      setWorkbenchNavigationRevision(value => value + 1);
    }
    if (!workbenchSections.includes(next)) {
      setWorkbenchDirty(false);
    }
    setSection(workbenchSections.includes(next) && !selectedProject ? 'projects' : next);
  }

  function navigate(next: StudioSection, returnFocus?: HTMLElement) {
    if (isWorkbenchSection && workbenchDirty && !workbenchSections.includes(next)) {
      setPendingNavigation({ section: next, returnFocus });
      return;
    }
    applyNavigate(next);
  }

  function applyProject(project: Project) {
    setSelectedProject(project);
    setWorkbenchDirty(false);
    setWorkbenchTab('model');
    setWorkbenchNavigationRevision(value => value + 1);
    setSection('workbench');
  }

  function openProject(project: Project, returnFocus?: HTMLElement) {
    if (isWorkbenchSection && workbenchDirty && selectedProject?.id !== project.id) {
      setPendingNavigation({ project, returnFocus });
      return;
    }
    applyProject(project);
  }

  function selectProject(id: string, returnFocus?: HTMLElement) {
    const project = projects.find(row => row.id === id);
    if (project && selectedProject?.id !== id) openProject(project, returnFocus);
  }

  function confirmNavigation() {
    const intended = pendingNavigation;
    setPendingNavigation(null);
    if (!intended) return;
    if ('project' in intended) {
      const project = projects.find(row => row.id === intended.project.id);
      if (project) applyProject(project);
    } else {
      applyNavigate(intended.section);
    }
  }

  const chooseProjectAction = (
    <Button label="Chọn project" variant="secondary" onActivate={() => setSection('projects')} />
  );

  return (
    <AppShell key={JSON.stringify([session.workspaceId, session.userId])}
      session={session}
      section={section}
      onNavigate={navigate}
      onSignOut={onSignOut}
      theme={theme}
      onThemeChange={onThemeChange}
      onOpenGuide={() => setGuideOpen(true)}
      onStartTour={() => startOnboardingTour(locale)}
      projects={projects}
      project={activeProject ?? undefined}
      onSelectProject={selectProject}
    >
      {section === 'overview' && (
        <>
          <PageHeader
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
          <ProductJourneyPanel
            projectCount={projects.length}
            selectedProjectName={activeProject?.name || activeProject?.id}
            canCreate={canCreate}
            onNavigate={navigate}
            onOpenGuide={() => setGuideOpen(true)}
            onStartTour={() => startOnboardingTour(locale)}
          />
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

      {section === 'workspaces' && (
        <WorkspacesView session={session} onSessionChange={onSessionChange} onSignOut={onSignOut} />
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

      {isWorkbenchSection && activeProject && (
        <ProjectWorkbench
          key={session.workspaceId + ':' + activeProject.id}
          session={session}
          project={activeProject}
          onBack={() => { setWorkbenchDirty(false); setSection('projects'); }}
          onSignOut={onSignOut}
          initialTab={workbenchTab}
          navigationRevision={workbenchNavigationRevision}
          onDirtyChange={setWorkbenchDirty}
        />
      )}

      {isWorkbenchSection && !activeProject && (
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
          <ComponentCatalogPanel />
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

      {section === 'repositories' && (
        <RepositoryConnectionsView
          session={session}
          projectId={activeProject?.id}
          projectName={activeProject?.name}
          onBindingChange={setActiveBinding}
          onSignOut={onSignOut}
        />
      )}

      {section === 'releases' && (
        <ReleasesView
          token={session.token}
          role={session.role}
          projectId={activeProject?.id}
          projectName={activeProject?.name}
          onSignOut={onSignOut}
        />
      )}

      {section === 'users' && session.role === 'Admin' && (
        <UsersAdminView token={session.token} currentUserId={session.userId} onSignOut={onSignOut} />
      )}

      {section === 'architecture-profiles' && (
        <ArchitectureProfilesView
          token={session.token}
          role={session.role}
          projectId={activeProject?.id}
          projectName={activeProject?.name}
          onSignOut={onSignOut}
        />
      )}

      {section === 'agent-workbench' && (
        <AgentWorkbench
          token={session.token}
          projectId={activeProject?.id ?? projects[0]?.id ?? ''}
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
      {pendingNavigation !== null ? (
        <DraftDiscardDialog
          action="leave"
          returnFocus={pendingNavigation.returnFocus}
          onCancel={() => setPendingNavigation(null)}
          onDiscard={confirmNavigation}
        />
      ) : null}
    </AppShell>
  );
}
