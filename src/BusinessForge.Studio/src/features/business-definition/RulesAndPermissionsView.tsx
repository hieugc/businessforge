import { useId, useState } from 'react';
import type { ManifestDraft } from '../entity-designer/model-draft';
import { Button } from '../../shared/ui/Button';
import { DataTable } from '../../shared/ui/DataTable';
import { FormField } from '../../shared/ui/FormField';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { Tabs } from '../../shared/ui/Tabs';
import {
  findCreateInputMismatches,
  suggestFeatureDefaults,
  suggestFeatureFromName,
  suggestRuleDefaults,
  syncCreateFeatureInputs,
  toggleDesignerGrant,
  upsertDesignerFeature,
  upsertDesignerRule,
  type DesignerGrantInput,
} from './business-forms-draft';
import { BusinessRuleInventory, DeclaredPermissionInventory } from './BusinessDefinitionInventory';

export type RulesSubTab = 'features' | 'rules' | 'permissions';

export interface RulesAndPermissionsViewProps {
  model: ManifestDraft;
  activeTab: RulesSubTab;
  canEdit: boolean;
  busy: boolean;
  revisionLabel: string;
  digest: string;
  onSelectTab: (tab: RulesSubTab) => void;
  onApplyDraft: (nextJson: string) => void;
}

