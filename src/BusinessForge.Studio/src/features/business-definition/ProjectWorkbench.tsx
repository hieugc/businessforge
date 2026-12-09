import React,{useEffect,useMemo,useRef,useState} from 'react';
import {
  ApiError,commitProjectRevision,enqueueGeneration,getProjectManifest
} from '../../shared/session-api';
import type {GenerationJob,Project,ProjectManifest,Session} from '../../shared/session-api';
import {GenerationExplorer} from '../generation/GenerationExplorer';

import {dependentEntity,editField,modelName,parseDraft} from './model-draft';
import type {ManifestDraft,Relationship} from './model-draft';
import {RelationshipGraph} from './RelationshipGraph';

async function digest(value:string):Promise<string> {
  const bytes=await crypto.subtle.digest('SHA-256',new TextEncoder().encode(value));
  return Array.from(new Uint8Array(bytes),item=>item.toString(16).padStart(2,'0')).join('');
}
function compact(value:ManifestDraft):string { return JSON.stringify(value); }

export function ProjectWorkbench({
  session,project,onBack,onSignOut
}:{session:Session;project:Project;onBack:()=>void;onSignOut:()=>void}) {
  const [manifest,setManifest]=useState<ProjectManifest|null>(null);
  const [draft,setDraft]=useState('');
  const [loading,setLoading]=useState(true);
  const [busy,setBusy]=useState(false);
  const [error,setError]=useState('');
  const [notice,setNotice]=useState('');
  const [tab,setTab]=useState<'model'|'json'|'features'>('model');
  const [entityName,setEntityName]=useState('');
  const [fieldEntity,setFieldEntity]=useState('');
  const [fieldName,setFieldName]=useState('');
  const [fieldType,setFieldType]=useState('string');
  const [fieldRequired,setFieldRequired]=useState(false);
  const [relationshipName,setRelationshipName]=useState('');
  const [relationshipFrom,setRelationshipFrom]=useState('');
  const [relationshipTo,setRelationshipTo]=useState('');
  const [relationshipCardinality,setRelationshipCardinality]=useState<Relationship['cardinality']>('oneToMany');
  const [relationshipForeignKey,setRelationshipForeignKey]=useState('');
  const [relationshipJoinTable,setRelationshipJoinTable]=useState('');
  const [inverseName,setInverseName]=useState('');
  const [renaming,setRenaming]=useState<{entity:string;field:string;next:string}|null>(null);
  const [undo,setUndo]=useState<string[]>([]);
  const [redo,setRedo]=useState<string[]>([]);
  const [writeDenied,setWriteDenied]=useState(false);
  const [job,setJob]=useState<GenerationJob|null>(null);
  const request=useRef<AbortController|null>(null);

  useEffect(()=>{
    const controller=new AbortController();
    setLoading(true);setError('');setNotice('');setUndo([]);setRedo([]);setRenaming(null);setWriteDenied(false);
    getProjectManifest(session.token,project.id,controller.signal).then(value=>{
      if(controller.signal.aborted)return;
      setManifest(value);
      try { setDraft(JSON.stringify(JSON.parse(value.canonicalSnapshot),null,2)); }
      catch { setDraft(value.canonicalSnapshot);setError('Manifest hiện tại không phải JSON hợp lệ.'); }
    }).catch(reason=>{
      if(controller.signal.aborted)return;
      if(reason instanceof ApiError && reason.status===401)onSignOut();
      else setError(String(reason));
    }).finally(()=>{if(!controller.signal.aborted)setLoading(false);});
    return ()=>controller.abort();
  },[session.token,project.id,onSignOut]);

  useEffect(()=>()=>request.current?.abort(),[]);
  const parsed=useMemo(()=>parseDraft(draft),[draft]);
  const entities=parsed?.entities??[];
  const relationships=parsed?.relationships??[];
  const loaded=manifest?parseDraft(manifest.canonicalSnapshot):null;
  const isDirty=!!(manifest&&(parsed&&loaded?compact(parsed)!==compact(loaded):draft!==manifest.canonicalSnapshot));
  const parseError=draft.trim()&&!parsed?'JSON không hợp lệ hoặc thiếu mảng entities.':'';
  const selectedFieldEntity=fieldEntity||entities[0]?.name||'';
  const relationshipFromValue=relationshipFrom||entities[0]?.name||'';
  const relationshipToValue=relationshipTo||entities[1]?.name||'';
  const canEdit=!writeDenied&&['editor','admin'].includes(session.role.toLowerCase());

  function recordDraft(next:string) {
    if(!canEdit||next===draft)return;
    setUndo(history=>[...history.slice(-49),draft]);setRedo([]);setDraft(next);setNotice('');
  }
  function moveHistory(useUndo:boolean) {
    if(!canEdit)return;
    const from=useUndo?undo:redo;
    const previous=from.at(-1);
    if(previous===undefined)return;
    if(useUndo){setUndo(from.slice(0,-1));setRedo(history=>[...history.slice(-49),draft]);}
    else {setRedo(from.slice(0,-1));setUndo(history=>[...history.slice(-49),draft]);}
    setDraft(previous);setRenaming(null);setError('');setNotice('');
  }
  function updateManifest(change:(value:ManifestDraft)=>void) {
    if(!parsed||!canEdit)return;
    const next=structuredClone(parsed);
    change(next);
    recordDraft(JSON.stringify(next,null,2));
  }
  function applyFieldEdit(entity:string,field:string,command:Parameters<typeof editField>[3]) {
    if(!parsed||!canEdit)return;
    const result=editField(parsed,entity,field,command);
    if(!result.ok){setError(result.error);return;}
    recordDraft(JSON.stringify(result.value,null,2));setRenaming(null);setError('');
  }
  function addEntity(event:React.FormEvent) {
    event.preventDefault();
    const name=entityName.trim();
    if(!/^[A-Z][A-Za-z0-9]*$/.test(name)){setError('Tên entity phải là PascalCase.');return;}
    if(entities.some(item=>item.name.toLowerCase()===name.toLowerCase())){setError('Entity đã tồn tại.');return;}
    updateManifest(value=>value.entities.push({
      name,primaryKey:'Id',fields:[{id:crypto.randomUUID(),name:'Id',type:'uuid',required:true}]
    }));
    setEntityName('');setError('');
  }
  function addField(event:React.FormEvent) {
    event.preventDefault();
    const name=fieldName.trim();
    if(!selectedFieldEntity||!parsed){setError('Chọn entity trước khi thêm field.');return;}
    if(!/^[A-Z][A-Za-z0-9]*$/.test(name)){setError('Tên field phải là PascalCase.');return;}
    const entity=entities.find(item=>item.name===selectedFieldEntity);
    if(entity?.fields.some(item=>item.name.toLowerCase()===name.toLowerCase())){setError('Field đã tồn tại trong entity.');return;}
    updateManifest(value=>{
      const target=value.entities.find(item=>item.name===selectedFieldEntity);
      if(target)target.fields.push({id:crypto.randomUUID(),name,type:fieldType,required:fieldRequired});
    });
    setFieldName('');setError('');
  }
  function addRelationship(event:React.FormEvent) {
    event.preventDefault();
    if(!parsed||entities.length<2){setError('Cần ít nhất hai entity để tạo relationship.');return;}
    const name=relationshipName.trim();
    if(!modelName.test(name)){setError('Tên relationship phải là PascalCase.');return;}
    if(relationships.some(item=>item.name.toLowerCase()===name.toLowerCase())){setError('Relationship đã tồn tại.');return;}
    const from=relationshipFromValue;
    const to=relationshipToValue;
    if(!from||!to||from===to){setError('Relationship phải nối hai entity khác nhau.');return;}
    if(relationshipCardinality==='manyToMany'&&!/^[A-Za-z_][A-Za-z0-9_]*$/.test(relationshipJoinTable)){setError('Tên join table không hợp lệ.');return;}
    const inverse=inverseName.trim();
    if(inverse&&!modelName.test(inverse)){setError('Inverse name phải là PascalCase.');return;}
    if(relationshipCardinality!=='manyToMany') {
      const dependent=relationshipCardinality==='manyToOne'?from:to;
      if(!entities.find(item=>item.name===dependent)?.fields.some(field=>field.name===relationshipForeignKey.trim())){
        setError('Foreign key phải là field có sẵn của '+dependent+'.');return;
      }
    }
    updateManifest(value=>{
      const relationship:Relationship={
        name,from,to,cardinality:relationshipCardinality,
        onDelete:'restrict'
      };
      if(relationshipCardinality==='manyToMany')relationship.joinTable=relationshipJoinTable.trim();
      else relationship.foreignKey=relationshipForeignKey.trim();
      if(inverse)relationship.inverseName=inverse;
      value.relationships=[...(value.relationships??[]),relationship];
    });
    setRelationshipName('');setRelationshipForeignKey('');setRelationshipJoinTable('');setInverseName('');setError('');
  }
  async function save() {
    if(!manifest||!parsed||busy||request.current||!canEdit)return;
    if(parsed.project!==project.id||parsed.schemaVersion!=='1.0'){setError('Project hoặc schemaVersion không khớp.');return;}
    const controller=new AbortController();request.current=controller;
    setBusy(true);setError('');setNotice('');
    try {
      const canonical=compact(parsed);
      const hash=await digest(canonical);
      const revision=await commitProjectRevision(
        session.token,project.id,manifest.revisionId,canonical,hash,controller.signal
      );
      if(controller.signal.aborted)return;
      setManifest({...manifest,revisionId:revision.id,digest:revision.digest,canonicalSnapshot:revision.canonicalSnapshot});
      setDraft(JSON.stringify(parsed,null,2));setUndo([]);setRedo([]);
      setNotice('Revision đã được lưu: '+revision.id);
      setJob(null);
    } catch(reason) {
      if(controller.signal.aborted)return;
      if(reason instanceof ApiError&&reason.status===401)onSignOut();
      else if(reason instanceof ApiError&&reason.status===403){setWriteDenied(true);setError('Quyền chỉnh sửa đã bị thu hồi. Draft chưa được lưu.');}
      else if(reason instanceof ApiError&&reason.status===409)setError('Revision đã thay đổi ở phiên khác. Hãy tải lại trước khi lưu.');
      else setError(String(reason));
    } finally {if(request.current===controller){if(!controller.signal.aborted)setBusy(false);request.current=null;}}
  }
  async function generate() {
    if(!manifest||isDirty||!parsed||busy||request.current||!canEdit)return;
    const controller=new AbortController();request.current=controller;
    setBusy(true);setError('');setNotice('');
    try {
      const result=await enqueueGeneration(
        session.token,project.id,manifest.schemaVersion,manifest.digest,crypto.randomUUID(),controller.signal
      );
      if(!controller.signal.aborted){setJob(result);setNotice('Generation job đã được tạo: '+result.id);}
    } catch(reason) {
      if(controller.signal.aborted)return;
      if(reason instanceof ApiError&&reason.status===401)onSignOut();
      else if(reason instanceof ApiError&&reason.status===403){setWriteDenied(true);setError('Quyền tạo ứng dụng đã bị thu hồi.');}
      else setError(String(reason));
    } finally {if(!controller.signal.aborted)setBusy(false);request.current=null;}
  }
  async function reload() {
    request.current?.abort();
    const controller=new AbortController();request.current=controller;
    setLoading(true);setError('');setNotice('');
    try {
      const value=await getProjectManifest(session.token,project.id,controller.signal);
      if(controller.signal.aborted)return;
      setManifest(value);setDraft(JSON.stringify(JSON.parse(value.canonicalSnapshot),null,2));setJob(null);setUndo([]);setRedo([]);setRenaming(null);
    } catch(reason) {
      if(!controller.signal.aborted){
        if(reason instanceof ApiError&&reason.status===401)onSignOut();
        else setError(String(reason));
      }
    } finally {if(request.current===controller){if(!controller.signal.aborted)setLoading(false);request.current=null;}}
  }

  return <section className="workbench">
    <div className="workbench-heading">
      <div><p className="eyebrow">BUSINESS DEFINITION</p><h1>{project.name}</h1><p>{project.id} · immutable revision workflow</p></div>
      <button className="button-secondary" onClick={onBack}>← Projects</button>
    </div>
    {loading&&<p role="status">Đang tải Business Definition…</p>}
    {error&&<p role="alert" className="error">{error}</p>}
    {notice&&<p role="status" className="success-note">{notice}</p>}
    {manifest&&<>
      <div className="workbench-toolbar">
        <div className="tabs" role="tablist" aria-label="Project designer">
          <button className={tab==='model'?'tab active':'tab'} onClick={()=>setTab('model')}>Data model</button>
          <button className={tab==='features'?'tab active':'tab'} onClick={()=>setTab('features')}>Features & rules</button>
          <button className={tab==='json'?'tab active':'tab'} onClick={()=>setTab('json')}>JSON source</button>
        </div>
        <div className="revision-meta"><span>Revision: {manifest.revisionId??'Uncommitted'}</span><span>SHA: {manifest.digest.slice(0,12)}…</span></div>
      </div>
      {tab==='model'&&parsed&&<div className="designer-grid">
        <section className="panel designer-panel">
          <div className="section-heading"><div><h2>Entities</h2><p>{entities.length} entities · {entities.reduce((sum,item)=>sum+item.fields.length,0)} fields</p></div></div>
          {canEdit&&<form className="inline-form" onSubmit={addEntity}>
            <label>New entity<input value={entityName} onChange={e=>setEntityName(e.target.value)} placeholder="e.g. Invoice" required /></label>
            <button disabled={busy||!parsed}>Add entity</button>
          </form>}
          <div className="entity-list">
            {entities.map(entity=><article className="entity-card" key={entity.name}>
              <div className="entity-title"><strong>{entity.name}</strong><span>{entity.fields.length} fields</span></div>
              <div className="field-list">{entity.fields.map(field=><div className="field-row" key={field.id??field.name} aria-label={entity.name+'.'+field.name}>
                <span>{field.name}</span><code>{field.type}</code><small>{field.required?'Required':'Optional'}{field.unique?' · Unique':''}</small>
                {canEdit&&renaming?.entity===entity.name&&renaming.field===field.name?
                  <form onSubmit={event=>{event.preventDefault();applyFieldEdit(entity.name,field.name,{kind:'rename',name:renaming.next});}}>
                    <label>Tên field mới<input required value={renaming.next} onChange={event=>setRenaming({...renaming,next:event.target.value})}/></label>
                    <button disabled={busy}>Lưu tên</button><button type="button" onClick={()=>setRenaming(null)}>Hủy</button>
                  </form>:canEdit&&<>
                    <button type="button" disabled={busy} aria-label={'Đổi tên '+entity.name+'.'+field.name} onClick={()=>setRenaming({entity:entity.name,field:field.name,next:field.name})}>Đổi tên</button>
                    <button type="button" disabled={busy} aria-label={'Xóa '+entity.name+'.'+field.name} onClick={()=>applyFieldEdit(entity.name,field.name,{kind:'remove'})}>Xóa</button>
                  </>}
              </div>)}</div>
            </article>)}
          </div>
          {canEdit&&<form className="inline-form field-form" onSubmit={addField}>
            <label>Entity<select value={selectedFieldEntity} onChange={e=>setFieldEntity(e.target.value)} required>
              {entities.map(entity=><option key={entity.name} value={entity.name}>{entity.name}</option>)}
            </select></label>
            <label>Field<input value={fieldName} onChange={e=>setFieldName(e.target.value)} placeholder="e.g. Email" required /></label>
            <label>Type<select value={fieldType} onChange={e=>setFieldType(e.target.value)}>
              {['uuid','string','bool','byte','short','int','long','float','double','decimal','date','time','datetime','bytes'].map(type=><option key={type}>{type}</option>)}
            </select></label>
            <label className="check-label"><input type="checkbox" checked={fieldRequired} onChange={e=>setFieldRequired(e.target.checked)} />Required</label>
            <button disabled={busy||!entities.length}>Add field</button>
          </form>}
        </section>
        <section className="panel designer-panel">
          <h2>Relationships</h2><p>{relationships.length} relationships defined</p>
          <RelationshipGraph entities={entities} relationships={relationships} />
          <div className="relationship-list">{relationships.map(item=><div className="relationship-row" key={item.name}>
            <strong>{item.name}</strong><span>{item.from} → {item.to}</span><code>{item.cardinality}</code>
            {item.foreignKey&&<span>FK: {dependentEntity(item)}.{item.foreignKey}</span>}{item.inverseName&&<span>Inverse: {item.inverseName}</span>}
          </div>)}</div>
          {canEdit&&<form className="relationship-form" onSubmit={addRelationship}>
            <label>Name<input value={relationshipName} onChange={e=>setRelationshipName(e.target.value)} placeholder="e.g. LeadContacts" required /></label>
            <div className="form-two">
              <label>From<select value={relationshipFromValue} onChange={e=>setRelationshipFrom(e.target.value)} required>
                {entities.map(entity=><option key={entity.name}>{entity.name}</option>)}
              </select></label>
              <label>To<select value={relationshipToValue} onChange={e=>setRelationshipTo(e.target.value)} required>
                {entities.map(entity=><option key={entity.name}>{entity.name}</option>)}
              </select></label>
            </div>
            <label>Cardinality<select value={relationshipCardinality} onChange={e=>setRelationshipCardinality(e.target.value as Relationship['cardinality'])}>
              <option value="oneToOne">One to one</option><option value="oneToMany">One to many</option>
              <option value="manyToOne">Many to one</option><option value="manyToMany">Many to many</option>
            </select></label>
            {relationshipCardinality==='manyToMany'
              ? <label>Join table<input value={relationshipJoinTable} onChange={e=>setRelationshipJoinTable(e.target.value)} required /></label>
              : <label>Foreign key<input value={relationshipForeignKey} onChange={e=>setRelationshipForeignKey(e.target.value)} placeholder="e.g. LeadId" required /></label>}
            <label>Inverse name<input value={inverseName} onChange={e=>setInverseName(e.target.value)} /></label>
            <button disabled={busy||entities.length<2}>Add relationship</button>
          </form>}
        </section>
      </div>}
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
      {tab==='json'&&<section className="panel designer-panel">
        <label>Canonical Business Definition<textarea className="json-editor" spellCheck={false} value={draft} readOnly={!canEdit} onChange={e=>recordDraft(e.target.value)} /></label>
        {parseError&&<p role="alert" className="error">{parseError}</p>}
      </section>}
      <div className="save-bar">
        <div><strong>{isDirty?'Unsaved changes':'Saved revision'}</strong><small>{isDirty?'Save a new immutable revision before generating.':'Generation uses this exact manifest digest.'}</small></div>
        <button className="button-secondary" onClick={reload} disabled={busy}>Reload</button>
        {canEdit&&<>
          <button type="button" onClick={()=>moveHistory(true)} disabled={busy||!undo.length}>Hoàn tác</button>
          <button type="button" onClick={()=>moveHistory(false)} disabled={busy||!redo.length}>Làm lại</button>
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
