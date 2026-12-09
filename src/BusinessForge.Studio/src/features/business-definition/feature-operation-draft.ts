export interface FeatureOperationDraft {
  readonly id: string;
  featureId: string;
  operationId: string;
  kind: 'query' | 'command' | 'crud' | 'action';
  method: 'GET' | 'POST' | 'PUT' | 'DELETE';
  path: string;
  implementation: 'generated' | 'custom';
}

export interface ManifestWithFeatures {
  features?: FeatureOperationDraft[];
  [key: string]: unknown;
}

export function upsertFeatureOperation(
  manifest: ManifestWithFeatures,
  op: FeatureOperationDraft
): { ok: true; manifest: ManifestWithFeatures & { features: FeatureOperationDraft[] } } | { ok: false; errors: string[] } {
  const errors: string[] = [];
  if (!op.id.trim()) errors.push('Operation id is required.');
  if (!op.operationId.trim()) errors.push('operationId is required.');
  if (!op.path.trim().startsWith('/')) errors.push('path must start with "/".');

  const existing = Array.isArray(manifest.features) ? manifest.features : [];
  const duplicateOp = existing.find(
    (item) => item.operationId === op.operationId && item.id !== op.id
  );
  if (duplicateOp) {
    errors.push(`Duplicate operationId "${op.operationId}".`);
  }
  if (errors.length > 0) {
    return { ok: false, errors };
  }

  const idx = existing.findIndex((item) => item.id === op.id);
  const nextFeatures =
    idx === -1
      ? [...existing, { ...op }]
      : existing.map((item, i) => (i === idx ? { ...op } : item));

  return {
    ok: true,
    manifest: {
      ...manifest,
      features: nextFeatures,
    },
  };
}
