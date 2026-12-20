export interface GeneratedScreenPlanInput {
  resourceId: string;
  operations: Array<'List' | 'Read' | 'Create' | 'Update' | 'Delete' | 'Action'>;
  grants: string[];
  customSlots?: string[];
}

export interface GeneratedScreenPlan {
  resourceId: string;
  routes: string[];
  actions: string[];
  preservedSlots: string[];
}

export function planGeneratedAppScreens(input: GeneratedScreenPlanInput): GeneratedScreenPlan {
  const grantSet = new Set(input.grants);
  const routes: string[] = [];
  const actions: string[] = [];

  if (input.operations.includes('List') && grantSet.has(`${input.resourceId}.LIST`)) {
    routes.push(`/${input.resourceId}`);
    actions.push('QueryShell');
  }
  if (input.operations.includes('Read') && grantSet.has(`${input.resourceId}.READ`)) {
    routes.push(`/${input.resourceId}/:id`);
  }
  if (input.operations.includes('Create') && grantSet.has(`${input.resourceId}.CREATE`)) {
    routes.push(`/${input.resourceId}/new`);
    actions.push('CreateForm');
  }
  if (input.operations.includes('Update') && grantSet.has(`${input.resourceId}.UPDATE`)) {
    routes.push(`/${input.resourceId}/:id/edit`);
    actions.push('EditForm');
  }
  if (input.operations.includes('Action') && grantSet.has(`${input.resourceId}.ASSIGN`)) {
    actions.push('PermissionActions:ASSIGN');
  }

  return {
    resourceId: input.resourceId,
    routes,
    actions,
    preservedSlots: [...(input.customSlots ?? [])],
  };
}

export interface UiDesignPage {
  id: string;
  title: string;
  route: string;
  resourceId: string;
  layoutId: string;
  actions: string[];
  customSlots?: string[];
}

export type LayoutSpacingPreset = 'compact' | 'normal' | 'spacious';
export type RegionSpan = 'full' | 'half' | 'third';

export interface UiDesignRegionStyle {
  span?: RegionSpan;
  hidden?: boolean;
}

export interface UiDesignLayout {
  id: string;
  name: string;
  shell: 'Sidebar' | 'TopNav' | 'Minimal' | 'Storefront';
  regions: string[];
  layoutMode?: 'stack' | 'grid';
  columns?: 1 | 2 | 3 | 4;
  gap?: LayoutSpacingPreset;
  padding?: LayoutSpacingPreset;
  regionStyles?: Record<string, UiDesignRegionStyle>;
}

export interface UiDesignFormField {
  id: string;
  resourceId: string;
  fieldKey: string;
  label: string;
  control: 'Text' | 'Number' | 'Select' | 'Date' | 'Toggle';
  required: boolean;
}

export interface UiDesignTableColumn {
  id: string;
  resourceId: string;
  fieldKey: string;
  header: string;
  sortable: boolean;
  filterable: boolean;
}

export interface UiDesignDashboardWidget {
  id: string;
  title: string;
  kind: 'Kpi' | 'Table' | 'Chart';
  resourceId: string;
  span: number;
}

export interface UiDesignTheme {
  preset: 'Enterprise' | 'Compact' | 'HighContrast' | 'Storefront';
  primaryColor: string;
  radiusPx: number;
  density: 'comfortable' | 'compact';
  radius?: 'sharp' | 'rounded' | 'pill';
  colorMode?: 'system' | 'light' | 'dark';
  brandName?: string;
  tagline?: string;
  searchPlaceholder?: string;
}

export interface UiDesignApiBinding {
  id: string;
  resourceId: string;
  operation: 'List' | 'Read' | 'Create' | 'Update' | 'Delete' | 'Action';
  method: 'GET' | 'POST' | 'PUT' | 'DELETE';
  path: string;
  permission: string;
}

export interface UiDesignScreenflowEdge {
  id: string;
  fromPageId: string;
  toPageId: string;
  trigger: string;
  label: string;
}

