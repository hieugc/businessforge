import type {ContractDiagnostic, ContractResult} from '../../shared/contracts/generated-frontend';
import type {
  ApiValidationDesigner,
  OperationPreview,
  RevisionValidationInput,
  RevisionValidationResult,
} from '../../shared/contracts/studio-authoring';
import type {commitProjectRevision, Session} from '../../shared/session-api';
import type {ManifestDraft} from '../entity-designer/model-draft';

type RecordLike = Record<string, unknown>;
type HttpLocation = 'path' | 'query' | 'body';

export interface FeatureInputSpec {
  readonly id?: string;
  readonly name?: string;
  readonly typeRef?: string;
  readonly required?: boolean;
}

export interface FeatureApiSpec {
  readonly method?: string;
  readonly path?: string;
  readonly operationId?: string;
}

export interface FeatureSpecLike {
  readonly id?: string;
  readonly name?: string;
  readonly kind?: string;
  readonly entityId?: string;
  readonly input?: readonly FeatureInputSpec[];
  readonly output?: FeatureInputSpec;
  readonly api?: FeatureApiSpec;
}

export interface RuleSpecLike {
  readonly id?: string;
  readonly entityId?: string;
  readonly featureId?: string;
  readonly fieldId?: string;
  readonly kind?: string;
  readonly errorCode?: string;
  readonly message?: string;
}

export interface SampleValidationIssue {
  readonly parameterPath: string;
  readonly ruleId?: string;
  readonly errorCode: string;
  readonly message: string;
}

export interface DesignerDependencies {
  readonly fetcher?: typeof fetch;
  readonly saveRevision?: typeof commitProjectRevision;
}

function isRecord(value: unknown): value is RecordLike {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function str(value: unknown, fallback = ''): string {
  return typeof value === 'string' ? value.trim() : fallback;
}

function extractPathParams(routePath: string): Set<string> {
  const names = new Set<string>();
  const pattern = /\{([A-Za-z0-9_]+)(?::[^}]*)?\}/g;
  let match = pattern.exec(routePath);
  while (match !== null) {
    names.add(match[1]);
    match = pattern.exec(routePath);
  }
  return names;
}

function normalizeMethod(feature: FeatureSpecLike): string {
  const explicit = str(feature.api?.method).toUpperCase();
  if (explicit) return explicit;
  return str(feature.kind).toLowerCase() === 'query' ? 'GET' : 'POST';
}

function defaultRoute(feature: FeatureSpecLike): string {
  const explicit = str(feature.api?.path);
  if (explicit) return explicit;
  const entitySlug = (str(feature.entityId) || 'resource').toLowerCase();
  const actionSlug = str(feature.name).toLowerCase();
  return actionSlug ? `/api/${entitySlug}s/${actionSlug}` : `/api/${entitySlug}s`;
}

function defaultOperationId(feature: FeatureSpecLike): string {
  const explicit = str(feature.api?.operationId);
  if (explicit) return explicit;
  const raw = str(feature.id) || str(feature.name) || 'operation';
  return raw.toLowerCase().replace(/[^a-z0-9]+/g, '_').replace(/^_+|_+$/g, '');
}

function inferLocation(wireName: string, method: string, pathParams: Set<string>): HttpLocation {
  if (pathParams.has(wireName)) return 'path';
  if (method === 'GET' || method === 'DELETE' || method === 'HEAD') return 'query';
  return 'body';
}

function asFeatures(model: ManifestDraft): FeatureSpecLike[] {
  return Array.isArray(model.features) ? (model.features.filter(isRecord) as FeatureSpecLike[]) : [];
}

function asRules(model: ManifestDraft): RuleSpecLike[] {
  return Array.isArray(model.rules) ? (model.rules.filter(isRecord) as RuleSpecLike[]) : [];
}

export function findDuplicateRoutes(features: readonly FeatureSpecLike[]): ContractDiagnostic[] {
  const seenRoutes = new Map<string, number>();
  const seenOps = new Map<string, number>();
  const diagnostics: ContractDiagnostic[] = [];

  features.forEach((feature, index) => {
    const method = normalizeMethod(feature);
    const route = defaultRoute(feature);
    const opId = defaultOperationId(feature);
    const routeKey = `${method} ${route.toLowerCase()}`;
    const firstRouteIdx = seenRoutes.get(routeKey);
    if (firstRouteIdx !== undefined) {
      diagnostics.push({
        code: 'DUPLICATE_HTTP_ROUTE',
        path: `features.${index}.api.path`,
        message: `Duplicate route ${method} ${route} conflicts with features.${firstRouteIdx}.`,
      });
    } else {
      seenRoutes.set(routeKey, index);
    }

    if (opId) {
      const firstOpIdx = seenOps.get(opId.toLowerCase());
      if (firstOpIdx !== undefined) {
        diagnostics.push({
          code: 'DUPLICATE_OPERATION_ID',
          path: `features.${index}.api.operationId`,
          message: `Duplicate operationId '${opId}' conflicts with features.${firstOpIdx}.`,
        });
      } else {
        seenOps.set(opId.toLowerCase(), index);
      }
    }
  });
  return diagnostics;
}

