import {useEffect,useRef,useState} from 'react';
import {ApiError,loadStoredPermissionReview} from '../../shared/api/session-api';
import type {Session} from '../../shared/api/session-api';
import type {ApprovalReceipt,EffectiveScope,StoredPermissionReview} from '../../shared/contracts/studio-authoring';
import {StatusMessage} from '../../shared/ui/StatusMessage';
import {revisionReviewAdapter} from './revision-review-adapter';

type Props={session:Session;projectId:string;revisionId:string;digest:string;onSignOut:()=>void};
function scope(value:EffectiveScope|null){
  return value===null?'—':value.scopeKind==='owner'?'owner: '+value.scopeFieldId:value.scopeKind;
}
const labels={Added:'Thêm',Removed:'Bỏ',ScopeChanged:'Đổi phạm vi'} as const;

export function StoredRevisionReview({session,projectId,revisionId,digest,onSignOut}:Props){
  const [review,setReview]=useState<StoredPermissionReview|null>(null);
  const [receipt,setReceipt]=useState<ApprovalReceipt|null>(null);
  const [busy,setBusy]=useState(false);
  const [error,setError]=useState('');
  const active=useRef<AbortController|null>(null);
  useEffect(()=>()=>active.current?.abort(),[]);

  async function run(operation:(signal:AbortSignal)=>Promise<void>){
    if(active.current)return;
    const controller=new AbortController();
    active.current=controller;
    setError('');
    setBusy(true);
    try {await operation(controller.signal);}
    catch(e){
      if(controller.signal.aborted)return;
      if(e instanceof ApiError&&e.status===401)onSignOut();
      else if(e instanceof ApiError&&e.status===409){
        setReview(null);
        setError('Revision đã đổi. Hãy lưu bản nháp nếu cần, tải lại project rồi xem quyền trước khi duyệt.');
      } else setError(String(e));
    } finally {
      if(active.current===controller)active.current=null;
      if(!controller.signal.aborted)setBusy(false);
    }
  }

  const canApprove=review!==null&&session.role.toLowerCase()==='admin'&&review.revisionId===review.headRevisionId&&
    review.revisionId===revisionId&&review.projectId===projectId&&review.digest===digest;
  return <section className="panel designer-panel" aria-label="Quyền hiệu lực của revision">
    <h2>Quyền hiệu lực của revision đã lưu</h2>
    <p>Máy chủ so sánh snapshot đã lưu với revision cha, gồm cả quyền kế thừa.</p>
    <button disabled={busy} onClick={()=>void run(async signal=>{
      setReview(null);
      setReceipt(null);
      const loaded=await loadStoredPermissionReview(session.token,projectId,revisionId,signal);
      if(!signal.aborted)setReview(loaded);
    })}>Tải quyền hiệu lực</button>
    <StatusMessage kind="error" message={error}/>
    {review&&<>
      <p><code>{review.revisionId}</code> · SHA-256 <code>{review.digest}</code></p>
      {review.changes.length===0?<p>Không đổi quyền hiệu lực.</p>:
        <table>
          <caption>Quyền hiệu lực thay đổi</caption>
          <thead><tr><th scope="col">Vai trò</th><th scope="col">Feature</th><th scope="col">Hành động</th>
            <th scope="col">Trước</th><th scope="col">Sau</th><th scope="col">Thay đổi</th></tr></thead>
          <tbody>{review.changes.map(change=><tr key={JSON.stringify([change.roleId,change.featureId,change.action])}>
            <td>{change.roleId}</td><td>{change.featureId}</td><td>{change.action}</td>
            <td>{scope(change.before)}</td><td>{scope(change.after)}</td><td>{labels[change.kind]}</td>
          </tr>)}</tbody>
        </table>}
      {canApprove&&<button disabled={busy||receipt!==null} onClick={()=>void run(async signal=>{
        const approved=await revisionReviewAdapter.approveRevision(session,{
          projectId,revisionId:review.revisionId,expectedHeadRevisionId:review.revisionId,digest:review.digest,
        },signal);
        if(!signal.aborted)setReceipt(approved);
      })}>Duyệt đúng revision này</button>}
      {review.revisionId!==review.headRevisionId&&<p>Revision này không còn là head; chỉ xem, không duyệt.</p>}
    </>}
    <StatusMessage kind="success" message={receipt?'Đã duyệt revision '+receipt.revisionId:''}/>
  </section>;
}