export interface GeneratedAppUiDesign {
  pages: UiDesignPage[];
  layouts: UiDesignLayout[];
  formFields: UiDesignFormField[];
  tableColumns: UiDesignTableColumn[];
  dashboardWidgets: UiDesignDashboardWidget[];
  theme: UiDesignTheme;
  screenflows?: UiDesignScreenflowEdge[];
  artboardPositions?: Record<string, { x: number; y: number }>;
  apiBindings: UiDesignApiBinding[];
  preservedSlots: string[];
}

const DEFAULT_LAYOUT: UiDesignLayout = {
  id: 'default-shell',
  name: 'Standard Sidebar Shell',
  shell: 'Sidebar',
  regions: ['header', 'sidebar', 'main', 'footer'],
};

const DEFAULT_THEME: UiDesignTheme = {
  preset: 'Enterprise',
  primaryColor: '#1d4ed8',
  radiusPx: 8,
  density: 'comfortable',
};

function mapFieldControl(fieldType: string): UiDesignFormField['control'] {
  const lower = fieldType.toLowerCase();
  if (lower.includes('int') || lower.includes('decimal') || lower.includes('number')) return 'Number';
  if (lower.includes('bool')) return 'Toggle';
  if (lower.includes('date') || lower.includes('time')) return 'Date';
  if (lower.includes('enum') || lower.includes('status')) return 'Select';
  return 'Text';
}

function asArray(val: unknown): Array<Record<string, unknown>> {
  return Array.isArray(val) ? val.filter((x): x is Record<string, unknown> => Boolean(x && typeof x === 'object')) : [];
}

