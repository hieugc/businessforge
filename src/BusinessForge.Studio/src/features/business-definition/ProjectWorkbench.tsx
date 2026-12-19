import {StatusMessage} from '../../shared/ui/StatusMessage';
import {Tabs} from '../../shared/ui/Tabs';
import {Badge} from '../../shared/ui/Badge';
import {Button} from '../../shared/ui/Button';
import {useEffect,useId,useMemo,useState} from 'react';
import {DraftDiscardDialog} from './DraftDiscardDialog';
import type {Project,Session} from '../../shared/api/session-api';
import {GenerationExplorer} from '../generation/GenerationExplorer';
import {EntityDesigner} from '../entity-designer/EntityDesigner';
import {useProjectDraft} from './useProjectDraft';
import {RevisionComparison} from './RevisionComparison';
import {PermissionDiff} from '../review/PermissionDiff';
import {StoredRevisionReview} from '../review/StoredRevisionReview';
import {ScenarioDesigner} from '../testing/ScenarioDesigner';
import {compareDeclaredPermissions} from '../review/permission-diff';
import {ApiValidationDesigner} from './ApiValidationDesigner';
import {BusinessDesignerForms} from './BusinessDesignerForms';
import {BusinessRuleInventory,DeclaredPermissionInventory} from './BusinessDefinitionInventory';
import {LifecycleDesignerView} from './LifecycleDesignerView';
import {AppDesignerHubView} from '../generation/AppDesignerHubView';
import type {FlowDraftState} from '../graph/flow-canvas';
import {readStudioFlow,replaceStudioFlow} from '../graph/flow-revision';
import {GraphViews} from '../graph/GraphViews';
import {projectManifestToGraph} from '../graph/manifest-to-graph';

export type WorkbenchTab = 'model' | 'json' | 'features' | 'lifecycle' | 'app-designer' | 'graph' | 'testing' | 'generation';

