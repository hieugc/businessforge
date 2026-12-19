import { type ReactNode, useEffect, useId, useMemo, useState } from 'react';
import type { Project, Session } from '../../shared/api/session-api';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import { Button } from '../../shared/ui/Button';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { Tabs } from '../../shared/ui/Tabs';
import { ProjectCanvasTopbar, type ProjectCanvasMode } from '../../shared/ui/studio-shell/ProjectCanvasTopbar';
import type { StudioSection } from '../../shared/ui/studio-shell/StudioNavigation';
import '../../shared/ui/studio-shell/canvas-workspace.css';
import { EntityDesigner } from '../entity-designer/EntityDesigner';
import { AppDesignerHubView } from '../generation/AppDesignerHubView';
import { GenerationExplorer } from '../generation/GenerationExplorer';
import { ReleasesView } from '../generation/ReleasesView';
import type { FlowDraftState } from '../graph/flow-canvas';
import { readStudioFlow, replaceStudioFlow } from '../graph/flow-revision';
import { GraphViews } from '../graph/GraphViews';
import { projectManifestToGraph } from '../graph/manifest-to-graph';
import { PermissionDiff } from '../review/PermissionDiff';
import { compareDeclaredPermissions } from '../review/permission-diff';
import { StoredRevisionReview } from '../review/StoredRevisionReview';
import { ScenarioDesigner } from '../testing/ScenarioDesigner';
import { ApiValidationDesigner } from './ApiValidationDesigner';
import { BusinessRuleInventory, DeclaredPermissionInventory } from './BusinessDefinitionInventory';
import { BusinessDesignerForms } from './BusinessDesignerForms';
import { DraftDiscardDialog } from './DraftDiscardDialog';
import { LifecycleDesignerView } from './LifecycleDesignerView';
import { RevisionComparison } from './RevisionComparison';
import { useProjectDraft } from './useProjectDraft';

export type WorkbenchTab = 'model' | 'json' | 'features' | 'lifecycle' | 'app-designer' | 'graph' | 'testing' | 'generation' | 'releases';

function tabToMode(tab: WorkbenchTab): ProjectCanvasMode {
  if (tab === 'graph') return 'flow';
  if (tab === 'app-designer') return 'app-ui';
  if (tab === 'features' || tab === 'lifecycle' || tab === 'testing' || tab === 'json') return 'rules-spec';
  if (tab === 'generation' || tab === 'releases') return 'build-release';
  return 'erd';
}

