import type { ManifestDraft } from '../entity-designer/model-draft';

export interface DesignerFeatureInput {
  id: string;
  name: string;
  entityId: string;
  kind: 'query' | 'crud';
  method: 'GET' | 'POST';
  path: string;
  operationId: string;
}

export interface DesignerRuleInput {
  id: string;
  entityId: string;
  fieldId: string;
  featureId?: string;
  kind: 'required' | 'email' | 'minimum' | 'maximum';
  operand?: number;
  errorCode: string;
  message: string;
}

export interface DesignerGrantInput {
  roleId: 'Viewer' | 'Editor' | 'Admin';
  featureId: string;
  action: 'List' | 'Read' | 'Create' | 'Update' | 'Delete';
  scopeKind: 'workspace' | 'owner';
}

export type FormDraftResult =
  | { ok: true; value: ManifestDraft }
  | { ok: false; error: string };

export function upsertDesignerFeature(manifest: ManifestDraft, input: DesignerFeatureInput): FormDraftResult {
  const id = input.id.trim();
  const name = input.name.trim();
  const path = input.path.trim();
  const operationId = input.operationId.trim();
  if (!id || !name) return { ok: false, error: 'Feature ID and Name are required.' };
  if (!path.startsWith('/')) return { ok: false, error: 'API path must start with "/".' };
  if (!operationId) return { ok: false, error: 'operationId is required.' };
  const entity = manifest.entities.find((e) => e.name === input.entityId);
  if (!entity) return { ok: false, error: `Entity "${input.entityId}" does not exist.` };

  const existing = (manifest.features ?? []) as Array<Record<string, unknown>>;
  if (existing.some((f) => f.id !== id && (f.api as Record<string, unknown> | undefined)?.operationId === operationId)) {
    return { ok: false, error: `Duplicate operationId "${operationId}".` };
  }

  const featureRecord: Record<string, unknown> = input.kind === 'query'
    ? {
        id,
        name,
        entityId: entity.name,
        kind: 'query',
        implementation: 'generated',
        input: [],
        output: { id: `${entity.name.toLowerCase()}-list`, name: `${entity.name}s`, typeRef: entity.name, required: true, collection: true },
        api: { method: input.method, path, operationId },
        steps: ['authorize', 'query'],
      }
    : {
        id,
        name,
        entityId: entity.name,
        kind: 'crud',
        implementation: 'generated',
        sideEffect: 'write',
        input: entity.fields
          .filter((f) => f.name.toLowerCase() !== 'id')
          .map((f) => ({ id: f.id ?? `${entity.name.toLowerCase()}-${f.name.toLowerCase()}`, name: f.name[0].toLowerCase() + f.name.slice(1), typeRef: f.type, required: f.required })),
        output: { id: `new-${entity.name.toLowerCase()}`, name: entity.name, typeRef: entity.name, required: true },
        api: { method: input.method, path, operationId },
        steps: ['authorize', 'validate', 'create'],
      };

  const idx = existing.findIndex((f) => f.id === id);
  const nextFeatures = idx === -1 ? [...existing, featureRecord] : existing.map((f, i) => (i === idx ? featureRecord : f));
  return { ok: true, value: { ...manifest, features: nextFeatures } };
}

export function upsertDesignerRule(manifest: ManifestDraft, input: DesignerRuleInput): FormDraftResult {
  const id = input.id.trim();
  const errorCode = input.errorCode.trim();
  const message = input.message.trim();
  if (!id || !errorCode || !message) return { ok: false, error: 'Rule ID, errorCode, and message are required.' };
  const entity = manifest.entities.find((e) => e.name === input.entityId);
  if (!entity) return { ok: false, error: `Entity "${input.entityId}" does not exist.` };
  const field = entity.fields.find((f) => (f.id ?? f.name) === input.fieldId || f.name === input.fieldId);
  if (!field) return { ok: false, error: `Field "${input.fieldId}" not found on "${entity.name}".` };
  if ((input.kind === 'minimum' || input.kind === 'maximum') && (input.operand === undefined || Number.isNaN(input.operand))) {
    return { ok: false, error: `Numeric operand is required for ${input.kind} rule.` };
  }

  const ruleRecord: Record<string, unknown> = {
    id,
    entityId: entity.name,
    ...(input.featureId ? { featureId: input.featureId } : {}),
    fieldId: field.id ?? field.name,
    kind: input.kind,
    ...(input.operand !== undefined && (input.kind === 'minimum' || input.kind === 'maximum') ? { operand: input.operand } : {}),
    errorCode,
    message,
  };

  const existing = (manifest.rules ?? []) as Array<Record<string, unknown>>;
  const idx = existing.findIndex((r) => r.id === id);
  const nextRules = idx === -1 ? [...existing, ruleRecord] : existing.map((r, i) => (i === idx ? ruleRecord : r));
  return { ok: true, value: { ...manifest, rules: nextRules } };
}

