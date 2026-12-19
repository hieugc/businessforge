import {StatusMessage} from '../../shared/ui/StatusMessage';
import {EmptyState} from '../../shared/ui/EmptyState';
import React,{useEffect,useId,useMemo,useRef,useState} from 'react';
import {Badge, type BadgeTone} from '../../shared/ui/Badge';
import {Button} from '../../shared/ui/Button';
import {FormField} from '../../shared/ui/FormField';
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
import './generation-explorer.css';

const POLL_INTERVAL_MS = 1500;
const stageTones: Readonly<Record<string, BadgeTone>> = { Passed:'success', Failed:'danger', Running:'info', Pending:'warning' };

export function GenerationExplorer({session,onSignOut,initialJobId,projectId}:{session:Session;onSignOut:()=>void;initialJobId?:string;projectId?:string}) {
  const gateway = useMemo(()=>createGenerationExplorerGateway({
    load: getGenerationJob,
    readJson: getArtifactJson,
    download: artifactDownload,
  }),[]);
  const jobFieldId=useId();
  const [id,setId]=useState('');
  const [lookup,setLookup]=useState<{jobId:string}|null>(initialJobId?{jobId:initialJobId}:null);
  const [job,setJob]=useState<GenerationJob|null>(null);
  const [phase,setPhase]=useState<string|null>(null);
  const [report,setReport]=useState('');
  const [parsedReport,setParsedReport]=useState<ReturnType<typeof parseBuildTestReport>>(null);
  const [error,setError]=useState('');
  const [busy,setBusy]=useState(false);
  const actionController=useRef<AbortController|null>(null);
  const stages=job ? buildAttemptStagePipeline(job.attemptCount??1,job.artifactRefs,job.status,parsedReport?{testsPassed:parsedReport.overallStatus==='Passed'}:undefined) : [];
  const summary=summarizeStagePipeline(stages);

  useEffect(()=>()=>actionController.current?.abort(),[]);

  useEffect(()=>{
    if(!initialJobId) return;
    setId(initialJobId);
    setLookup(current=>current?.jobId===initialJobId?current:{jobId:initialJobId});
  },[initialJobId]);

  useEffect(()=>{
    if(!lookup) return;
    const controller=new AbortController();
    setBusy(true);setError('');setJob(null);setPhase(null);setReport('');setParsedReport(null);
    void (async ()=>{
      try {
        for await (const view of gateway.watch(session,lookup.jobId,{pollMs:POLL_INTERVAL_MS},controller.signal)) {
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
  },[lookup,gateway,session,onSignOut,projectId]);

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
    setLookup({jobId:trimmed});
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

  return <section className="panel bf-generation-explorer">
    <h2>Generation job explorer</h2>
    <p>Tra cứu job và artifact thuộc Project hiện tại.</p>
    <form className="bf-generation-lookup" onSubmit={load}>
      <FormField id={jobFieldId} label="Job ID" value={id} onValueChange={setId} required />
      <Button type="submit" disabled={busy} label="Tải job" variant="secondary" />
    </form>
    {!lookup && !job && !busy && !error && <EmptyState illustration="generation" title="Chưa có generation job" description="Nhập Job ID để kiểm tra tiến trình và artifact được cấp quyền trong workspace." compact />}
    <StatusMessage kind="error" message={error} />
    <StatusMessage kind="status" message={busy?'Đang theo dõi job…':''} />
    {job&&<div className="bf-generation-job"><h3>{job.projectId} · {job.status}{phase&&phase!==job.status?` (${phase})`:''}</h3>
      <p>Manifest: {job.manifestVersion} · Attempt #{job.attemptCount ?? 1} · Job ID: <code>{job.id}</code></p>
      {(() => {
        const starterZip = job.artifactRefs.find(a => a.kind === 'starter-source' && a.relativePath.toLowerCase().endsWith('.zip'));
        return starterZip ? (
          <div style={{ display: 'flex', alignItems: 'center', gap: '12px', flexWrap: 'wrap', padding: '10px 12px', border: '1px solid var(--bf-color-border)', borderRadius: 'var(--bf-radius-md)', marginBottom: '12px' }}>
            <Button variant="primary" disabled={busy} onActivate={() => download(starterZip)} label="Tải mã nguồn ứng dụng (.ZIP)" />
            <Badge tone="info">{starterZip.sizeBytes} bytes</Badge>
            <small className="muted">Đã sinh ZIP · Cần giải nén &amp; chạy clean-room để xác nhận độc lập trước khi phát hành.</small>
          </div>
        ) : null;
      })()}
      <details className="bf-generation-receipts">
        <summary>Chi tiết revision, digest &amp; stage receipts (Attempt #{job.attemptCount??1}: {summary.passed}/{summary.total} Passed)</summary>
        <p style={{overflowWrap:'anywhere'}}>Manifest SHA-256: <code>{job.manifestSha256}</code></p>
        <ol className="bf-generation-stages" aria-label="Generation stage receipts">
          {stages.map(stage=><li key={stage.stageId}>
            <div><strong>{stage.title}</strong><Badge tone={stageTones[stage.status]??'neutral'}>{stage.status}</Badge></div>
            {stage.outputSha256&&<code title={stage.outputSha256}>{stage.outputSha256.slice(0,12)}…</code>}
          </li>)}
        </ol>
      </details>
      <h4>Artifacts</h4>
      {job.artifactRefs.length===0&&<p>Chưa có artifact.</p>}
      <ul className="bf-generation-artifacts">{job.artifactRefs.map(a=>{
        const canPreviewText=isTextArtifactPath(a.relativePath)&&a.sizeBytes<=MAX_INLINE_PREVIEW_BYTES;
        return <li key={a.id}>
          <div><Badge>{a.kind}</Badge> {a.relativePath} · {a.sizeBytes} bytes</div>
          <small>SHA-256: {a.sha256}</small>
          <div className="bf-generation-artifact-actions">
            {a.relativePath.endsWith('.json')&&canPreviewText&&<Button size="sm" variant="secondary" disabled={busy} onActivate={()=>inspect(a,'json')} label="Xem JSON" />}
            {!a.relativePath.endsWith('.json')&&canPreviewText&&<Button size="sm" variant="secondary" disabled={busy} onActivate={()=>inspect(a,'text')} label="Xem nội dung" />}
            <Button size="sm" variant="secondary" disabled={busy} onActivate={()=>download(a)}
              label={a.relativePath.toLowerCase().endsWith('.zip')?'Tải ứng dụng ZIP':a.kind==='manifest'?'Tải định nghĩa JSON':'Tải artifact'} />
          </div>
        </li>;
      })}</ul>
    </div>}
    {parsedReport&&<section aria-label="Build and test checks">
      <h4>Kết quả kiểm tra ({parsedReport.overallStatus})</h4>
      <dl className="bf-generation-stats">
        <div><dt>Passed</dt><dd>{parsedReport.counts.passed}</dd></div>
        <div><dt>Failed</dt><dd>{parsedReport.counts.failed}</dd></div>
        <div><dt>Skipped</dt><dd>{parsedReport.counts.skipped}</dd></div>
        <div><dt>NotRun</dt><dd>{parsedReport.counts.notRun}</dd></div>
      </dl>
      <ul>{parsedReport.checks.map((c,idx)=><li key={`${c.name}-${idx}`}>
        <strong>{c.name}</strong>: {c.status}{c.message?` — ${c.message}`:''}
        {c.sourcePath&&c.line?` (${c.sourcePath}:${c.line})`:''}
      </li>)}</ul>
    </section>}
    {report&&<pre style={{maxHeight:420,overflow:'auto',whiteSpace:'pre-wrap',overflowWrap:'anywhere'}}>{report}</pre>}
  </section>;
}
