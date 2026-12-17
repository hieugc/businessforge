import { ApiError, parseApiError } from '../../shared/api/api-error';

export interface ArchitectureProfileSummary {
  id: string;
  version: string;
  deploymentTopology: string;
  applicationArchitecture: string;
  domainModel: string;
  codeOrganization: string;
  apiPresentation: string;
  frontendPresentation: string;
  persistenceProvider: string;
  enabledCapabilities: readonly string[];
  sha256: string;
}

export interface ProjectSettingsDto {
  architectureProfileId: string;
  architectureProfileVersion: string;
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

export function listArchitectureProfiles(token: string, signal?: AbortSignal): Promise<ArchitectureProfileSummary[]> {
  return requestJson<ArchitectureProfileSummary[]>('/api/architecture-profiles', token, { signal });
}

export function getProjectSettings(
  token: string,
  projectId: string,
  signal?: AbortSignal,
): Promise<ProjectSettingsDto> {
  return requestJson<ProjectSettingsDto>(`/api/projects/${encodeURIComponent(projectId)}/settings`, token, { signal });
}

export function updateProjectSettings(
  token: string,
  projectId: string,
  settings: ProjectSettingsDto,
): Promise<ProjectSettingsDto> {
  return requestJson<ProjectSettingsDto>(`/api/projects/${encodeURIComponent(projectId)}/settings`, token, {
    method: 'PUT',
    body: JSON.stringify(settings),
  });
}

export function isUnauthorizedError(error: unknown): boolean {
  return error instanceof ApiError && error.status === 401;
}
