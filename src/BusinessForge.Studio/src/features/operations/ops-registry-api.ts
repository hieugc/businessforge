import { parseApiError } from '../../shared/api/api-error';

export interface SecurityAuditEventItem {
  id: string;
  actorUserId: string;
  action: string;
  targetType: string;
  targetId: string;
  summary: string;
  occurredAtUtc: string;
}

export interface AgentSkillItem {
  skillKey: string;
  name: string;
  version: string;
  description: string;
  category: string;
  enabled: boolean;
  updatedAtUtc: string;
}

export interface ToolInventoryItem {
  toolName: string;
  kind: string;
  description: string;
  schemaJson: string;
  updatedAtUtc: string;
}

export interface WorkspaceMemoryItem {
  entryKey: string;
  scope: string;
  projectId: string | null;
  valueJson: string;
  version: number;
  updatedAtUtc: string;
}

async function reqJson<T>(path: string, token: string, options: RequestInit = {}): Promise<T> {
  const headers = new Headers(options.headers);
  headers.set('accept', 'application/json, application/problem+json');
  headers.set('authorization', `Bearer ${token}`);
  if (options.body) headers.set('content-type', 'application/json');
  const res = await fetch(path, { ...options, headers, cache: 'no-store' });
  if (!res.ok) throw await parseApiError(res, 'session');
  return res.json() as Promise<T>;
}

export const opsRegistryApi = {
  listAuditEvents: (token: string, actor?: string, action?: string) => {
    const params = new URLSearchParams();
    if (actor) params.set('actor', actor);
    if (action) params.set('action', action);
    const qs = params.toString();
    return reqJson<{ items: SecurityAuditEventItem[] }>(`/api/operations/audit-events${qs ? `?${qs}` : ''}`, token);
  },
  listSkills: (token: string) => reqJson<AgentSkillItem[]>('/api/agent/skills', token),
  createSkill: (token: string, payload: { skillKey: string; name: string; version: string; description: string; category: string }) =>
    reqJson<AgentSkillItem>('/api/agent/skills', token, { method: 'POST', body: JSON.stringify({ ...payload, enabled: true }) }),
  updateSkill: (token: string, skillKey: string, payload: { name: string; version: string; description: string; category: string; enabled: boolean }) =>
    reqJson<AgentSkillItem>(`/api/agent/skills/${encodeURIComponent(skillKey)}`, token, { method: 'PUT', body: JSON.stringify(payload) }),
  deleteSkill: (token: string, skillKey: string) =>
    reqJson<{ deleted: boolean }>(`/api/agent/skills/${encodeURIComponent(skillKey)}`, token, { method: 'DELETE' }),
  listTools: (token: string) => reqJson<ToolInventoryItem[]>('/api/operations/tools', token),
  createTool: (token: string, payload: { toolName: string; kind: string; description: string }) =>
    reqJson<ToolInventoryItem>('/api/operations/tools', token, { method: 'POST', body: JSON.stringify({ ...payload, schemaJson: '{}' }) }),
  updateTool: (token: string, toolName: string, payload: { kind: string; description: string; schemaJson: string }) =>
    reqJson<ToolInventoryItem>(`/api/operations/tools/${encodeURIComponent(toolName)}`, token, { method: 'PUT', body: JSON.stringify(payload) }),
  listMemory: (token: string) => reqJson<WorkspaceMemoryItem[]>('/api/operations/memory-entries', token),
  upsertMemory: (token: string, entryKey: string, payload: { scope: string; valueJson: string; expectedVersion: number | null }) =>
    reqJson<WorkspaceMemoryItem>(`/api/operations/memory-entries/${encodeURIComponent(entryKey)}`, token, { method: 'PUT', body: JSON.stringify(payload) }),
  deleteMemory: (token: string, entryKey: string) =>
    reqJson<{ deleted: boolean }>(`/api/operations/memory-entries/${encodeURIComponent(entryKey)}`, token, { method: 'DELETE' }),
};
