import { useCallback, useEffect, useId, useRef, useState } from 'react';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { DataTable } from '../../shared/ui/DataTable';
import { FormField } from '../../shared/ui/FormField';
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
import './operations.css';
import { OpsRegistryView } from './OpsRegistryView';
import { McpHostView } from './McpHostView';

type OpsTab = 'health' | 'checkpoints' | 'observability' | 'policies' | 'registry' | 'mcp';

export interface OperationsPanelProps {
  token: string;
  role: string;
  onSignOut?: () => void;
}

export function OperationsPanel({ token, role, onSignOut }: OperationsPanelProps) {
  const opsId = useId();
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
  const [loadIssues, setLoadIssues] = useState<Partial<Record<OpsTab, string>>>({});
  const [loading, setLoading] = useState(true);
  const requestVersion = useRef(0);
  const invalidate = useCallback(() => { requestVersion.current++; }, []);

  const normalizedRole = role.toLowerCase();
  const canEdit = normalizedRole === 'admin' || normalizedRole === 'editor';
  const isAdmin = normalizedRole === 'admin';
  const loadError = loadIssues[tab];

  const refresh = useCallback(async () => {
    const request = ++requestVersion.current;
    setLoading(true);
    setLoadIssues({});
    setHealth(null);
    setObs(null);
    setCheckpoints([]);
    setPolicies([]);
    const [h, c, o, p] = await Promise.allSettled([
      operationsApi.getHealth(token),
      operationsApi.listCheckpoints(token),
      operationsApi.getObservability(token),
      operationsApi.listPolicies(token),
    ]);
    if (request !== requestVersion.current) return;
    const issues: Partial<Record<OpsTab, string>> = {};
    for (const [section, result] of [['health', h], ['checkpoints', c], ['observability', o], ['policies', p]] as const) {
      if (result.status === 'fulfilled') continue;
      const error: unknown = result.reason;
      issues[section] = error instanceof Error ? error.message : 'Failed to load operations data.';
    }
    if (Object.values(issues).some(message => message.includes('401')) && onSignOut) onSignOut();
    setHealth(h.status === 'fulfilled' ? h.value : null);
    setCheckpoints(c.status === 'fulfilled' ? c.value : []);
    setObs(o.status === 'fulfilled' ? o.value : null);
    setPolicies(p.status === 'fulfilled' ? p.value : []);
    setLoadIssues(issues);
    setLoading(false);
  }, [onSignOut, token]);

  useEffect(() => {
    void refresh();
    return invalidate;
  }, [invalidate, refresh]);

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
    <div className="bf-operations">
      <PageHeader
        eyebrow="OPERATIONS ECOSYSTEM"
        title="Operations, Checkpoints & Security"
        description="Real PostgreSQL health probes, resumable workflow checkpoints, execution observability, and tool permission policies."
      />
      {msg && <StatusMessage kind={msg.kind} message={msg.text} />}
      {loadError && <StatusMessage kind="error" message={loadError} />}
      <Tabs
        idBase="operations-tabs"
        label="Operations Sections"
        activeId={tab}
        items={[
          { id: 'health', label: 'System Health' },
          { id: 'checkpoints', label: `Checkpoints & Resume (${checkpoints.length})` },
          { id: 'observability', label: `Observability (${obs?.totalEvents ?? 0})` },
          { id: 'policies', label: `Tool Policies (${policies.length})` },
          { id: 'registry', label: 'Audit & Registries' },
          { id: 'mcp', label: 'MCP Host' },
        ]}
        onChange={setTab}
      />

      {tab === 'health' && (
        <Panel heading="Live PostgreSQL & Worker Health" variant="surface">
          {!health ? <p role="status">{loadError ? 'Health data unavailable.' : 'Checking health…'}</p> : <>
            <p><Badge tone={health.databaseReachable ? 'success' : 'danger'}>{health.status}</Badge></p>
            <dl className="bf-operations-metrics">
              <div><dt>Database Reachable</dt><dd>{String(health.databaseReachable)}</dd></div>
              {health.databaseReachable && <>
                <div><dt>Pending Generation Jobs</dt><dd>{health.pendingGenerationJobs}</dd></div>
                <div><dt>Running Generation Jobs</dt><dd>{health.runningGenerationJobs}</dd></div>
                <div><dt>Active Working Agents</dt><dd>{health.activeAgents}</dd></div>
                <div><dt>Resumable Checkpoints</dt><dd>{health.resumableCheckpoints}</dd></div>
              </>}
            </dl>
            {!health.databaseReachable && <p role="status">Workspace metrics are unavailable.</p>}
          </>}
          <Button variant="secondary" label="Refresh Health Probe" onActivate={() => void refresh()} />
        </Panel>
      )}

      {tab === 'checkpoints' && (
        <Panel heading="Workflow Checkpoints & Session Resume" variant="surface">
          <form onSubmit={handleSaveCheckpoint} className="flex flex-wrap items-end gap-2 mb-3">
            <FormField id={`${opsId}-cp-task`} label="Checkpoint task ID" value={cpTaskId} onValueChange={setCpTaskId} placeholder="Task ID" required />
            <FormField id={`${opsId}-cp-agent`} label="Checkpoint agent key" value={cpAgentKey} onValueChange={setCpAgentKey} placeholder="Agent Key" required />
            <FormField id={`${opsId}-cp-stage`} label="Checkpoint stage" value={cpStage} onValueChange={setCpStage} placeholder="Workflow Stage" required />
            <Button type="submit" variant="primary" disabled={!canEdit || busy} label="Save Checkpoint" />
          </form>
          {loading && <p role="status">Loading workflow checkpoints…</p>}
          {!loading && !loadError && checkpoints.length === 0 && <p>No workflow checkpoints.</p>}
          <div style={{ display: 'grid', gap: '8px' }}>
            {checkpoints.map(cp => {
              const expired = Date.parse(cp.expiresAt) <= Date.now();
              return <div key={cp.id} className="bf-checkpoint-row">
                <div>
                  <strong>{cp.taskId}</strong> ({cp.workflowStage}) · Agent: {cp.agentKey} ·{' '}
                  <Badge tone={cp.resumed ? 'success' : expired ? 'warning' : 'neutral'}>{cp.resumed ? 'Resumed' : expired ? 'Expired' : 'Resumable'}</Badge>
                </div>
                <Button variant="secondary" disabled={!canEdit || busy || cp.resumed || expired} label="Resume" onActivate={() => void handleResume(cp.id)} />
              </div>
            })}
          </div>
        </Panel>
      )}

      {tab === 'observability' && (
        <Panel heading="Observability Logs, Tool Calls & Errors" variant="surface">
          <Button variant="secondary" label="Refresh Events" onActivate={() => void refresh()} />
          {!obs ? <p role="status">{loadError ? 'Event data unavailable.' : 'Loading workspace events…'}</p> : <>
            <dl className="bf-operations-metrics">
              <div><dt>Total Events</dt><dd>{obs.totalEvents}</dd></div>
              <div><dt>Tool Calls</dt><dd>{obs.toolCalls}</dd></div>
              <div><dt>Errors and Denials</dt><dd>{obs.errorCount}</dd></div>
            </dl>
            <DataTable caption="Workspace agent events" emptyMessage="No workspace agent events."
              rows={obs.events.slice(0, 25)} rowKey={event=>event.id}
              columns={[
                {key:'event',header:'Event',render:event=><code>{event.eventType}</code>},
                {key:'workflow',header:'Workflow',render:event=>event.workflowKind},
                {key:'agent',header:'Agent',render:event=>event.agentKey},
                {key:'summary',header:'Summary',render:event=>event.summary},
              ]} />
          </>}
        </Panel>
      )}

      {tab === 'policies' && (
        <Panel heading="Role-Based Tool Permission Policies" variant="surface">
          <form onSubmit={handleUpsertPolicy} className="flex flex-wrap items-end gap-2 mb-3">
            <FormField id={`${opsId}-tool-name`} label="Tool name" value={toolName} onValueChange={setToolName} placeholder="Tool Name" required />
            <label className="flex items-center gap-1.5 text-sm">
              <input type="checkbox" checked={requiresIsolation} onChange={e => setRequiresIsolation(e.target.checked)} />
              Require Worktree Isolation
            </label>
            <Button type="submit" variant="primary" disabled={!isAdmin || busy} label="Save Policy (Admin)" />
          </form>
          {loading && <p role="status">Loading workspace tool policies…</p>}
          {!loading && !loadError && <DataTable caption="Workspace tool policies" emptyMessage="No workspace tool policies."
            rows={policies} rowKey={policy=>policy.id}
            columns={[
              {key:'tool',header:'Tool',render:policy=><strong>{policy.toolName}</strong>},
              {key:'roles',header:'Roles',render:policy=><code>{policy.allowedRolesJson}</code>},
              {key:'isolation',header:'Isolation required',render:policy=>String(policy.requiresWorktreeIsolation)},
              {key:'rate',header:'Requests per minute',render:policy=>policy.rateLimitPerMinute},
            ]} />}
        </Panel>
      )}

      {tab === 'registry' && <OpsRegistryView token={token} role={role} />}
      {tab === 'mcp' && <McpHostView token={token} role={role} />}
    </div>
  );
}
