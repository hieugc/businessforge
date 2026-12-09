export interface ComponentDescriptor {
  readonly id: string;
  readonly version: string;
  category: 'action' | 'form' | 'data' | 'layout' | 'feedback' | 'visualization';
  runtimeScope: 'studio' | 'generated' | 'both';
  license: string;
  variants: readonly string[];
  slots: readonly string[];
}

export const STUDIO_COMPONENT_CATALOG: readonly ComponentDescriptor[] = [
  { id: 'bf-button', version: '1.0.0', category: 'action', runtimeScope: 'both', license: 'MIT', variants: ['primary', 'secondary', 'quiet'], slots: [] },
  { id: 'bf-form-field', version: '1.0.0', category: 'form', runtimeScope: 'both', license: 'MIT', variants: ['text', 'password', 'email', 'search'], slots: ['hint', 'error'] },
  { id: 'bf-panel', version: '1.0.0', category: 'layout', runtimeScope: 'both', license: 'MIT', variants: ['surface', 'muted'], slots: ['children'] },
  { id: 'bf-tabs', version: '1.0.0', category: 'layout', runtimeScope: 'both', license: 'MIT', variants: ['default'], slots: [] },
  { id: 'bf-data-table', version: '1.0.0', category: 'data', runtimeScope: 'both', license: 'MIT', variants: ['default'], slots: ['empty'] },
  { id: 'bf-modal', version: '1.0.0', category: 'feedback', runtimeScope: 'both', license: 'MIT', variants: ['dialog'], slots: ['children', 'footer'] },
  { id: 'bf-guide-3d', version: '1.0.0', category: 'visualization', runtimeScope: 'studio', license: 'MIT', variants: ['modal', 'panel'], slots: ['canvas'] },
];

export function validateComponentCatalog(
  entries: readonly ComponentDescriptor[],
  allowedLicenses: readonly string[] = ['MIT', 'Apache-2.0']
): { valid: boolean; errors: string[] } {
  const errors: string[] = [];
  const seen = new Set<string>();
  for (const item of entries) {
    if (!item.id.trim()) errors.push('Component id is required.');
    if (seen.has(item.id)) errors.push(`Duplicate component id "${item.id}".`);
    seen.add(item.id);
    if (!allowedLicenses.includes(item.license)) {
      errors.push(`Disallowed license "${item.license}" on "${item.id}".`);
    }
  }
  return { valid: errors.length === 0, errors };
}

export function filterCatalogByCategory(
  entries: readonly ComponentDescriptor[],
  category?: ComponentDescriptor['category']
): readonly ComponentDescriptor[] {
  if (!category) return entries;
  return entries.filter((item) => item.category === category);
}
