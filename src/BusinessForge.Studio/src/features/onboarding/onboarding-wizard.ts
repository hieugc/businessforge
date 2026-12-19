export type OnboardingMode = 'quick-start' | 'advanced';
export type ProjectSourceKind = 'blank' | 'template' | 'import' | 'existing-repo';

export interface OnboardingWizardDraft {
  mode: OnboardingMode;
  sourceKind: ProjectSourceKind;
  slug: string;
  name: string;
  description: string;
  templateId?: string;
  repositoryUrl?: string;
  architectureProfile: string;
  currentStep: number;
  primaryEntityName?: string;
  enableList?: boolean;
  enableCreate?: boolean;
  enqueueOnCreate?: boolean;
}

const SLUG_RE = /^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$/;
const ENTITY_NAME_RE = /^[A-Za-z_][A-Za-z0-9_]{0,63}$/;

export function suggestSlugFromName(name: string): string {
  const normalized = name
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/đ/g, 'd')
    .replace(/Đ/g, 'D')
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
    .slice(0, 63)
    .replace(/-+$/g, '');
  return normalized;
}

export function validateWizardStep(draft: OnboardingWizardDraft): {
  valid: boolean;
  errors: Record<string, string>;
} {
  const errors: Record<string, string> = {};
  if (!SLUG_RE.test(draft.slug.trim())) {
    errors.slug = 'Slug phải bắt đầu bằng chữ thường hoặc số, chỉ gồm chữ thường, số hoặc dấu gạch ngang - (2–63 ký tự, ví dụ: customerapp).';
  }
  const trimmedName = draft.name.trim();
  if (trimmedName.length < 2 || trimmedName.length > 80) {
    errors.name = 'Tên project phải từ 2 đến 80 ký tự.';
  }
  if (draft.sourceKind === 'import') {
    errors.sourceKind = 'Chưa hỗ trợ import trực tiếp trong wizard; hãy tạo project rồi nhập tại Business Workbench → JSON.';
  }
  if (draft.sourceKind === 'existing-repo' && !draft.repositoryUrl?.trim()) {
    errors.repositoryUrl = 'Cần nhập URL repository khi chọn Existing Repository.';
  }
  if (draft.primaryEntityName !== undefined && !ENTITY_NAME_RE.test(draft.primaryEntityName.trim())) {
    errors.primaryEntityName = 'Tên Entity phải bắt đầu bằng chữ cái hoặc _, chỉ gồm chữ, số và _.';
  }
  return { valid: Object.keys(errors).length === 0, errors };
}

export function buildInitialManifestFromWizard(draft: OnboardingWizardDraft): {
  schemaVersion: string;
  projectId: string;
  architectureProfile: string;
  entities: Array<{ id: string; name: string; fields: Array<{ id: string; name: string; type: string; required: boolean }> }>;
  features: Array<{ id: string; name: string; entityId: string; operation: 'list' | 'create' }>;
  roles: Array<{ id: string; name: string }>;
} {
  const entityName = (draft.primaryEntityName || 'Item').trim();
  const entityId = `ent-${entityName.toLowerCase().replace(/[^a-z0-9]+/g, '-')}`;
  const features: Array<{ id: string; name: string; entityId: string; operation: 'list' | 'create' }> = [];

  if (draft.enableList !== false) {
    features.push({
      id: `feat-${entityId}-list`,
      name: `List ${entityName}`,
      entityId,
      operation: 'list',
    });
  }
  if (draft.enableCreate === true) {
    features.push({
      id: `feat-${entityId}-create`,
      name: `Create ${entityName}`,
      entityId,
      operation: 'create',
    });
  }

  return {
    schemaVersion: '1.0.0',
    projectId: draft.slug.trim(),
    architectureProfile: draft.architectureProfile || 'modular-monolith-clean-ddd-vslice@1.0.0',
    entities: [
      {
        id: entityId,
        name: entityName,
        fields: [
          { id: `${entityId}-id`, name: 'id', type: 'uuid', required: true },
          { id: `${entityId}-name`, name: 'name', type: 'string', required: true },
        ],
      },
    ],
    features,
    roles: [
      { id: 'role-viewer', name: 'Viewer' },
      { id: 'role-editor', name: 'Editor' },
    ],
  };
}

