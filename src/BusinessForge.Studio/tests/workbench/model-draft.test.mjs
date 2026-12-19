import test from 'node:test';
import assert from 'node:assert/strict';
import {applyModelEdit,dependentEntity,editField,parseDraft} from '../../src/features/entity-designer/model-draft.ts';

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

test('model commands build immutable drafts and allocate IDs only for valid additions',() => {
  const source=manifest();
  let next=0;
  const id=()=>String(++next);
  const duplicate=applyModelEdit(source,{kind:'addEntity',name:'Lead'},id);
  assert.equal(duplicate.ok,false);
  assert.equal(next,0);
  const added=applyModelEdit(source,{kind:'addEntity',name:' Invoice '},id);
  assert.deepEqual(added.value.entities.at(-1),{name:'Invoice',primaryKey:'Id',
    fields:[{id:'1',name:'Id',type:'uuid',required:true}]});
  const field=applyModelEdit(added.value,{kind:'addField',entity:'Invoice',name:'Memo',type:'string',required:false},id);
  assert.deepEqual(field.value.entities.at(-1).fields.at(-1),{id:'2',name:'Memo',type:'string',required:false});
  assert.equal(source.entities.length,2);
  assert.equal(added.value.entities.at(-1).fields.length,1);
});

test('relationship commands enforce dependent FK and normalize the generated contract',() => {
  const source=manifest();
  const never=()=>{throw new Error('Relationship must not allocate an ID');};
  const relation={name:'AssignedContact',from:'Contact',to:'Lead',cardinality:'manyToOne',inverseName:'AssignedContacts'};
  const invalid=applyModelEdit(source,{kind:'addRelationship',relationship:{...relation,foreignKey:'Missing'}},never);
  assert.match(invalid.error,/field có sẵn của Contact/);
  const valid=applyModelEdit(source,{kind:'addRelationship',relationship:{...relation,foreignKey:' LeadId '}},never);
  assert.deepEqual(valid.value.relationships.at(-1),{...relation,foreignKey:'LeadId',onDelete:'restrict'});
  const join=applyModelEdit(source,{kind:'addRelationship',relationship:{
    name:'Reviewers',from:'Contact',to:'Lead',cardinality:'manyToMany',joinTable:'Reviewers',
  }},never);
  assert.equal(join.value.relationships.at(-1).joinTable,'Reviewers');
  assert.equal(source.relationships.length,1);
});

test('addField and toggleUnique preserve unique field flag immutably',() => {
  const source=manifest();
  const added=applyModelEdit(source,{kind:'addField',entity:'Lead',name:'Email',type:'string',required:true,unique:true},()=>'email-id');
  assert.equal(added.ok,true);
  assert.equal(added.value.entities[0].fields.at(-1).unique,true);
  const toggledOff=editField(added.value,'Lead','Email',{kind:'toggleUnique'});
  assert.equal(toggledOff.ok,true);
  assert.equal(toggledOff.value.entities[0].fields.at(-1).unique,false);
  assert.equal(added.value.entities[0].fields.at(-1).unique,true);
});

test('addEntity with template fields creates entity and all fields atomically',() => {
  const source=manifest();
  let seq=0;
  const added=applyModelEdit(source,{
    kind:'addEntity',
    name:'CatalogItem',
    fields:[
      {name:'Code',type:'string',required:true,unique:true},
      {name:'Price',type:'decimal',required:true},
    ],
  },()=>`id-${++seq}`);
  assert.equal(added.ok,true);
  const created=added.value.entities.find((e)=>e.name==='CatalogItem');
  assert.ok(created);
  assert.deepEqual(created.fields.map((f)=>({name:f.name,type:f.type,unique:Boolean(f.unique)})),[
    {name:'Id',type:'uuid',unique:false},
    {name:'Code',type:'string',unique:true},
    {name:'Price',type:'decimal',unique:false},
  ]);
  assert.equal(source.entities.length,2);
});