export function buildOperationPreview(model: ManifestDraft, featureId: string): ContractResult<OperationPreview> {
  const features = asFeatures(model);
  const featureIndex = features.findIndex((item) => str(item.id) === featureId || str(item.name) === featureId);
  if (featureIndex < 0) {
    return {
      ok: false,
      diagnostics: [{code: 'FEATURE_NOT_FOUND', path: 'features', message: `Feature '${featureId}' was not found.`}],
    };
  }

  const feature = features[featureIndex];
  const method = normalizeMethod(feature);
  const path = defaultRoute(feature);
  const operationId = defaultOperationId(feature);
  const pathParams = extractPathParams(path);
  const inputs = Array.isArray(feature.input) ? feature.input.filter(isRecord) : [];
  const diagnostics: ContractDiagnostic[] = [];

  for (const routeDiag of findDuplicateRoutes(features)) {
    if (routeDiag.path.startsWith(`features.${featureIndex}.`)) diagnostics.push(routeDiag);
  }

  const parameters = inputs.map((item, idx) => {
    const inputId = str(item.id) || `input_${idx}`;
    const wireName = str(item.name) || inputId;
    const typeRef = str(item.typeRef);
    if (!typeRef) {
      diagnostics.push({
        code: 'UNRESOLVED_PARAMETER_TYPE',
        path: `features.${featureIndex}.input.${idx}.typeRef`,
        message: `Parameter '${wireName}' has no resolved typeRef.`,
      });
    }
    return {inputId, wireName, in: inferLocation(wireName, method, pathParams), typeRef: typeRef || 'unknown'};
  });

  for (const paramName of pathParams) {
    if (!parameters.some((p) => p.wireName === paramName)) {
      diagnostics.push({
        code: 'UNDECLARED_PATH_PARAM',
        path: `features.${featureIndex}.api.path`,
        message: `Route parameter '{${paramName}}' is not declared in feature inputs.`,
      });
    }
  }

  const rules = asRules(model).filter((rule) => {
    const fId = str(rule.featureId);
    const eId = str(rule.entityId);
    return (fId && fId === str(feature.id)) || (!fId && eId && eId === str(feature.entityId));
  });
  const validationRuleIds = rules.map((r) => str(r.id)).filter(Boolean);
  const errorResponses = new Map<string, {readonly status: number; readonly typeRef?: string; readonly errorCode?: string}>();
  for (const rule of rules) {
    const errorCode = str(rule.errorCode) || 'VALIDATION_FAILED';
    const status = errorCode.includes('NOT_FOUND') ? 404 : errorCode.includes('CONFLICT') ? 409 : 400;
    if (!errorResponses.has(errorCode)) errorResponses.set(errorCode, {status, typeRef: 'ProblemDetails', errorCode});
  }
  const successStatus = method === 'POST' && str(feature.name).startsWith('Create') ? 201 : 200;
  const outputRef = isRecord(feature.output) ? str(feature.output.typeRef) || undefined : undefined;
  const preview: OperationPreview = {
    method,
    path,
    operationId,
    parameters,
    responses: [{status: successStatus, typeRef: outputRef}, ...errorResponses.values()],
    validationRuleIds,
  };
  return diagnostics.length > 0 ? {ok: false, diagnostics} : {ok: true, value: preview};
}

export function validateSamplePayload(
  model: ManifestDraft,
  featureId: string,
  sample: RecordLike,
): SampleValidationIssue[] {
  const features = asFeatures(model);
  const feature = features.find((item) => str(item.id) === featureId || str(item.name) === featureId);
  if (!feature) return [{parameterPath: 'featureId', errorCode: 'FEATURE_NOT_FOUND', message: `Feature '${featureId}' not found.`}];
  const inputs = Array.isArray(feature.input) ? feature.input.filter(isRecord) : [];
  const rules = asRules(model);
  const issues: SampleValidationIssue[] = [];

  for (const item of inputs) {
    const wireName = str(item.name) || str(item.id);
    const required = Boolean(item.required);
    const rawValue = sample[wireName];
    const missing = rawValue === undefined || rawValue === null || (typeof rawValue === 'string' && rawValue.trim() === '');
    if (required && missing) {
      const matchingRule = rules.find(
        (r) =>
          (str(r.featureId) === str(feature.id) || str(r.entityId) === str(feature.entityId)) &&
          (str(r.kind) === 'required' || str(r.fieldId).toLowerCase().endsWith(wireName.toLowerCase())),
      );
      issues.push({
        parameterPath: `sample.${wireName}`,
        ruleId: str(matchingRule?.id) || undefined,
        errorCode: str(matchingRule?.errorCode) || 'REQUIRED_PARAMETER',
        message: str(matchingRule?.message) || `Required parameter '${wireName}' is missing.`,
      });
    }
  }
  return issues;
}

