import { useCallback, useEffect, useState } from 'react';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { DataTable } from '../../shared/ui/DataTable';
import type { DataTableColumn } from '../../shared/ui/DataTable';
import { FormField } from '../../shared/ui/FormField';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';

export interface McpToolDescriptor {
  name: string;
  phase: string;
  mode: string;
  requiredRole: string;
}

export function McpHostView({ token, role }: { token: string; role: string }) {
  const [tools, setTools] = useState<McpToolDescriptor[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [status, setStatus] = useState('');
  const [projectId, setProjectId] = useState('crm');
  const [taskId, setTaskId] = useState('');
  const [specId, setSpecId] = useState('');
  const [resultJson, setResultJson] = useState('');
  const [busy, setBusy] = useState(false);
  const [modeFilter, setModeFilter] = useState<'all' | 'read' | 'write'>('all');

  const roleRank = (r: string) => (r.toLowerCase() === 'admin' ? 3 : r.toLowerCase() === 'editor' ? 2 : 1);
  const canInvoke = (requiredRole: string) => roleRank(role) >= roleRank(requiredRole);

  const loadTools = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      const res = await fetch('/api/mcp/tools', {
        headers: { Authorization: `Bearer ${token}` },
      });
      if (!res.ok) throw new Error(`Failed to load MCP tools (${res.status})`);
      const data = (await res.json()) as McpToolDescriptor[];
      setTools(data);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to load MCP tools.');
    } finally {
      setLoading(false);
    }
  }, [token]);

  useEffect(() => {
    void loadTools();
  }, [loadTools]);

  async function invokeTool(toolName: string) {
    setBusy(true);
    setError('');
    setStatus('');
    try {
      const res = await fetch('/api/mcp/invoke', {
        method: 'POST',
        headers: {
          Authorization: `Bearer ${token}`,
          'Content-Type': 'application/json',
        },
        body: JSON.stringify({
          toolName,
          projectId: projectId.trim() || 'crm',
          taskId: taskId.trim() || undefined,
          specId: specId.trim() || undefined,
        }),
      });
      const body = await res.text();
      if (!res.ok) throw new Error(body || `Invoke failed (${res.status})`);
      try {
        setResultJson(JSON.stringify(JSON.parse(body), null, 2));
      } catch {
        setResultJson(body);
      }
      setStatus(`Executed MCP tool '${toolName}'.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'MCP invocation failed.');
    } finally {
      setBusy(false);
    }
  }

  const columns: DataTableColumn<McpToolDescriptor>[] = [
    { key: 'name', header: 'Tool', render: t => <code>{t.name}</code> },
    { key: 'phase', header: 'Phase', render: t => <Badge tone="neutral">{t.phase}</Badge> },
    { key: 'mode', header: 'Mode', render: t => <Badge tone={t.mode === 'write' ? 'warning' : 'info'}>{t.mode}</Badge> },
    { key: 'role', header: 'Required Role', render: t => t.requiredRole },
    {
      key: 'action',
      header: 'Invoke',
      render: t => (
        <Button
          size="sm"
          variant="secondary"
          disabled={busy || !canInvoke(t.requiredRole)}
          label={t.mode === 'read' ? 'Run' : 'Invoke'}
          onActivate={() => void invokeTool(t.name)}
        />
      ),
    },
  ];

  return (
    <Panel heading="MCP Host Bridge (MCP-01)">
      <p className="muted">
        Signed-in role: <Badge tone="info">{role}</Badge> · Connected to <code>/api/mcp/tools</code> and{' '}
        <code>/api/mcp/invoke</code>.
      </p>
      <StatusMessage kind="error" message={error} />
      <StatusMessage kind="success" message={status} />
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(180px, 1fr))', gap: '12px' }}>
        <FormField
          id="mcp-project-id"
          label="Target Project ID"
          value={projectId}
          onValueChange={setProjectId}
          placeholder="crm"
        />
        <FormField
          id="mcp-task-id"
          label="Task ID (optional)"
          value={taskId}
          onValueChange={setTaskId}
          placeholder="CRM-01 or UUID"
        />
        <FormField
          id="mcp-spec-id"
          label="Spec ID (optional)"
          value={specId}
          onValueChange={setSpecId}
          placeholder="BF-FACTORY-CRM"
        />
      </div>
      <div className="bf-row-actions" role="group" aria-label="Filter MCP tools by mode">
        <Button size="sm" variant={modeFilter === 'all' ? 'primary' : 'secondary'} label={`All (${tools.length})`} onActivate={() => setModeFilter('all')} />
        <Button size="sm" variant={modeFilter === 'read' ? 'primary' : 'secondary'} label="Read" onActivate={() => setModeFilter('read')} />
        <Button size="sm" variant={modeFilter === 'write' ? 'primary' : 'secondary'} label="Write" onActivate={() => setModeFilter('write')} />
      </div>
      {loading ? (
        <p role="status">Loading MCP tool catalog…</p>
      ) : (
        <DataTable
          caption="MCP Tools"
          hideCaption
          emptyMessage="No MCP tools available."
          columns={columns}
          rows={modeFilter === 'all' ? tools : tools.filter(t => t.mode === modeFilter)}
          rowKey={t => t.name}
        />
      )}
      {resultJson && (
        <pre aria-label="MCP tool result" style={{ overflowX: 'auto', padding: '12px' }}>
          {resultJson}
        </pre>
      )}
    </Panel>
  );
}