export function ProjectWorkbench({
  session,project,onBack,onSignOut,initialTab='model',navigationRevision=0,initialGraphView='erd',initialJobId,onTabChange,onDirtyChange
}:{session:Session;project:Project;onBack:()=>void;onSignOut:()=>void;initialTab?:WorkbenchTab;navigationRevision?:number;initialGraphView?:'business'|'erd'|'sequence'|'flow';initialJobId?:string;onTabChange?:(tab:WorkbenchTab)=>void;onDirtyChange?:(dirty:boolean)=>void}) {
  const tabsId=useId();
  const [flowPreview,setFlowPreview]=useState<{draft:FlowDraftState;projectId:string;revisionId:string|null}|null>(null);
  const [pendingDiscard,setPendingDiscard]=useState<'back'|'reload'|null>(null);
  const [tab,setTab]=useState<WorkbenchTab>(initialTab);
  useEffect(()=>{setTab(initialTab);},[initialTab,navigationRevision]);
  function selectTab(next:WorkbenchTab) { setTab(next); onTabChange?.(next); }
  const {
    manifest,draft,loading,busy,error,notice,parsed,baseDraft,isDirty,parseError,canEdit,renaming,setRenaming,job,
    conflict,canUndo,canRedo,recordDraft,moveHistory,editModel,save,generate,reload,
  }=useProjectDraft(session,project,onSignOut);
  const revisionFlow=useMemo(()=>readStudioFlow(parsed?.businessFlows),[parsed?.businessFlows]);
  const preview=flowPreview?.projectId===project.id&&flowPreview.revisionId===manifest?.revisionId?flowPreview.draft:null;
  useEffect(()=>{onDirtyChange?.(isDirty);},[isDirty,onDirtyChange]);
  const declaredGraph=useMemo(()=>manifest&&parsed?projectManifestToGraph(parsed,{
    projectId:project.id,repositoryId:project.id,commitSha:manifest.revisionId??'draft',manifestSha256:manifest.digest,
  }):null,[manifest,parsed,project.id]);
  const activeTab=tab==='testing'&&!canEdit?'model':tab;
  const stage=activeTab==='graph'?'graph':activeTab==='generation'?'generation':'model';
  const panelProps=(id:typeof tab)=>({
    id:`${tabsId}-panel-${id}`,
    role:'tabpanel',
    'aria-labelledby':`${tabsId}-tab-${id}`,
    hidden:activeTab!==id,
    tabIndex:0,
  });
  function runNavigation(action:'back'|'reload') {
    if(action==='back') onBack();
    else {setFlowPreview(null);void reload();}
  }
  function applyFlow(next:FlowDraftState) {
    if(!parsed||!canEdit||busy)return false;
    const businessFlows=replaceStudioFlow(parsed.businessFlows,next);
    if(!businessFlows)return false;
    if(businessFlows!==parsed.businessFlows)recordDraft(JSON.stringify({...parsed,businessFlows},null,2));
    setFlowPreview(null);
    return true;
  }
  function requestNavigation(action:'back'|'reload') {
    if(busy||loading) return;
    if(isDirty) setPendingDiscard(action);
    else runNavigation(action);
  }
  return <section className="workbench">
    <div className="workbench-heading">
      <div>
        <h1>{project.name}</h1>
        <div className="bf-workbench-metadata">
          <code>{project.id}</code>
          {manifest?.revisionId && <Badge tone="neutral">Revision {manifest.revisionId.slice(0, 8)}</Badge>}
        </div>
      </div>
      <Button variant="secondary" disabled={busy||loading} label="← Projects" onActivate={()=>requestNavigation('back')} />
    </div>
    <StatusMessage kind="status" message={loading?'Đang tải Business Definition…':''} />
    <StatusMessage kind="error" message={error} />
    <StatusMessage kind="success" message={notice} />
    {conflict&&<RevisionComparison draft={draft} {...conflict} />}
    {manifest&&<section aria-label="Tiến trình Project" data-tour="project-process">
      <Tabs label="Các bước Project" idBase={tabsId+'-process'} activeId={stage}
        items={[{id:'model',label:'1. Thiết kế'},{id:'graph',label:'2. Đối chiếu mô hình'},{id:'generation',label:'3. Sinh & tải'}]} onChange={selectTab} />
      <div id={tabsId+'-process-panel-model'} role="tabpanel" aria-labelledby={tabsId+'-process-tab-model'} hidden={stage!=='model'}>
      <div className="workbench-toolbar">
        <Tabs
          label="Project designer"
          idBase={tabsId}
          activeId={activeTab}
          items={[
            { id: 'model', label: 'Data model' },
            { id: 'features', label: 'Features & rules' },
            { id: 'lifecycle', label: 'Lifecycle' },
            { id: 'app-designer', label: 'App designer' },
            ...(canEdit ? [{ id: 'testing' as const, label: 'Rule tests' }] : []),
            { id: 'json', label: 'JSON source' },
          ]}
          onChange={selectTab}
        />
        <div className="revision-meta"><span>Revision: {manifest.revisionId??'Uncommitted'}</span><span>SHA: {manifest.digest.slice(0,12)}…</span></div>
      </div>
      <div {...panelProps('model')} data-tour="entity-designer">
        <EntityDesigner model={parsed} visible={activeTab==='model'} canEdit={canEdit} busy={busy}
          renaming={renaming} setRenaming={setRenaming} onEdit={editModel} onApplyDraft={recordDraft} />
      </div>
      <div {...panelProps('lifecycle')}>
        {activeTab==='lifecycle'&&<LifecycleDesignerView model={parsed as Record<string,unknown>|null} canEdit={canEdit} busy={busy} onApplyDraft={recordDraft} />}
      </div>
      <div {...panelProps('app-designer')}>
        {activeTab==='app-designer'&&<AppDesignerHubView model={parsed as Record<string,unknown>|null} canEdit={canEdit} busy={busy} onApplyDraft={recordDraft} />}
      </div>
      <div {...panelProps('features')} data-tour="business-workbench">
      {activeTab==='features'&&parsed&&<div className="bf-workbench-feature-layout">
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
          <div><strong>{(parsed.features??[]).length}</strong><span>Features</span></div>
          <div><strong>{(parsed.rules??[]).length}</strong><span>Validation rules</span></div>
          <div><strong>{(parsed.roles??[]).length}</strong><span>Roles</span></div>
          <div><strong>{(parsed.workflows??[]).length}</strong><span>Workflows</span></div>
        </div>
        </section>
      {baseDraft&&
        <PermissionDiff before={baseDraft} after={parsed} compare={compareDeclaredPermissions} />}
      {manifest.revisionId&&!isDirty&&['editor','admin'].includes(session.role.toLowerCase())&&
        <div data-tour="project-review"><StoredRevisionReview key={JSON.stringify([session.workspaceId,session.userId,manifest.revisionId])}
          session={session} projectId={project.id} revisionId={manifest.revisionId} digest={manifest.digest}
          onSignOut={onSignOut} /></div>}
        </aside>
      </div>}
      </div>
      {canEdit&&<div {...panelProps('testing')} data-tour="project-testing">
      {activeTab==='testing'&&(manifest.revisionId&&!isDirty?
        <ScenarioDesigner key={JSON.stringify([session.workspaceId,session.userId,manifest.revisionId])}
          session={session} projectId={project.id} revisionId={manifest.revisionId} digest={manifest.digest} onSignOut={onSignOut} />:
        <p>Lưu Business Definition trước khi tạo test case.</p>)}
      </div>}
      <div {...panelProps('json')}>
      {activeTab==='json'&&<section className="panel designer-panel">
        <label>Canonical Business Definition<textarea className="json-editor" spellCheck={false} value={draft} readOnly={!canEdit} onChange={e=>recordDraft(e.target.value)} /></label>
        <StatusMessage kind="error" message={parseError} />
      </section>}
      </div>
      </div>
      <div id={tabsId+'-process-panel-graph'} role="tabpanel" aria-labelledby={tabsId+'-process-tab-graph'} hidden={activeTab!=='graph'} data-tour="project-graph">
        {activeTab==='graph'&&<GraphViews graph={declaredGraph} flowDraft={preview??revisionFlow.draft}
          initialGraphView={initialGraphView} navigationRevision={navigationRevision}
          flowRevisionBlocked={!revisionFlow.editable} onApplyFlow={applyFlow}
          onPreviewFlow={next=>setFlowPreview({draft:next,projectId:project.id,revisionId:manifest.revisionId})}
          flowAccess={canEdit&&!busy?{projectId:project.id,bearer:session.token}:undefined} />}
      </div>
      <div className="save-bar" data-tour="project-revision">
        <div><strong>{isDirty?'Unsaved changes':'Saved revision'}</strong><small>{isDirty?'Save a new immutable revision before generating.':'Generation uses this exact manifest digest.'}</small></div>
        <Button variant="secondary" onActivate={()=>requestNavigation('reload')} disabled={busy||loading} label="Reload" />
        {canEdit&&<>
          <Button variant="secondary" onActivate={()=>moveHistory(true)} disabled={busy||!canUndo} label="Hoàn tác" />
          <Button variant="secondary" onActivate={()=>moveHistory(false)} disabled={busy||!canRedo} label="Làm lại" />
          <Button variant="primary" onActivate={()=>void save()} disabled={busy||!isDirty||!!parseError} label="Save revision" />
          {stage==='generation'&&<Button variant="primary" onActivate={()=>void generate()} disabled={busy||isDirty||!!parseError||!manifest.revisionId} label="Generate application" />}
        </>}
      </div>
      <div id={tabsId+'-process-panel-generation'} role="tabpanel" aria-labelledby={tabsId+'-process-tab-generation'} hidden={stage!=='generation'} data-tour="project-generation">
        {stage==='generation'&&<GenerationExplorer session={session} onSignOut={onSignOut} projectId={project.id} initialJobId={job?.id ?? initialJobId} />}
      </div>
    </section>}
    {pendingDiscard&&<DraftDiscardDialog action={pendingDiscard}
      onCancel={()=>setPendingDiscard(null)}
      onDiscard={()=>{
        setPendingDiscard(null);
        runNavigation(pendingDiscard);
      }} />}
  </section>;
}
