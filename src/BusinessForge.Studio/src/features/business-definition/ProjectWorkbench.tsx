import {StatusMessage} from '../../shared/ui/StatusMessage';
import {Tabs} from '../../shared/ui/Tabs';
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
import {GraphViews} from '../graph/GraphViews';
import {projectManifestToGraph} from '../graph/manifest-to-graph';

type WorkbenchTab = 'model' | 'json' | 'features' | 'graph' | 'testing';

export function ProjectWorkbench({
  session,project,onBack,onSignOut,initialTab='model',navigationRevision=0
}:{session:Session;project:Project;onBack:()=>void;onSignOut:()=>void;initialTab?:WorkbenchTab;navigationRevision?:number}) {
  const tabsId=useId();
  const [pendingDiscard,setPendingDiscard]=useState<'back'|'reload'|null>(null);
  const [tab,setTab]=useState<WorkbenchTab>(initialTab);
  useEffect(()=>{setTab(initialTab);},[initialTab,navigationRevision]);
  const {
    manifest,draft,loading,busy,error,notice,parsed,baseDraft,isDirty,parseError,canEdit,renaming,setRenaming,job,
    conflict,canUndo,canRedo,recordDraft,moveHistory,editModel,save,generate,reload,
  }=useProjectDraft(session,project,onSignOut);
  const declaredGraph=useMemo(()=>manifest&&parsed?projectManifestToGraph(parsed,{
    projectId:project.id,repositoryId:project.id,commitSha:manifest.revisionId??'draft',manifestSha256:manifest.digest,
  }):null,[manifest,parsed,project.id]);
  const activeTab=tab==='testing'&&!canEdit?'model':tab;
  const panelProps=(id:typeof tab)=>({
    id:`${tabsId}-panel-${id}`,
    role:'tabpanel',
    'aria-labelledby':`${tabsId}-tab-${id}`,
    hidden:activeTab!==id,
    tabIndex:0,
  });
  function runNavigation(action:'back'|'reload') {
    if(action==='back') onBack();
    else void reload();
  }
  function requestNavigation(action:'back'|'reload') {
    if(busy||loading) return;
    if(isDirty) setPendingDiscard(action);
    else runNavigation(action);
  }
  return <section className="workbench">
    <div className="workbench-heading">
      <div><p className="eyebrow">BUSINESS DEFINITION</p><h1>{project.name}</h1><p>{project.id} · immutable revision workflow</p></div>
      <button type="button" className="button-secondary" disabled={busy||loading} onClick={()=>requestNavigation('back')}>← Projects</button>
    </div>
    <StatusMessage kind="status" message={loading?'Đang tải Business Definition…':''} />
    <StatusMessage kind="error" message={error} />
    <StatusMessage kind="success" message={notice} />
    {conflict&&<RevisionComparison draft={draft} {...conflict} />}
    {manifest&&<>
      <div className="workbench-toolbar">
        <Tabs
          label="Project designer"
          idBase={tabsId}
          activeId={activeTab}
          items={[
            { id: 'model', label: 'Data model' },
            { id: 'features', label: 'Features & rules' },
            { id: 'graph', label: 'Graph & impact' },
            ...(canEdit ? [{ id: 'testing' as const, label: 'Rule tests' }] : []),
            { id: 'json', label: 'JSON source' },
          ]}
          onChange={setTab}
        />
        <div className="revision-meta"><span>Revision: {manifest.revisionId??'Uncommitted'}</span><span>SHA: {manifest.digest.slice(0,12)}…</span></div>
      </div>
      <div {...panelProps('model')}>
        <EntityDesigner model={parsed} visible={activeTab==='model'} canEdit={canEdit} busy={busy}
          renaming={renaming} setRenaming={setRenaming} onEdit={editModel} />
      </div>
      <div {...panelProps('features')}>
      {activeTab==='features'&&parsed&&<section className="panel designer-panel">
        <h2>Business capabilities</h2>
        <div className="summary-grid">
          <div><strong>{(parsed.features??[]).length}</strong><span>Features</span></div>
          <div><strong>{(parsed.rules??[]).length}</strong><span>Validation rules</span></div>
          <div><strong>{(parsed.roles??[]).length}</strong><span>Roles</span></div>
          <div><strong>{(parsed.workflows??[]).length}</strong><span>Workflows</span></div>
        </div>
        <p className="muted">Feature and rule editing is available in JSON source in this increment; typed visual editors are still being built.</p>
      </section>}
      {activeTab==='features'&&parsed&&<ApiValidationDesigner session={session} manifest={manifest} draftModel={parsed} canEdit={canEdit} onCommit={save} />}
      {activeTab==='features'&&baseDraft&&parsed&&
        <PermissionDiff before={baseDraft} after={parsed} compare={compareDeclaredPermissions} />}
      {activeTab==='features'&&manifest.revisionId&&!isDirty&&['editor','admin'].includes(session.role.toLowerCase())&&
        <StoredRevisionReview key={JSON.stringify([session.workspaceId,session.userId,manifest.revisionId])}
          session={session} projectId={project.id} revisionId={manifest.revisionId} digest={manifest.digest}
          onSignOut={onSignOut} />}
      </div>
      <div {...panelProps('graph')}>
        {activeTab==='graph'&&<GraphViews graph={declaredGraph} />}
      </div>
      {canEdit&&<div {...panelProps('testing')}>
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
      <div className="save-bar">
        <div><strong>{isDirty?'Unsaved changes':'Saved revision'}</strong><small>{isDirty?'Save a new immutable revision before generating.':'Generation uses this exact manifest digest.'}</small></div>
        <button type="button" className="button-secondary" onClick={()=>requestNavigation('reload')} disabled={busy||loading}>Reload</button>
        {canEdit&&<>
          <button type="button" onClick={()=>moveHistory(true)} disabled={busy||!canUndo}>Hoàn tác</button>
          <button type="button" onClick={()=>moveHistory(false)} disabled={busy||!canRedo}>Làm lại</button>
          <button onClick={()=>void save()} disabled={busy||!isDirty||!!parseError}>Save revision</button>
          <button onClick={()=>void generate()} disabled={busy||isDirty||!!parseError}>Generate application</button>
        </>}
      </div>
    </>}
    {pendingDiscard&&<DraftDiscardDialog action={pendingDiscard}
      onCancel={()=>setPendingDiscard(null)}
      onDiscard={()=>{
        setPendingDiscard(null);
        runNavigation(pendingDiscard);
      }} />}
    {job&&<section className="panel designer-panel"><h2>Generation job</h2><p>{job.id} · {job.status}</p>
      <GenerationExplorer session={session} onSignOut={onSignOut} initialJobId={job.id} />
    </section>}
  </section>;
}
