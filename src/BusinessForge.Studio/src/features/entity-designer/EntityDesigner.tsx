import React,{useId,useRef,useState} from 'react';
import {Button} from '../../shared/ui/Button';
import {FormField} from '../../shared/ui/FormField';
import {dependentEntity} from './model-draft';
import type {FieldCommand,ManifestDraft,ModelEdit,Relationship} from './model-draft';
import {RelationshipGraph} from './RelationshipGraph';

export type FieldRename = {entity:string;field:string;next:string};

export interface EntityDesignerProps {
  model:ManifestDraft|null;
  visible:boolean;
  canEdit:boolean;
  busy:boolean;
  renaming:FieldRename|null;
  setRenaming:(value:FieldRename|null)=>void;
  onEdit:(command:ModelEdit)=>boolean;
}

export function EntityDesigner({
  model,visible,canEdit,busy,renaming,setRenaming,onEdit,
}:EntityDesignerProps) {
  const fieldsId=useId();
  const [entityName,setEntityName]=useState('');
  const [fieldEntity,setFieldEntity]=useState('');
  const [fieldName,setFieldName]=useState('');
  const [fieldType,setFieldType]=useState('string');
  const [fieldRequired,setFieldRequired]=useState(false);
  const [relationshipName,setRelationshipName]=useState('');
  const [relationshipFrom,setRelationshipFrom]=useState('');
  const [relationshipTo,setRelationshipTo]=useState('');
  const [relationshipCardinality,setRelationshipCardinality]=useState<Relationship['cardinality']>('oneToMany');
  const [relationshipForeignKey,setRelationshipForeignKey]=useState('');
  const [relationshipJoinTable,setRelationshipJoinTable]=useState('');
  const [inverseName,setInverseName]=useState('');
  const relationshipNameInput=useRef<HTMLInputElement>(null);
  // Keep unsubmitted form fields while the operator switches tabs or repairs JSON.
  if(!visible||!model)return null;
  const {entities}=model;
  const relationships=model.relationships??[];
  const selectedFieldEntity=fieldEntity||entities[0]?.name||'';
  const relationshipFromValue=relationshipFrom||entities[0]?.name||'';
  const relationshipToValue=relationshipTo||entities[1]?.name||'';

  function addEntity(event:React.FormEvent) {
    event.preventDefault();
    if(onEdit({kind:'addEntity',name:entityName}))setEntityName('');
  }
  function addField(event:React.FormEvent) {
    event.preventDefault();
    if(onEdit({kind:'addField',entity:selectedFieldEntity,name:fieldName,type:fieldType,required:fieldRequired}))
      setFieldName('');
  }
  function applyFieldEdit(entity:string,field:string,command:FieldCommand) {
    onEdit({kind:'changeField',entity,field,command});
  }
  function prefillRelationship(from:string,to:string) {
    setRelationshipFrom(from);setRelationshipTo(to);setRelationshipForeignKey('');
    relationshipNameInput.current?.focus();
  }
  function addRelationship(event:React.FormEvent) {
    event.preventDefault();
    if(onEdit({
      kind:'addRelationship',
      relationship:{
        name:relationshipName,from:relationshipFromValue,to:relationshipToValue,
        cardinality:relationshipCardinality,foreignKey:relationshipForeignKey,
        joinTable:relationshipJoinTable,inverseName,
      },
    })) {
      setRelationshipName('');setRelationshipForeignKey('');setRelationshipJoinTable('');setInverseName('');
    }
  }
  return <div className="designer-grid">
        <section className="panel designer-panel">
          <div className="section-heading"><div><h2>Entities</h2><p>{entities.length} entities · {entities.reduce((sum,item)=>sum+item.fields.length,0)} fields</p></div></div>
          {canEdit&&<form className="inline-form" onSubmit={addEntity}>
            <FormField id={fieldsId+"-entity"} label="New entity" value={entityName} onValueChange={setEntityName} placeholder="e.g. Invoice" required />
            <Button type="submit" disabled={busy} label="Add entity" />
          </form>}
          <div className="entity-list">
            {entities.map(entity=><article className="entity-card" key={entity.name}>
              <div className="entity-title"><strong>{entity.name}</strong><span>{entity.fields.length} fields</span></div>
              <div className="field-list">{entity.fields.map(field=><div className="field-row" key={field.id??field.name} aria-label={entity.name+'.'+field.name}>
                <span>{field.name}</span><code>{field.type}</code><small>{field.required?'Required':'Optional'}{field.unique?' · Unique':''}</small>
                {canEdit&&renaming?.entity===entity.name&&renaming.field===field.name?
                  <form onSubmit={event=>{event.preventDefault();applyFieldEdit(entity.name,field.name,{kind:'rename',name:renaming.next});}}>
                    <FormField id={fieldsId+"-rename"} label="Tên field mới" required value={renaming.next} onValueChange={next=>setRenaming({...renaming,next})} />
                    <Button type="submit" disabled={busy} label="Lưu tên" /><Button type="button" onActivate={()=>setRenaming(null)} variant="secondary" size="sm" label="Hủy" />
                  </form>:canEdit&&<>
                    <Button type="button" disabled={busy} ariaLabel={'Đổi tên '+entity.name+'.'+field.name} onActivate={()=>setRenaming({entity:entity.name,field:field.name,next:field.name})} variant="secondary" size="sm" label="Đổi tên" />
                    <Button type="button" disabled={busy} ariaLabel={'Xóa '+entity.name+'.'+field.name} onActivate={()=>applyFieldEdit(entity.name,field.name,{kind:'remove'})} variant="secondary" size="sm" label="Xóa" />
                  </>}
              </div>)}</div>
            </article>)}
          </div>
          {canEdit&&<form className="inline-form field-form" onSubmit={addField}>
            <label>Entity<select value={selectedFieldEntity} onChange={e=>setFieldEntity(e.target.value)} required>
              {entities.map(entity=><option key={entity.name} value={entity.name}>{entity.name}</option>)}
            </select></label>
            <FormField id={fieldsId+"-field"} label="Field" value={fieldName} onValueChange={setFieldName} placeholder="e.g. Email" required />
            <label>Type<select value={fieldType} onChange={e=>setFieldType(e.target.value)}>
              {['uuid','string','bool','byte','short','int','long','float','double','decimal','date','time','datetime','bytes'].map(type=><option key={type}>{type}</option>)}
            </select></label>
            <label className="check-label"><input type="checkbox" checked={fieldRequired} onChange={e=>setFieldRequired(e.target.checked)} />Required</label>
            <Button type="submit" disabled={busy||!entities.length} label="Add field" />
          </form>}
        </section>
        <section className="panel designer-panel">
          <h2>Relationships</h2><p>{relationships.length} relationships defined</p>
          <RelationshipGraph entities={entities} relationships={relationships}
            onConnect={canEdit&&!busy?prefillRelationship:undefined} />
          <div className="relationship-list">{relationships.map(item=><div className="relationship-row" key={item.name}>
            <strong>{item.name}</strong><span>{item.from} → {item.to}</span><code>{item.cardinality}</code>
            {item.foreignKey&&<span>FK: {dependentEntity(item)}.{item.foreignKey}</span>}{item.inverseName&&<span>Inverse: {item.inverseName}</span>}
          </div>)}</div>
          {canEdit&&<form className="relationship-form" onSubmit={addRelationship}>
            <FormField id={fieldsId+"-relationship"} label="Name" inputRef={relationshipNameInput} value={relationshipName} onValueChange={setRelationshipName} placeholder="e.g. LeadContacts" required />
            <div className="form-two">
              <label>From<select aria-label="From" value={relationshipFromValue} onChange={e=>setRelationshipFrom(e.target.value)} required>
                {entities.map(entity=><option key={entity.name}>{entity.name}</option>)}
              </select></label>
              <label>To<select aria-label="To" value={relationshipToValue} onChange={e=>setRelationshipTo(e.target.value)} required>
                {entities.map(entity=><option key={entity.name}>{entity.name}</option>)}
              </select></label>
            </div>
            <label>Cardinality<select value={relationshipCardinality} onChange={e=>setRelationshipCardinality(e.target.value as Relationship['cardinality'])}>
              <option value="oneToOne">One to one</option><option value="oneToMany">One to many</option>
              <option value="manyToOne">Many to one</option><option value="manyToMany">Many to many</option>
            </select></label>
            {relationshipCardinality==='manyToMany'
              ? <FormField id={fieldsId+"-join-table"} label="Join table" value={relationshipJoinTable} onValueChange={setRelationshipJoinTable} required />
              : <FormField id={fieldsId+"-foreign-key"} label="Foreign key" value={relationshipForeignKey} onValueChange={setRelationshipForeignKey} placeholder="e.g. LeadId" required />}
            <FormField id={fieldsId+"-inverse"} label="Inverse name" value={inverseName} onValueChange={setInverseName} />
            <Button type="submit" disabled={busy||entities.length<2} label="Add relationship" />
          </form>}
        </section>
  </div>;
}