function modeToDefaultTab(mode: ProjectCanvasMode): WorkbenchTab {
  if (mode === 'flow') return 'graph';
  if (mode === 'app-ui') return 'app-designer';
  if (mode === 'rules-spec') return 'features';
  if (mode === 'build-release') return 'generation';
  return 'model';
}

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
  initialGraphView = 'erd', initialJobId, activeSecondarySection = null, secondaryContent,
  onOpenSecondary, onOpenPalette, onTabChange, onDirtyChange,
}: ProjectWorkbenchProps) {
  const { locale } = usePreferences();
  const tabsId = useId();
  const [flowPreview, setFlowPreview] = useState<{ draft: FlowDraftState; projectId: string; revisionId: string | null } | null>(null);
  const [pendingDiscard, setPendingDiscard] = useState<'back' | 'reload' | null>(null);
  const [tab, setTab] = useState<WorkbenchTab>(initialTab);
  useEffect(() => { setTab(initialTab); }, [initialTab, navigationRevision]);

  function selectTab(next: WorkbenchTab) {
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

  const activeTab = tab === 'testing' && !canEdit ? 'model' : tab;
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
        onBack={() => requestNavigation('back')}
        onModeChange={(mode) => selectTab(modeToDefaultTab(mode))}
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
            {activeMode === 'erd' && (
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

            {activeMode === 'flow' && (
              <GraphViews
                graph={declaredGraph}
                flowDraft={preview ?? revisionFlow.draft}
                initialGraphView={initialGraphView}
                navigationRevision={navigationRevision}
                flowRevisionBlocked={!revisionFlow.editable}
                onApplyFlow={applyFlow}
                onPreviewFlow={(next) => setFlowPreview({ draft: next, projectId: project.id, revisionId: manifest.revisionId })}
                flowAccess={canEdit && !busy ? { projectId: project.id, bearer: session.token } : undefined}
              />
            )}

            {activeMode === 'app-ui' && (
              <div className="bf-canvas-fullbleed">
                <AppDesignerHubView model={parsed as Record<string, unknown> | null} canEdit={canEdit} busy={busy} onApplyDraft={recordDraft} />
              </div>
            )}

            {activeMode === 'rules-spec' && (
              <div className="bf-canvas-board-wrap" data-tour="business-workbench">
                <div className="bf-canvas-board">
                  <div className="bf-canvas-subnav">
                    <Tabs
                      label="Rules & Spec"
                      idBase={tabsId}
                      activeId={activeTab}
                      items={[
                        { id: 'features', label: 'Features & rules' },
                        { id: 'lifecycle', label: 'Lifecycle' },
                        ...(canEdit ? [{ id: 'testing' as const, label: 'Rule tests' }] : []),
                        { id: 'json', label: 'JSON source' },
                      ]}
                      onChange={selectTab}
                    />
                    <div className="revision-meta">
                      <span>Revision: {manifest.revisionId ?? 'Uncommitted'}</span>
                      <span>SHA: {manifest.digest.slice(0, 12)}…</span>
                    </div>
                  </div>
                  {activeTab === 'features' && parsed && (
                    <div className="bf-workbench-feature-layout">
                      <div className="bf-workbench-feature-editor">
                        <BusinessRuleInventory rules={parsed.rules} />
                        <BusinessDesignerForms model={parsed} canEdit={canEdit} busy={busy} onApplyDraft={recordDraft} />
                        <DeclaredPermissionInventory model={parsed} />
                        <ApiValidationDesigner session={session} manifest={manifest} draftModel={parsed} canEdit={canEdit} onCommit={save} />
                      </div>
                      <aside aria-label="Business definition and review">
                        <section className="panel designer-panel">
                          <h2>Business capabilities</h2>
                          <div className="summary-grid">
                            <div><strong>{(parsed.features ?? []).length}</strong><span>Features</span></div>
                            <div><strong>{(parsed.rules ?? []).length}</strong><span>Validation rules</span></div>
                            <div><strong>{(parsed.roles ?? []).length}</strong><span>Roles</span></div>
                            <div><strong>{(parsed.workflows ?? []).length}</strong><span>Workflows</span></div>
                          </div>
                        </section>
                        {baseDraft && <PermissionDiff before={baseDraft} after={parsed} compare={compareDeclaredPermissions} />}
                        {manifest.revisionId && !isDirty && ['editor', 'admin'].includes(session.role.toLowerCase()) && (
                          <div data-tour="project-review">
                            <StoredRevisionReview
                              key={JSON.stringify([session.workspaceId, session.userId, manifest.revisionId])}
                              session={session} projectId={project.id} revisionId={manifest.revisionId} digest={manifest.digest} onSignOut={onSignOut}
                            />
                          </div>
                        )}
                      </aside>
                    </div>
                  )}
                  {activeTab === 'lifecycle' && (
                    <LifecycleDesignerView model={parsed as Record<string, unknown> | null} canEdit={canEdit} busy={busy} onApplyDraft={recordDraft} />
                  )}
                  {canEdit && activeTab === 'testing' && (
                    manifest.revisionId && !isDirty ? (
                      <ScenarioDesigner
                        key={JSON.stringify([session.workspaceId, session.userId, manifest.revisionId])}
                        session={session} projectId={project.id} revisionId={manifest.revisionId} digest={manifest.digest} onSignOut={onSignOut}
                      />
                    ) : <p>Lưu Business Definition trước khi tạo test case.</p>
                  )}
                  {activeTab === 'json' && (
                    <section className="panel designer-panel">
                      <label>Canonical Business Definition
                        <textarea className="json-editor" spellCheck={false} value={draft} readOnly={!canEdit} onChange={(e) => recordDraft(e.target.value)} />
                      </label>
                      <StatusMessage kind="error" message={parseError} />
                    </section>
                  )}
                </div>
              </div>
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
