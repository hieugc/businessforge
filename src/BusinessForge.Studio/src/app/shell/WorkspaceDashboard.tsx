import { useEffect, useState } from 'react';
import type { Project, Session } from '../../shared/api/session-api';
import { ProjectWorkbench, type WorkbenchTab } from '../../features/business-definition/ProjectWorkbench';
import { AgentEvaluationPanel } from '../../features/agent-evaluation/AgentEvaluationPanel';
import { AgentWorkbench } from '../../features/agent-workbench/AgentWorkbench';
import { OperationsPanel } from '../../features/operations/OperationsPanel';
import { describeRepositoryBinding, loadRepositoryBinding } from '../../features/projects/project-catalog';
import type { RepositoryBinding, Versioned } from '../../shared/contracts/studio-authoring';
import { WorkspacesView } from '../../features/workspaces/WorkspacesView';
import { useProjectCatalog } from '../../features/projects/useProjectCatalog';
import { OnboardingModal } from '../../features/onboarding/OnboardingModal';
import { ProjectCatalogView } from '../../features/projects/ProjectCatalogView';
import { AppShell } from '../../shared/ui/AppShell';
import { StudioCommandPalette } from '../../shared/ui/studio-shell/StudioCommandPalette';
import { MissingProjectContextView } from './NavigationStateViews';
import { WorkspaceSecondarySections } from './WorkspaceSecondarySections';
import { readInitialSection, readInitialWorkbenchTab, useDashboardHashSync } from './useDashboardHashSync';
import type { StudioSection } from '../../shared/ui/AppShell';
import { DraftDiscardDialog } from '../../features/business-definition/DraftDiscardDialog';
import { GuideModal } from '../../features/guide/GuideModal';
import { startOnboardingTour, stopOnboardingTour } from '../../features/guide/onboarding-tour';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import { Button } from '../../shared/ui/Button';
import { Icon } from '../../shared/ui/Icon';
import { PageHeader } from '../../shared/ui/PageHeader';
import type { ThemeMode } from '../../shared/ui/theme';

