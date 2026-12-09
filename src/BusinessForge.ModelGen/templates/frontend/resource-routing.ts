const UUID_PATTERN = /^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i;
const STORAGE_KEY = 'businessforge.returnRoute';

export interface ContractDiagnostic {
  readonly code: string;
  readonly path: string;
  readonly message: string;
}

export type ContractResult<T> =
  | {readonly ok: true; readonly value: T}
  | {readonly ok: false; readonly diagnostics: readonly ContractDiagnostic[]};

export type ResourceRoute =
  | {readonly kind: 'list' | 'create'; readonly featureId: string}
  | {readonly kind: 'detail' | 'edit'; readonly featureId: string; readonly id: string};

export interface ResourceDescriptor {
  readonly featureId: string;
  readonly name: string;
  readonly entity: string;
  readonly listOperationId: string;
  readonly detailOperationId?: string;
  readonly createOperationId?: string;
  readonly updateOperationId?: string;
}

export interface CapabilitySnapshot {
  readonly workspaceId: string;
  readonly revision: string;
  readonly entries: readonly {readonly featureId: string; readonly action: string; readonly allowed: boolean}[];
}

export interface ResourceRoutePattern {
  readonly kind: ResourceRoute['kind'];
  readonly featureId: string;
  readonly fragmentPattern: string;
}

export interface ResourceRouteTable {
  readonly entries: readonly ResourceRoutePattern[];
  match(fragment: string): ResourceRoute | null;
  href(route: ResourceRoute): string;
}

export function formatResourceHref(route: ResourceRoute): string {
  const base = '#/resources/' + encodeURIComponent(route.featureId);
  if (route.kind === 'list') return base;
  if (route.kind === 'create') return base + '/new';
  if (route.kind === 'detail') return base + '/' + encodeURIComponent(route.id);
  return base + '/' + encodeURIComponent(route.id) + '/edit';
}

export function parseInternalFragment(fragment: string): ResourceRoute | {readonly kind: 'home'} | null {
  if (typeof fragment !== 'string') return null;
  const trimmed = fragment.trim();
  if (!trimmed || trimmed === '#' || trimmed === '#/') return {kind: 'home'};
  if (!trimmed.startsWith('#/resources/')) return null;

  const match = /^#\/resources\/([^/]+)(?:\/([^/]+)(\/edit)?)?$/.exec(trimmed);
  if (!match) return null;
  try {
    const featureId = decodeURIComponent(match[1]);
    if (!featureId) return null;
    const segment = match[2] ? decodeURIComponent(match[2]) : undefined;
    if (segment === 'new' && !match[3]) {
      return {kind: 'create', featureId};
    }
    if (segment !== undefined) {
      if (!UUID_PATTERN.test(segment)) return null;
      return match[3] ? {kind: 'edit', featureId, id: segment} : {kind: 'detail', featureId, id: segment};
    }
    return {kind: 'list', featureId};
  } catch {
    return null;
  }
}

export function sanitizeReturnRoute(input: string | ResourceRoute): ResourceRoute | null {
  if (typeof input === 'string') {
    const parsed = parseInternalFragment(input);
    return parsed && parsed.kind !== 'home' ? parsed : null;
  }
  if (!input || typeof input !== 'object' || !input.featureId) return null;
  if (input.kind === 'detail' || input.kind === 'edit') {
    return UUID_PATTERN.test(input.id) ? input : null;
  }
  return input.kind === 'list' || input.kind === 'create' ? input : null;
}

export function savePendingReturnRoute(route: ResourceRoute, storage?: Pick<Storage, 'setItem'>): string | null {
  const safe = sanitizeReturnRoute(route);
  if (!safe) return null;
  const fragment = formatResourceHref(safe);
  storage?.setItem(STORAGE_KEY, fragment);
  return fragment;
}

export function consumePendingReturnRoute(storage?: Pick<Storage, 'getItem' | 'removeItem'>): ResourceRoute | null {
  if (!storage) return null;
  const raw = storage.getItem(STORAGE_KEY);
  storage.removeItem(STORAGE_KEY);
  return raw ? sanitizeReturnRoute(raw) : null;
}

export function buildRoutes(
  resources: readonly ResourceDescriptor[],
  capabilities: CapabilitySnapshot,
): ContractResult<ResourceRouteTable> {
  const diagnostics: ContractDiagnostic[] = [];
  const seenFeatures = new Set<string>();
  const seenOperations = new Set<string>();

  for (const [index, resource] of resources.entries()) {
    if (!resource.featureId) {
      diagnostics.push({code: 'INVALID_FEATURE_ID', path: `resources[${index}].featureId`, message: 'Missing featureId.'});
      continue;
    }
    if (seenFeatures.has(resource.featureId)) {
      diagnostics.push({
        code: 'DUPLICATE_ROUTE_FEATURE',
        path: `resources[${index}].featureId`,
        message: `Duplicate route for feature '${resource.featureId}'.`,
      });
    } else {
      seenFeatures.add(resource.featureId);
    }

    for (const opId of [resource.listOperationId, resource.detailOperationId, resource.createOperationId, resource.updateOperationId]) {
      if (!opId) continue;
      if (seenOperations.has(opId)) {
        diagnostics.push({
          code: 'DUPLICATE_OPERATION_ID',
          path: `resources[${index}]`,
          message: `Duplicate operationId '${opId}'.`,
        });
      } else {
        seenOperations.add(opId);
      }
    }
  }

  if (diagnostics.length > 0) return {ok: false, diagnostics};

  const allowedList = new Set(
    capabilities.entries.filter(entry => entry.action === 'List' && entry.allowed).map(entry => entry.featureId),
  );

  const visibleResources = resources.filter(resource => allowedList.has(resource.featureId));
  const byFeature = new Map(visibleResources.map(resource => [resource.featureId, resource]));
  const entries: ResourceRoutePattern[] = [];

  for (const resource of visibleResources) {
    const base = `#/resources/${encodeURIComponent(resource.featureId)}`;
    entries.push({kind: 'list', featureId: resource.featureId, fragmentPattern: base});
    if (resource.createOperationId) {
      entries.push({kind: 'create', featureId: resource.featureId, fragmentPattern: `${base}/new`});
    }
    if (resource.detailOperationId) {
      entries.push({kind: 'detail', featureId: resource.featureId, fragmentPattern: `${base}/:id`});
      if (resource.updateOperationId) {
        entries.push({kind: 'edit', featureId: resource.featureId, fragmentPattern: `${base}/:id/edit`});
      }
    }
  }

  return {
    ok: true,
    value: {
      entries,
      match(fragment: string): ResourceRoute | null {
        const parsed = parseInternalFragment(fragment);
        if (!parsed) return null;
        if (parsed.kind === 'home') {
          const first = visibleResources[0];
          return first ? {kind: 'list', featureId: first.featureId} : null;
        }
        const descriptor = byFeature.get(parsed.featureId);
        if (!descriptor) return null;
        if (parsed.kind === 'create' && !descriptor.createOperationId) return null;
        if (parsed.kind === 'detail' && !descriptor.detailOperationId) return null;
        if (parsed.kind === 'edit' && (!descriptor.detailOperationId || !descriptor.updateOperationId)) return null;
        return parsed;
      },
      href(route: ResourceRoute): string {
        return formatResourceHref(route);
      },
    },
  };
}
