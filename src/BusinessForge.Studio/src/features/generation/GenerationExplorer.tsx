import {StatusMessage} from '../../shared/ui/StatusMessage';
import {EmptyState} from '../../shared/ui/EmptyState';
import React,{useEffect,useMemo,useRef,useState} from 'react';
import {ApiError,artifactDownload,getArtifactJson,getGenerationJob} from '../../shared/api/session-api';
import type {ArtifactRef,GenerationJob,Session} from '../../shared/api/session-api';
import {
  buildAttemptStagePipeline,
  summarizeStagePipeline,
} from './stage-pipeline';
import {
  createGenerationExplorerGateway,
  isTextArtifactPath,
  MAX_INLINE_PREVIEW_BYTES,
  parseBuildTestReport,
  StaleArtifactError,
} from './generation-explorer';

const POLL_INTERVAL_MS = 1500;

export function GenerationExplorer({session,onSignOut,initialJobId,projectId}:{session:Session;onSignOut:()=>void;initialJobId?:string;projectId?:string}) {
  const gateway = useMemo(()=>createGenerationExplorerGateway({
    load: getGenerationJob,
    readJson: getArtifactJson,
    download: artifactDownload,
  }),[]);
  const [id,setId]=useState('');
  const [activeJobId,setActiveJobId]=useState<string|null>(initialJobId??null);
  const [job,setJob]=useState<GenerationJob|null>(null);
  const [phase,setPhase]=useState<string|null>(null);
  const [report,setReport]=useState('');
  const [parsedReport,setParsedReport]=useState<ReturnType<typeof parseBuildTestReport>>(null);
  const [error,setError]=useState('');
  const [busy,setBusy]=useState(false);
  const actionController=useRef<AbortController|null>(null);

  useEffect(()=>()=>actionController.current?.abort(),[]);

  useEffect(()=>{
    if(!initialJobId) return;
    setId(initialJobId);
    setActiveJobId(initialJobId);
  },[initialJobId]);

  useEffect(()=>{
    if(!activeJobId) return;
    const controller=new AbortController();
    setBusy(true);setError('');setJob(null);setPhase(null);setReport('');setParsedReport(null);
    void (async ()=>{
      try {
        for await (const view of gateway.watch(session,activeJobId,{pollMs:POLL_INTERVAL_MS},controller.signal)) {
          if(controller.signal.aborted) return;
          if(projectId&&view.job.projectId!==projectId) {
            setError('Job không thuộc Project đang mở.');
            return;
          }
          setJob(view.job);
          setPhase(view.phase);
          setBusy(!view.terminal);
        }
      } catch(reason) {
        if(controller.signal.aborted) return;
        if(reason instanceof ApiError && reason.status===401) onSignOut();
        else setError(String(reason));
      } finally {
        if(!controller.signal.aborted) setBusy(false);
      }
    })();
    return ()=>controller.abort();
  },[activeJobId,gateway,session,onSignOut,projectId]);

  async function perform(action:(signal:AbortSignal)=>Promise<void>) {
    actionController.current?.abort();
    const controller=new AbortController();
    actionController.current=controller;
    setBusy(true);setError('');
    try { await action(controller.signal); }
    catch(e) {
      if(!controller.signal.aborted) {
        if(e instanceof ApiError && e.status===401) onSignOut();
        else if(e instanceof StaleArtifactError) setError(`${e.code}: ${e.message}`);
        else setError(String(e));
      }
    } finally {if(!controller.signal.aborted) setBusy(false);}
  }

  function load(event:React.FormEvent) {
    event.preventDefault();
    const trimmed=id.trim();
    if(!trimmed) return;
    setActiveJobId(trimmed);
  }

  function inspect(artifact:ArtifactRef, view:'json'|'text') {
    if(!job) return;
    setReport('');setParsedReport(null);
    void perform(async signal=>{
      const preview=await gateway.openArtifact(session,{
        jobId:job.id, artifactId:artifact.id, expectedSha256:artifact.sha256, view,
      },signal);
      if(signal.aborted) return;
      if(preview.kind==='json') {
        setParsedReport(parseBuildTestReport(preview.data));
        setReport(JSON.stringify(preview.data,null,2));
      } else if(preview.kind==='text') {
        setReport(preview.text);
      }
    });
  }

  function download(artifact:ArtifactRef) {
    if(!job) return;
    void perform(async signal=>{
      const preview=await gateway.openArtifact(session,{
        jobId:job.id, artifactId:artifact.id, expectedSha256:artifact.sha256, view:'download',
      },signal);
      if(signal.aborted || preview.kind!=='download') return;
      const url=URL.createObjectURL(preview.content);
      const anchor=document.createElement('a');
      anchor.href=url;anchor.download=artifact.relativePath.split('/').pop()||'artifact';
      anchor.click();setTimeout(()=>URL.revokeObjectURL(url),1000);
    });
  }

  return <section className="panel" style={{maxWidth:'100%'}}>
    <h2>Generation job explorer</h2>
    <p>Tra cứu job và artifact thuộc Project hiện tại.</p>
    <form onSubmit={load}><label>Job ID<input value={id} onChange={e=>setId(e.target.value)} required /></label>
      <button disabled={busy}>Tải job</button></form>
    {!activeJobId && !job && !busy && !error && <EmptyState illustration="generation" title="Chưa có generation job" description="Nhập Job ID để kiểm tra tiến trình và artifact được cấp quyền trong workspace." compact />}
    <StatusMessage kind="error" message={error} />
    <StatusMessage kind="status" message={busy?'Đang theo dõi job…':''} />
    {job&&<div><h3>{job.projectId} · {job.status}{phase&&phase!==job.status?` (${phase})`:''}</h3>
      <p>Manifest: {job.manifestVersion} · Attempt #{job.attemptCount ?? 1}</p>
      <p style={{overflowWrap:'anywhere'}}>SHA-256: {job.manifestSha256}</p>
      {(()=>{const stages=buildAttemptStagePipeline(job.attemptCount??1,job.artifactRefs,job.status);const summary=summarizeStagePipeline(stages);return <details open><summary>Stage receipts (Attempt #{job.attemptCount??1}: {summary.passed}/{summary.total} Passed)</summary><ul>{stages.map(s=><li key={s.stageId}><strong>{s.title}</strong>: {s.status}{s.outputSha256?` (${s.outputSha256.slice(0,12)}…)`:''}</li>)}</ul></details>;})()}
      {job.artifactRefs.length===0&&<p>Chưa có artifact.</p>}
      <ul>{job.artifactRefs.map(a=>{
        const canPreviewText=isTextArtifactPath(a.relativePath)&&a.sizeBytes<=MAX_INLINE_PREVIEW_BYTES;
        return <li key={a.id} style={{marginBottom:12}}>
          <div><strong>{a.kind}</strong> · {a.relativePath} · {a.sizeBytes} bytes</div>
          <small style={{overflowWrap:'anywhere'}}>SHA-256: {a.sha256}</small><div>
            {a.relativePath.endsWith('.json')&&canPreviewText&&<button disabled={busy} onClick={()=>inspect(a,'json')}>Xem JSON</button>}
            {!a.relativePath.endsWith('.json')&&canPreviewText&&<button disabled={busy} onClick={()=>inspect(a,'text')}>Xem nội dung</button>}
            {' '}<button disabled={busy} onClick={()=>download(a)}>{a.relativePath.toLowerCase().endsWith('.zip')?'Tải ứng dụng ZIP':a.kind==='manifest'?'Tải định nghĩa JSON':'Tải artifact'}</button></div>
        </li>;
      })}</ul>
    </div>}
    {parsedReport&&<div>
      <h4>Kết quả kiểm tra ({parsedReport.overallStatus})</h4>
      <p>Passed: {parsedReport.counts.passed} · Failed: {parsedReport.counts.failed} · NotRun: {parsedReport.counts.notRun}</p>
      <ul>{parsedReport.checks.map((c,idx)=><li key={`${c.name}-${idx}`}>
        <strong>{c.name}</strong>: {c.status}{c.message?` — ${c.message}`:''}
        {c.sourcePath&&c.line?` (${c.sourcePath}:${c.line})`:''}
      </li>)}</ul>
    </div>}
    {report&&<pre style={{maxHeight:420,overflow:'auto',whiteSpace:'pre-wrap',overflowWrap:'anywhere'}}>{report}</pre>}
  </section>;
}
