import {useEffect,useRef,useState} from 'react';
import {ApiError,loadStoredPermissionReview} from '../../shared/api/session-api';
import type {Session} from '../../shared/api/session-api';
import type {ApprovalReceipt,EffectiveScope,StoredPermissionReview} from '../../shared/contracts/studio-authoring';
import {Button} from '../../shared/ui/Button';
import {DataTable} from '../../shared/ui/DataTable';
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
    <Button label="Tải quyền hiệu lực" disabled={busy} onActivate={()=>void run(async signal=>{
      setReview(null);
      setReceipt(null);
      const loaded=await loadStoredPermissionReview(session.token,projectId,revisionId,signal);
      if(!signal.aborted)setReview(loaded);
    })} />
    <StatusMessage kind="error" message={error}/>
    {review&&<>
      <p><code>{review.revisionId}</code> · SHA-256 <code>{review.digest}</code></p>
      <DataTable
        caption="Quyền hiệu lực thay đổi"
        emptyMessage="Không đổi quyền hiệu lực."
        rows={review.changes}
        rowKey={row=>JSON.stringify([row.roleId,row.featureId,row.action])}
        columns={[
          {key:'role',header:'Vai trò',render:row=>row.roleId},
          {key:'feature',header:'Feature',render:row=>row.featureId},
          {key:'action',header:'Hành động',render:row=>row.action},
          {key:'before',header:'Trước',render:row=>scope(row.before)},
          {key:'after',header:'Sau',render:row=>scope(row.after)},
          {key:'change',header:'Thay đổi',render:row=>labels[row.kind]},
        ]}
      />
      <div className="bf-insp-group" style={{ marginTop: 10 }}>
        <Button label="Duyệt đúng revision này" disabled={!canApprove || busy || receipt !== null} onActivate={()=>void run(async signal=>{
          const approved=await revisionReviewAdapter.approveRevision(session,{
            projectId,revisionId:review.revisionId,expectedHeadRevisionId:review.revisionId,digest:review.digest,
          },signal);
          if(!signal.aborted)setReceipt(approved);
        })} />
        {!canApprove && (
          <StatusMessage
            kind="status"
            message={
              session.role.toLowerCase() !== 'admin'
                ? 'Cần quyền Admin để phê duyệt revision.'
                : review.revisionId !== review.headRevisionId
                  ? 'Revision này không còn là head; chỉ xem, không duyệt.'
                  : 'Cần khớp revisionId và digest hiện tại trước khi duyệt.'
            }
          />
        )}
      </div>
    </>}
    <StatusMessage kind="success" message={receipt?'Đã duyệt revision '+receipt.revisionId:''}/>
  </section>;
}
