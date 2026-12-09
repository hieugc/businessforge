export interface Descriptor {
  project: { workspace_id: string; project_id: string };
  manifest_sha256: string;
  entity_count: number;
  task_ids: string[];
}

export function parseDescriptor(raw: unknown): Descriptor | null {
  if (typeof raw !== 'object' || raw === null || Array.isArray(raw)) return null;
  const obj = raw as Record<string, unknown>;
  const proj = obj.project as Record<string, unknown> | undefined;
  if (
    !proj ||
    typeof proj !== 'object' ||
    typeof proj.workspace_id !== 'string' ||
    !proj.workspace_id.trim() ||
    typeof proj.project_id !== 'string' ||
    !proj.project_id.trim() ||
    typeof obj.manifest_sha256 !== 'string' ||
    !obj.manifest_sha256.trim() ||
    typeof obj.entity_count !== 'number' ||
    !Array.isArray(obj.task_ids)
  ) {
    return null;
  }
  return {
    project: { workspace_id: proj.workspace_id, project_id: proj.project_id },
    manifest_sha256: obj.manifest_sha256,
    entity_count: obj.entity_count,
    task_ids: obj.task_ids.filter((id): id is string => typeof id === 'string'),
  };
}
