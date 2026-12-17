import { ApiError, parseApiError } from '../../shared/api/api-error';

export interface ProjectReleaseSummary {
  id: string;
  projectId: string;
  versionTag: string;
  generationJobId: string;
  artifactId: string;
  artifactSha256: string;
  status: string;
  publishedCommitSha: string | null;
  publishedAtUtc: string | null;
  notes: string;
  version: number;
  createdAtUtc: string;
}

export interface CreateReleasePayload {
  versionTag: string;
  generationJobId: string;
  artifactId: string;
  artifactSha256: string;
  notes?: string;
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

export function listReleases(token: string, projectId: string, signal?: AbortSignal): Promise<ProjectReleaseSummary[]> {
  return requestJson<ProjectReleaseSummary[]>(`/api/projects/${encodeURIComponent(projectId)}/releases`, token, { signal });
}

export function createReleaseCandidate(
  token: string,
  projectId: string,
  payload: CreateReleasePayload,
): Promise<ProjectReleaseSummary> {
  return requestJson<ProjectReleaseSummary>(`/api/projects/${encodeURIComponent(projectId)}/releases`, token, {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function publishRelease(
  token: string,
  projectId: string,
  releaseId: string,
  expectedVersion: number,
  commitSha: string,
): Promise<ProjectReleaseSummary> {
  return requestJson<ProjectReleaseSummary>(
    `/api/projects/${encodeURIComponent(projectId)}/releases/${encodeURIComponent(releaseId)}/publish`,
    token,
    {
      method: 'POST',
      body: JSON.stringify({ expectedVersion, commitSha }),
    },
  );
}

export function isUnauthorizedError(error: unknown): boolean {
  return error instanceof ApiError && error.status === 401;
}
