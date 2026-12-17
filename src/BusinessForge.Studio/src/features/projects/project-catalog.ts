import type {ContractDiagnostic, ContractResult} from '../../shared/contracts/generated-frontend';
import type {ProjectCatalogState, RepositoryBinding, Versioned} from '../../shared/contracts/studio-authoring';
import type {Project, ProjectDraft, Session} from '../../shared/api/session-api';

export interface ProjectCatalogSnapshot {
  readonly workspaceId: string | null;
  readonly projects: readonly Project[];
  readonly loading: boolean;
  readonly error: ContractDiagnostic | null;
}

export type RepositoryBindingViewState =
  | {readonly configured: false; readonly message: string}
  | {readonly configured: true; readonly binding: Versioned<RepositoryBinding>};

export interface ProjectCatalogControllerOptions {
  readonly listProjects: (token: string, signal?: AbortSignal) => Promise<Project[]>;
  readonly createProject?: (token: string, draft: ProjectDraft, signal?: AbortSignal) => Promise<Project>;
  readonly onSignOut?: () => void;
  readonly onChange?: (snapshot: ProjectCatalogSnapshot) => void;
}

export interface ProjectCatalogController extends ProjectCatalogState {
  getSnapshot(): ProjectCatalogSnapshot;
  setSession(session: Session | null, externalSignal?: AbortSignal): Promise<void>;
  create(draft: ProjectDraft, externalSignal?: AbortSignal): Promise<ContractResult<Project>>;
  dispose(): void;
}

export function describeRepositoryBinding(binding: Versioned<RepositoryBinding> | null): RepositoryBindingViewState {
  if (!binding) {
    return {
      configured: false,
      message: 'Chưa cấu hình repository binding (chờ kết nối G-02).',
    };
  }
  return {configured: true, binding};
}

function projectBindingPath(projectId: string): string {
  if (!/^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$/.test(projectId)) {
    throw new Error('Invalid project identifier');
  }
  return `/api/projects/${projectId}/repository-binding`;
}

export async function loadRepositoryBinding(
  session: Session,
  projectId: string,
  signal: AbortSignal,
  fetcher: typeof fetch = fetch,
): Promise<Versioned<RepositoryBinding> | null> {
  const response = await fetcher(projectBindingPath(projectId), {
    method: 'GET',
    signal,
    redirect: 'error',
    cache: 'no-store',
    headers: {accept: 'application/json', authorization: `Bearer ${session.token}`},
  });
  if (response.status === 404) return null;
  if (!response.ok) {
    const body = await response.json().catch(() => null) as {error?: unknown} | null;
    const error = new Error(typeof body?.error === 'string' ? body.error : `HTTP ${response.status}`);
    (error as {status?: number}).status = response.status;
    throw error;
  }
  const data = await response.json() as {origin: string; mainRef: string; displayName: string; version: number};
  return {
    version: String(data.version),
    value: {
      remoteUrl: data.origin,
      branch: data.mainRef,
      projectRoot: `generated-apps/${projectId}`,
    },
  };
}

export async function deleteRepositoryBinding(
  session: Session,
  projectId: string,
  fetcher: typeof fetch = fetch,
): Promise<void> {
  const response = await fetcher(projectBindingPath(projectId), {
    method: 'DELETE',
    redirect: 'error',
    cache: 'no-store',
    headers: {accept: 'application/json', authorization: `Bearer ${session.token}`},
  });
  if (!response.ok && response.status !== 204) {
    const body = await response.json().catch(() => null) as {error?: unknown} | null;
    const error = new Error(typeof body?.error === 'string' ? body.error : `HTTP ${response.status}`);
    (error as {status?: number}).status = response.status;
    throw error;
  }
}

export async function saveRepositoryBinding(
  session: Session,
  projectId: string,
  binding: RepositoryBinding,
  expectedVersion: string,
  signal: AbortSignal,
  fetcher: typeof fetch = fetch,
): Promise<Versioned<RepositoryBinding>> {
  const response = await fetcher(projectBindingPath(projectId), {
    method: 'PUT',
    signal,
    redirect: 'error',
    cache: 'no-store',
    headers: {
      accept: 'application/json',
      'content-type': 'application/json',
      authorization: `Bearer ${session.token}`,
    },
    body: JSON.stringify({
      remoteUrl: binding.remoteUrl,
      branch: binding.branch,
      projectRoot: binding.projectRoot,
      expectedVersion: expectedVersion ? Number(expectedVersion) : null,
    }),
  });
  if (!response.ok) {
    const body = await response.json().catch(() => null) as {error?: unknown} | null;
    const error = new Error(typeof body?.error === 'string' ? body.error : `HTTP ${response.status}`);
    (error as {status?: number}).status = response.status;
    throw error;
  }
  const data = await response.json() as {origin: string; mainRef: string; version: number};
  return {
    version: String(data.version),
    value: {
      remoteUrl: data.origin,
      branch: data.mainRef,
      projectRoot: binding.projectRoot,
    },
  };
}

function readApiErrorStatus(error: unknown): {status: number; message: string} | null {
  if (typeof error !== 'object' || error === null || !('status' in error)) return null;
  const status = (error as {status?: unknown}).status;
  if (typeof status !== 'number') return null;
  const message = error instanceof Error ? error.message : `HTTP ${status}`;
  return {status, message};
}

