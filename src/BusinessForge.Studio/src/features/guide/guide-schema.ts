export type GuideScenePreset =
  | 'architecture-layers'
  | 'entity-flow'
  | 'pipeline-stages'
  | 'workspace-hub';

export interface GuideNode3D {
  id: string;
  label: string;
  color: string;
  position: [number, number, number];
  description: string;
}

export interface GuideStep {
  id: string;
  title: string;
  detail: string;
  focusNodeId?: string;
  targetSelector?: string;
}

export interface GuideSection {
  id: string;
  order: number;
  title: string;
  category: string;
  summary: string;
  targetTab?: string;
  scenePreset: GuideScenePreset;
  nodes: GuideNode3D[];
  steps: GuideStep[];
}

export interface GuideValidationResult {
  valid: boolean;
  errors: string[];
}

const VALID_PRESETS: ReadonlySet<string> = new Set([
  'architecture-layers',
  'entity-flow',
  'pipeline-stages',
  'workspace-hub',
]);

export function validateGuideSection(section: GuideSection): GuideValidationResult {
  const errors: string[] = [];
  if (!section.id?.trim()) errors.push('Section id is required.');
  if (!section.title?.trim()) errors.push('Section title is required.');
  if (!section.category?.trim()) errors.push('Section category is required.');
  if (!section.summary?.trim()) errors.push('Section summary is required.');
  if (!VALID_PRESETS.has(section.scenePreset)) {
    errors.push(`Invalid scenePreset: ${String(section.scenePreset)}`);
  }
  if (!Array.isArray(section.steps) || section.steps.length === 0) {
    errors.push('At least one guide step is required.');
  } else {
    section.steps.forEach((step, idx) => {
      if (!step.title?.trim()) errors.push(`Step ${idx + 1} title is required.`);
      if (!step.detail?.trim()) errors.push(`Step ${idx + 1} detail is required.`);
    });
  }
  return { valid: errors.length === 0, errors };
}

export function upsertGuideSection(
  sections: readonly GuideSection[],
  incoming: GuideSection
): GuideSection[] {
  const idx = sections.findIndex((s) => s.id === incoming.id);
  if (idx === -1) {
    const nextOrder = sections.length > 0 ? Math.max(...sections.map((s) => s.order)) + 1 : 1;
    return [...sections, { ...incoming, order: incoming.order || nextOrder }];
  }
  return sections.map((s, i) => (i === idx ? { ...incoming } : s));
}

export function deleteGuideSection(sections: readonly GuideSection[], id: string): GuideSection[] {
  return sections
    .filter((s) => s.id !== id)
    .map((s, idx) => ({ ...s, order: idx + 1 }));
}

export function reorderGuideSections(
  sections: readonly GuideSection[],
  fromIndex: number,
  toIndex: number
): GuideSection[] {
  if (
    fromIndex < 0 ||
    toIndex < 0 ||
    fromIndex >= sections.length ||
    toIndex >= sections.length ||
    fromIndex === toIndex
  ) {
    return [...sections];
  }
  const copy = [...sections];
  const [moved] = copy.splice(fromIndex, 1);
  copy.splice(toIndex, 0, moved);
  return copy.map((s, idx) => ({ ...s, order: idx + 1 }));
}

export function exportGuideJson(sections: readonly GuideSection[]): string {
  return JSON.stringify(sections, null, 2);
}

export function importGuideJson(raw: string): { ok: true; sections: GuideSection[] } | { ok: false; error: string } {
  try {
    const parsed: unknown = JSON.parse(raw);
    if (!Array.isArray(parsed) || parsed.length === 0) {
      return { ok: false, error: 'Guide JSON must be a non-empty array of sections.' };
    }
    for (let i = 0; i < parsed.length; i++) {
      const check = validateGuideSection(parsed[i] as GuideSection);
      if (!check.valid) {
        return { ok: false, error: `Section ${i + 1}: ${check.errors.join(' ')}` };
      }
    }
    return { ok: true, sections: parsed as GuideSection[] };
  } catch (err) {
    return { ok: false, error: err instanceof Error ? err.message : String(err) };
  }
}
