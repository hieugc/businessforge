import type {
  CapabilitySnapshot,
  PermissionActions,
  ResourceDescriptor,
  TransitionCapability,
  WorkflowRecordRef,
  WorkflowTransitionCommand,
  WorkflowTransitionResult,
} from '../../../BusinessForge.Studio/src/shared/contracts/generated-frontend';

export class PermissionActionError extends Error {
  readonly status: number;

  constructor(status: number, message: string) {
    super(message);
    this.name = 'PermissionActionError';
    this.status = status;
  }
}

export interface PermissionActionsConfig {
  readonly baseUrl: string;
  readonly getAccessToken: () => string | null;
  readonly fetchImpl?: typeof fetch;
  readonly onCapabilitiesRevoked?: (snapshot: CapabilitySnapshot | null) => void;
  readonly onSessionExpired?: () => void;
}

export function createPermissionActions(config: PermissionActionsConfig): PermissionActions {
  const fetcher = config.fetchImpl ?? fetch;
  const inFlight = new Map<string, Promise<WorkflowTransitionResult>>();
  let cachedSnapshot: CapabilitySnapshot | null = null;

  async function authedJson(path: string, init: RequestInit, signal?: AbortSignal): Promise<Response> {
    const token = config.getAccessToken();
    const headers = new Headers(init.headers);
    if (token) headers.set('authorization', `Bearer ${token}`);
    const response = await fetcher(`${config.baseUrl.replace(/\/$/, '')}${path}`, {
      ...init,
      headers,
      signal,
      redirect: 'error',
      cache: 'no-store',
    });
    if (response.status === 401) {
      cachedSnapshot = null;
      config.onSessionExpired?.();
    }
    return response;
  }

  return {
    async loadCapabilities(signal: AbortSignal): Promise<CapabilitySnapshot> {
      const response = await authedJson('/api/_businessforge/resource-capabilities', {method: 'GET'}, signal);
      if (!response.ok) {
        if (response.status === 403) {
          cachedSnapshot = null;
          config.onCapabilitiesRevoked?.(null);
        }
        throw new PermissionActionError(response.status, `Capability load failed (HTTP ${response.status}).`);
      }
      const snapshot = (await response.json()) as CapabilitySnapshot;
      if (cachedSnapshot && cachedSnapshot.workspaceId !== snapshot.workspaceId) {
        cachedSnapshot = null;
      }
      cachedSnapshot = snapshot;
      return snapshot;
    },

    visibleResources(
      resources: readonly ResourceDescriptor[],
      capabilities: CapabilitySnapshot,
    ): readonly ResourceDescriptor[] {
      const listAllowed = new Set(
        capabilities.entries.filter((e) => e.action === 'List' && e.allowed).map((e) => e.featureId),
      );
      const createAllowed = new Set(
        capabilities.entries.filter((e) => e.action === 'Create' && e.allowed).map((e) => e.featureId),
      );
      const updateAllowed = new Set(
        capabilities.entries.filter((e) => e.action === 'Update' && e.allowed).map((e) => e.featureId),
      );
      return resources
        .filter((resource) => listAllowed.has(resource.featureId))
        .map((resource) => ({
          ...resource,
          createOperationId: createAllowed.has(resource.featureId) ? resource.createOperationId : undefined,
          updateOperationId: updateAllowed.has(resource.featureId) ? resource.updateOperationId : undefined,
        }));
    },

    async availableTransitions(record: WorkflowRecordRef, signal: AbortSignal): Promise<readonly TransitionCapability[]> {
      const path = `/api/_businessforge/workflows/${encodeURIComponent(record.featureId)}/${encodeURIComponent(record.recordId)}/transitions`;
      const response = await authedJson(path, {method: 'GET'}, signal);
      if (response.status === 403) {
        config.onCapabilitiesRevoked?.(cachedSnapshot);
        return [];
      }
      if (!response.ok) {
        throw new PermissionActionError(response.status, `Failed to load transitions (HTTP ${response.status}).`);
      }
      const data = (await response.json()) as {readonly transitions?: readonly TransitionCapability[]};
      return Array.isArray(data.transitions) ? data.transitions : [];
    },

    async invokeTransition(command: WorkflowTransitionCommand, signal: AbortSignal): Promise<WorkflowTransitionResult> {
      const key = `${command.record.featureId}:${command.record.recordId}:${command.transitionId}`;
      const existing = inFlight.get(key);
      if (existing) return existing;

      const work = (async () => {
        const path = `/api/_businessforge/workflows/${encodeURIComponent(command.record.featureId)}/${encodeURIComponent(command.record.recordId)}/transitions/${encodeURIComponent(command.transitionId)}`;
        const response = await authedJson(
          path,
          {
            method: 'POST',
            headers: {
              'content-type': 'application/json',
              'if-match': command.expectedVersion,
              'idempotency-key': command.idempotencyKey,
            },
            body: JSON.stringify({expectedVersion: command.expectedVersion}),
          },
          signal,
        );
        if (response.status === 403) {
          cachedSnapshot = null;
          config.onCapabilitiesRevoked?.(null);
          throw new PermissionActionError(403, 'Permission revoked before completing workflow transition.');
        }
        if (response.status === 409 || response.status === 412) {
          throw new PermissionActionError(response.status, 'Record version changed concurrently. Reload required.');
        }
        if (!response.ok) {
          throw new PermissionActionError(response.status, `Transition failed (HTTP ${response.status}).`);
        }
        return (await response.json()) as WorkflowTransitionResult;
      })().finally(() => {
        inFlight.delete(key);
      });

      inFlight.set(key, work);
      return work;
    },
  };
}
