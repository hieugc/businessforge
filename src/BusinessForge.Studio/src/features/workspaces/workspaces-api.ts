import { ApiError, parseApiError } from '../../shared/api/api-error';

export interface WorkspaceSummary {
  id: string;
  name: string;
  slug: string;
  region: string;
  defaultTargetStack: string;
  status: string;
  role: string;
  createdAtUtc: string;
}

export interface CreateWorkspacePayload {
  name: string;
  slug: string;
  region: string;
  defaultTargetStack: string;
}

export interface SwitchWorkspaceResponse {
  token: string;
  workspaceId: string;
  role: string;
}

async function requestJson<T>(path: string, token: string, options: RequestInit = {}): Promise<T> {
  const headers = new Headers(options.headers);
  headers.set('accept', 'application/json, application/problem+json');
  headers.set('authorization', `Bearer ${token}`);
  if (options.body) {
    headers.set('content-type', 'application/json');
  }
  const response = await fetch(path, { ...options, headers, cache: 'no-store' });
  if (!response.ok) {
    throw await parseApiError(response, 'session');
  }
  return response.json() as Promise<T>;
}

export function listWorkspaces(token: string, signal?: AbortSignal): Promise<WorkspaceSummary[]> {
  return requestJson<WorkspaceSummary[]>('/api/workspaces', token, { signal });
}

export function createWorkspace(token: string, payload: CreateWorkspacePayload): Promise<WorkspaceSummary> {
  return requestJson<WorkspaceSummary>('/api/workspaces', token, {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function switchWorkspace(token: string, workspaceId: string): Promise<SwitchWorkspaceResponse> {
  return requestJson<SwitchWorkspaceResponse>(`/api/workspaces/${encodeURIComponent(workspaceId)}/switch`, token, {
    method: 'POST',
  });
}

export function isUnauthorizedError(error: unknown): boolean {
  return error instanceof ApiError && error.status === 401;
}
