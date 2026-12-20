export interface ComponentDescriptor {
  readonly id: string;
  readonly name: string;
  readonly source: string;
  readonly version: string;
  category: 'action' | 'form' | 'data' | 'layout' | 'feedback' | 'navigation' | 'visualization';
  runtimeScope: 'studio' | 'generated' | 'both';
  license: string;
  variants: readonly string[];
  states: readonly string[];
  tokens: readonly string[];
  a11y: string;
  slots: readonly string[];
}

export const STUDIO_COMPONENT_CATALOG: readonly ComponentDescriptor[] = [
  { id: 'bf-app-shell', name: 'AppShell', source: 'src/shared/ui/AppShell.tsx', version: '1.0.0', category: 'navigation', runtimeScope: 'studio', license: 'MIT', variants: ['default'], states: ['default', 'active-nav', 'mobile-collapsed'], tokens: ['--bf-color-surface', '--bf-color-border', '--bf-color-text'], a11y: 'Landmark nav with aria-current="page" and keyboard focus', slots: ['children', 'topActions'] },
  { id: 'bf-badge', name: 'Badge', source: 'src/shared/ui/Badge.tsx', version: '1.0.0', category: 'data', runtimeScope: 'both', license: 'MIT', variants: ['neutral', 'success', 'warning', 'danger', 'info'], states: ['default'], tokens: ['--bf-color-surface-muted', '--bf-color-text'], a11y: 'Always pairs status text with semantic color', slots: ['children'] },
  { id: 'bf-brand-logo', name: 'BrandLogo', source: 'src/shared/ui/BrandLogo.tsx', version: '1.0.0', category: 'layout', runtimeScope: 'studio', license: 'MIT', variants: ['mark', 'wordmark', 'lockup'], states: ['default'], tokens: ['--bf-color-primary', '--bf-color-text'], a11y: 'Decorative SVG uses aria-hidden or explicit accessible label', slots: [] },
  { id: 'bf-button', name: 'Button', source: 'src/shared/ui/Button.tsx', version: '1.0.0', category: 'action', runtimeScope: 'both', license: 'MIT', variants: ['primary', 'secondary', 'quiet'], states: ['default', 'hover', 'focus', 'disabled', 'busy'], tokens: ['--bf-color-primary', '--bf-color-border', '--bf-color-focus'], a11y: 'Native button with disabled/busy suppression and ariaLabel support', slots: [] },
  { id: 'bf-data-table', name: 'DataTable', source: 'src/shared/ui/DataTable.tsx', version: '1.0.0', category: 'data', runtimeScope: 'both', license: 'MIT', variants: ['default'], states: ['ready', 'empty'], tokens: ['--bf-color-surface', '--bf-color-border', '--bf-color-text'], a11y: 'Caption, scope="col" headers, horizontal scroll wrapper', slots: ['emptyMessage'] },
  { id: 'bf-empty-state', name: 'EmptyState', source: 'src/shared/ui/EmptyState.tsx', version: '1.0.0', category: 'feedback', runtimeScope: 'both', license: 'MIT', variants: ['default'], states: ['empty'], tokens: ['--bf-color-surface-muted', '--bf-color-text-muted'], a11y: 'Heading, explanation, optional action; decorative asset alt=""', slots: ['action'] },
  { id: 'bf-form-field', name: 'FormField', source: 'src/shared/ui/FormField.tsx', version: '1.0.0', category: 'form', runtimeScope: 'both', license: 'MIT', variants: ['text', 'password', 'email', 'search'], states: ['default', 'focus', 'error', 'disabled', 'readOnly'], tokens: ['--bf-color-border', '--bf-color-danger', '--bf-color-focus'], a11y: 'Linked <label htmlFor>, aria-describedby for hint/error, role="alert" on error', slots: ['hint', 'error'] },
  { id: 'bf-icon', name: 'Icon', source: 'src/shared/ui/Icon.tsx', version: '1.0.0', category: 'layout', runtimeScope: 'studio', license: 'MIT', variants: ['sm', 'md', 'lg'], states: ['default'], tokens: ['--bf-color-text'], a11y: 'SVG sprite reference; decorative icons use aria-hidden="true"', slots: [] },
  { id: 'bf-modal', name: 'Modal', source: 'src/shared/ui/Modal.tsx', version: '1.0.0', category: 'feedback', runtimeScope: 'both', license: 'MIT', variants: ['dialog'], states: ['closed', 'open'], tokens: ['--bf-color-surface', '--bf-color-border', '--bf-z-dialog'], a11y: 'Native <dialog> showModal, Escape close, aria-labelledby heading, opener focus return', slots: ['children', 'footer'] },
  { id: 'bf-page-header', name: 'PageHeader', source: 'src/shared/ui/PageHeader.tsx', version: '1.0.0', category: 'layout', runtimeScope: 'studio', license: 'MIT', variants: ['default'], states: ['default'], tokens: ['--bf-color-text', '--bf-color-text-muted'], a11y: 'Single primary page heading and action slot', slots: ['actions'] },
  { id: 'bf-panel', name: 'Panel', source: 'src/shared/ui/Panel.tsx', version: '1.0.0', category: 'layout', runtimeScope: 'both', license: 'MIT', variants: ['surface', 'muted'], states: ['default'], tokens: ['--bf-color-surface', '--bf-color-surface-muted', '--bf-color-border'], a11y: 'Section container with optional heading', slots: ['children'] },
  { id: 'bf-status-message', name: 'StatusMessage', source: 'src/shared/ui/StatusMessage.tsx', version: '1.0.0', category: 'feedback', runtimeScope: 'both', license: 'MIT', variants: ['status', 'error', 'success'], states: ['visible'], tokens: ['--bf-color-surface', '--bf-color-error', '--bf-color-success'], a11y: 'role="alert" for error, role="status" for status/success', slots: [] },
  { id: 'bf-toast', name: 'ToastProvider', source: 'src/shared/ui/ToastProvider.tsx', version: '1.0.0', category: 'feedback', runtimeScope: 'studio', license: 'MIT', variants: ['success', 'info', 'error'], states: ['visible', 'dismissed'], tokens: ['--bf-color-surface-elevated', '--bf-color-border', '--bf-color-success', '--bf-color-primary', '--bf-color-danger'], a11y: 'Fixed bottom-right stack; role="alert" for error, role="status" for success/info, dismiss button', slots: [] },
  { id: 'bf-tabs', name: 'Tabs', source: 'src/shared/ui/Tabs.tsx', version: '1.0.0', category: 'navigation', runtimeScope: 'both', license: 'MIT', variants: ['default'], states: ['default', 'selected', 'disabled'], tokens: ['--bf-color-primary', '--bf-color-border', '--bf-color-focus'], a11y: 'role="tablist"/tab, aria-selected, roving tabIndex, Arrow/Home/End keys', slots: [] },
  { id: 'bf-theme-picker', name: 'ThemePicker', source: 'src/shared/ui/ThemePicker.tsx', version: '1.0.0', category: 'form', runtimeScope: 'studio', license: 'MIT', variants: ['light', 'dark', 'system'], states: ['default', 'focus'], tokens: ['--bf-color-surface', '--bf-color-text'], a11y: 'Labeled <select> controlling theme preference', slots: [] },
];

export function validateComponentCatalog(
  entries: readonly ComponentDescriptor[],
  allowedLicenses: readonly string[] = ['MIT', 'Apache-2.0']
): { valid: boolean; errors: string[] } {
  const errors: string[] = [];
  const seenIds = new Set<string>();
  const seenSources = new Set<string>();
  for (const item of entries) {
    if (!item.id.trim()) errors.push('Component id is required.');
    if (!item.name.trim()) errors.push(`Component name is required on "${item.id}".`);
    if (!item.source.trim()) errors.push(`Component source is required on "${item.id}".`);
    if (seenIds.has(item.id)) errors.push(`Duplicate component id "${item.id}".`);
    if (seenSources.has(item.source)) errors.push(`Duplicate component source "${item.source}".`);
    seenIds.add(item.id);
    seenSources.add(item.source);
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
