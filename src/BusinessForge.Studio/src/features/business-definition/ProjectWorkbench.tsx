import {StatusMessage} from '../../shared/ui/StatusMessage';
import {useMemo,useState} from 'react';
import type {Project,Session} from '../../shared/session-api';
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

export function ProjectWorkbench({
  session,project,onBack,onSignOut
}:{session:Session;project:Project;onBack:()=>void;onSignOut:()=>void}) {
  const [tab,setTab]=useState<'model'|'json'|'features'|'graph'|'testing'>('model');
  const {
    manifest,draft,loading,busy,error,notice,parsed,baseDraft,isDirty,parseError,canEdit,renaming,setRenaming,job,
    conflict,canUndo,canRedo,recordDraft,moveHistory,editModel,save,generate,reload,
  }=useProjectDraft(session,project,onSignOut);
  const declaredGraph=useMemo(()=>manifest&&parsed?projectManifestToGraph(parsed,{
    projectId:project.id,repositoryId:project.id,commitSha:manifest.revisionId??'draft',manifestSha256:manifest.digest,
  }):null,[manifest,parsed,project.id]);
  return <section className="workbench">
    <div className="workbench-heading">
      <div><p className="eyebrow">BUSINESS DEFINITION</p><h1>{project.name}</h1><p>{project.id} · immutable revision workflow</p></div>
      <button className="button-secondary" onClick={onBack}>← Projects</button>
    </div>
    <StatusMessage kind="status" message={loading?'Đang tải Business Definition…':''} />
    <StatusMessage kind="error" message={error} />
    <StatusMessage kind="success" message={notice} />
    {conflict&&<RevisionComparison draft={draft} {...conflict} />}
    {manifest&&<>
      <div className="workbench-toolbar">
        <div className="tabs" role="tablist" aria-label="Project designer">
          <button className={tab==='model'?'tab active':'tab'} onClick={()=>setTab('model')}>Data model</button>
          <button className={tab==='features'?'tab active':'tab'} onClick={()=>setTab('features')}>Features & rules</button>
          <button className={tab==='graph'?'tab active':'tab'} onClick={()=>setTab('graph')}>Graph & impact</button>
          {canEdit&&<button className={tab==='testing'?'tab active':'tab'} onClick={()=>setTab('testing')}>Rule tests</button>}
          <button className={tab==='json'?'tab active':'tab'} onClick={()=>setTab('json')}>JSON source</button>
        </div>
        <div className="revision-meta"><span>Revision: {manifest.revisionId??'Uncommitted'}</span><span>SHA: {manifest.digest.slice(0,12)}…</span></div>
      </div>
      <EntityDesigner model={parsed} visible={tab==='model'} canEdit={canEdit} busy={busy}
        renaming={renaming} setRenaming={setRenaming} onEdit={editModel} />
      {tab==='features'&&parsed&&<section className="panel designer-panel">
        <h2>Business capabilities</h2>
        <div className="summary-grid">
          <div><strong>{(parsed.features??[]).length}</strong><span>Features</span></div>
          <div><strong>{(parsed.rules??[]).length}</strong><span>Validation rules</span></div>
          <div><strong>{(parsed.roles??[]).length}</strong><span>Roles</span></div>
          <div><strong>{(parsed.workflows??[]).length}</strong><span>Workflows</span></div>
        </div>
        <p className="muted">Feature and rule editing is available in JSON source in this increment; typed visual editors are still being built.</p>
      </section>}
      {tab==='features'&&parsed&&<ApiValidationDesigner session={session} manifest={manifest} draftModel={parsed} canEdit={canEdit} onCommit={save} />}
      {tab==='features'&&baseDraft&&parsed&&
        <PermissionDiff before={baseDraft} after={parsed} compare={compareDeclaredPermissions} />}
      {tab==='features'&&manifest.revisionId&&!isDirty&&['editor','admin'].includes(session.role.toLowerCase())&&
        <StoredRevisionReview key={JSON.stringify([session.workspaceId,session.userId,manifest.revisionId])}
          session={session} projectId={project.id} revisionId={manifest.revisionId} digest={manifest.digest}
          onSignOut={onSignOut} />}
      {tab==='graph'&&<GraphViews graph={declaredGraph} />}
      {tab==='testing'&&canEdit&&(manifest.revisionId&&!isDirty?
        <ScenarioDesigner key={JSON.stringify([session.workspaceId,session.userId,manifest.revisionId])}
          session={session} projectId={project.id} revisionId={manifest.revisionId} digest={manifest.digest} onSignOut={onSignOut} />:
        <p>Lưu Business Definition trước khi tạo test case.</p>)}
      {tab==='json'&&<section className="panel designer-panel">
        <label>Canonical Business Definition<textarea className="json-editor" spellCheck={false} value={draft} readOnly={!canEdit} onChange={e=>recordDraft(e.target.value)} /></label>
        <StatusMessage kind="error" message={parseError} />
      </section>}
      <div className="save-bar">
        <div><strong>{isDirty?'Unsaved changes':'Saved revision'}</strong><small>{isDirty?'Save a new immutable revision before generating.':'Generation uses this exact manifest digest.'}</small></div>
        <button className="button-secondary" onClick={reload} disabled={busy}>Reload</button>
        {canEdit&&<>
          <button type="button" onClick={()=>moveHistory(true)} disabled={busy||!canUndo}>Hoàn tác</button>
          <button type="button" onClick={()=>moveHistory(false)} disabled={busy||!canRedo}>Làm lại</button>
          <button onClick={()=>void save()} disabled={busy||!isDirty||!!parseError}>Save revision</button>
          <button onClick={()=>void generate()} disabled={busy||isDirty||!!parseError}>Generate application</button>
        </>}
      </div>
    </>}
    {job&&<section className="panel designer-panel"><h2>Generation job</h2><p>{job.id} · {job.status}</p>
      <GenerationExplorer session={session} onSignOut={onSignOut} initialJobId={job.id} />
    </section>}
  </section>;
}
