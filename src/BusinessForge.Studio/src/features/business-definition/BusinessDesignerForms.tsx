import { useId, useState } from 'react';
import type { ManifestDraft } from '../entity-designer/model-draft';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import {
  toggleDesignerGrant,
  upsertDesignerFeature,
  upsertDesignerRule,
  type DesignerGrantInput,
} from './business-forms-draft';

interface BusinessDesignerFormsProps {
  model: ManifestDraft;
  canEdit: boolean;
  busy: boolean;
  onApplyDraft: (nextJson: string) => void;
}

export function BusinessDesignerForms({ model, canEdit, busy, onApplyDraft }: BusinessDesignerFormsProps) {
  const id = useId();
  const firstEntity = model.entities[0]?.name ?? '';
  const firstFeature = ((model.features ?? [])[0] as Record<string, unknown> | undefined)?.id as string | undefined ?? '';
  const [error, setError] = useState('');
  const [featId, setFeatId] = useState('');
  const [featName, setFeatName] = useState('');
  const [featEntity, setFeatEntity] = useState(firstEntity);
  const [featKind, setFeatKind] = useState<'query' | 'crud'>('query');
  const [featPath, setFeatPath] = useState('/api/');
  const [featOpId, setFeatOpId] = useState('');

  const [ruleId, setRuleId] = useState('');
  const [ruleEntity, setRuleEntity] = useState(firstEntity);
  const [ruleField, setRuleField] = useState('');
  const [ruleKind, setRuleKind] = useState<'required' | 'email' | 'minimum' | 'maximum'>('required');
  const [ruleOperand, setRuleOperand] = useState('0');
  const [ruleCode, setRuleCode] = useState('');
  const [ruleMsg, setRuleMsg] = useState('');

  const [grantRole, setGrantRole] = useState<DesignerGrantInput['roleId']>('Editor');
  const [grantFeature, setGrantFeature] = useState(firstFeature);
  const [grantAction, setGrantAction] = useState<DesignerGrantInput['action']>('Create');

  const selectedRuleEntity = model.entities.find((e) => e.name === (ruleEntity || firstEntity));
  const featureList = (model.features ?? []) as Array<Record<string, unknown>>;

  function applyResult(res: ReturnType<typeof upsertDesignerFeature>) {
    if (!res.ok) {
      setError(res.error);
      return;
    }
    setError('');
    onApplyDraft(JSON.stringify(res.value, null, 2));
  }

  return (
    <section className="panel designer-panel" aria-label="Business Designer Forms">
      <h3>Features, Rules &amp; Permissions Form</h3>
      <StatusMessage kind="error" message={error} />

      <div className="bf-business-forms">
        <fieldset disabled={!canEdit || busy}>
          <legend>Add / Update Feature</legend>
          <FormField id={id + '-feature-id'} label="Feature ID" value={featId} onValueChange={setFeatId} placeholder="LIB.BOOKS.LIST" />
          <FormField id={id + '-feature-name'} label="Feature Name" value={featName} onValueChange={setFeatName} placeholder="ListBooks" />
          <label>Entity<select value={featEntity || firstEntity} onChange={(e) => setFeatEntity(e.target.value)}>
            {model.entities.map((ent) => <option key={ent.name} value={ent.name}>{ent.name}</option>)}
          </select></label>
          <label>Kind<select value={featKind} onChange={(e) => setFeatKind(e.target.value as 'query' | 'crud')}>
            <option value="query">Query (GET)</option>
            <option value="crud">Create Command (POST)</option>
          </select></label>
          <FormField id={id + '-feature-path'} label="API Path" value={featPath} onValueChange={setFeatPath} placeholder="/api/books" />
          <FormField id={id + '-feature-operation'} label="Operation ID" value={featOpId} onValueChange={setFeatOpId} placeholder="lib_books_list" />
          <Button label="Save feature" onActivate={() => applyResult(upsertDesignerFeature(model, {
            id: featId, name: featName, entityId: featEntity || firstEntity,
            kind: featKind, method: featKind === 'query' ? 'GET' : 'POST', path: featPath, operationId: featOpId,
          }))} />
        </fieldset>

        <fieldset disabled={!canEdit || busy}>
          <legend>Add / Update Rule</legend>
          <FormField id={id + '-rule-id'} label="Rule ID" value={ruleId} onValueChange={setRuleId} placeholder="BOOK_TITLE_REQ" />
          <label>Entity<select value={ruleEntity || firstEntity} onChange={(e) => setRuleEntity(e.target.value)}>
            {model.entities.map((ent) => <option key={ent.name} value={ent.name}>{ent.name}</option>)}
          </select></label>
          <label>Field<select value={ruleField || selectedRuleEntity?.fields[0]?.name || ''} onChange={(e) => setRuleField(e.target.value)}>
            {(selectedRuleEntity?.fields ?? []).map((f) => <option key={f.id ?? f.name} value={f.id ?? f.name}>{f.name}</option>)}
          </select></label>
          <label>Rule Kind<select value={ruleKind} onChange={(e) => setRuleKind(e.target.value as 'required' | 'email' | 'minimum' | 'maximum')}>
            <option value="required">required</option>
            <option value="email">email</option>
            <option value="minimum">minimum</option>
            <option value="maximum">maximum</option>
          </select></label>
          {(ruleKind === 'minimum' || ruleKind === 'maximum') && (
            <label>Operand<input type="number" value={ruleOperand} onChange={(e) => setRuleOperand(e.target.value)} /></label>
          )}
          <FormField id={id + '-rule-code'} label="Error Code" value={ruleCode} onValueChange={setRuleCode} placeholder="TITLE_REQUIRED" />
          <FormField id={id + '-rule-message'} label="Message" value={ruleMsg} onValueChange={setRuleMsg} placeholder="Title is required" />
          <Button label="Save rule" onActivate={() => applyResult(upsertDesignerRule(model, {
            id: ruleId, entityId: ruleEntity || firstEntity,
            fieldId: ruleField || selectedRuleEntity?.fields[0]?.id || selectedRuleEntity?.fields[0]?.name || '',
            kind: ruleKind, operand: Number(ruleOperand), errorCode: ruleCode, message: ruleMsg,
          }))} />
        </fieldset>

        <fieldset disabled={!canEdit || busy}>
          <legend>Toggle Role Grant</legend>
          <label>Role<select value={grantRole} onChange={(e) => setGrantRole(e.target.value as DesignerGrantInput['roleId'])}>
            <option value="Viewer">Viewer</option>
            <option value="Editor">Editor</option>
            <option value="Admin">Admin</option>
          </select></label>
          <label>Feature<select value={grantFeature || firstFeature} onChange={(e) => setGrantFeature(e.target.value)}>
            {featureList.map((f) => <option key={String(f.id)} value={String(f.id)}>{String(f.id)}</option>)}
          </select></label>
          <label>Action<select value={grantAction} onChange={(e) => setGrantAction(e.target.value as DesignerGrantInput['action'])}>
            <option value="List">List</option>
            <option value="Read">Read</option>
            <option value="Create">Create</option>
            <option value="Update">Update</option>
            <option value="Delete">Delete</option>
          </select></label>
          <Button label="Toggle grant" variant="secondary" onActivate={() => applyResult(toggleDesignerGrant(model, {
            roleId: grantRole, featureId: grantFeature || firstFeature, action: grantAction, scopeKind: 'workspace',
          }))} />
        </fieldset>
      </div>
    </section>
  );
}