function toCatalogDiagnostic(error: unknown): {unauthorized: true} | {unauthorized: false; diagnostic: ContractDiagnostic} {
  const api = readApiErrorStatus(error);
  if (api) {
    if (api.status === 401) return {unauthorized: true};
    if (api.status === 403) {
      return {
        unauthorized: false,
        diagnostic: {code: 'FORBIDDEN', path: 'projects', message: 'Bạn không có quyền xem project.'},
      };
    }
    if (api.status === 404) {
      return {
        unauthorized: false,
        diagnostic: {code: 'NOT_FOUND', path: 'projects', message: 'Không tìm thấy project trong workspace.'},
      };
    }
    if (api.status === 409) {
      return {
        unauthorized: false,
        diagnostic: {code: 'PROJECT_CONFLICT', path: 'slug', message: api.message},
      };
    }
    return {
      unauthorized: false,
      diagnostic: {code: 'CATALOG_HTTP_ERROR', path: 'projects', message: api.message},
    };
  }
  return {
    unauthorized: false,
    diagnostic: {code: 'CATALOG_LOAD_FAILED', path: 'projects', message: String(error)},
  };
}

function linkAbortSignal(controller: AbortController, externalSignal?: AbortSignal): () => void {
  if (!externalSignal) return () => {};
  if (externalSignal.aborted) {
    controller.abort(externalSignal.reason);
    return () => {};
  }
  const onAbort = () => controller.abort(externalSignal.reason);
  externalSignal.addEventListener('abort', onAbort, {once: true});
  return () => externalSignal.removeEventListener('abort', onAbort);
}

export function createProjectCatalogController(options: ProjectCatalogControllerOptions): ProjectCatalogController {
  let currentSession: Session | null = null;
  let activeController: AbortController | null = null;
  let activeRunId = 0;
  let snapshot: ProjectCatalogSnapshot = {
    workspaceId: null,
    projects: [],
    loading: false,
    error: null,
  };

  function updateSnapshot(next: ProjectCatalogSnapshot): void {
    snapshot = next;
    options.onChange?.(snapshot);
  }

  function abortActive(): void {
    activeController?.abort();
    activeController = null;
  }

  async function runLoad(session: Session, clearProjects: boolean, externalSignal?: AbortSignal): Promise<void> {
    abortActive();
    const runId = ++activeRunId;
    const expectedWorkspaceId = session.workspaceId;
    const controller = new AbortController();
    activeController = controller;
    const unlink = linkAbortSignal(controller, externalSignal);

    updateSnapshot({
      workspaceId: expectedWorkspaceId,
      projects: clearProjects ? [] : snapshot.projects,
      loading: true,
      error: null,
    });

    try {
      const rows = await options.listProjects(session.token, controller.signal);
      // Ignore delayed responses from superseded reloads or previous workspaces.
      if (controller.signal.aborted || runId !== activeRunId || currentSession?.workspaceId !== expectedWorkspaceId) {
        return;
      }
      updateSnapshot({
        workspaceId: expectedWorkspaceId,
        projects: rows,
        loading: false,
        error: null,
      });
    } catch (error) {
      if (controller.signal.aborted || runId !== activeRunId || currentSession?.workspaceId !== expectedWorkspaceId) {
        return;
      }
      const mapped = toCatalogDiagnostic(error);
      if (mapped.unauthorized) {
        updateSnapshot({workspaceId: null, projects: [], loading: false, error: null});
        options.onSignOut?.();
        return;
      }
      const denied = mapped.diagnostic.code === 'FORBIDDEN' || mapped.diagnostic.code === 'NOT_FOUND';
      updateSnapshot({
        workspaceId: expectedWorkspaceId,
        projects: clearProjects || denied ? [] : snapshot.projects,
        loading: false,
        error: mapped.diagnostic,
      });
    } finally {
      unlink();
      if (activeController === controller) activeController = null;
    }
  }

  return {
    get projects() { return snapshot.projects; },
    get loading() { return snapshot.loading; },
    get error() { return snapshot.error; },
    getSnapshot() { return snapshot; },
    async setSession(session: Session | null, externalSignal?: AbortSignal): Promise<void> {
      const workspaceChanged = currentSession?.workspaceId !== session?.workspaceId;
      currentSession = session;
      if (!session) {
        activeRunId++;
        abortActive();
        updateSnapshot({workspaceId: null, projects: [], loading: false, error: null});
        return;
      }
      await runLoad(session, workspaceChanged, externalSignal);
    },
    async reload(externalSignal?: AbortSignal): Promise<void> {
      if (!currentSession) return;
      await runLoad(currentSession, false, externalSignal);
    },
    async create(draft: ProjectDraft, externalSignal?: AbortSignal): Promise<ContractResult<Project>> {
      if (!currentSession) {
        return {ok: false, diagnostics: [{code: 'UNAUTHORIZED', path: 'session', message: 'Phiên đăng nhập đã kết thúc.'}]};
      }
      if (!options.createProject) {
        return {ok: false, diagnostics: [{code: 'NOT_CONFIGURED', path: 'create', message: 'Chưa cấu hình createProject.'}]};
      }
      const session = currentSession;
      try {
        const created = await options.createProject(session.token, draft, externalSignal);
        if (!externalSignal?.aborted && currentSession?.workspaceId === session.workspaceId) {
          await runLoad(session, false, externalSignal);
        }
        return {ok: true, value: created};
      } catch (error) {
        if (externalSignal?.aborted) {
          return {ok: false, diagnostics: [{code: 'ABORTED', path: 'projects', message: 'Thao tác đã bị hủy.'}]};
        }
        const mapped = toCatalogDiagnostic(error);
        if (mapped.unauthorized) {
          options.onSignOut?.();
          return {ok: false, diagnostics: [{code: 'UNAUTHORIZED', path: 'session', message: 'Phiên đăng nhập đã hết hạn.'}]};
        }
        return {ok: false, diagnostics: [mapped.diagnostic]};
      }
    },
    dispose(): void {
      activeRunId++;
      abortActive();
    },
  };
}
