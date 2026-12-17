import { useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { DataTable } from '../../shared/ui/DataTable';
import type { DataTableColumn } from '../../shared/ui/DataTable';
import { FormField } from '../../shared/ui/FormField';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';

export interface LifecycleState {
  id: string;
  terminal?: boolean;
  terminalErrorCode?: string;
}

export interface LifecycleTransition {
  id: string;
  fromStateId: string;
  toStateId: string;
  triggerId: string;
  guardIds?: string[];
}

export interface EntityWorkflow {
  id: string;
  name: string;
  entityId: string;
  statusType: string;
  stateField: string;
  initialStateId: string;
  states: LifecycleState[];
  transitions: LifecycleTransition[];
}

export function addWorkflowTransition(
  workflows: readonly EntityWorkflow[],
  workflowId: string,
  transition: LifecycleTransition,
): { ok: true; workflows: EntityWorkflow[] } | { ok: false; error: string } {
  const target = workflows.find(w => w.id === workflowId);
  if (!target) return { ok: false, error: 'Workflow not found.' };
  const stateIds = new Set(target.states.map(s => s.id));
  if (!stateIds.has(transition.fromStateId) || !stateIds.has(transition.toStateId)) {
    return { ok: false, error: 'Transition states must exist in workflow states.' };
  }
  if (!transition.id.trim() || !transition.triggerId.trim()) {
    return { ok: false, error: 'Transition ID and trigger ID are required.' };
  }
  if (target.transitions.some(t => t.id === transition.id.trim())) {
    return { ok: false, error: `Transition '${transition.id.trim()}' already exists.` };
  }
  const updated = workflows.map(w =>
    w.id === workflowId
      ? {
          ...w,
          transitions: [
            ...w.transitions,
            {
              id: transition.id.trim().toUpperCase(),
              fromStateId: transition.fromStateId,
              toStateId: transition.toStateId,
              triggerId: transition.triggerId.trim(),
              guardIds: transition.guardIds ?? [],
            },
          ],
        }
      : w,
  );
  return { ok: true, workflows: updated };
}

interface LifecycleDesignerViewProps {
  model: Record<string, unknown> | null;
  canEdit: boolean;
  busy: boolean;
  onApplyDraft: (nextJson: string) => void;
}

export function LifecycleDesignerView({ model, canEdit, busy, onApplyDraft }: LifecycleDesignerViewProps) {
  const { locale } = usePreferences();
  const isVi = locale === 'vi';
  const workflows = useMemo(
    () => (Array.isArray(model?.workflows) ? (model.workflows as EntityWorkflow[]) : []),
    [model],
  );
  const [selectedId, setSelectedId] = useState('');
  const activeWorkflow = workflows.find(w => w.id === selectedId) ?? workflows[0] ?? null;

  const [transitionId, setTransitionId] = useState('');
  const [fromStateId, setFromStateId] = useState('');
  const [toStateId, setToStateId] = useState('');
  const [triggerId, setTriggerId] = useState('');
  const [error, setError] = useState('');

  const effectiveFrom = fromStateId || activeWorkflow?.states[0]?.id || '';
  const effectiveTo = toStateId || activeWorkflow?.states[1]?.id || activeWorkflow?.states[0]?.id || '';

  function handleAddTransition(event: FormEvent) {
    event.preventDefault();
    if (!model || !activeWorkflow || !canEdit || busy) return;
    setError('');
    const result = addWorkflowTransition(workflows, activeWorkflow.id, {
      id: transitionId,
      fromStateId: effectiveFrom,
      toStateId: effectiveTo,
      triggerId,
    });
    if (!result.ok) {
      setError(result.error);
      return;
    }
    onApplyDraft(JSON.stringify({ ...model, workflows: result.workflows }, null, 2));
    setTransitionId('');
    setTriggerId('');
  }

  const transitionColumns: readonly DataTableColumn<LifecycleTransition>[] = [
    { key: 'id', header: 'ID', render: row => <strong>{row.id}</strong> },
    { key: 'from', header: 'From', render: row => <Badge tone="neutral">{row.fromStateId}</Badge> },
    { key: 'to', header: 'To', render: row => <Badge tone="success">{row.toStateId}</Badge> },
    { key: 'trigger', header: 'Trigger', render: row => <span>{row.triggerId}</span> },
  ];

  return (
    <div className="bf-form-stack">
      <StatusMessage kind="error" message={error} />
      <Panel heading={isVi ? 'Entity Lifecycle (Business IR workflows)' : 'Entity Lifecycle (Business IR workflows)'}>
        {workflows.length === 0 ? (
          <p className="muted" role="status">
            {isVi ? 'Chưa có workflow nào được khai báo trong Business IR.' : 'No entity workflows declared in Business IR.'}
          </p>
        ) : (
          <div className="bf-form-stack">
            <label htmlFor="bf-lifecycle-select">
              <span>{isVi ? 'Workflow' : 'Workflow'}</span>
              <select
                id="bf-lifecycle-select"
                value={activeWorkflow?.id ?? ''}
                onChange={e => setSelectedId(e.target.value)}
              >
                {workflows.map(w => (
                  <option key={w.id} value={w.id}>
                    {w.name} ({w.entityId}.{w.stateField})
                  </option>
                ))}
              </select>
            </label>

            {activeWorkflow && (
              <>
                <div>
                  <Badge tone="neutral">Initial: {activeWorkflow.initialStateId}</Badge>{' '}
                  {activeWorkflow.states.map(s => (
                    <span key={s.id} style={{ marginRight: 6 }}>
                      <Badge tone={s.terminal ? 'warning' : 'neutral'}>
                        {s.id}{s.terminal ? ' (terminal)' : ''}
                      </Badge>
                    </span>
                  ))}
                </div>

                <DataTable
                  caption={isVi ? 'Danh sách chuyển trạng thái' : 'Lifecycle transitions'}
                  hideCaption
                  columns={transitionColumns}
                  rows={activeWorkflow.transitions}
                  rowKey={row => row.id}
                  emptyMessage={isVi ? 'Chưa có transition.' : 'No transitions declared.'}
                />

                {canEdit && (
                  <form onSubmit={e => handleAddTransition(e)} className="bf-form-stack">
                    <FormField
                      id="bf-lc-tr-id"
                      label="Transition ID"
                      required
                      value={transitionId}
                      onValueChange={setTransitionId}
                      placeholder="e.g. ARCHIVE"
                    />
                    <label htmlFor="bf-lc-from">
                      <span>From State</span>
                      <select id="bf-lc-from" value={effectiveFrom} onChange={e => setFromStateId(e.target.value)}>
                        {activeWorkflow.states.map(s => <option key={s.id} value={s.id}>{s.id}</option>)}
                      </select>
                    </label>
                    <label htmlFor="bf-lc-to">
                      <span>To State</span>
                      <select id="bf-lc-to" value={effectiveTo} onChange={e => setToStateId(e.target.value)}>
                        {activeWorkflow.states.map(s => <option key={s.id} value={s.id}>{s.id}</option>)}
                      </select>
                    </label>
                    <FormField
                      id="bf-lc-trigger"
                      label="Trigger ID"
                      required
                      value={triggerId}
                      onValueChange={setTriggerId}
                      placeholder="e.g. CRM.LEADS.ARCHIVE"
                    />
                    <div>
                      <Button
                        label={isVi ? 'Thêm transition vào draft' : 'Add transition to draft'}
                        type="submit"
                        disabled={busy}
                      />
                    </div>
                  </form>
                )}
              </>
            )}
          </div>
        )}
      </Panel>
    </div>
  );
}
