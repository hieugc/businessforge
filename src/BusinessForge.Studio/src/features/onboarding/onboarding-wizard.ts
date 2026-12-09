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
}

const SLUG_RE = /^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$/;

export function validateWizardStep(draft: OnboardingWizardDraft): {
  valid: boolean;
  errors: Record<string, string>;
} {
  const errors: Record<string, string> = {};
  if (!SLUG_RE.test(draft.slug.trim())) {
    errors.slug = 'Slug chỉ gồm chữ thường, số và dấu gạch ngang (2–63 ký tự).';
  }
  const trimmedName = draft.name.trim();
  if (trimmedName.length < 2 || trimmedName.length > 80) {
    errors.name = 'Tên project phải từ 2 đến 80 ký tự.';
  }
  if (draft.sourceKind === 'existing-repo' && !draft.repositoryUrl?.trim()) {
    errors.repositoryUrl = 'Cần nhập URL repository khi chọn Existing Repository.';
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
