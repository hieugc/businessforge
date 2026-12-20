export type Field = {id?:string;name:string;type:string;required:boolean;unique?:boolean};
export type Entity = {id?:string;name:string;primaryKey?:string;description?:string;fields:Field[]};
export type Relationship = {
  name:string;from:string;to:string;cardinality:'oneToOne'|'oneToMany'|'manyToOne'|'manyToMany';
  foreignKey?:string;joinTable?:string;inverseName?:string;onDelete?:'restrict'|'cascade'|'setNull'|'noAction';
};
export type ManifestDraft = {
  schemaVersion:string;project:string;description?:string;types?:unknown[];
  entities:Entity[];relationships?:Relationship[];features?:unknown[];rules?:unknown[];
  roles?:unknown[];grants?:unknown[];workflows?:unknown[];
  [key:string]:unknown;
};

export const modelName = /^[A-Z][A-Za-z0-9]*$/;
function record(value:unknown):value is Record<string,unknown> {
  return typeof value==='object'&&value!==null&&!Array.isArray(value);
}

export function parseDraft(draft:string):ManifestDraft|null {
  let value:unknown;
  try {value=JSON.parse(draft);} catch {return null;}
  if(!record(value)||!Array.isArray(value.entities)||!value.entities.every(entity=>
    record(entity)&&typeof entity.name==='string'&&Array.isArray(entity.fields)&&entity.fields.every(field=>
      record(field)&&typeof field.name==='string'&&typeof field.type==='string'&&typeof field.required==='boolean'
    )))return null;
  for(const key of ['relationships','types','rules','roles','grants','workflows','features']) {
    if(value[key]!==undefined&&!Array.isArray(value[key]))return null;
  }
  if(Array.isArray(value.relationships)&&!value.relationships.every(item=>
    record(item)&&typeof item.name==='string'&&typeof item.from==='string'&&typeof item.to==='string'&&
      ['oneToOne','oneToMany','manyToOne','manyToMany'].includes(String(item.cardinality))
  ))return null;
  return value as ManifestDraft;
}

export function dependentEntity(item:Relationship):string|null {
  if(item.cardinality==='manyToMany')return null;
  return item.cardinality==='manyToOne'?item.from:item.to;
}

export type FieldCommand = {kind:'rename';name:string}|{kind:'remove'}|{kind:'toggleUnique'};
type DraftEditResult = {ok:true;value:ManifestDraft}|{ok:false;error:string};

// This is a draft operation only. The server still owns scoped revision saves.
export function editField(manifest:ManifestDraft, entityName:string, fieldName:string, command:FieldCommand):DraftEditResult {
  const value=structuredClone(manifest);
  const entity=value.entities.find(item=>item.name===entityName);
  const field=entity?.fields.find(item=>item.name===fieldName);
  if(!entity||!field)return {ok:false,error:'Field không còn trong draft.'};
  const fieldId=field.id??(entity.id??entity.name)+'.'+field.name;
  const relationRefs=(value.relationships??[]).filter(item=>dependentEntity(item)===entityName&&item.foreignKey===field.name);
  const workflowRefs=(value.workflows??[]).filter(item=>record(item)&&item.entityId===entityName&&item.stateField===field.name);
  const lookupRefs=(value.types??[]).filter(item=>record(item)&&item.lookupEntityId===entityName&&
    (item.keyField===field.name||item.labelField===field.name));
  const isKey=(entity.primaryKey??'Id')===field.name;
  if(command.kind==='remove') {
    const dependencies = [
      ...(isKey?['khóa chính']:[]),
      ...relationRefs.map(item=>'relationship '+item.name),
      ...workflowRefs.map(()=> 'workflow'),
      ...lookupRefs.map(()=> 'lookup'),
      ...(value.rules??[]).filter(item=>record(item)&&item.fieldId===fieldId).map(()=> 'validation rule'),
      ...(value.grants??[]).filter(item=>record(item)&&item.scopeFieldId===fieldId).map(()=> 'permission grant')
    ];
    if(dependencies.length)return {ok:false,error:'Không thể xóa '+field.name+': đang được dùng bởi '+[...new Set(dependencies)].join(', ')+'.'};
    entity.fields=entity.fields.filter(item=>item!==field);
  } else if(command.kind==='toggleUnique') {
    if(isKey)return {ok:false,error:'Không thể đổi unique trên khóa chính.'};
    field.unique=!field.unique;
  } else {
    const name=command.name.trim();
    if(!modelName.test(name))return {ok:false,error:'Tên field phải là PascalCase.'};
    if(entity.fields.some(item=>item!==field&&item.name.toLowerCase()===name.toLowerCase()))
      return {ok:false,error:'Field đã tồn tại trong entity.'};
    if(name===field.name)return {ok:true,value};
    // Materialize the compiler's fallback identity before changing the name.
    field.id=fieldId;
    if(isKey)entity.primaryKey=name;
    for(const relationship of relationRefs)relationship.foreignKey=name;
    for(const workflow of workflowRefs)if(record(workflow))workflow.stateField=name;
    for(const lookup of lookupRefs)if(record(lookup)) {
      if(lookup.keyField===fieldName)lookup.keyField=name;
      if(lookup.labelField===fieldName)lookup.labelField=name;
    }
    field.name=name;
  }
  return {ok:true,value};
}

