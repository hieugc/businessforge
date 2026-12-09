import test from 'node:test';
import assert from 'node:assert/strict';
import {dependentEntity,editField,parseDraft} from '../src/features/business-definition/model-draft.ts';

const manifest = () => ({
  schemaVersion:'1.0',project:'crm',
  entities:[{name:'Lead',fields:[
    {name:'Id',type:'uuid',required:true},{name:'Name',id:'stable-name',type:'string',required:true},
    {name:'Status',type:'string',required:true}
  ]},{name:'Contact',fields:[{name:'Id',type:'uuid',required:true},{name:'LeadId',type:'uuid',required:false}]}],
  relationships:[{name:'Contacts',from:'Lead',to:'Contact',cardinality:'oneToMany',foreignKey:'LeadId',inverseName:'Lead'}],
  workflows:[{entityId:'Lead',stateField:'Status'}],
  rules:[{entityId:'Lead',fieldId:'stable-name'}],
});

test('field rename retains explicit and implicit stable ID and updates name references',() => {
  const source=manifest();
  const name=editField(source,'Lead','Name',{kind:'rename',name:'FullName'});
  assert.deepEqual(name.value.entities[0].fields[1],{name:'FullName',id:'stable-name',type:'string',required:true});
  assert.equal(source.entities[0].fields[1].name,'Name');
  assert.equal(name.value.rules[0].fieldId,'stable-name');
  const fk=editField(name.value,'Contact','LeadId',{kind:'rename',name:'OwnerId'});
  assert.equal(fk.value.entities[1].fields[1].id,'Contact.LeadId');
  assert.equal(fk.value.relationships[0].foreignKey,'OwnerId');
  assert.equal(fk.value.relationships[0].inverseName,'Lead');
  const key=editField(source,'Lead','Id',{kind:'rename',name:'LeadKey'});
  assert.equal(key.value.entities[0].fields[0].id,'Lead.Id');
  assert.equal(key.value.entities[0].primaryKey,'LeadKey');
  const workflow=editField(source,'Lead','Status',{kind:'rename',name:'Lifecycle'});
  assert.equal(workflow.value.workflows[0].stateField,'Lifecycle');
});

test('deleting fields guarded by FK, primary, rule or workflow emits diagnostics',() => {
  const source=manifest();
  for(const [entity,field,reason] of [
    ['Contact','LeadId',/relationship Contacts/],['Contact','Id',/khóa chính/],
    ['Lead','Name',/validation rule/],['Lead','Status',/workflow/]
  ]) {
    const result=editField(source,entity,field,{kind:'remove'});
    assert.equal(result.ok,false);assert.match(result.error,reason);
  }
  assert.equal(dependentEntity({...source.relationships[0],cardinality:'manyToOne'}),'Lead');
  assert.equal(dependentEntity({...source.relationships[0],cardinality:'manyToMany'}),null);
});

test('unreferenced removal, duplicate prevention, malformed draft, and inverseName round trip',() => {
  const source=manifest();
  source.entities[0].fields.push({name:'Memo',type:'string',required:false});
  assert.equal(editField(source,'Lead','Memo',{kind:'remove'}).value.entities[0].fields.find(field=>field.name==='Memo'),undefined);
  assert.equal(editField(source,'Lead','Memo',{kind:'rename',name:'Name'}).ok,false);
  assert.equal(parseDraft('{'),null);
  assert.equal(parseDraft('{"entities":[null]}'),null);
  assert.equal(parseDraft(JSON.stringify(source)).relationships[0].inverseName,'Lead');
});
