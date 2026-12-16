import { useEffect, useState } from 'react';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import {
  agentWorkbenchApi,
  type AgentExecutionEventItem,
  type AgentRecordItem,
} from '../../shared/api/agent-platform-api';

export interface AgentManagementPanelProps {
  token: string;
  agents: AgentRecordItem[];
  canEdit: boolean;
  onRefresh: () => Promise<void>;
}

export function AgentManagementPanel({ token, agents, canEdit, onRefresh }: AgentManagementPanelProps) {
  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState('ALL');
  const [selectedKey, setSelectedKey] = useState(agents[0]?.agentKey ?? '');
  const [historyResult, setHistoryResult] = useState<{ key: string; events: AgentExecutionEventItem[]; error?: string } | null>(null);
  const [historyRevision, setHistoryRevision] = useState(0);
  const [agentKey, setAgentKey] = useState('');
  const [role, setRole] = useState('Coder');
  const [modelId, setModelId] = useState('gemini-hydrogen-medium');
  const [busy, setBusy] = useState(false);
  const [msg, setMsg] = useState<{ kind: 'success' | 'error'; text: string } | null>(null);

  const filtered = agents.filter(a => {
    const matchesStatus = statusFilter === 'ALL' || a.status === statusFilter;
    const q = search.trim().toLowerCase();
    const matchesQuery = !q || a.agentKey.toLowerCase().includes(q) || a.role.toLowerCase().includes(q) || a.modelId.toLowerCase().includes(q);
    return matchesStatus && matchesQuery;
  });

  const selected = filtered.find(a => a.agentKey === selectedKey) ?? filtered[0] ?? null;
  const activeKey = selected?.agentKey;
  const activeHistory = activeKey && historyResult?.key === activeKey ? historyResult : null;
  const history = activeHistory?.events ?? [];

  useEffect(() => {
    if (!activeKey) return;
    let active = true;
    void agentWorkbenchApi.getAgentHistory(token, activeKey).then(events => {
      if (active) setHistoryResult({ key: activeKey, events });
    }).catch(error => {
      if (active) setHistoryResult({ key: activeKey, events: [], error: String(error) });
    });
    return () => { active = false; };
  }, [activeKey, token, historyRevision]);

  async function handleRegister(e: React.FormEvent) {
    e.preventDefault();
    if (!agentKey.trim()) return;
    setBusy(true);
    setMsg(null);
    try {
      const saved = await agentWorkbenchApi.upsertAgent(token, {
        agentKey: agentKey.trim(),
        role,
        modelId,
        currentWorkflow: 'ImplementationFactory',
        status: 'Idle',
        loadedSkills: ['businessforge-pipeline'],
        availableTools: ['read_file', 'edit_file', 'run_command'],
        contextTokensUsed: 0,
        contextTokenBudget: 128000,
        currentCheckpoint: 'init',
        lastCompletedAction: 'Registered',
        nextAction: 'Await assignment',
      });
      setAgentKey('');
      await onRefresh();
      setSelectedKey(saved.agentKey);
      setHistoryRevision(revision => revision + 1);
      setMsg({ kind: 'success', text: `Registered agent "${saved.agentKey}".` });
    } catch (err) {
      setMsg({ kind: 'error', text: err instanceof Error ? err.message : 'Failed to save agent.' });
    } finally {
      setBusy(false);
    }
  }

  const errorEvents = history.filter(h => h.eventType.toLowerCase().includes('fail') || h.eventType.toLowerCase().includes('denied'));

  return (
    <div style={{ display: 'grid', gap: '16px' }}>
      {msg && <StatusMessage kind={msg.kind} message={msg.text} />}
      <div style={{ display: 'flex', gap: '8px', flexWrap: 'wrap' }}>
        <input value={search} onChange={e => setSearch(e.target.value)} placeholder="Filter by Agent ID, role, model..." aria-label="Search agents" />
        <select value={statusFilter} onChange={e => setStatusFilter(e.target.value)} aria-label="Filter agent status">
          <option value="ALL">All statuses</option>
          <option value="Idle">Idle</option>
          <option value="Working">Working</option>
          <option value="Blocked">Blocked</option>
          <option value="Paused">Paused</option>
        </select>
      </div>

      <div className="bf-impl-grid">
        <Panel heading="Registered Agents" variant="surface">
          <form onSubmit={handleRegister} style={{ display: 'grid', gap: '8px', marginBottom: '12px' }}>
            <input aria-label="Agent key" value={agentKey} onChange={e => setAgentKey(e.target.value)} placeholder="Agent Key (e.g. coder-2)" required />
            <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '6px' }}>
              <input aria-label="Agent role" value={role} onChange={e => setRole(e.target.value)} placeholder="Role" />
              <input aria-label="Model ID" value={modelId} onChange={e => setModelId(e.target.value)} placeholder="Model ID" />
            </div>
            <Button type="submit" variant="primary" disabled={!canEdit || busy} label="Register / Update Agent" />
          </form>
          <div style={{ display: 'grid', gap: '6px' }}>
            {filtered.map(a => (
              <button
                key={a.id}
                type="button"
                aria-pressed={a.agentKey === activeKey}
                className={a.agentKey === activeKey ? 'bf-impl-task-btn is-selected' : 'bf-impl-task-btn'}
                onClick={() => setSelectedKey(a.agentKey)}
              >
                <div style={{ display: 'flex', justifyContent: 'space-between' }}>
                  <strong>{a.agentKey}</strong>
                  <Badge tone={a.status === 'Working' ? 'success' : a.status === 'Blocked' ? 'danger' : 'neutral'}>{a.status}</Badge>
                </div>
                <div style={{ fontSize: '12px', opacity: 0.75 }}>{a.role} · {a.modelId}</div>
              </button>
            ))}
          </div>
        </Panel>

        <Panel heading={selected ? `Agent Detail — ${selected.agentKey}` : 'Agent Detail'} variant="surface">
          {!selected ? <p className="bf-muted">Select or register an agent.</p> : (
            <div style={{ display: 'grid', gap: '8px', fontSize: '14px' }}>
              <div><strong>Agent ID:</strong> {selected.agentKey} | <strong>Role:</strong> {selected.role} | <strong>Model:</strong> {selected.modelId}</div>
              <div><strong>Workflow:</strong> {selected.currentWorkflow} | <strong>Current Task:</strong> {selected.currentTaskId || 'none'} | <strong>Status:</strong> {selected.status}</div>
              <div><strong>Loaded Skills:</strong> <code>{selected.loadedSkillsJson}</code></div>
              <div><strong>Available Tools:</strong> <code>{selected.availableToolsJson}</code></div>
              <div><strong>Context Usage:</strong> {selected.contextTokensUsed.toLocaleString()} / {selected.contextTokenBudget.toLocaleString()} tokens</div>
              <div><strong>Current Checkpoint:</strong> {selected.currentCheckpoint || 'none'}</div>
              <div><strong>Last Completed Action:</strong> {selected.lastCompletedAction || 'none'}</div>
              <div><strong>Current Blocker:</strong> {selected.currentBlocker || 'none'}</div>
              <div><strong>Next Action:</strong> {selected.nextAction || 'none'}</div>
              <hr />
              <section aria-label="Agent event history">
                <strong>Execution History ({history.length})</strong>
                {!activeHistory && <StatusMessage kind="status" message="Loading agent history…" />}
                {activeHistory?.error && <StatusMessage kind="error" message={activeHistory.error} />}
                {activeHistory && !activeHistory.error && history.length === 0 && <p>No execution events for this agent.</p>}
                <ul style={{ margin: 0, paddingLeft: '18px' }}>
                  {history.slice(0, 8).map(ev => (
                    <li key={ev.id}><code>{ev.eventType}</code> — {ev.summary}</li>
                  ))}
                </ul>
              </section>
              <strong>Error History ({errorEvents.length})</strong>
              <ul style={{ margin: 0, paddingLeft: '18px' }}>
                {errorEvents.slice(0, 5).map(ev => (
                  <li key={ev.id}><code>{ev.eventType}</code> — {ev.summary}</li>
                ))}
              </ul>
            </div>
          )}
        </Panel>
      </div>
    </div>
  );
}