export function toggleDesignerGrant(manifest: ManifestDraft, input: DesignerGrantInput): FormDraftResult {
  if (!input.featureId.trim()) return { ok: false, error: 'Feature ID is required for permission grant.' };
  const roles = Array.isArray(manifest.roles) && manifest.roles.length > 0
    ? manifest.roles
    : [{ id: 'Viewer', parents: [] }, { id: 'Editor', parents: ['Viewer'] }, { id: 'Admin', parents: ['Editor'] }];
  const existing = (manifest.grants ?? []) as Array<Record<string, unknown>>;
  const match = (g: Record<string, unknown>) =>
    g.roleId === input.roleId && g.featureId === input.featureId && g.action === input.action;
  const exists = existing.some(match);
  const nextGrants = exists
    ? existing.filter((g) => !match(g))
    : [...existing, { roleId: input.roleId, featureId: input.featureId, action: input.action, scopeKind: input.scopeKind }];
  return { ok: true, value: { ...manifest, roles, grants: nextGrants } };
}

export function suggestFeatureDefaults(entityName: string, kind: 'query' | 'crud'): {
  id: string;
  name: string;
  path: string;
  operationId: string;
} {
  const clean = entityName.trim();
  const upper = clean.toUpperCase();
  const lower = clean.toLowerCase();
  const plural = lower.endsWith('s') ? lower : `${lower}s`;
  if (kind === 'query') {
    return {
      id: `${upper}.${upper}S.LIST`,
      name: `List${clean}s`,
      path: `/api/${plural}`,
      operationId: `${lower}_list`,
    };
  }
  return {
    id: `${upper}.${upper}S.CREATE`,
    name: `Create${clean}`,
    path: `/api/${plural}`,
    operationId: `${lower}_create`,
  };
}

export function suggestFeatureFromName(
  entityName: string,
  kind: 'query' | 'crud',
  customName: string,
): { id: string; path: string; operationId: string } {
  const base = suggestFeatureDefaults(entityName, kind);
  const slug = customName.trim().replace(/[^a-zA-Z0-9]+/g, '_').replace(/^_+|_+$/g, '');
  if (!slug) {
    return { id: base.id, path: base.path, operationId: base.operationId };
  }
  const entUpper = entityName.trim().replace(/[^a-zA-Z0-9]/g, '').toUpperCase() || 'ENTITY';
  const nameUpper = slug.toUpperCase();
  const nameLower = slug.toLowerCase();
  return {
    id: `${entUpper}.${nameUpper}`,
    path: base.path,
    operationId: `${entityName.trim().toLowerCase()}_${nameLower}`,
  };
}

export function suggestRuleDefaults(
  entityName: string,
  fieldName: string,
  kind: DesignerRuleInput['kind'],
  operand = 0,
): { id: string; errorCode: string; message: string } {
  const ent = entityName.trim().replace(/[^a-zA-Z0-9]/g, '').toUpperCase() || 'ENTITY';
  const fld = fieldName.trim().replace(/[^a-zA-Z0-9]/g, '').toUpperCase() || 'FIELD';
  const kindUpper = kind.toUpperCase();
  const label = fieldName.trim() || 'Field';
  const message =
    kind === 'required' ? `${label} is required.`
      : kind === 'email' ? `${label} must be a valid email address.`
        : kind === 'minimum' ? `${label} must be at least ${operand}.`
          : `${label} must be at most ${operand}.`;
  return {
    id: `${ent}_${fld}_${kindUpper}`,
    errorCode: `${fld}_${kindUpper}`,
    message,
  };
}

export interface CreateInputMismatch {
  featureId: string;
  entityId: string;
  path: string;
  missingFields: string[];
}

export function findCreateInputMismatches(manifest: ManifestDraft): CreateInputMismatch[] {
  const features = (manifest.features ?? []) as Array<Record<string, unknown>>;
  const out: CreateInputMismatch[] = [];
  for (const f of features) {
    const api = f.api as Record<string, unknown> | undefined;
    if (f.kind !== 'crud' || api?.method !== 'POST') continue;
    const entity = manifest.entities.find((e) => e.name === f.entityId);
    if (!entity) continue;
    const inputs = Array.isArray(f.input) ? (f.input as Array<Record<string, unknown>>) : [];
    const inputNames = new Set(inputs.map((i) => String(i.name ?? '').toLowerCase()));
    const missingFields = entity.fields
      .filter((ef) => ef.name.toLowerCase() !== 'id' && !inputNames.has(ef.name.toLowerCase()))
      .map((ef) => ef.name);
    if (missingFields.length > 0) {
      out.push({
        featureId: String(f.id ?? ''),
        entityId: entity.name,
        path: String(api?.path ?? ''),
        missingFields,
      });
    }
  }
  return out;
}

export function syncCreateFeatureInputs(manifest: ManifestDraft, featureId: string): FormDraftResult {
  const features = (manifest.features ?? []) as Array<Record<string, unknown>>;
  const target = features.find((f) => f.id === featureId);
  if (!target) return { ok: false, error: `Feature "${featureId}" not found.` };
  const entity = manifest.entities.find((e) => e.name === target.entityId);
  if (!entity) return { ok: false, error: `Entity "${String(target.entityId)}" not found.` };
  const syncedInput = entity.fields
    .filter((f) => f.name.toLowerCase() !== 'id')
    .map((f) => ({
      id: f.id ?? `${entity.name.toLowerCase()}-${f.name.toLowerCase()}`,
      name: f.name[0].toLowerCase() + f.name.slice(1),
      typeRef: f.type,
      required: f.required,
    }));
  const nextFeatures = features.map((f) => (f.id === featureId ? { ...f, input: syncedInput } : f));
  return { ok: true, value: { ...manifest, features: nextFeatures } };
}
