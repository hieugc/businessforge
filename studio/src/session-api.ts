export type Project = { id: string; name: string; description: string; entityCount: number; file: string };
export type Session = { token: string; userId: string; workspaceId: string; role: string };
export type ProjectDraft = { slug: string; name: string; description?: string };
type Fetcher = typeof fetch;

export class ApiError extends Error {
  readonly status: number;
  constructor(status: number, message: string) {
    super(message);
    this.status = status;
    this.name = 'ApiError';
  }
}
async function request<T>(path: string, options: RequestInit, token: string | undefined, fetcher: Fetcher): Promise<T> {
  const headers = new Headers(options.headers);
  headers.set('accept', 'application/json');
  if (options.body) headers.set('content-type', 'application/json');
  if (token) headers.set('authorization', 'Bearer ' + token);
  const response = await fetcher(path, { ...options, headers, cache: 'no-store' });
  if (!response.ok) {
    const body = await response.json().catch(() => null);
    throw new ApiError(response.status, typeof body?.error === 'string' ? body.error : 'HTTP ' + response.status);
  }
  return response.json() as Promise<T>;
}

export async function login(username: string, password: string, signal?: AbortSignal, fetcher: Fetcher = fetch): Promise<Session> {
  const result = await request<{token: string}>('/api/auth/login', {
    method: 'POST', signal, body: JSON.stringify({username, password})
  }, undefined, fetcher);
  if (!result.token) throw new Error('Login response is missing a token');
  const user = await request<Omit<Session, 'token'>>('/api/auth/me', {signal}, result.token, fetcher);
  if (!user.userId || !user.workspaceId || !user.role) throw new Error('Login response is missing workspace identity');
  return { ...user, token: result.token };
}

export function listProjects(token: string, signal?: AbortSignal, fetcher: Fetcher = fetch): Promise<Project[]> {
  return request('/api/projects', {signal}, token, fetcher);
}

export function createProject(token: string, draft: ProjectDraft, signal?: AbortSignal, fetcher: Fetcher = fetch): Promise<Project> {
  return request('/api/projects', {method:'POST', signal, body: JSON.stringify(draft)}, token, fetcher);
}