export function buildCanonicalManifestFromWizard(draft: OnboardingWizardDraft): string {
  const slug = draft.slug.trim();
  const safeEntity = (draft.primaryEntityName ?? '').trim();
  if (!ENTITY_NAME_RE.test(safeEntity)) {
    throw new Error('Tên Entity không hợp lệ; phải bắt đầu bằng chữ cái hoặc _, chỉ gồm chữ, số và _.');
  }
  const entityPrefix = safeEntity.toUpperCase();
  const routeSegment = safeEntity.toLowerCase() + 's';
  const opPrefix = safeEntity.toLowerCase();
  const features: Array<Record<string, unknown>> = [];
  const grants: Array<Record<string, unknown>> = [];

  if (draft.enableList !== false) {
    const listId = `${entityPrefix}.${entityPrefix}S.LIST`;
    features.push({
      id: listId,
      name: `List${safeEntity}s`,
      entityId: safeEntity,
      kind: 'query',
      implementation: 'generated',
      input: [],
      output: { id: `${opPrefix}-list`, name: `${safeEntity}s`, typeRef: safeEntity, required: true, collection: true },
      api: { method: 'GET', path: `/api/${routeSegment}`, operationId: `${opPrefix}_list` },
      steps: ['authorize', 'query'],
    });
    grants.push({ roleId: 'Viewer', featureId: listId, action: 'List', scopeKind: 'workspace' });
  }
  if (draft.enableCreate === true) {
    const createId = `${entityPrefix}.${entityPrefix}S.CREATE`;
    features.push({
      id: createId,
      name: `Create${safeEntity}`,
      entityId: safeEntity,
      kind: 'crud',
      implementation: 'generated',
      sideEffect: 'write',
      input: [{ id: `${opPrefix}-name`, name: 'name', typeRef: 'string', required: true }],
      output: { id: `new-${opPrefix}`, name: safeEntity, typeRef: safeEntity, required: true },
      api: { method: 'POST', path: `/api/${routeSegment}`, operationId: `${opPrefix}_create` },
      steps: ['authorize', 'validate', 'create'],
    });
    grants.push({ roleId: 'Editor', featureId: createId, action: 'Create', scopeKind: 'workspace' });
  }

  return JSON.stringify({
    schemaVersion: '1.0',
    project: slug,
    description: draft.description.trim() || `${draft.name.trim()} application`,
    types: [],
    entities: [
      {
        name: safeEntity,
        primaryKey: 'Id',
        fields: [
          { id: `${opPrefix}-id`, name: 'Id', type: 'uuid', required: true },
          { id: `${opPrefix}-name`, name: 'Name', type: 'string', required: true },
        ],
      },
    ],
    features,
    roles: [
      { id: 'Viewer', parents: [] },
      { id: 'Editor', parents: ['Viewer'] },
      { id: 'Admin', parents: ['Editor'] },
    ],
    grants,
  });
}

export interface WizardSubmissionState {
  projectCreated: boolean;
  savedRevision?: { id: string; digest: string };
  idempotencyKey?: string;
  enqueuedJobId?: string;
}

export interface WizardSubmissionGateway {
  createProject: (input: { slug: string; name: string; description: string }) => Promise<unknown>;
  saveSettings?: (projectId: string, settings: { architectureProfileId: string; architectureProfileVersion: string }) => Promise<unknown>;
  commitRevision: (projectId: string, baseRevisionId: string | null, canonicalSnapshot: string, digest: string) => Promise<{ id: string; digest: string }>;
  enqueueGeneration: (projectId: string, manifestVersion: string, manifestSha256: string, idempotencyKey: string) => Promise<{ id: string }>;
  sha256: (text: string) => Promise<string>;
  newIdempotencyKey: () => string;
  onProgress?: (state: WizardSubmissionState) => void;
}

export async function submitOnboardingWizard(
  draft: OnboardingWizardDraft,
  state: WizardSubmissionState,
  gateway: WizardSubmissionGateway,
): Promise<WizardSubmissionState> {
  const slug = draft.slug.trim();
  const next: WizardSubmissionState = { ...state };
  if (!next.projectCreated) {
    await gateway.createProject({ slug, name: draft.name.trim(), description: draft.description });
    next.projectCreated = true;
    gateway.onProgress?.({ ...next });
  }
  if (gateway.saveSettings && draft.architectureProfile) {
    await gateway.saveSettings(slug, {
      architectureProfileId: draft.architectureProfile,
      architectureProfileVersion: '1.0.0',
    });
  }
  const canonicalSnapshot = buildCanonicalManifestFromWizard(draft);
  const digest = await gateway.sha256(canonicalSnapshot);
  if (!next.savedRevision || next.savedRevision.digest !== digest) {
    next.savedRevision = await gateway.commitRevision(slug, null, canonicalSnapshot, digest);
    gateway.onProgress?.({ ...next });
  }
  if (draft.enqueueOnCreate && !next.enqueuedJobId) {
    if (!next.idempotencyKey) {
      next.idempotencyKey = gateway.newIdempotencyKey();
      gateway.onProgress?.({ ...next });
    }
    const job = await gateway.enqueueGeneration(slug, '1.0', next.savedRevision.digest, next.idempotencyKey);
    next.enqueuedJobId = job.id;
    gateway.onProgress?.({ ...next });
  }
  return next;
}
