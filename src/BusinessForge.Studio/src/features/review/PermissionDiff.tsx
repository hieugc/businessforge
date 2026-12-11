import {DataTable} from '../../shared/ui/DataTable';
import type {PermissionGrantRef,RevisionReview} from '../../shared/contracts/studio-authoring';

type Input={readonly project:string;readonly grants?:readonly unknown[]};
type Props={
  before:Input;after:Input;compare:RevisionReview<Input>['comparePermissions'];
};
const labels={added:'Thêm',removed:'Bỏ',broadened:'Mở rộng',narrowed:'Thu hẹp',changed:'Đổi phạm vi'} as const;

function scope(grant:PermissionGrantRef|undefined) {
  if(!grant)return '—';
  return grant.scopeKind==='owner'?'owner: '+grant.scopeFieldId:grant.scopeKind;
}

export function PermissionDiff({before,after,compare}:Props) {
  const result=compare(before,after);
  return <section className="panel designer-panel" aria-label="Đối chiếu quyền khai báo">
    <h2>Đối chiếu quyền khai báo</h2>
    <p>So sánh revision đã lưu với draft. Không tính quyền kế thừa và không thay kiểm tra quyền của API.</p>
    {!result.ok?<ul role="alert">
      {result.diagnostics.map((item,index)=><li key={index}>{item.path}: {item.message}</li>)}
    </ul>: <DataTable
      caption="Thay đổi theo vai trò, feature và hành động"
      emptyMessage="Không có thay đổi grant khai báo."
      rows={result.value.flatMap(change=>{
        const grant=change.after??change.before;
        return grant?[{...change,grant}]:[];
      })}
      rowKey={({grant})=>JSON.stringify([grant.roleId,grant.featureId,grant.action])}
      columns={[
        {key:'role',header:'Vai trò',render:row=>row.grant.roleId},
        {key:'feature',header:'Feature',render:row=>row.grant.featureId},
        {key:'action',header:'Hành động',render:row=>row.grant.action},
        {key:'before',header:'Trước',render:row=>scope(row.before)},
        {key:'after',header:'Sau',render:row=>scope(row.after)},
        {key:'change',header:'Thay đổi',render:row=>labels[row.kind]},
      ]}
    />}
  </section>;
}