export function deriveDefaultUiDesign(model: Record<string, unknown> | null): GeneratedAppUiDesign {
  const existing = (model && typeof model.uiDesign === 'object' && model.uiDesign !== null
    ? model.uiDesign
    : null) as Partial<GeneratedAppUiDesign> | null;

  const entities = asArray(model?.entities);
  const pages: UiDesignPage[] = existing?.pages ? [...existing.pages] : [];
  const formFields: UiDesignFormField[] = existing?.formFields ? [...existing.formFields] : [];
  const tableColumns: UiDesignTableColumn[] = existing?.tableColumns ? [...existing.tableColumns] : [];
  const apiBindings: UiDesignApiBinding[] = existing?.apiBindings ? [...existing.apiBindings] : [];

  if (pages.length === 0) {
    for (const entity of entities) {
      const resourceId = String(entity.id ?? entity.name ?? 'resource');
      const title = String(entity.name ?? resourceId);
      const plan = planGeneratedAppScreens({
        resourceId,
        operations: ['List', 'Read', 'Create', 'Update'],
        grants: [`${resourceId}.LIST`, `${resourceId}.READ`, `${resourceId}.CREATE`, `${resourceId}.UPDATE`],
      });
      pages.push({
        id: `${resourceId}-list`,
        title: `${title} Workspace`,
        route: plan.routes[0] ?? `/resources/${resourceId}`,
        resourceId,
        layoutId: DEFAULT_LAYOUT.id,
        actions: plan.actions,
      });

      if (apiBindings.every(b => b.resourceId !== resourceId)) {
        const declaredFeatures = asArray(model?.features).filter(f => {
          if (!f.api && !f.kind) return false;
          const targetEntity = String(f.entityId ?? f.entity ?? '').toLowerCase();
          return targetEntity === resourceId.toLowerCase() || targetEntity === title.toLowerCase();
        });
        if (declaredFeatures.length > 0) {
          for (const feat of declaredFeatures) {
            const apiObj = (typeof feat.api === 'object' && feat.api !== null ? feat.api : {}) as Record<string, unknown>;
            const rawMethod = String(apiObj.method ?? (feat.kind === 'query' ? 'GET' : 'POST')).toUpperCase();
            const method: UiDesignApiBinding['method'] =
              rawMethod === 'GET' || rawMethod === 'PUT' || rawMethod === 'DELETE' ? rawMethod : 'POST';
            const apiPath = String(apiObj.path ?? `/api/${resourceId.toLowerCase()}s`);
            const rawKind = String(feat.kind ?? '').toLowerCase();
            const opName: UiDesignApiBinding['operation'] =
              rawKind === 'query' ? 'List' : rawKind === 'command' ? 'Create' : 'Action';
            apiBindings.push({
              id: `${String(feat.id ?? resourceId)}-${opName.toLowerCase()}`,
              resourceId,
              operation: opName,
              method,
              path: apiPath,
              permission: String(feat.permission ?? `${resourceId}.${opName.toUpperCase()}`),
            });
          }
        } else {
          const defaultApiPath = `/api/${resourceId.toLowerCase()}s`;
          apiBindings.push(
            { id: `${resourceId}-list-api`, resourceId, operation: 'List', method: 'GET', path: defaultApiPath, permission: `${resourceId}.LIST` },
            { id: `${resourceId}-create-api`, resourceId, operation: 'Create', method: 'POST', path: defaultApiPath, permission: `${resourceId}.CREATE` },
          );
        }
      }

      const fields = asArray(entity.fields);
      for (const field of fields) {
        const fieldKey = String(field.id ?? field.name ?? '');
        if (!fieldKey) continue;
        const label = String(field.name ?? fieldKey);
        if (!formFields.some(f => f.resourceId === resourceId && f.fieldKey === fieldKey)) {
          formFields.push({
            id: `${resourceId}-${fieldKey}-field`,
            resourceId,
            fieldKey,
            label,
            control: mapFieldControl(String(field.type ?? 'string')),
            required: Boolean(field.required),
          });
        }
        if (!tableColumns.some(c => c.resourceId === resourceId && c.fieldKey === fieldKey)) {
          tableColumns.push({
            id: `${resourceId}-${fieldKey}-col`,
            resourceId,
            fieldKey,
            header: label,
            sortable: true,
            filterable: true,
          });
        }
      }
    }
  }

  return {
    pages,
    layouts: existing?.layouts?.length ? [...existing.layouts] : [DEFAULT_LAYOUT],
    formFields,
    tableColumns,
    dashboardWidgets: existing?.dashboardWidgets ? [...existing.dashboardWidgets] : [],
    theme: existing?.theme ? { ...DEFAULT_THEME, ...existing.theme } : { ...DEFAULT_THEME },
    apiBindings,
    preservedSlots: existing?.preservedSlots ? [...existing.preservedSlots] : [],
  };
}

export function withUpdatedUiDesign(
  model: Record<string, unknown>,
  uiDesign: GeneratedAppUiDesign,
): Record<string, unknown> {
  return {
    ...model,
    uiDesign,
  };
}

function upsertById<T extends { id: string }>(items: readonly T[], next: T): T[] {
  const index = items.findIndex(item => item.id === next.id);
  if (index === -1) return [...items, next];
  return items.map((item, idx) => (idx === index ? next : item));
}

export function upsertUiDesignPage(
  design: GeneratedAppUiDesign,
  page: UiDesignPage,
): { ok: true; design: GeneratedAppUiDesign } | { ok: false; error: string } {
  if (!page.id.trim() || !page.title.trim() || !page.route.trim()) {
    return { ok: false, error: 'Page id, title, and route are required.' };
  }
  return { ok: true, design: { ...design, pages: upsertById(design.pages, { ...page, id: page.id.trim() }) } };
}

export function upsertUiDesignFormField(
  design: GeneratedAppUiDesign,
  field: UiDesignFormField,
): { ok: true; design: GeneratedAppUiDesign } | { ok: false; error: string } {
  if (!field.id.trim() || !field.fieldKey.trim() || !field.label.trim()) {
    return { ok: false, error: 'Form field id, key, and label are required.' };
  }
  return { ok: true, design: { ...design, formFields: upsertById(design.formFields, { ...field, id: field.id.trim() }) } };
}

