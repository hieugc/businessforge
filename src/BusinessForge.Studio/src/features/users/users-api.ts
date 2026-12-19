import { ApiError, parseApiError } from '../../shared/api/api-error';

export type WorkspaceRole = 'Viewer' | 'Editor' | 'Admin';

export interface WorkspaceUser {
  id: string;
  username: string;
  workspaceId: string;
  role: WorkspaceRole;
}

export interface CreateUserPayload {
  username: string;
  password: string;
  role: WorkspaceRole;
}

async function requestJson<T>(
  path: string,
  token: string,
  options: RequestInit = {},
): Promise<T> {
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

interface RawWorkspaceUser {
  id?: string;
  userId?: string;
  username?: string;
  userName?: string;
  normalizedUserName?: string;
  workspaceId?: string;
  role?: WorkspaceRole;
}

export async function listUsers(token: string, signal?: AbortSignal): Promise<WorkspaceUser[]> {
  const rows = await requestJson<RawWorkspaceUser[]>('/api/users', token, { signal });
  return rows.map((row) => ({
    id: row.id ?? row.userId ?? '',
    username: row.username ?? row.userName ?? row.normalizedUserName ?? row.id ?? 'member',
    workspaceId: row.workspaceId ?? '',
    role: row.role ?? 'Viewer',
  }));
}

export function createUser(token: string, payload: CreateUserPayload): Promise<WorkspaceUser> {
  return requestJson<WorkspaceUser>('/api/users', token, {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function updateUserRole(token: string, userId: string, role: WorkspaceRole): Promise<WorkspaceUser> {
  return requestJson<WorkspaceUser>(`/api/users/${encodeURIComponent(userId)}/role`, token, {
    method: 'PUT',
    body: JSON.stringify({ role }),
  });
}

export function deleteUser(token: string, userId: string): Promise<{ message: string }> {
  return requestJson<{ message: string }>(`/api/users/${encodeURIComponent(userId)}`, token, {
    method: 'DELETE',
  });
}

export function isUnauthorizedError(error: unknown): boolean {
  return error instanceof ApiError && error.status === 401;
}
