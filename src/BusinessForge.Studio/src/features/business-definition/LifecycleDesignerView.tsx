import { useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import '@xyflow/react/dist/style.css';
import { Background, Controls, MiniMap, ReactFlow, type Connection } from '@xyflow/react';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { DataTable } from '../../shared/ui/DataTable';
import type { DataTableColumn } from '../../shared/ui/DataTable';
import { FormField } from '../../shared/ui/FormField';
import { FullscreenWorkspaceOverlay } from '../../shared/ui/studio-shell/FullscreenWorkspaceOverlay';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { addWorkflowState, addWorkflowTransition } from './lifecycle-designer';
import type { EntityWorkflow, LifecycleState, LifecycleTransition } from './lifecycle-designer';
import { toLifecycleNodesAndEdges } from './lifecycle-graph';

export { addWorkflowState, addWorkflowTransition };
export type { EntityWorkflow, LifecycleState, LifecycleTransition };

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

  const [selectedStateId, setSelectedStateId] = useState('');
  const [fullscreen, setFullscreen] = useState(false);
  const [simStateOverride, setSimStateOverride] = useState('');
  const [simTrace, setSimTrace] = useState<string[]>([]);

  const [newStateId, setNewStateId] = useState('');
  const [newStateTerminal, setNewStateTerminal] = useState(false);

  const [transitionId, setTransitionId] = useState('');
  const [fromStateId, setFromStateId] = useState('');
  const [toStateId, setToStateId] = useState('');
  const [triggerId, setTriggerId] = useState('');
  const [error, setError] = useState('');

  const simStateId = useMemo(() => {
    if (!activeWorkflow) return '';
    if (simStateOverride && activeWorkflow.states.some(s => s.id === simStateOverride)) return simStateOverride;
    return activeWorkflow.initialStateId || activeWorkflow.states[0]?.id || '';
  }, [activeWorkflow, simStateOverride]);

  const effectiveFrom = fromStateId || activeWorkflow?.states[0]?.id || '';
  const effectiveTo = toStateId || activeWorkflow?.states[1]?.id || activeWorkflow?.states[0]?.id || '';

  const { nodes, edges } = useMemo(
    () => (activeWorkflow ? toLifecycleNodesAndEdges(activeWorkflow, selectedStateId, simStateId) : { nodes: [], edges: [] }),
    [activeWorkflow, selectedStateId, simStateId],
  );

  const outgoingTransitions = useMemo(
    () => (activeWorkflow ? activeWorkflow.transitions.filter(t => t.fromStateId === simStateId) : []),
    [activeWorkflow, simStateId],
  );

  function handleConnect(conn: Connection) {
    if (!canEdit || busy || !conn.source || !conn.target || conn.source === conn.target) return;
    setFromStateId(conn.source);
    setToStateId(conn.target);
    if (!transitionId) setTransitionId(`TR_${conn.source}_${conn.target}`.toUpperCase());
    if (!triggerId) setTriggerId(`On${conn.target}`);
  }

  function handleAddState(event: FormEvent) {
    event.preventDefault();
    if (!model || !activeWorkflow || !canEdit || busy) return;
    setError('');
    const result = addWorkflowState(workflows, activeWorkflow.id, {
      id: newStateId,
      terminal: newStateTerminal,
    });
    if (!result.ok) {
      setError(result.error);
      return;
    }
    onApplyDraft(JSON.stringify({ ...model, workflows: result.workflows }, null, 2));
    setNewStateId('');
    setNewStateTerminal(false);
  }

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

  function fireTransition(tr: LifecycleTransition) {
    setSimStateOverride(tr.toStateId);
    setSimTrace(prev => [`${tr.fromStateId} --(${tr.triggerId})--> ${tr.toStateId}`, ...prev].slice(0, 8));
  }

  const transitionColumns: readonly DataTableColumn<LifecycleTransition>[] = [
    { key: 'id', header: 'ID', render: row => <strong>{row.id}</strong> },
    { key: 'from', header: 'From', render: row => <Badge tone="neutral">{row.fromStateId}</Badge> },
    { key: 'to', header: 'To', render: row => <Badge tone="success">{row.toStateId}</Badge> },
    { key: 'trigger', header: 'Trigger', render: row => <span>{row.triggerId}</span> },
  ];

  const lifecycleContent = (
    <div className="bf-form-stack">
      <StatusMessage kind="error" message={error} />
      <Panel
        heading={isVi ? 'Entity Lifecycle (Business IR State Machine)' : 'Entity Lifecycle (Business IR State Machine)'}
      >
        <div className="bf-row-actions" style={{ justifyContent: 'flex-end', marginBottom: 8 }}>
          <Button
            size="sm"
            variant="secondary"
            label={fullscreen ? (isVi ? 'Thu gọn' : 'Restore') : (isVi ? 'Mở toàn màn hình' : 'Fullscreen')}
            onActivate={() => setFullscreen(v => !v)}
          />
        </div>
        {workflows.length === 0 ? (
          <div className="bf-form-stack">
            <p className="muted" role="status">
              {isVi ? 'Chưa có workflow nào được khai báo trong Business IR.' : 'No entity workflows declared in Business IR.'}
            </p>
            {canEdit && (
              <Button
                size="sm"
                variant="primary"
                disabled={busy}
                label={isVi ? 'Khởi tạo Workflow mặc định (Draft → Approved)' : 'Create Default Workflow (Draft → Approved)'}
                onActivate={() => {
                  if (!model) return;
                  const entities = Array.isArray(model.entities) ? (model.entities as Array<Record<string, unknown>>) : [];
                  const entityName = String(entities[0]?.name ?? 'Record');
                  const nextWorkflow: EntityWorkflow = {
                    id: `${entityName.toUpperCase()}.LIFECYCLE`,
                    name: `${entityName}Lifecycle`,
                    entityId: entityName,
                    statusType: `${entityName}Status`,
                    stateField: 'Status',
                    initialStateId: 'Draft',
                    states: [
                      { id: 'Draft', terminal: false },
                      { id: 'Approved', terminal: true },
                    ],
                    transitions: [
                      { id: 'APPROVE', fromStateId: 'Draft', toStateId: 'Approved', triggerId: `${entityName.toUpperCase()}.APPROVE`, guardIds: [] },
                    ],
                  };
                  onApplyDraft(JSON.stringify({ ...model, workflows: [nextWorkflow] }, null, 2));
                }}
              />
            )}
          </div>
        ) : (
          <div className="bf-form-stack">
            <label htmlFor="bf-lifecycle-select">
              <span>{isVi ? 'Workflow' : 'Workflow'}</span>
              <select
                id="bf-lifecycle-select"
                value={activeWorkflow?.id ?? ''}
                onChange={e => {
                  setSelectedId(e.target.value);
                  setSimStateOverride('');
                  setSimTrace([]);
                }}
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
                <div className="bf-erd-canvas-wrap bf-canvas-grid" style={{ minHeight: fullscreen ? '56dvh' : 340, height: fullscreen ? '56dvh' : 340 }} aria-label="Lifecycle State Machine Canvas">
                  <ReactFlow
                    nodes={nodes}
                    edges={edges}
                    nodesConnectable={canEdit && !busy}
                    onNodeClick={(_, node) => setSelectedStateId(node.id)}
                    onConnect={handleConnect}
                    fitView
                  >
                    <Background gap={18} size={1} />
                    <Controls showInteractive={false} />
                    <MiniMap pannable zoomable />
                  </ReactFlow>
                </div>

                <div className="bf-panel-split" style={{ display: 'grid', gap: 12, gridTemplateColumns: 'repeat(auto-fit, minmax(260px, 1fr))' }}>
                  <Panel heading={isVi ? 'Mô phỏng chuyển trạng thái (Local Preview)' : 'Lifecycle Simulator (Local Preview)'}>
                    <div className="bf-form-stack">
                      <div className="bf-row-actions">
                        <Badge tone="info">{isVi ? `Trạng thái hiện tại: ${simStateId}` : `Current state: ${simStateId}`}</Badge>
                        <Button
                          size="sm"
                          variant="quiet"
                          label={isVi ? 'Đặt lại Initial' : 'Reset to Initial'}
                          onActivate={() => {
                            setSimStateOverride(activeWorkflow.initialStateId);
                            setSimTrace([]);
                          }}
                        />
                      </div>
                      <div className="bf-row-actions">
                        {outgoingTransitions.length === 0 ? (
                          <span className="muted">{isVi ? 'Không có transition đi tiếp.' : 'No outgoing transitions.'}</span>
                        ) : (
                          outgoingTransitions.map(tr => (
                            <Button
                              key={tr.id}
                              size="sm"
                              variant="secondary"
                              label={`${tr.triggerId} → ${tr.toStateId}`}
                              onActivate={() => fireTransition(tr)}
                            />
                          ))
                        )}
                      </div>
                      {simTrace.length > 0 && (
                        <ul className="bf-trace-list" style={{ margin: 0, paddingLeft: 18 }}>
                          {simTrace.map((line, i) => <li key={i}><code>{line}</code></li>)}
                        </ul>
                      )}
                    </div>
                  </Panel>

                  {canEdit && (
                    <Panel heading={isVi ? 'Thêm trạng thái mới' : 'Add State'}>
                      <form onSubmit={e => handleAddState(e)} className="bf-form-stack">
                        <FormField
                          id="bf-lc-st-id"
                          label={isVi ? 'Mã trạng thái (State ID)' : 'State ID'}
                          value={newStateId}
                          onValueChange={setNewStateId}
                          placeholder="Approved"
                          required
                        />
                        <label>
                          <input
                            type="checkbox"
                            checked={newStateTerminal}
                            onChange={e => setNewStateTerminal(e.target.checked)}
                          />{' '}
                          {isVi ? 'Trạng thái kết thúc (Terminal)' : 'Terminal state'}
                        </label>
                        <Button type="submit" size="sm" variant="secondary" label={isVi ? 'Thêm state' : 'Add state'} disabled={busy} />
                      </form>
                    </Panel>
                  )}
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
                      value={transitionId}
                      onValueChange={setTransitionId}
                      placeholder="QUALIFY_LEAD"
                      required
                    />
                    <div className="bf-form-row">
                      <label htmlFor="bf-lc-from">
                        <span>From</span>
                        <select
                          id="bf-lc-from"
                          value={effectiveFrom}
                          onChange={e => setFromStateId(e.target.value)}
                        >
                          {activeWorkflow.states.map(s => (
                            <option key={s.id} value={s.id}>{s.id}</option>
                          ))}
                        </select>
                      </label>
                      <label htmlFor="bf-lc-to">
                        <span>To</span>
                        <select
                          id="bf-lc-to"
                          value={effectiveTo}
                          onChange={e => setToStateId(e.target.value)}
                        >
                          {activeWorkflow.states.map(s => (
                            <option key={s.id} value={s.id}>{s.id}</option>
                          ))}
                        </select>
                      </label>
                    </div>
                    <FormField
                      id="bf-lc-trigger"
                      label="Trigger ID"
                      value={triggerId}
                      onValueChange={setTriggerId}
                      placeholder="Qualify"
                      required
                    />
                    <Button type="submit" label="Add transition" disabled={busy} />
                  </form>
                )}
              </>
            )}
          </div>
        )}
      </Panel>
    </div>
  );

  if (fullscreen) {
    return (
      <FullscreenWorkspaceOverlay
        open
        title={isVi ? 'Entity Lifecycle — Không gian toàn màn hình' : 'Entity Lifecycle — Fullscreen'}
        onClose={() => setFullscreen(false)}
        closeLabel={isVi ? 'Thu gọn' : 'Restore'}
      >
        {lifecycleContent}
      </FullscreenWorkspaceOverlay>
    );
  }
  return lifecycleContent;
}