type PendingNavigation = ({ section: StudioSection } | { project: Project }) & { returnFocus?: HTMLElement };
const workbenchSections: readonly StudioSection[] = ['workbench', 'entities', 'graph', 'execution-flow', 'app-designer', 'generation', 'releases'];
const secondaryCanvasSections: readonly StudioSection[] = [
  'spec-factory', 'impl-factory', 'agent-workbench', 'agent-evaluation',
  'architecture-profiles', 'templates', 'component-catalog', 'design-system',
  'operations', 'mcp-host', 'factory',
];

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
  const [section, setSection] = useState<StudioSection>(() => {
    const initial = readInitialSection<StudioSection>('projects');
    return initial === 'overview' ? 'projects' : initial;
  });
  const [workbenchTab, setWorkbenchTab] = useState<WorkbenchTab>(() => readInitialWorkbenchTab<WorkbenchTab>('model'));
  const [canvasPaletteOpen, setCanvasPaletteOpen] = useState(false);
  useDashboardHashSync({
    section,
    setSection,
    workbenchTab,
    setWorkbenchTab,
    isWorkbenchSection: workbenchSections.includes(section),
    projectsLoading: loading,
    projects,
    selectedProject,
    setSelectedProject,
    onHashNavigate: (nextSec, nextTab) => {
      if (isWorkbenchSection && workbenchDirty && !workbenchSections.includes(nextSec)) {
        setPendingNavigation({ section: nextSec });
        return;
      }
      setSection(nextSec);
      if (nextTab) setWorkbenchTab(nextTab);
    },
  });
  const [guideOpen, setGuideOpen] = useState(false);
  const [wizardState, setWizardState] = useState<{ open: boolean; mode: 'create' | 'edit'; project?: Project }>({
    open: false,
    mode: 'create',
  });
  const [createdJobId, setCreatedJobId] = useState<string | undefined>(undefined);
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
    const needsBinding = section === 'projects' || section === 'repositories' || section === 'releases';
    if (!activeProject || !needsBinding) {
      if (!activeProject) setActiveBinding(null);
      return;
    }
    const controller = new AbortController();
    void loadRepositoryBinding(session, activeProject.id, controller.signal)
      .then(result => setActiveBinding(result))
      .catch(() => setActiveBinding(null));
    return () => controller.abort();
  }, [activeProject, section, session]);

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
    const normalized = next === 'overview' ? 'projects' : next;
    if (normalized === 'workbench' || normalized === 'entities') setWorkbenchTab('model');
    if (normalized === 'app-designer') setWorkbenchTab('app-designer');
    if (normalized === 'graph' || normalized === 'execution-flow') setWorkbenchTab('graph');
    if (normalized === 'generation') setWorkbenchTab('generation');
    if (normalized === 'releases') setWorkbenchTab('releases');
    if (workbenchSections.includes(normalized)) {
      setWorkbenchNavigationRevision(value => value + 1);
    }
    if (!workbenchSections.includes(normalized)) {
      setWorkbenchDirty(false);
    }
    setSection(workbenchSections.includes(normalized) && !selectedProject ? 'projects' : normalized);
  }

  function navigate(next: StudioSection, returnFocus?: HTMLElement) {
    if (isWorkbenchSection && workbenchDirty && !workbenchSections.includes(next)) {
      setPendingNavigation({ section: next, returnFocus });
      return;
    }
    applyNavigate(next);
  }

  function applyProject(project: Project) {
    try {
      window.localStorage.setItem('bf.studio.lastProjectId', project.id);
    } catch {
      // Optional storage
    }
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

  const isCanvasSecondary = activeProject !== null && secondaryCanvasSections.includes(section);
  const inProjectCanvas = activeProject !== null && (isWorkbenchSection || isCanvasSecondary);

  const secondaryPanelContent = (
    <>
      <WorkspaceSecondarySections
        section={section}
        session={session}
        activeProject={activeProject}
        onBindingChange={setActiveBinding}
        onBackToOverview={() => setSection('projects')}
        onSignOut={onSignOut}
      />
      {(section === 'agent-workbench' || section === 'spec-factory' || section === 'impl-factory') && (
        <AgentWorkbench
          key={section}
          token={session.token}
          projectId={activeProject?.id ?? ''}
          role={session.role}
          initialTab={section === 'impl-factory' ? 'impl-factory' : section === 'agent-workbench' ? 'agents' : 'spec-factory'}
          onSignOut={onSignOut}
        />
      )}
      {section === 'agent-evaluation' && (
        <AgentEvaluationPanel token={session.token} role={session.role} onSignOut={onSignOut} />
      )}
      {section === 'operations' && (
        <OperationsPanel token={session.token} role={session.role} onSignOut={onSignOut} />
      )}
    </>
  );

  const sharedModals = (
    <>
      {canCreate && (
        <OnboardingModal
          open={wizardState.open}
          token={session.token}
          mode={wizardState.mode}
          initialProject={wizardState.project}
          onClose={() => setWizardState(s => ({ ...s, open: false }))}
          onCreated={async (signal, created) => {
            await reload(signal);
            if (created?.project) {
              setSelectedProject(created.project);
              setCreatedJobId(created.enqueuedJobId);
              setWorkbenchTab('model');
              setSection('workbench');
            }
          }}
          onOpenStudio={openProject}
          onOpenTemplates={() => setSection('templates')}
          onSignOut={onSignOut}
        />
      )}
      <GuideModal open={guideOpen} contextTab={section} onClose={() => setGuideOpen(false)} />
      {pendingNavigation !== null ? (
        <DraftDiscardDialog
          action="leave"
          returnFocus={pendingNavigation.returnFocus}
          onCancel={() => setPendingNavigation(null)}
          onDiscard={confirmNavigation}
        />
      ) : null}
    </>
  );

  if (inProjectCanvas && activeProject) {
    return (
      <>
        <ProjectWorkbench
          key={session.workspaceId + ':' + activeProject.id}
          session={session}
          project={activeProject}
          onBack={() => { setWorkbenchDirty(false); setSection('projects'); }}
          onSignOut={onSignOut}
          initialTab={workbenchTab}
          navigationRevision={workbenchNavigationRevision}
          initialGraphView={section === 'execution-flow' ? 'flow' : 'erd'}
          initialJobId={createdJobId}
          activeSecondarySection={isCanvasSecondary ? section : null}
          secondaryContent={isCanvasSecondary ? secondaryPanelContent : undefined}
          onOpenSecondary={(next) => navigate(next)}
          onOpenPalette={() => setCanvasPaletteOpen(true)}
          onTabChange={(next) => {
            setWorkbenchTab(next);
            if (isCanvasSecondary) setSection('workbench');
          }}
          onDirtyChange={setWorkbenchDirty}
        />
        <StudioCommandPalette
          open={canvasPaletteOpen}
          destinations={[
            { id: 'projects', label: locale === 'vi' ? 'Dự án' : 'Projects', icon: 'folder' },
            { id: 'workbench', label: 'ERD', icon: 'database' },
            { id: 'execution-flow', label: 'Flow', icon: 'workflow' },
            { id: 'app-designer', label: 'App UI', icon: 'layers' },
            { id: 'generation', label: 'Build & Release', icon: 'play' },
            { id: 'spec-factory', label: 'Spec Factory', icon: 'book-open' },
            { id: 'operations', label: 'Operations', icon: 'shield' },
            { id: 'mcp-host', label: 'MCP Host', icon: 'network' },
          ]}
          favorites={[]}
          recent={[]}
          locale={locale}
          onClose={() => setCanvasPaletteOpen(false)}
          onNavigate={(next) => {
            setCanvasPaletteOpen(false);
            navigate(next);
          }}
        />
        {sharedModals}
      </>
    );
  }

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
      dirty={workbenchDirty}
      lastJobId={createdJobId}
      onSelectProject={selectProject}
    >
      {section === 'workspaces' && (
        <WorkspacesView session={session} onSessionChange={onSessionChange} onSignOut={onSignOut} />
      )}

      {(section === 'projects' || section === 'overview') && (
        <>
          <PageHeader
            eyebrow="WORKSPACE"
            title="Projects"
            description={locale === 'vi' ? 'Chọn một project để mở Canvas thiết kế & triển khai.' : 'Select a project to open the design & build Canvas.'}
            action={canCreate ? <Button label={locale === 'vi' ? 'Tạo project' : 'New project'} icon="plus" onActivate={() => setWizardState({ open: true, mode: 'create' })} /> : undefined}
          />
          <div className="bf-stats-grid">
            <div className="bf-stat-card">
              <span className="bf-stat-card__icon"><Icon name="folder" size={20} /></span>
              <span className="bf-stat-card__label">{locale === 'vi' ? 'Dự án trong workspace' : 'Projects in workspace'}</span>
              <strong>{loading ? '—' : projects.length}</strong>
            </div>
            <div className="bf-stat-card">
              <span className="bf-stat-card__icon"><Icon name="layers" size={20} /></span>
              <span className="bf-stat-card__label">{locale === 'vi' ? 'Thực thể đã khai báo' : 'Declared entities'}</span>
              <strong>{loading ? '—' : entityCount}</strong>
            </div>
            <div className="bf-stat-card">
              <span className="bf-stat-card__icon"><Icon name="shield" size={20} /></span>
              <span className="bf-stat-card__label">{locale === 'vi' ? 'Vai trò hiện tại' : 'Current role'}</span>
              <strong className="bf-stat-card__role">{session.role}</strong>
            </div>
            <div className="bf-stat-card" data-tone={error ? 'danger' : 'success'}>
              <span className="bf-stat-card__icon"><Icon name="check-circle" size={20} /></span>
              <span className="bf-stat-card__label">Control API · PostgreSQL</span>
              <strong>{error ? (locale === 'vi' ? 'Lỗi kết nối' : 'Connection error') : loading ? (locale === 'vi' ? 'Đang tải…' : 'Loading…') : (locale === 'vi' ? 'Sẵn sàng' : 'Ready')}</strong>
            </div>
          </div>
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
        </>
      )}

      {isWorkbenchSection && !activeProject && (
        <MissingProjectContextView onSelectProjects={() => setSection('projects')} />
      )}

      {secondaryPanelContent}
      {sharedModals}
    </AppShell>
  );
}