export type ModelEdit =
  | {kind:'addEntity';name:string;fields?:Omit<Field,'id'>[]}
  | {kind:'addField';entity:string;name:string;type:string;required:boolean;unique?:boolean}
  | {kind:'addRelationship';relationship:Relationship}
  | {kind:'removeRelationship';name:string}
  | {kind:'changeField';entity:string;field:string;command:FieldCommand};

// New IDs are supplied at the application boundary so commands are deterministic in tests.
export function applyModelEdit(manifest:ManifestDraft, command:ModelEdit, newId:()=>string):DraftEditResult {
  if(command.kind==='changeField')return editField(manifest,command.entity,command.field,command.command);
  const value=structuredClone(manifest);
  const {entities}=value;
  const reject=(error:string):DraftEditResult=>({ok:false,error});
  if(command.kind==='addEntity') {
    const name=command.name.trim();
    if(!modelName.test(name))return reject('Tên entity phải là PascalCase.');
    if(entities.some(entity=>entity.name.toLowerCase()===name.toLowerCase()))return reject('Entity đã tồn tại.');
    const extraFields=(command.fields??[]).map(f=>({
      id:newId(),name:f.name,type:f.type,required:f.required,
      ...(f.unique?{unique:true}:{})
    }));
    entities.push({name,primaryKey:'Id',fields:[{id:newId(),name:'Id',type:'uuid',required:true},...extraFields]});
  } else if(command.kind==='addField') {
    const entity=entities.find(item=>item.name===command.entity);
    const name=command.name.trim();
    if(!entity)return reject('Chọn entity trước khi thêm field.');
    if(!modelName.test(name))return reject('Tên field phải là PascalCase.');
    if(entity.fields.some(item=>item.name.toLowerCase()===name.toLowerCase()))
      return reject('Field đã tồn tại trong entity.');
    entity.fields.push(command.unique
      ? {id:newId(),name,type:command.type,required:command.required,unique:true}
      : {id:newId(),name,type:command.type,required:command.required});
  } else if(command.kind==='removeRelationship') {
    const before=value.relationships?.length??0;
    value.relationships=(value.relationships??[]).filter(item=>item.name!==command.name);
    if(value.relationships.length===before)return reject('Relationship không còn trong draft.');
  } else {
    const input=command.relationship;
    const name=input.name.trim();
    if(entities.length<2)return reject('Cần ít nhất hai entity để tạo relationship.');
    if(!modelName.test(name))return reject('Tên relationship phải là PascalCase.');
    if(value.relationships?.some(item=>item.name.toLowerCase()===name.toLowerCase()))
      return reject('Relationship đã tồn tại.');
    const {from,to,cardinality}=input;
    if(!from||!to||from===to||![from,to].every(endpoint=>entities.some(item=>item.name===endpoint)))
      return reject('Relationship phải nối hai entity khác nhau.');
    const foreignKey=input.foreignKey?.trim()??'';
    const joinTable=input.joinTable?.trim()??'';
    if(cardinality==='manyToMany'&&!/^[A-Za-z_][A-Za-z0-9_]*$/.test(joinTable))
      return reject('Tên join table không hợp lệ.');
    const inverseName=input.inverseName?.trim()??'';
    if(inverseName&&!modelName.test(inverseName))return reject('Inverse name phải là PascalCase.');
    const relationship:Relationship={name,from,to,cardinality,onDelete:'restrict'};
    if(cardinality==='manyToMany')relationship.joinTable=joinTable;
    else {
      const dependent=dependentEntity(relationship);
      if(!entities.find(item=>item.name===dependent)?.fields.some(field=>field.name===foreignKey))
        return reject('Foreign key phải là field có sẵn của '+dependent+'.');
      relationship.foreignKey=foreignKey;
    }
    if(inverseName)relationship.inverseName=inverseName;
    value.relationships=[...(value.relationships??[]),relationship];
  }
  return {ok:true,value};
}
