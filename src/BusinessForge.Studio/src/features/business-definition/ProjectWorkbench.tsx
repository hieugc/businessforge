import { type ReactNode, useEffect, useId, useMemo, useState } from 'react';
import type { Project, Session } from '../../shared/api/session-api';
import { Button } from '../../shared/ui/Button';
import { Modal } from '../../shared/ui/Modal';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { Tabs } from '../../shared/ui/Tabs';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import { ProjectCanvasTopbar } from '../../shared/ui/studio-shell/ProjectCanvasTopbar';
import type { StudioSection } from '../../shared/ui/studio-shell/StudioNavigation';
import '../../shared/ui/studio-shell/canvas-workspace.css';
import { EntityDesigner } from '../entity-designer/EntityDesigner';
import { AppDesignerHubView } from '../generation/AppDesignerHubView';
import { GenerationExplorer } from '../generation/GenerationExplorer';
import { ReleasesView } from '../generation/ReleasesView';
import type { FlowDraftState } from '../graph/flow-canvas';
import { readStudioFlow, replaceStudioFlow } from '../graph/flow-revision';
import { projectManifestToGraph } from '../graph/manifest-to-graph';
import { ApiValidationDesigner } from './ApiValidationDesigner';
import { DraftDiscardDialog } from './DraftDiscardDialog';
import { FlowsAndLifecycleView, type FlowsSubTab } from './FlowsAndLifecycleView';
import { RevisionComparison } from './RevisionComparison';
import { RulesAndPermissionsView, type RulesSubTab } from './RulesAndPermissionsView';
import { useProjectDraft } from './useProjectDraft';
import { VerifyAndReviewView, type VerifySubTab } from './VerifyAndReviewView';
import {
  modeToDefaultTab,
  resolveWorkbenchTab,
  tabToMode,
  type ActiveWorkbenchTab,
  type WorkbenchTab,
} from './workbench-navigation';

export type { WorkbenchTab };

export interface ProjectWorkbenchProps {
  session: Session;
  project: Project;
  onBack: () => void;
  onSignOut: () => void;
  initialTab?: WorkbenchTab;
  navigationRevision?: number;
  initialGraphView?: 'business' | 'erd' | 'sequence' | 'flow';
  initialJobId?: string;
  activeSecondarySection?: StudioSection | null;
  secondaryContent?: ReactNode;
  onOpenSecondary?: (section: StudioSection) => void;
  onOpenPalette?: () => void;
  onTabChange?: (tab: WorkbenchTab) => void;
  onDirtyChange?: (dirty: boolean) => void;
}