function normalizeServerDiagnostics(payload: unknown): ContractDiagnostic[] {
  if (!isRecord(payload) || !Array.isArray(payload.diagnostics)) return [];
  return payload.diagnostics.filter(isRecord).map((d) => ({
    code: str(d.code, 'VALIDATION_ERROR'),
    path: str(d.path, 'manifest'),
    message: str(d.message, 'Validation failed.'),
  }));
}

export function createApiValidationDesigner(deps: DesignerDependencies = {}): ApiValidationDesigner<ManifestDraft> {
  const fetcher = deps.fetcher ?? fetch;
  const saveRevision: typeof commitProjectRevision =
    deps.saveRevision ??
    (async () => {
      throw new Error('saveRevision delegate is required outside browser bundle.');
    });
  return {
    buildOperationPreview,
    async validateDraft(session: Session, input: RevisionValidationInput, signal: AbortSignal): Promise<RevisionValidationResult> {
      let parsed: unknown;
      try {
        parsed = JSON.parse(input.canonicalSnapshot);
      } catch {
        return {
          status: 'rejected',
          diagnostics: [{code: 'INVALID_JSON', path: 'canonicalSnapshot', message: 'Canonical snapshot is not valid JSON.'}],
        };
      }
      if (!isRecord(parsed) || !Array.isArray(parsed.entities)) {
        return {
          status: 'rejected',
          diagnostics: [{code: 'INVALID_MANIFEST', path: 'entities', message: 'Manifest must declare entities.'}],
        };
      }
      const features = asFeatures(parsed as ManifestDraft);
      const localDiagnostics: ContractDiagnostic[] = [...findDuplicateRoutes(features)];
      for (const f of features) {
        const fid = str(f.id) || str(f.name);
        if (!fid) continue;
        const preview = buildOperationPreview(parsed as ManifestDraft, fid);
        if (!preview.ok) {
          for (const diag of preview.diagnostics) {
            if (!localDiagnostics.some((existing) => existing.code === diag.code && existing.path === diag.path)) {
              localDiagnostics.push(diag);
            }
          }
        }
      }
      if (localDiagnostics.length > 0) return {status: 'rejected', diagnostics: localDiagnostics};

      try {
        const url = `/api/projects/${encodeURIComponent(input.projectId)}/revisions/validate`;
        const response = await fetcher(url, {
          method: 'POST',
          signal,
          redirect: 'error',
          headers: {authorization: `Bearer ${session.token}`, 'content-type': 'application/json'},
          body: JSON.stringify({
            baseRevisionId: input.baseRevisionId,
            canonicalSnapshot: input.canonicalSnapshot,
            digest: input.digest,
          }),
        });
        if (response.status === 404 || response.status === 501 || response.status === 503) {
          return {
            status: 'unavailable',
            diagnostics: [{code: 'VALIDATION_UNAVAILABLE', path: 'revision', message: `Validation endpoint unavailable (HTTP ${response.status}).`}],
          };
        }
        const body = await response.json().catch(() => null);
        if (response.status === 400 || response.status === 422 || response.status === 409) {
          const diags = normalizeServerDiagnostics(body);
          return {
            status: 'rejected',
            diagnostics: diags.length > 0 ? diags : [{code: `HTTP_${response.status}`, path: 'revision', message: 'Validation rejected by server.'}],
          };
        }
        if (!response.ok) {
          return {
            status: 'unavailable',
            diagnostics: [{code: `HTTP_${response.status}`, path: 'revision', message: `Validation request failed with HTTP ${response.status}.`}],
          };
        }
        if (isRecord(body) && body.status === 'rejected') {
          return {status: 'rejected', diagnostics: normalizeServerDiagnostics(body)};
        }
        return {status: 'accepted', diagnostics: normalizeServerDiagnostics(body)};
      } catch (err) {
        if (err instanceof Error && err.name === 'AbortError') throw err;
        return {
          status: 'unavailable',
          diagnostics: [{code: 'VALIDATION_UNAVAILABLE', path: 'revision', message: err instanceof Error ? err.message : 'Validation service unreachable.'}],
        };
      }
    },
    saveRevision,
  };
}