export function RulesAndPermissionsView({
  model, activeTab, canEdit, busy, revisionLabel, digest, onSelectTab, onApplyDraft,
}: RulesAndPermissionsViewProps) {
  const id = useId();
  const firstEntity = model.entities[0]?.name ?? '';
  const firstField = model.entities[0]?.fields[0]?.id ?? model.entities[0]?.fields[0]?.name ?? '';
  const featureList = (model.features ?? []) as Array<Record<string, unknown>>;
  const firstFeature = (featureList[0]?.id as string | undefined) ?? '';

  const initialFeat = suggestFeatureDefaults(firstEntity, 'query');
  const initialRule = suggestRuleDefaults(firstEntity, firstField, 'required');

  const [error, setError] = useState('');
  const [editingFeatId, setEditingFeatId] = useState<string | null>(null);
  const [featId, setFeatId] = useState(initialFeat.id);
  const [featName, setFeatName] = useState(initialFeat.name);
  const [featEntity, setFeatEntity] = useState(firstEntity);
  const [featKind, setFeatKind] = useState<'query' | 'crud'>('query');
  const [featPath, setFeatPath] = useState(initialFeat.path);
  const [featOpId, setFeatOpId] = useState(initialFeat.operationId);

  const [editingRuleId, setEditingRuleId] = useState<string | null>(null);
  const [ruleId, setRuleId] = useState(initialRule.id);
  const [ruleEntity, setRuleEntity] = useState(firstEntity);
  const [ruleField, setRuleField] = useState(firstField);
  const [ruleKind, setRuleKind] = useState<'required' | 'email' | 'minimum' | 'maximum'>('required');
  const [ruleOperand, setRuleOperand] = useState('0');
  const [ruleCode, setRuleCode] = useState(initialRule.errorCode);
  const [ruleMsg, setRuleMsg] = useState(initialRule.message);

  const [grantRole, setGrantRole] = useState<DesignerGrantInput['roleId']>('Editor');
  const [grantFeature, setGrantFeature] = useState(firstFeature);
  const [grantAction, setGrantAction] = useState<DesignerGrantInput['action']>('Create');

  const selectedRuleEntity = model.entities.find((e) => e.name === (ruleEntity || firstEntity));
  const createMismatches = findCreateInputMismatches(model);

  function applyFeatureSuggestion(nextEntity: string, nextKind: 'query' | 'crud') {
    if (!nextEntity) return;
    const s = suggestFeatureDefaults(nextEntity, nextKind);
    setEditingFeatId(null);
    setFeatId(s.id);
    setFeatName(s.name);
    setFeatPath(s.path);
    setFeatOpId(s.operationId);
  }

  function handleFeatureNameChange(nextName: string) {
    setFeatName(nextName);
    if (!editingFeatId) {
      const s = suggestFeatureFromName(featEntity || firstEntity, featKind, nextName);
      setFeatId(s.id);
      setFeatOpId(s.operationId);
    }
  }

  function loadFeatureForEdit(row: Record<string, unknown>) {
    const api = (row.api as Record<string, unknown> | undefined) ?? {};
    const existingId = String(row.id ?? '');
    setEditingFeatId(existingId);
    setFeatId(existingId);
    setFeatName(String(row.name ?? ''));
    setFeatEntity(String(row.entityId ?? firstEntity));
    setFeatKind(row.kind === 'crud' ? 'crud' : 'query');
    setFeatPath(String(api.path ?? '/api/'));
    setFeatOpId(String(api.operationId ?? ''));
  }

  function applyRuleSuggestion(nextEntity: string, nextField: string, nextKind: 'required' | 'email' | 'minimum' | 'maximum', nextOp: string) {
    if (editingRuleId) return;
    const s = suggestRuleDefaults(nextEntity, nextField, nextKind, Number(nextOp) || 0);
    setRuleId(s.id);
    setRuleCode(s.errorCode);
    setRuleMsg(s.message);
  }

  function loadRuleForEdit(rule: Record<string, unknown>) {
    const existingId = String(rule.id ?? '');
    setEditingRuleId(existingId);
    setRuleId(existingId);
    setRuleEntity(String(rule.entityId ?? firstEntity));
    setRuleField(String(rule.fieldId ?? firstField));
    const kind = (rule.kind as 'required' | 'email' | 'minimum' | 'maximum') ?? 'required';
    setRuleKind(kind);
    setRuleOperand(String(rule.operand ?? '0'));
    setRuleCode(String(rule.errorCode ?? ''));
    setRuleMsg(String(rule.message ?? ''));
  }

  function applyResult(res: ReturnType<typeof upsertDesignerFeature>) {
    if (!res.ok) {
      setError(res.error);
      return;
    }
    setError('');
    onApplyDraft(JSON.stringify(res.value, null, 2));
  }

  return (
    <div className="bf-canvas-board-wrap" data-tour="business-workbench">
      <div className="bf-canvas-board">
        <div className="bf-canvas-subnav">
          <Tabs
            label="Features & Rules"
            idBase={id + '-rules-tabs'}
            activeId={activeTab}
            items={[
              { id: 'features', label: `Features (${featureList.length})` },
              { id: 'rules', label: `Validation Rules (${(model.rules ?? []).length})` },
              { id: 'permissions', label: `Roles & Permissions (${(model.roles ?? []).length})` },
            ]}
            onChange={onSelectTab}
          />
          <div className="revision-meta">
            <span>Revision: {revisionLabel}</span>
            <span>SHA: {digest.slice(0, 12)}…</span>
          </div>
        </div>

        <StatusMessage kind="error" message={error} />

        {activeTab === 'features' && (
          <div className="bf-workbench-feature-layout">
            <div className="bf-workbench-feature-editor">
              {createMismatches.map((m) => (
                <div key={m.featureId} role="status" className="panel designer-panel" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '8px', flexWrap: 'wrap' }}>
                  <span>
                    <strong>{m.featureId}</strong> (<code>POST {m.path}</code>) thiếu trường so với {m.entityId}:{' '}
                    <code>{m.missingFields.join(', ')}</code>
                  </span>
                  <Button
                    size="sm"
                    variant="secondary"
                    disabled={!canEdit || busy}
                    label="Đồng bộ input POST theo Entity"
                    onActivate={() => applyResult(syncCreateFeatureInputs(model, m.featureId))}
                  />
                </div>
              ))}
              <Panel heading="Declared features">
                <DataTable
                  caption="Features declared in the Business Definition"
                  rows={featureList}
                  rowKey={(row) => String(row.id ?? Math.random())}
                  emptyMessage="No features declared yet."
                  columns={[
                    { key: 'name', header: 'Name', render: (row) => String(row.name ?? '') },
                    { key: 'entity', header: 'Entity', render: (row) => String(row.entityId ?? '') },
                    { key: 'endpoint', header: 'Endpoint', render: (row) => {
                      const api = row.api as Record<string, unknown> | undefined;
                      const fallbackMethod = row.kind === 'crud' || row.kind === 'command' ? 'POST' : 'GET';
                      const method = String(api?.method ?? row.method ?? fallbackMethod);
                      const path = String(api?.path ?? row.path ?? '');
                      return <code>{`${method} ${path}`}</code>;
                    } },
                    { key: 'actions', header: '', render: (row) => <Button size="sm" variant="quiet" label="Edit" onActivate={() => loadFeatureForEdit(row)} /> },
                  ]}
                />
              </Panel>
            </div>
            <aside aria-label="Feature editor">
              <section className="panel designer-panel">
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '8px' }}>
                  <h3>{editingFeatId ? 'Update Feature' : 'Add Feature'}</h3>
                  {editingFeatId && (
                    <Button size="sm" variant="quiet" label="+ New" onActivate={() => applyFeatureSuggestion(featEntity || firstEntity, featKind)} />
                  )}
                </div>
                <fieldset disabled={!canEdit || busy} className="bf-business-forms">
                  <label>Entity<select value={featEntity || firstEntity} onChange={(e) => { setFeatEntity(e.target.value); applyFeatureSuggestion(e.target.value, featKind); }}>
                    {model.entities.map((ent) => <option key={ent.name} value={ent.name}>{ent.name}</option>)}
                  </select></label>
                  <label>Kind<select value={featKind} onChange={(e) => { const k = e.target.value as 'query' | 'crud'; setFeatKind(k); applyFeatureSuggestion(featEntity || firstEntity, k); }}>
                    <option value="query">Query (GET)</option>
                    <option value="crud">Create Command (POST)</option>
                  </select></label>
                  <FormField id={id + '-feature-name'} label="Feature Name" value={featName} onValueChange={handleFeatureNameChange} placeholder="ListCadAssemblies" />
                  <FormField id={id + '-feature-path'} label="API Path" value={featPath} onValueChange={setFeatPath} placeholder="/api/cad-assemblies" />
                  <details>
                    <summary>Advanced (IDs)</summary>
                    <div className="bf-business-forms" style={{ marginTop: '8px' }}>
                      <FormField id={id + '-feature-id'} label="Feature ID" value={featId} onValueChange={setFeatId} readOnly={Boolean(editingFeatId)} />
                      <FormField id={id + '-feature-operation'} label="Operation ID" value={featOpId} onValueChange={setFeatOpId} />
                    </div>
                  </details>
                  <Button variant="primary" label={editingFeatId ? 'Update feature' : 'Save feature'} onActivate={() => applyResult(upsertDesignerFeature(model, {
                    id: featId, name: featName, entityId: featEntity || firstEntity,
                    kind: featKind, method: featKind === 'query' ? 'GET' : 'POST', path: featPath, operationId: featOpId,
                  }))} />
                </fieldset>
              </section>
            </aside>
          </div>
        )}

        {activeTab === 'rules' && (
          <div className="bf-workbench-feature-layout">
            <div className="bf-workbench-feature-editor">
              <BusinessRuleInventory rules={model.rules} onSelectRule={loadRuleForEdit} />
            </div>
            <aside aria-label="Validation rule editor">
              <section className="panel designer-panel">
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '8px' }}>
                  <h3>{editingRuleId ? 'Update Rule' : 'Add Rule'}</h3>
                  {editingRuleId && (
                    <Button size="sm" variant="quiet" label="+ New" onActivate={() => {
                      setEditingRuleId(null);
                      const ent = ruleEntity || firstEntity;
                      const fld = ruleField || firstField;
                      const s = suggestRuleDefaults(ent, fld, ruleKind, Number(ruleOperand) || 0);
                      setRuleId(s.id); setRuleCode(s.errorCode); setRuleMsg(s.message);
                    }} />
                  )}
                </div>
                <fieldset disabled={!canEdit || busy} className="bf-business-forms">
                  <label>Entity<select value={ruleEntity || firstEntity} onChange={(e) => {
                    const nextEnt = e.target.value;
                    const nextFld = model.entities.find((ent) => ent.name === nextEnt)?.fields[0]?.name ?? '';
                    setRuleEntity(nextEnt);
                    setRuleField(nextFld);
                    applyRuleSuggestion(nextEnt, nextFld, ruleKind, ruleOperand);
                  }}>
                    {model.entities.map((ent) => <option key={ent.name} value={ent.name}>{ent.name}</option>)}
                  </select></label>
                  <label>Field<select value={ruleField || selectedRuleEntity?.fields[0]?.name || ''} onChange={(e) => {
                    setRuleField(e.target.value);
                    applyRuleSuggestion(ruleEntity || firstEntity, e.target.value, ruleKind, ruleOperand);
                  }}>
                    {(selectedRuleEntity?.fields ?? []).map((f) => <option key={f.id ?? f.name} value={f.id ?? f.name}>{f.name}</option>)}
                  </select></label>
                  <label>Rule Kind<select value={ruleKind} onChange={(e) => {
                    const nextKind = e.target.value as 'required' | 'email' | 'minimum' | 'maximum';
                    setRuleKind(nextKind);
                    applyRuleSuggestion(ruleEntity || firstEntity, ruleField || firstField, nextKind, ruleOperand);
                  }}>
                    <option value="required">required</option>
                    <option value="email">email</option>
                    <option value="minimum">minimum</option>
                    <option value="maximum">maximum</option>
                  </select></label>
                  {(ruleKind === 'minimum' || ruleKind === 'maximum') && (
                    <FormField id={id + '-rule-operand'} label="Operand" type="number" value={ruleOperand} onValueChange={(val) => {
                      setRuleOperand(val);
                      applyRuleSuggestion(ruleEntity || firstEntity, ruleField || firstField, ruleKind, val);
                    }} />
                  )}
                  <FormField id={id + '-rule-message'} label="Message" value={ruleMsg} onValueChange={setRuleMsg} placeholder="Title is required" />
                  <details>
                    <summary>Advanced (IDs)</summary>
                    <div className="bf-business-forms" style={{ marginTop: '8px' }}>
                      <FormField id={id + '-rule-id'} label="Rule ID" value={ruleId} onValueChange={setRuleId} readOnly={Boolean(editingRuleId)} />
                      <FormField id={id + '-rule-code'} label="Error Code" value={ruleCode} onValueChange={setRuleCode} />
                    </div>
                  </details>
                  <Button variant="primary" label={editingRuleId ? 'Update rule' : 'Save rule'} onActivate={() => applyResult(upsertDesignerRule(model, {
                    id: ruleId, entityId: ruleEntity || firstEntity,
                    fieldId: ruleField || selectedRuleEntity?.fields[0]?.id || selectedRuleEntity?.fields[0]?.name || '',
                    kind: ruleKind, operand: Number(ruleOperand), errorCode: ruleCode, message: ruleMsg,
                  }))} />
                </fieldset>
                <div className="bf-insp-group" style={{ marginTop: '12px' }}>
                  <h4>Condition preview</h4>
                  <code>
                    {`${ruleEntity || firstEntity}.${ruleField || selectedRuleEntity?.fields[0]?.name || 'field'} · ${ruleKind}${(ruleKind === 'minimum' || ruleKind === 'maximum') ? ` (${ruleOperand})` : ''}`}
                  </code>
                  <StatusMessage kind="status" message={ruleMsg || 'Validation message preview'} />
                </div>
              </section>
            </aside>
          </div>
        )}

        {activeTab === 'permissions' && (
          <div className="bf-workbench-feature-layout">
            <div className="bf-workbench-feature-editor">
              <DeclaredPermissionInventory model={model} />
            </div>
            <aside aria-label="Role grant editor">
              <section className="panel designer-panel">
                <h3>Toggle Role Grant</h3>
                <fieldset disabled={!canEdit || busy} className="bf-business-forms">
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
              </section>
            </aside>
          </div>
        )}
      </div>
    </div>
  );
}
