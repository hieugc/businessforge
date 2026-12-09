import type {ContractDiagnostic, ContractResult, GrantAction} from '../../shared/contracts/generated-frontend';
import type {PermissionChange, PermissionGrantRef, RevisionReview} from '../../shared/contracts/studio-authoring';

type PermissionInput = {readonly project:string;readonly grants?:readonly unknown[]};
const actions = new Set<GrantAction>(['List','Read','Create','Update','Delete','Execute']);
const scopeRank:Record<PermissionGrantRef['scopeKind'],number> = {owner:0,workspace:1,global:2};

function grantOf(value:unknown):PermissionGrantRef|null {
  if(typeof value!=='object'||value===null||Array.isArray(value))return null;
  const data=value as Record<string,unknown>;
  const {roleId,featureId,action,scopeKind,scopeFieldId}=data;
  if(typeof roleId!=='string'||!roleId.trim()||typeof featureId!=='string'||!featureId.trim()
    ||typeof action!=='string'||!actions.has(action as GrantAction))return null;
  const base={roleId,featureId,action:action as GrantAction};
  if(scopeKind==='owner'&&typeof scopeFieldId==='string'&&scopeFieldId.trim())return {...base,scopeKind,scopeFieldId};
  if((scopeKind==='workspace'||scopeKind==='global')&&scopeFieldId===undefined)return {...base,scopeKind};
  return null;
}

function declarationKey(grant:PermissionGrantRef) {
  // The logical grant ID omits scope so an expanded scope shows as one change, not add/remove.
  return JSON.stringify([grant.roleId,grant.featureId,grant.action]);
}
function sameScope(left:PermissionGrantRef,right:PermissionGrantRef) {
  return left.scopeKind===right.scopeKind&&
    (left.scopeKind!=='owner'||(right.scopeKind==='owner'&&left.scopeFieldId===right.scopeFieldId));
}

function indexGrants(
  manifest:PermissionInput,side:'before'|'after',diagnostics:ContractDiagnostic[]
):Map<string,PermissionGrantRef> {
  const result=new Map<string,PermissionGrantRef>();
  if(manifest.grants!==undefined&&!Array.isArray(manifest.grants)){
    diagnostics.push({code:'INVALID_GRANTS_ARRAY',path:side+'.grants',message:'Grants phải là mảng.'});
    return result;
  }
  for(const [index,value] of (manifest.grants??[]).entries()){
    const path=side+'.grants['+index+']';
    const grant=grantOf(value);
    if(!grant){
      diagnostics.push({code:'INVALID_GRANT',path,message:'Grant khai báo không hợp lệ.'});
      continue;
    }
    const key=declarationKey(grant);
    const prior=result.get(key);
    if(prior&&!sameScope(prior,grant)){
      diagnostics.push({code:'CONFLICTING_GRANT_SCOPE',path,message:'Cùng grant nhưng khác phạm vi.'});
      continue;
    }
    result.set(key,grant);
  }
  return result;
}

// Only compare declarations. This never substitutes for the server's permission matrix.
export const compareDeclaredPermissions:RevisionReview<PermissionInput>['comparePermissions']=(before,after)=>{
  if(before.project!==after.project){
    return {ok:false,diagnostics:[{code:'PROJECT_MISMATCH',path:'project',message:'Hai bản phải cùng project.'}]};
  }
  const diagnostics:ContractDiagnostic[]=[];
  const left=indexGrants(before,'before',diagnostics),right=indexGrants(after,'after',diagnostics);
  if(diagnostics.length)return {ok:false,diagnostics};
  const keys=[...new Set([...left.keys(),...right.keys()])].sort();
  const rows:PermissionChange[]=[];
  for(const id of keys){
    const was=left.get(id),now=right.get(id);
    if(was&&now){
      if(sameScope(was,now))continue;
      const scopeChange=scopeRank[now.scopeKind]-scopeRank[was.scopeKind];
      rows.push({kind:scopeChange>0?'broadened':scopeChange<0?'narrowed':'changed',
        before:was,after:now,inherited:false});
    } else if(now){
      rows.push({kind:'added',after:now,inherited:false});
    } else if(was){
      rows.push({kind:'removed',before:was,inherited:false});
    }
  }
  return {ok:true,value:rows} satisfies ContractResult<readonly PermissionChange[]>;
};
