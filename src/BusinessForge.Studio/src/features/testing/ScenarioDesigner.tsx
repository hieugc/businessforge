import {useEffect,useRef,useState} from 'react';
import type {CaseDraft,CaseRun,SavedCase} from '../../shared/contracts/acceptance-cases';
import {ApiError,loadCase,runCase,saveCase} from '../../shared/api/session-api';
import type {Session} from '../../shared/api/session-api';
import {Button} from '../../shared/ui/Button';
import {FormField} from '../../shared/ui/FormField';
import {StatusMessage} from '../../shared/ui/StatusMessage';

type Props={session:Session;projectId:string;revisionId:string;digest:string;onSignOut:()=>void};
const initial={featureId:'',ruleIds:[],fixtureRefs:[],given:{},input:{},expected:{}};
const stringify=(value:unknown)=>JSON.stringify(value,null,2);
function object(source:string):Record<string,unknown>{
  const value:unknown=JSON.parse(source);
  if(!value||typeof value!=='object'||Array.isArray(value))throw new Error('Cần nhập một đối tượng JSON.');
  return value as Record<string,unknown>;
}
function ids(value:unknown):string[]{
  if(!Array.isArray(value)||!value.every(item=>typeof item==='string'))throw new Error('Rule IDs và fixture refs phải là mảng chuỗi.');
  return value;
}
function draftFrom(source:string,caseId:string):CaseDraft{
  const value=object(source);
  if(typeof value.featureId!=='string'||!value.featureId.trim()||
    (value.workflowId!==undefined&&typeof value.workflowId!=='string'))throw new Error('Cần featureId và, nếu mô phỏng luồng, workflowId.');
  return {caseId,featureId:value.featureId,workflowId:value.workflowId,ruleIds:ids(value.ruleIds),
    fixtureRefs:ids(value.fixtureRefs),given:value.given,input:value.input,expected:value.expected,profile:'fixture-only'};
}

export function ScenarioDesigner({session,projectId,revisionId,digest,onSignOut}:Props){
  const [caseId,setCaseId]=useState('');
  const [fromRevision,setFromRevision]=useState(revisionId);
  const [source,setSource]=useState(stringify(initial));
  const [fixtures,setFixtures]=useState('{}');
  const [saved,setSaved]=useState<SavedCase|null>(null);
  const [result,setResult]=useState<CaseRun|null>(null);
  const [error,setError]=useState('');
  const [busy,setBusy]=useState(false);
  const active=useRef<AbortController|null>(null);
  const errorFocus=useRef<HTMLParagraphElement>(null);
  useEffect(()=>()=>active.current?.abort(),[]);
  useEffect(()=>{if(error) errorFocus.current?.focus();},[error]);

  async function act(operation:(signal:AbortSignal)=>Promise<void>){
    if(active.current)return;
    const controller=new AbortController();
    active.current=controller;
    setBusy(true);setError('');setResult(null);
    try{await operation(controller.signal);}
    catch(cause){
      if(controller.signal.aborted)return;
      if(cause instanceof ApiError&&cause.status===401)onSignOut();
      else setError(cause instanceof Error?cause.message:String(cause));
    }finally{
      if(active.current===controller)active.current=null;
      if(!controller.signal.aborted)setBusy(false);
    }
  }
  function accept(receipt:SavedCase){
    const {caseId:_case,profile:_profile,...definition}=receipt.draft;
    setSource(stringify(definition));setSaved(receipt);
  }
  return <section className="panel designer-panel" aria-label="Rule test cases">
    <h2>Rule test cases</h2>
    <p>Case được lưu với revision cụ thể. Chạy chỉ dùng fixture, không gọi handler thật.</p>
    <p>Revision đích: <code>{revisionId}</code></p>
    <FormField id="scenario-case-id" label="Mã test case" value={caseId} disabled={busy}
      onValueChange={val=>{setCaseId(val.slice(0,64));setSaved(null);setResult(null);}} />
    <FormField id="scenario-from-rev" label="Revision nguồn" value={fromRevision} disabled={busy}
      onValueChange={val=>setFromRevision(val.slice(0,36))} />
    <Button variant="secondary" disabled={busy||!caseId} label="Tải case đã lưu" onActivate={()=>void act(async signal=>{
      const loaded=await loadCase(session.token,projectId,fromRevision,caseId,signal);
      if(!signal.aborted)accept(loaded);
    })} />
    <label>Case JSON <textarea className="json-editor" spellCheck={false} disabled={busy} value={source} onChange={e=>setSource(e.target.value)} /></label>
    <Button disabled={busy||!caseId} label={saved&&saved.revision.revisionId!==revisionId?'Sao chép case sang revision đích':'Lưu test case'} onActivate={()=>void act(async signal=>{
      const receipt=await saveCase(session.token,projectId,revisionId,digest,draftFrom(source,caseId),signal);
      if(!signal.aborted){accept(receipt);setFromRevision(revisionId);}
    })} />
    {saved&&<StatusMessage kind="success" message={'Đã nạp case '+saved.draft.caseId+' · '+saved.revision.revisionId}/>}
    <label>Fixture JSON <textarea className="json-editor" spellCheck={false} disabled={busy} value={fixtures} onChange={e=>setFixtures(e.target.value)} /></label>
    <Button variant="secondary" disabled={busy||!saved} label="Chạy case đã lưu" onActivate={()=>void act(async signal=>{
      if(!saved)return;
      const observed=await runCase(session.token,projectId,saved.revision.revisionId,saved.draft.caseId,object(fixtures),signal);
      if(!signal.aborted)setResult(observed);
    })} />
    {error&&<p ref={errorFocus} tabIndex={-1} role="alert">{error}</p>}
    {result&&<div role="status">
      <p>Kết quả: {result.status}{result.reason?' · '+result.reason:''}</p>
      {result.trace.map(step=><div key={step.refId}><strong>{step.refId}</strong>
        <pre>{stringify({expected:step.expected,actual:step.actual,passed:step.passed})}</pre>
      </div>)}
    </div>}
  </section>;
}
