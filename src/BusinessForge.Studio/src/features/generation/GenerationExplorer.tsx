import {StatusMessage} from '../../shared/ui/StatusMessage';
import React,{useEffect,useRef,useState} from 'react';
import {ApiError,getGenerationJob,getArtifactJson,artifactDownload} from '../../shared/session-api';
import type {Session,GenerationJob,ArtifactRef} from '../../shared/session-api';

export function GenerationExplorer({session,onSignOut,initialJobId}:{session:Session;onSignOut:()=>void;initialJobId?:string}) {
  const [id,setId]=useState('');
  const [job,setJob]=useState<GenerationJob|null>(null);
  const [report,setReport]=useState('');
  const [error,setError]=useState('');
  const [busy,setBusy]=useState(false);
  const request=useRef<AbortController|null>(null);
  useEffect(()=>()=>request.current?.abort(),[]);
  useEffect(()=>{
    if(!initialJobId)return;
    const controller=new AbortController();
    request.current=controller;
    setId(initialJobId);setBusy(true);setError('');
    getGenerationJob(session.token,initialJobId,controller.signal).then(data=>{
      if(!controller.signal.aborted)setJob(data);
    }).catch(reason=>{
      if(controller.signal.aborted)return;
      if(reason instanceof ApiError&&reason.status===401)onSignOut();
      else setError(String(reason));
    }).finally(()=>{if(!controller.signal.aborted)setBusy(false);});
    return ()=>controller.abort();
  },[initialJobId,session.token,onSignOut]);
  async function perform(action:(signal:AbortSignal)=>Promise<void>) {
    request.current?.abort();
    const controller=new AbortController();
    request.current=controller;
    setBusy(true);setError('');
    try { await action(controller.signal); }
    catch(e) {
      if(!controller.signal.aborted) {
        if(e instanceof ApiError && e.status===401) onSignOut();
        else setError(String(e));
      }
    } finally {if(!controller.signal.aborted) setBusy(false);}
  }
  function load(event:React.FormEvent) {
    event.preventDefault();setJob(null);setReport('');
    void perform(async signal=>{
      const data=await getGenerationJob(session.token,id.trim(),signal);
      if(!signal.aborted) setJob(data);
    });
  }
  function inspect(artifact:ArtifactRef) {
    if(!job) return;
    setReport('');
    void perform(async signal=>{
      const data=await getArtifactJson(session.token,job.id,artifact.id,signal);
      if(!signal.aborted) setReport(JSON.stringify(data,null,2));
    });
  }
  function download(artifact:ArtifactRef) {
    if(!job) return;
    void perform(async signal=>{
      const blob=await artifactDownload(session.token,job.id,artifact.id,signal);
      if(signal.aborted) return;
      const url=URL.createObjectURL(blob);
      const anchor=document.createElement('a');
      anchor.href=url;anchor.download=artifact.relativePath.split('/').pop()||'artifact';
      anchor.click();setTimeout(()=>URL.revokeObjectURL(url),1000);
    });
  }
  return <section className="panel" style={{maxWidth:'100%'}}>
    <h2>Generation job explorer</h2>
    <p>Tra cứu job và artifact thuộc workspace hiện tại.</p>
    <form onSubmit={load}><label>Job ID<input value={id} onChange={e=>setId(e.target.value)} required /></label>
      <button disabled={busy}>Tải job</button></form>
    <StatusMessage kind="error" message={error} />
    <StatusMessage kind="status" message={busy?'Đang tải…':''} />
    {job&&<div><h3>{job.projectId} · {job.status}</h3><p>Manifest: {job.manifestVersion}</p>
      <p style={{overflowWrap:'anywhere'}}>SHA-256: {job.manifestSha256}</p>
      {job.artifactRefs.length===0&&<p>Chưa có artifact.</p>}
      <ul>{job.artifactRefs.map(a=><li key={a.id} style={{marginBottom:12}}>
        <div><strong>{a.kind}</strong> · {a.relativePath} · {a.sizeBytes} bytes</div>
        <small style={{overflowWrap:'anywhere'}}>SHA-256: {a.sha256}</small><div>
          {a.relativePath.endsWith('.json')&&<button disabled={busy||a.sizeBytes>2*1024*1024} onClick={()=>inspect(a)}>Xem JSON</button>}
          {' '}<button disabled={busy} onClick={()=>download(a)}>Tải artifact</button></div>
      </li>)}</ul>
    </div>}
    {report&&<pre style={{maxHeight:420,overflow:'auto',whiteSpace:'pre-wrap',overflowWrap:'anywhere'}}>{report}</pre>}
  </section>;
}