export function ProjectWorkbench({
  session, project, onBack, onSignOut, initialTab = 'model', navigationRevision = 0,
  initialGraphView = 'flow', initialJobId, activeSecondarySection = null, secondaryContent,
  onOpenSecondary, onOpenPalette, onTabChange, onDirtyChange,
}: ProjectWorkbenchProps) {
  const { locale } = usePreferences();
  const tabsId = useId();
  const [flowPreview, setFlowPreview] = useState<{ draft: FlowDraftState; projectId: string; revisionId: string | null } | null>(null);
  const [pendingDiscard, setPendingDiscard] = useState<'back' | 'reload' | null>(null);
  const [jsonOpen, setJsonOpen] = useState(() => initialTab === 'json');
  const [tab, setTab] = useState<ActiveWorkbenchTab>(() => (initialTab === 'json' ? 'model' : initialTab));

  useEffect(() => {
    if (initialTab === 'json') {
      setJsonOpen(true);
      return;
    }
    setTab(initialTab);
  }, [initialTab, navigationRevision]);

  function selectTab(next: ActiveWorkbenchTab) {
    setTab(next);
    onTabChange?.(next);
  }

  const {
    manifest, draft, loading, busy, error, notice, parsed, baseDraft, isDirty, parseError, canEdit, renaming, setRenaming, job,
    conflict, canUndo, canRedo, recordDraft, moveHistory, editModel, save, generate, reload,
  } = useProjectDraft(session, project, onSignOut);

  const revisionFlow = useMemo(() => readStudioFlow(parsed?.businessFlows), [parsed?.businessFlows]);
  const preview = flowPreview?.projectId === project.id && flowPreview.revisionId === manifest?.revisionId ? flowPreview.draft : null;
  useEffect(() => { onDirtyChange?.(isDirty); }, [isDirty, onDirtyChange]);

  const declaredGraph = useMemo(() => manifest && parsed ? projectManifestToGraph(parsed, {
    projectId: project.id, repositoryId: project.id, commitSha: manifest.revisionId ?? 'draft', manifestSha256: manifest.digest,
  }) : null, [manifest, parsed, project.id]);

  const { activeTab } = resolveWorkbenchTab(tab, canEdit);
  const activeMode = tabToMode(activeTab);

  function runNavigation(action: 'back' | 'reload') {
    if (action === 'back') onBack();
    else { setFlowPreview(null); void reload(); }
  }

  function applyFlow(next: FlowDraftState) {
    if (!parsed || !canEdit || busy) return false;
    const businessFlows = replaceStudioFlow(parsed.businessFlows, next);
    if (!businessFlows) return false;
    if (businessFlows !== parsed.businessFlows) recordDraft(JSON.stringify({ ...parsed, businessFlows }, null, 2));
    setFlowPreview(null);
    return true;
  }

  function requestNavigation(action: 'back' | 'reload') {
    if (busy || loading) return;
    if (isDirty) setPendingDiscard(action);
    else runNavigation(action);
  }

  return (
    <div className="bf-canvas-shell">
      <ProjectCanvasTopbar
        projectName={project.name || project.id}
        revisionId={manifest?.revisionId}
        isDirty={isDirty}
        canEdit={canEdit}
        busy={busy}
        loading={loading}
        canUndo={canUndo}
        canRedo={canRedo}
        hasParseError={Boolean(parseError)}
        locale={locale}
        activeMode={activeMode}
        activeSecondarySection={activeSecondarySection}
        jsonOpen={jsonOpen}
        onBack={() => requestNavigation('back')}
        onModeChange={(mode) => selectTab(modeToDefaultTab(mode, canEdit))}
        onOpenJson={() => setJsonOpen((prev) => !prev)}
        onUndo={() => moveHistory(true)}
        onRedo={() => moveHistory(false)}
        onReload={() => requestNavigation('reload')}
        onSave={() => void save()}
        onOpenPalette={() => onOpenPalette?.()}
        onOpenSecondary={(next) => onOpenSecondary?.(next)}
      />

      <main className="bf-canvas-stage" id="studio-content" tabIndex={-1}>
        {(loading || error || notice || conflict) && (
          <div className="bf-canvas-status-strip">
            <StatusMessage kind="status" message={loading ? 'Đang tải Business Definition…' : ''} />
            <StatusMessage kind="error" message={error} />
            <StatusMessage kind="success" message={notice} />
            {conflict && <RevisionComparison draft={draft} {...conflict} />}
          </div>
        )}

        {activeSecondarySection && secondaryContent ? (
          <div className="bf-canvas-board-wrap">
            <div className="bf-canvas-board">{secondaryContent}</div>
          </div>
        ) : manifest ? (
          <>
            {activeMode === 'data' && (
              <EntityDesigner
                model={parsed}
                visible
                canEdit={canEdit}
                busy={busy}
                renaming={renaming}
                setRenaming={setRenaming}
                onEdit={editModel}
                onApplyDraft={recordDraft}
              />
            )}

            {activeMode === 'rules' && parsed && (
              <RulesAndPermissionsView
                model={parsed}
                activeTab={activeTab as RulesSubTab}
                canEdit={canEdit}
                busy={busy}
                revisionLabel={manifest.revisionId ?? 'Uncommitted'}
                digest={manifest.digest}
                onSelectTab={selectTab}
                onApplyDraft={recordDraft}
              />
            )}

            {activeMode === 'flows' && (
              <FlowsAndLifecycleView
                activeTab={activeTab as FlowsSubTab}
                model={parsed as Record<string, unknown> | null}
                graph={declaredGraph}
                flowDraft={preview ?? revisionFlow.draft}
                flowRevisionBlocked={!revisionFlow.editable}
                initialGraphView={initialGraphView}
                navigationRevision={navigationRevision}
                canEdit={canEdit}
                busy={busy}
                flowAccess={canEdit && !busy ? { projectId: project.id, bearer: session.token } : undefined}
                onSelectTab={selectTab}
                onApplyDraft={recordDraft}
                onApplyFlow={applyFlow}
                onPreviewFlow={(next) => setFlowPreview({ draft: next, projectId: project.id, revisionId: manifest.revisionId })}
              />
            )}

            {activeMode === 'ui-api' && (
              activeTab === 'api' && parsed ? (
                <div className="bf-canvas-board-wrap">
                  <div className="bf-canvas-board">
                    <div className="bf-canvas-subnav">
                      <Tabs
                        label="App UI & API"
                        idBase={tabsId + '-ui-api'}
                        activeId="api"
                        items={[
                          { id: 'app-designer', label: 'App UI' },
                          { id: 'api', label: 'API Contracts' },
                        ]}
                        onChange={selectTab}
                      />
                    </div>
                    <ApiValidationDesigner session={session} manifest={manifest} draftModel={parsed} canEdit={canEdit} onCommit={save} />
                  </div>
                </div>
              ) : (
                <div className="bf-app-ui-edge">
                  <div className="bf-app-ui-edge__subnav">
                    <Tabs
                      label="App UI & API"
                      idBase={tabsId + '-ui-api'}
                      activeId="app-designer"
                      items={[
                        { id: 'app-designer', label: 'App UI' },
                        { id: 'api', label: 'API Contracts' },
                      ]}
                      onChange={selectTab}
                    />
                  </div>
                  <AppDesignerHubView model={parsed as Record<string, unknown> | null} canEdit={canEdit} busy={busy} onApplyDraft={recordDraft} />
                </div>
              )
            )}

            {activeMode === 'verify' && (
              <VerifyAndReviewView
                session={session}
                project={project}
                activeTab={activeTab as VerifySubTab}
                revisionId={manifest.revisionId}
                digest={manifest.digest}
                parsed={parsed}
                baseDraft={baseDraft}
                isDirty={isDirty}
                canEdit={canEdit}
                busy={busy}
                hasParseError={Boolean(parseError)}
                onSelectTab={selectTab}
                onSave={() => void save()}
                onSignOut={onSignOut}
              />
            )}

            {activeMode === 'build-release' && (
              <div className="bf-canvas-board-wrap" data-tour="project-generation">
                <div className="bf-canvas-board">
                  <div className="bf-canvas-subnav">
                    <Tabs
                      label="Build & Release"
                      idBase={tabsId + '-build'}
                      activeId={activeTab === 'releases' ? 'releases' : 'generation'}
                      items={[
                        { id: 'generation', label: 'Generation Pipeline' },
                        { id: 'releases', label: 'Releases' },
                      ]}
                      onChange={selectTab}
                    />
                    {canEdit && activeTab !== 'releases' && (
                      <Button
                        variant="primary"
                        size="sm"
                        onActivate={() => void generate()}
                        disabled={busy || isDirty || Boolean(parseError) || !manifest.revisionId}
                        label="Generate application"
                      />
                    )}
                  </div>
                  {activeTab === 'releases' ? (
                    <ReleasesView token={session.token} role={session.role} projectId={project.id} projectName={project.name} onSignOut={onSignOut} />
                  ) : (
                    <GenerationExplorer session={session} onSignOut={onSignOut} projectId={project.id} initialJobId={job?.id ?? initialJobId} />
                  )}
                </div>
              </div>
            )}
          </>
        ) : null}
      </main>

      <Modal
        open={jsonOpen}
        title="Canonical Business Definition (JSON)"
        onClose={() => setJsonOpen(false)}
      >
        <section className="panel designer-panel">
          <label>Canonical Business Definition
            <textarea className="json-editor" spellCheck={false} value={draft} readOnly={!canEdit} onChange={(e) => recordDraft(e.target.value)} />
          </label>
          <StatusMessage kind="error" message={parseError} />
        </section>
      </Modal>

      {pendingDiscard && (
        <DraftDiscardDialog
          action={pendingDiscard}
          onCancel={() => setPendingDiscard(null)}
          onDiscard={() => {
            setPendingDiscard(null);
            runNavigation(pendingDiscard);
          }}
        />
      )}
    </div>
  );
}
