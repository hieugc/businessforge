import test from 'node:test';
import assert from 'node:assert/strict';
import {compareDeclaredPermissions} from '../../src/features/review/permission-diff.ts';

const project=grants=>({project:'crm',grants});
const grant=(action,scopeKind,scopeFieldId)=>({
  roleId:'Editor',featureId:'CRM.LEADS.ASSIGN',action,scopeKind,
  ...(scopeFieldId===undefined?{}:{scopeFieldId}),
});

test('permission diff reports newly added write actions without modifying either revision',()=>{
  const before=project([grant('Read','workspace')]);
  const after=project([...before.grants,grant('Update','workspace')]);
  assert.deepEqual(compareDeclaredPermissions(before,after),{ok:true,value:[
    {kind:'added',after:grant('Update','workspace'),inherited:false},
  ]});
  assert.equal(before.grants.length,1);
  assert.equal(after.grants.length,2);
});

test('stable logical grants distinguish scope direction and owner-field changes',()=>{
  const owner=project([grant('Update','owner','lead-owner-id')]);
  const team=project([grant('Update','workspace')]);
  assert.equal(compareDeclaredPermissions(owner,team).value[0].kind,'broadened');
  assert.equal(compareDeclaredPermissions(team,owner).value[0].kind,'narrowed');
  assert.equal(compareDeclaredPermissions(owner,project([grant('Update','owner','tenant-owner-id')])).value[0].kind,'changed');
});

test('malformed and conflicting declarations fail closed rather than hiding a change',()=>{
  const owner=grant('Update','owner','lead-owner-id');
  const conflicting=project([owner,grant('Update','global')]);
  const output=compareDeclaredPermissions(project([owner]),conflicting);
  assert.equal(output.ok,false);
  assert.equal(output.diagnostics[0].code,'CONFLICTING_GRANT_SCOPE');
  assert.equal(compareDeclaredPermissions(project([]),project([grant('Update','owner')])).ok,false);
  assert.equal(compareDeclaredPermissions(project([]),{project:'hrm',grants:[]}).ok,false);
  assert.deepEqual(compareDeclaredPermissions(project([owner,owner]),project([owner])),{ok:true,value:[]});
});
