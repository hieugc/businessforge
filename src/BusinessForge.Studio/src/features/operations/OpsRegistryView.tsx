import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { DataTable } from '../../shared/ui/DataTable';
import { FormField } from '../../shared/ui/FormField';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import {
  opsRegistryApi,
  type AgentSkillItem,
  type SecurityAuditEventItem,
  type ToolInventoryItem,
  type WorkspaceMemoryItem,
} from './ops-registry-api';

interface OpsRegistryViewProps {
  token: string;
  role: string;
}

export function OpsRegistryView({ token, role }: OpsRegistryViewProps) {
  const normalized = role.toLowerCase();
  const canEdit = normalized === 'admin' || normalized === 'editor';
  const isAdmin = normalized === 'admin';

  const [auditEvents, setAuditEvents] = useState<SecurityAuditEventItem[]>([]);
  const [skills, setSkills] = useState<AgentSkillItem[]>([]);
  const [tools, setTools] = useState<ToolInventoryItem[]>([]);
  const [memory, setMemory] = useState<WorkspaceMemoryItem[]>([]);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');

  const [skillKey, setSkillKey] = useState('');
  const [skillName, setSkillName] = useState('');
  const [toolName, setToolName] = useState('');
  const [memKey, setMemKey] = useState('');
  const [memJson, setMemJson] = useState('{"note":""}');

  const loadAll = useCallback(async () => {
    setError('');
    try {
      const [a, s, t, m] = await Promise.all([
        opsRegistryApi.listAuditEvents(token),
        opsRegistryApi.listSkills(token),
        opsRegistryApi.listTools(token),
        opsRegistryApi.listMemory(token),
      ]);
      setAuditEvents(a.items);
      setSkills(s);
      setTools(t);
      setMemory(m);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load registry data.');
    }
  }, [token]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  async function handleAddSkill(e: FormEvent) {
    e.preventDefault();
    if (!canEdit || !skillKey.trim() || !skillName.trim()) return;
    setError('');
    setNotice('');
    try {
      await opsRegistryApi.createSkill(token, {
        skillKey: skillKey.trim(),
        name: skillName.trim(),
        version: '1.0.0',
        description: 'Registered from Studio',
        category: 'Engineering',
      });
      setSkillKey('');
      setSkillName('');
      setNotice('Skill registered.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to register skill.');
    }
  }

  async function handleAddTool(e: FormEvent) {
    e.preventDefault();
    if (!isAdmin || !toolName.trim()) return;
    setError('');
    setNotice('');
    try {
      await opsRegistryApi.createTool(token, {
        toolName: toolName.trim(),
        kind: 'CLI',
        description: 'Registered from Studio',
      });
      setToolName('');
      setNotice('Tool registered.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to register tool.');
    }
  }

  async function handleSaveMemory(e: FormEvent) {
    e.preventDefault();
    if (!canEdit || !memKey.trim()) return;
    setError('');
    setNotice('');
    try {
      const existing = memory.find(m => m.entryKey === memKey.trim());
      await opsRegistryApi.upsertMemory(token, memKey.trim(), {
        scope: 'workspace',
        valueJson: memJson,
        expectedVersion: existing ? existing.version : null,
      });
      setMemKey('');
      setNotice('Memory entry saved.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to save memory entry.');
    }
  }

  return (
    <div className="bf-form-stack">
      <StatusMessage kind="status" message={notice} />
      <StatusMessage kind="error" message={error} />

      <div className="bf-kpi-strip" aria-label="Operations registry summary">
        <div className="bf-kpi-card">
          <span className="bf-kpi-card__label">Audit Events</span>
          <strong className="bf-kpi-card__value">{auditEvents.length}</strong>
        </div>
        <div className="bf-kpi-card">
          <span className="bf-kpi-card__label">Skills</span>
          <strong className="bf-kpi-card__value">{skills.length}</strong>
        </div>
        <div className="bf-kpi-card">
          <span className="bf-kpi-card__label">Tools</span>
          <strong className="bf-kpi-card__value">{tools.length}</strong>
        </div>
        <div className="bf-kpi-card">
          <span className="bf-kpi-card__label">Memory Keys</span>
          <strong className="bf-kpi-card__value">{memory.length}</strong>
        </div>
      </div>

      <div className="bf-split-pane bf-split-pane--balanced">
      <Panel heading={`Security Audit Feed (${auditEvents.length})`} variant="surface">
        <DataTable
          caption="Security Audit Feed"
          hideCaption
          rows={auditEvents}
          rowKey={row => row.id}
          emptyMessage="No security audit events recorded yet."
          columns={[
            { key: 'action', header: 'Action', render: row => <Badge tone="neutral">{row.action}</Badge> },
            { key: 'target', header: 'Target', render: row => <span>{row.targetType}:{row.targetId}</span> },
            { key: 'summary', header: 'Summary', render: row => <span>{row.summary}</span> },
          ]}
        />
      </Panel>

      <Panel heading={`Skills Registry (${skills.length})`} variant="surface">
        {canEdit && (
          <form onSubmit={e => void handleAddSkill(e)} className="bf-form-stack">
            <FormField id="bf-skill-key" label="Skill Key" required value={skillKey} onValueChange={setSkillKey} placeholder="triage-helper" />
            <FormField id="bf-skill-name" label="Skill Name" required value={skillName} onValueChange={setSkillName} placeholder="Triage Helper" />
            <div><Button type="submit" label="Add Skill" /></div>
          </form>
        )}
        <DataTable
          caption="Skills Registry"
          hideCaption
          rows={skills}
          rowKey={row => row.skillKey}
          emptyMessage="No skills registered."
          columns={[
            { key: 'key', header: 'Key', render: row => <strong>{row.skillKey}</strong> },
            { key: 'name', header: 'Name', render: row => <span>{row.name}</span> },
            { key: 'version', header: 'Version', render: row => <Badge tone={row.enabled ? 'success' : 'neutral'}>{row.version}{row.enabled ? '' : ' (disabled)'}</Badge> },
            ...(canEdit
              ? [{
                  key: 'actions',
                  header: 'Actions',
                  render: (row: AgentSkillItem) => (
                    <div className="bf-row-actions">
                      <Button
                        size="sm"
                        variant="secondary"
                        label={row.enabled ? 'Disable' : 'Enable'}
                        onActivate={() => void opsRegistryApi.updateSkill(token, row.skillKey, {
                          name: row.name,
                          version: row.version,
                          description: row.description,
                          category: row.category,
                          enabled: !row.enabled,
                        }).then(loadAll)}
                      />
                      <Button
                        size="sm"
                        variant="quiet"
                        label="Delete"
                        onActivate={() => void opsRegistryApi.deleteSkill(token, row.skillKey).then(loadAll)}
                      />
                    </div>
                  ),
                }]
              : []),
          ]}
        />
      </Panel>
      </div>

      <div className="bf-split-pane bf-split-pane--balanced">
      <Panel heading={`Tool Inventory (${tools.length})`} variant="surface">
        {isAdmin && (
          <form onSubmit={e => void handleAddTool(e)} className="bf-form-stack">
            <FormField id="bf-tool-name" label="Tool Name" required value={toolName} onValueChange={setToolName} placeholder="git_status" />
            <div><Button type="submit" label="Add Tool (Admin)" /></div>
          </form>
        )}
        <DataTable
          caption="Tool Inventory"
          hideCaption
          rows={tools}
          rowKey={row => row.toolName}
          emptyMessage="No tools registered."
          columns={[
            { key: 'name', header: 'Tool', render: row => <strong>{row.toolName}</strong> },
            { key: 'kind', header: 'Kind', render: row => <Badge tone="neutral">{row.kind}</Badge> },
            { key: 'desc', header: 'Description', render: row => <span>{row.description}</span> },
          ]}
        />
      </Panel>

      <Panel heading={`Skills Registry (${skills.length})`} variant="surface">
        {canEdit && (
          <form onSubmit={e => void handleSaveMemory(e)} className="bf-form-stack">
            <FormField id="bf-mem-key" label="Entry Key" required value={memKey} onValueChange={setMemKey} placeholder="release-notes" />
            <FormField id="bf-mem-json" label="Value JSON" required value={memJson} onValueChange={setMemJson} />
            <div><Button type="submit" label="Save Memory Entry" /></div>
          </form>
        )}
        <DataTable
          caption="Memory Entries"
          hideCaption
          rows={memory}
          rowKey={row => row.entryKey}
          emptyMessage="No workspace memory entries."
          columns={[
            { key: 'key', header: 'Key', render: row => <strong>{row.entryKey}</strong> },
            { key: 'ver', header: 'Version', render: row => <Badge tone="neutral">v{row.version}</Badge> },
            { key: 'val', header: 'JSON', render: row => <code>{row.valueJson}</code> },
            ...(canEdit
              ? [{
                  key: 'actions',
                  header: 'Actions',
                  render: (row: WorkspaceMemoryItem) => (
                    <Button
                      size="sm"
                      variant="quiet"
                      label="Delete"
                      onActivate={() => void opsRegistryApi.deleteMemory(token, row.entryKey).then(loadAll)}
                    />
                  ),
                }]
              : []),
          ]}
        />
      </Panel>
      </div>
    </div>
  );
}
