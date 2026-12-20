export type GeneratedUiRegionId =
  | 'app-shell'
  | 'page-header'
  | 'tabs-bar'
  | 'kpi-row'
  | 'filter-bar'
  | 'data-table'
  | 'detail-card'
  | 'form-drawer'
  | 'status-alert'
  | 'empty-state';

export const DEFAULT_GENERATED_REGIONS: readonly GeneratedUiRegionId[] = [
  'app-shell',
  'page-header',
  'kpi-row',
  'filter-bar',
  'data-table',
  'form-drawer',
];

export interface GeneratedUiLayoutConfig {
  shell: string;
  regions: readonly GeneratedUiRegionId[];
}

const VALID_REGION_SET = new Set<string>([
  'app-shell', 'page-header', 'tabs-bar', 'kpi-row', 'filter-bar',
  'data-table', 'detail-card', 'form-drawer', 'status-alert', 'empty-state',
]);

/**
 * Resolves the active shell and ordered UI regions from generated Business IR uiDesign.
 */
export function resolveGeneratedLayout(uiDesign: unknown, layoutId?: string): GeneratedUiLayoutConfig {
  const layouts = (uiDesign as { layouts?: Array<{ id?: string; shell?: string; regions?: string[] }> } | null | undefined)?.layouts ?? [];
  const target = (layoutId ? layouts.find((l) => l.id === layoutId) : undefined) ?? layouts[0];
  const shell = typeof target?.shell === 'string' && target.shell ? target.shell : 'Sidebar';
  const regions = (target?.regions ?? []).filter((r): r is GeneratedUiRegionId => VALID_REGION_SET.has(r));
  return {
    shell,
    regions: regions.length > 0 ? regions : DEFAULT_GENERATED_REGIONS,
  };
}
