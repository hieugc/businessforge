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
    </ul>:result.value.length===0?<p>Không có thay đổi grant khai báo.</p>:
      <table>
        <caption>Thay đổi theo vai trò, feature và hành động</caption>
        <thead><tr><th scope="col">Vai trò</th><th scope="col">Feature</th><th scope="col">Hành động</th>
          <th scope="col">Trước</th><th scope="col">Sau</th><th scope="col">Thay đổi</th></tr></thead>
        <tbody>{result.value.map(({kind,before:left,after:right})=>{
          const grant=right??left;
          if(!grant)return null;
          return <tr key={JSON.stringify([grant.roleId,grant.featureId,grant.action])}>
            <td>{grant.roleId}</td><td>{grant.featureId}</td><td>{grant.action}</td>
            <td>{scope(left)}</td><td>{scope(right)}</td><td>{labels[kind]}</td>
          </tr>;
        })}</tbody>
      </table>}
  </section>;
}
