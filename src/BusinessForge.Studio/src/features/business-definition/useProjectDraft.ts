import {useEffect,useMemo,useRef,useState} from 'react';
import {ApiError} from '../../shared/api/session-api';
import type {GenerationJob,Project,ProjectManifest,Session} from '../../shared/api/session-api';
import {applyModelEdit,parseDraft} from '../entity-designer/model-draft';
import type {ManifestDraft,ModelEdit} from '../entity-designer/model-draft';
import type {FieldRename} from '../entity-designer/EntityDesigner';
import {projectRevisionGateway} from './project-revision-gateway';
import type {ProjectRevisionGateway} from './project-revision-gateway';

type RevisionConflict = {loading:boolean;remote:ProjectManifest|null};

async function digest(value:string):Promise<string> {
  const bytes=await crypto.subtle.digest('SHA-256',new TextEncoder().encode(value));
  return Array.from(new Uint8Array(bytes),item=>item.toString(16).padStart(2,'0')).join('');
}
function compact(value:ManifestDraft):string { return JSON.stringify(value); }

export function useProjectDraft(
  session:Session,project:Project,onSignOut:()=>void,gateway:ProjectRevisionGateway=projectRevisionGateway
) {
  const [manifest,setManifest]=useState<ProjectManifest|null>(null);
  const [draft,setDraft]=useState('');
  const [loading,setLoading]=useState(true);
  const [busy,setBusy]=useState(false);
  const [error,setError]=useState('');
  const [notice,setNotice]=useState('');
  const [renaming,setRenaming]=useState<FieldRename|null>(null);
  const [undo,setUndo]=useState<string[]>([]);
  const [redo,setRedo]=useState<string[]>([]);
  const [writeDenied,setWriteDenied]=useState(false);
  const [job,setJob]=useState<GenerationJob|null>(null);
  const [conflict,setConflict]=useState<RevisionConflict|null>(null);
  const request=useRef<AbortController|null>(null);

  useEffect(()=>{
    const controller=new AbortController();
    setLoading(true);setError('');setNotice('');setUndo([]);setRedo([]);setRenaming(null);setWriteDenied(false);setConflict(null);
    gateway.load(session.token,project.id,controller.signal).then(value=>{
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
  },[session.token,project.id,onSignOut,gateway]);

  useEffect(()=>()=>request.current?.abort(),[]);
  const parsed=useMemo(()=>parseDraft(draft),[draft]);
  const loaded=manifest?parseDraft(manifest.canonicalSnapshot):null;
  const isDirty=!!(manifest&&(parsed&&loaded?compact(parsed)!==compact(loaded):draft!==manifest.canonicalSnapshot));
  const parseError=draft.trim()&&!parsed?'JSON không hợp lệ hoặc thiếu mảng entities.':'';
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
  function editModel(command:ModelEdit):boolean {
    if(!parsed||!canEdit||busy)return false;
    const result=applyModelEdit(parsed,command,()=>crypto.randomUUID());
    if(!result.ok){setError(result.error);return false;}
    recordDraft(JSON.stringify(result.value,null,2));
    if(command.kind==='changeField')setRenaming(null);
    setError('');
    return true;
  }

  async function save() {
    if(!manifest||!parsed||busy||request.current||!canEdit)return;
    if(parsed.project!==project.id||parsed.schemaVersion!=='1.0'){setError('Project hoặc schemaVersion không khớp.');return;}
    const controller=new AbortController();request.current=controller;
    setBusy(true);setError('');setNotice('');setConflict(null);
    try {
      const canonical=compact(parsed);
      const hash=await digest(canonical);
      const revision=await gateway.commit(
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
      else if(reason instanceof ApiError&&reason.status===409){
        setError('Revision đã thay đổi ở phiên khác. Hãy đối chiếu trước khi tải lại.');
        setConflict({loading:true,remote:null});
        try {
          // Read the new head separately; never replace a losing draft automatically.
          const remote=await gateway.load(session.token,project.id,controller.signal);
          if(!controller.signal.aborted)setConflict({loading:false,remote});
        } catch(headError) {
          if(!controller.signal.aborted){
            if(headError instanceof ApiError&&headError.status===401)onSignOut();
            else setConflict({loading:false,remote:null});
          }
        }
      }
      else setError(String(reason));
    } finally {if(request.current===controller){if(!controller.signal.aborted)setBusy(false);request.current=null;}}
  }
  async function generate() {
    if(!manifest?.revisionId||isDirty||!parsed||busy||request.current||!canEdit)return;
    const controller=new AbortController();request.current=controller;
    setBusy(true);setError('');setNotice('');
    try {
      const result=await gateway.enqueue(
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
    setLoading(true);setError('');setNotice('');setConflict(null);
    try {
      const value=await gateway.load(session.token,project.id,controller.signal);
      if(controller.signal.aborted)return;
      setManifest(value);setDraft(JSON.stringify(JSON.parse(value.canonicalSnapshot),null,2));setJob(null);setUndo([]);setRedo([]);setRenaming(null);
    } catch(reason) {
      if(!controller.signal.aborted){
        if(reason instanceof ApiError&&reason.status===401)onSignOut();
        else setError(String(reason));
      }
    } finally {if(request.current===controller){if(!controller.signal.aborted)setLoading(false);request.current=null;}}
  }

  return {
    manifest,draft,loading,busy,error,notice,parsed,baseDraft:loaded,isDirty,parseError,canEdit,renaming,setRenaming,job,
    conflict,canUndo:undo.length>0,canRedo:redo.length>0,recordDraft,moveHistory,editModel,save,generate,reload,
  };
}
