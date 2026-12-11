import { useCallback, useEffect, useState } from 'react';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { PageHeader } from '../../shared/ui/PageHeader';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { Tabs } from '../../shared/ui/Tabs';
import {
  operationsApi,
  type OperationsHealthResponse,
  type OperationsObservabilityResponse,
  type ToolPermissionPolicyItem,
  type WorkflowCheckpointItem,
} from '../../shared/api/agent-platform-api';

type OpsTab = 'health' | 'checkpoints' | 'observability' | 'policies';

export interface OperationsPanelProps {
  token: string;
  role: string;
  onSignOut?: () => void;
}

export function OperationsPanel({ token, role, onSignOut }: OperationsPanelProps) {
  const [tab, setTab] = useState<OpsTab>('health');
  const [health, setHealth] = useState<OperationsHealthResponse | null>(null);
  const [checkpoints, setCheckpoints] = useState<WorkflowCheckpointItem[]>([]);
  const [obs, setObs] = useState<OperationsObservabilityResponse | null>(null);
  const [policies, setPolicies] = useState<ToolPermissionPolicyItem[]>([]);
  const [cpTaskId, setCpTaskId] = useState('');
  const [cpAgentKey, setCpAgentKey] = useState('coder-1');
  const [cpStage, setCpStage] = useState('Implementation');
  const [toolName, setToolName] = useState('run_command');
  const [requiresIsolation, setRequiresIsolation] = useState(true);
  const [busy, setBusy] = useState(false);
  const [msg, setMsg] = useState<{ kind: 'success' | 'error'; text: string } | null>(null);

  const normalizedRole = role.toLowerCase();
  const canEdit = normalizedRole === 'admin' || normalizedRole === 'editor';
  const isAdmin = normalizedRole === 'admin';

  const refresh = useCallback(async () => {
    try {
      const [h, c, o, p] = await Promise.all([
        operationsApi.getHealth(token),
        operationsApi.listCheckpoints(token),
        operationsApi.getObservability(token),
        operationsApi.listPolicies(token),
      ]);
      setHealth(h);
      setCheckpoints(c);
      setObs(o);
      setPolicies(p);
    } catch (err) {
      if (onSignOut && err instanceof Error && err.message.includes('401')) onSignOut();
      setMsg({ kind: 'error', text: err instanceof Error ? err.message : 'Failed to load operations telemetry.' });
    }
  }, [onSignOut, token]);

  useEffect(() => {
    void refresh();
  }, [refresh]);

  async function handleSaveCheckpoint(e: React.FormEvent) {
    e.preventDefault();
    if (!cpTaskId.trim()) return;
    setBusy(true);
    setMsg(null);
    try {
      await operationsApi.saveCheckpoint(token, {
        taskId: cpTaskId.trim(),
        agentKey: cpAgentKey.trim(),
        workflowStage: cpStage,
        revisionSha: 'HEAD',
        decisions: ['Persist PostgreSQL checkpoint'],
        artifacts: [],
        ttlHours: 168,
      });
      setCpTaskId('');
      await refresh();
      setMsg({ kind: 'success', text: 'Saved workflow checkpoint.' });
    } catch (err) {
      setMsg({ kind: 'error', text: err instanceof Error ? err.message : 'Failed to save checkpoint.' });
    } finally {
      setBusy(false);
    }
  }

  async function handleResume(id: string) {
    setBusy(true);
    setMsg(null);
    try {
      await operationsApi.resumeCheckpoint(token, id);
      await refresh();
      setMsg({ kind: 'success', text: `Resumed checkpoint ${id}.` });
    } catch (err) {
      setMsg({ kind: 'error', text: err instanceof Error ? err.message : 'Failed to resume checkpoint.' });
    } finally {
      setBusy(false);
    }
  }

  async function handleUpsertPolicy(e: React.FormEvent) {
    e.preventDefault();
    if (!toolName.trim()) return;
    setBusy(true);
    setMsg(null);
    try {
      await operationsApi.upsertPolicy(token, {
        toolName: toolName.trim(),
        allowedRoles: ['Editor', 'Admin'],
        requiresWorktreeIsolation: requiresIsolation,
        rateLimitPerMinute: 60,
        enabled: true,
      });
      await refresh();
      setMsg({ kind: 'success', text: `Updated policy for tool "${toolName}".` });
    } catch (err) {
      setMsg({ kind: 'error', text: err instanceof Error ? err.message : 'Failed to update tool policy.' });
    } finally {
      setBusy(false);
    }
  }

  return (
    <div style={{ display: 'grid', gap: '16px' }}>
      <PageHeader
        eyebrow="OPERATIONS ECOSYSTEM"
        title="Operations, Checkpoints & Security"
        description="Real PostgreSQL health probes, resumable workflow checkpoints, execution observability, and tool permission policies."
      />
      {msg && <StatusMessage kind={msg.kind} message={msg.text} />}
      <Tabs
        idBase="operations-tabs"
        label="Operations Sections"
        activeId={tab}
        items={[
          { id: 'health', label: 'System Health' },
          { id: 'checkpoints', label: `Checkpoints & Resume (${checkpoints.length})` },
          { id: 'observability', label: `Observability (${obs?.totalEvents ?? 0})` },
          { id: 'policies', label: `Tool Policies (${policies.length})` },
        ]}
        onChange={setTab}
      />

      {tab === 'health' && (
        <Panel heading="Live PostgreSQL & Worker Health" variant="surface">
          {!health ? <p className="bf-muted">Checking health...</p> : (
            <div style={{ display: 'grid', gap: '8px' }}>
              <div>Status: <Badge tone={health.databaseReachable ? 'success' : 'danger'}>{health.status}</Badge></div>
              <div>Database Reachable: <strong>{String(health.databaseReachable)}</strong></div>
              <div>Pending Generation Jobs: <strong>{health.pendingGenerationJobs}</strong> | Running: <strong>{health.runningGenerationJobs}</strong></div>
              <div>Active Working Agents: <strong>{health.activeAgents}</strong> | Resumable Checkpoints: <strong>{health.resumableCheckpoints}</strong></div>
              <Button variant="secondary" label="Refresh Health Probe" onActivate={() => void refresh()} />
            </div>
          )}
        </Panel>
      )}

      {tab === 'checkpoints' && (
        <Panel heading="Workflow Checkpoints & Session Resume" variant="surface">
          <form onSubmit={handleSaveCheckpoint} style={{ display: 'flex', gap: '8px', flexWrap: 'wrap', marginBottom: '12px' }}>
            <input aria-label="Checkpoint task ID" value={cpTaskId} onChange={e => setCpTaskId(e.target.value)} placeholder="Task ID" required />
            <input aria-label="Checkpoint agent key" value={cpAgentKey} onChange={e => setCpAgentKey(e.target.value)} placeholder="Agent Key" required />
            <input aria-label="Checkpoint stage" value={cpStage} onChange={e => setCpStage(e.target.value)} placeholder="Workflow Stage" required />
            <Button type="submit" variant="primary" disabled={!canEdit || busy} label="Save Checkpoint" />
          </form>
          <div style={{ display: 'grid', gap: '8px' }}>
            {checkpoints.map(cp => (
              <div key={cp.id} style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', padding: '8px', border: '1px solid var(--bf-color-border)', borderRadius: '6px' }}>
                <div>
                  <strong>{cp.taskId}</strong> ({cp.workflowStage}) · Agent: {cp.agentKey} ·{' '}
                  <Badge tone={cp.resumed ? 'success' : 'neutral'}>{cp.resumed ? 'Resumed' : 'Resumable'}</Badge>
                </div>
                <Button variant="secondary" disabled={!canEdit || busy || cp.resumed} label="Resume" onActivate={() => void handleResume(cp.id)} />
              </div>
            ))}
          </div>
        </Panel>
      )}

      {tab === 'observability' && (
        <Panel heading="Observability Logs, Tool Calls & Errors" variant="surface">
          {obs && (
            <div style={{ display: 'grid', gap: '8px' }}>
              <div>Total Events: <strong>{obs.totalEvents}</strong> · Tool Calls: <strong>{obs.toolCalls}</strong> · Errors/Denials: <strong>{obs.errorCount}</strong></div>
              <ul>
                {obs.events.slice(0, 25).map(ev => (
                  <li key={ev.id}>
                    <code>{ev.eventType}</code> [{ev.workflowKind}] ({ev.agentKey}): {ev.summary}
                  </li>
                ))}
              </ul>
            </div>
          )}
        </Panel>
      )}

      {tab === 'policies' && (
        <Panel heading="Role-Based Tool Permission Policies" variant="surface">
          <form onSubmit={handleUpsertPolicy} style={{ display: 'flex', gap: '8px', flexWrap: 'wrap', marginBottom: '12px', alignItems: 'center' }}>
            <input aria-label="Tool name" value={toolName} onChange={e => setToolName(e.target.value)} placeholder="Tool Name" required />
            <label style={{ display: 'flex', alignItems: 'center', gap: '4px' }}>
              <input type="checkbox" checked={requiresIsolation} onChange={e => setRequiresIsolation(e.target.checked)} />
              Require Worktree Isolation
            </label>
            <Button type="submit" variant="primary" disabled={!isAdmin || busy} label="Save Policy (Admin)" />
          </form>
          <ul>
            {policies.map(p => (
              <li key={p.id}>
                <strong>{p.toolName}</strong> · Roles: <code>{p.allowedRolesJson}</code> · Isolation: {String(p.requiresWorktreeIsolation)} · Rate: {p.rateLimitPerMinute}/min
              </li>
            ))}
          </ul>
        </Panel>
      )}
    </div>
  );
}