export function upsertUiDesignTableColumn(
  design: GeneratedAppUiDesign,
  column: UiDesignTableColumn,
): { ok: true; design: GeneratedAppUiDesign } | { ok: false; error: string } {
  if (!column.id.trim() || !column.fieldKey.trim() || !column.header.trim()) {
    return { ok: false, error: 'Table column id, key, and header are required.' };
  }
  return { ok: true, design: { ...design, tableColumns: upsertById(design.tableColumns, { ...column, id: column.id.trim() }) } };
}

export function upsertUiDesignDashboardWidget(
  design: GeneratedAppUiDesign,
  widget: UiDesignDashboardWidget,
): { ok: true; design: GeneratedAppUiDesign } | { ok: false; error: string } {
  if (!widget.id.trim() || !widget.title.trim()) {
    return { ok: false, error: 'Widget id and title are required.' };
  }
  return { ok: true, design: { ...design, dashboardWidgets: upsertById(design.dashboardWidgets, { ...widget, id: widget.id.trim() }) } };
}

export function updateUiDesignTheme(
  design: GeneratedAppUiDesign,
  patch: Partial<UiDesignTheme>,
): GeneratedAppUiDesign {
  return {
    ...design,
    theme: {
      ...design.theme,
      ...patch,
    },
  };
}

export function preserveCustomSlot(design: GeneratedAppUiDesign, slot: string): GeneratedAppUiDesign {
  const trimmed = slot.trim();
  if (!trimmed || design.preservedSlots.includes(trimmed)) return design;
  return {
    ...design,
    preservedSlots: [...design.preservedSlots, trimmed],
  };
}

export function deriveDefaultScreenflows(pages: readonly UiDesignPage[]): UiDesignScreenflowEdge[] {
  const edges: UiDesignScreenflowEdge[] = [];
  for (let i = 0; i < pages.length - 1; i += 1) {
    const from = pages[i];
    const to = pages[i + 1];
    edges.push({
      id: `sf-${from.id}-${to.id}`,
      fromPageId: from.id,
      toPageId: to.id,
      trigger: 'onNavigate',
      label: `Go to ${to.title}`,
    });
  }
  return edges;
}

export function upsertUiDesignScreenflow(
  design: GeneratedAppUiDesign,
  edge: UiDesignScreenflowEdge,
): { ok: true; design: GeneratedAppUiDesign } | { ok: false; error: string } {
  if (!edge.id.trim() || !edge.fromPageId.trim() || !edge.toPageId.trim()) {
    return { ok: false, error: 'Screenflow id, source page, and target page are required.' };
  }
  if (edge.fromPageId === edge.toPageId) {
    return { ok: false, error: 'Screenflow source and target must be different pages.' };
  }
  const current = design.screenflows ?? deriveDefaultScreenflows(design.pages);
  return {
    ok: true,
    design: {
      ...design,
      screenflows: upsertById(current, { ...edge, id: edge.id.trim() }),
    },
  };
}

export function removeUiDesignScreenflow(
  design: GeneratedAppUiDesign,
  edgeId: string,
): GeneratedAppUiDesign {
  const current = design.screenflows ?? deriveDefaultScreenflows(design.pages);
  return {
    ...design,
    screenflows: current.filter((e) => e.id !== edgeId),
  };
}

export function reorderUiDesignFormFields(
  design: GeneratedAppUiDesign,
  fromId: string,
  toId: string,
): GeneratedAppUiDesign {
  const items = [...design.formFields];
  const fromIdx = items.findIndex((f) => f.id === fromId);
  const toIdx = items.findIndex((f) => f.id === toId);
  if (fromIdx < 0 || toIdx < 0 || fromIdx === toIdx) return design;
  const [moved] = items.splice(fromIdx, 1);
  items.splice(toIdx, 0, moved);
  return { ...design, formFields: items };
}
