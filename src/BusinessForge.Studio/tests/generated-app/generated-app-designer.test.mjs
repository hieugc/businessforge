import test from 'node:test';
import assert from 'node:assert/strict';
import {
  deriveDefaultUiDesign,
  planGeneratedAppScreens,
  preserveCustomSlot,
  updateUiDesignTheme,
  upsertUiDesignDashboardWidget,
  upsertUiDesignFormField,
  upsertUiDesignPage,
  upsertUiDesignTableColumn,
  withUpdatedUiDesign,
} from '../../src/features/generation/generated-app-designer.ts';
import fs from 'node:fs';
import {
  APP_COMPONENT_LIBRARY,
  COMPONENT_REGISTRIES,
  addLayoutRegion,
  addPageCustomSlot,
  moveLayoutRegion,
  movePageCustomSlot,
  removeLayoutRegion,
  removePageCustomSlot,
  resolveLayoutRegions,
  setLayoutShell,
} from '../../src/features/generation/app-component-library.ts';
import { resolveGeneratedLayout } from '../../../BusinessForge.ModelGen/templates/frontend/ui-design-regions.ts';

test('GAD-T01: entity with List only emits QueryShell route without CreateForm', () => {
  const plan = planGeneratedAppScreens({
    resourceId: 'leads',
    operations: ['List'],
    grants: ['leads.LIST'],
  });
  assert.deepEqual(plan.routes, ['/leads']);
  assert.deepEqual(plan.actions, ['QueryShell']);
});

test('GAD-T02: preserves custom extension slot across regeneration', () => {
  const plan = planGeneratedAppScreens({
    resourceId: 'leads',
    operations: ['List', 'Create', 'Action'],
    grants: ['leads.LIST', 'leads.CREATE', 'leads.ASSIGN'],
    customSlots: ['crm.leads.summary'],
  });
  assert.ok(plan.actions.includes('CreateForm'));
  assert.ok(plan.actions.includes('PermissionActions:ASSIGN'));
  assert.deepEqual(plan.preservedSlots, ['crm.leads.summary']);
});

test('GAD-T03: deriveDefaultUiDesign builds AP-01..08 metadata from Business IR entities without second schema', () => {
  const irModel = {
    project: { id: 'crm-demo', name: 'CRM' },
    entities: [
      {
        id: 'leads',
        name: 'Lead',
        fields: [
          { id: 'fullName', name: 'Full Name', type: 'string', required: true },
          { id: 'score', name: 'Score', type: 'int', required: false },
        ],
      },
    ],
    features: [{ id: 'leads-crud', entityId: 'leads', operations: ['List', 'Read', 'Create', 'Update'] }],
    permissions: ['leads.LIST', 'leads.READ', 'leads.CREATE', 'leads.UPDATE'],
  };
  const design = deriveDefaultUiDesign(irModel);
  assert.equal(design.pages.length >= 1, true);
  assert.equal(design.layouts[0].shell, 'Sidebar');
  assert.equal(design.formFields.some(f => f.resourceId === 'leads' && f.fieldKey === 'fullName'), true);
  assert.equal(design.tableColumns.some(c => c.resourceId === 'leads' && c.fieldKey === 'score'), true);
  assert.equal(design.apiBindings.some(b => b.resourceId === 'leads' && b.operation === 'List' && b.permission === 'leads.LIST'), true);
  assert.equal(design.theme.preset, 'Enterprise');
});

test('GAD-T04: upserts page, form field, table column, widget, theme, and custom slot into Business IR uiDesign', () => {
  const baseIr = { entities: [{ id: 'orders', name: 'Order', fields: [] }] };
  let design = deriveDefaultUiDesign(baseIr);

  const pageRes = upsertUiDesignPage(design, {
    id: 'orders-overview',
    title: 'Orders Overview',
    route: '/orders/overview',
    resourceId: 'orders',
    layoutId: 'default-shell',
    actions: ['QueryShell'],
  });
  assert.equal(pageRes.ok, true);
  if (pageRes.ok) design = pageRes.design;

  const fieldRes = upsertUiDesignFormField(design, {
    id: 'orders-ref',
    resourceId: 'orders',
    fieldKey: 'referenceCode',
    label: 'Reference Code',
    control: 'Text',
    required: true,
  });
  assert.equal(fieldRes.ok, true);
  if (fieldRes.ok) design = fieldRes.design;

  const colRes = upsertUiDesignTableColumn(design, {
    id: 'orders-ref-col',
    resourceId: 'orders',
    fieldKey: 'referenceCode',
    header: 'Ref',
    sortable: true,
    filterable: true,
  });
  assert.equal(colRes.ok, true);
  if (colRes.ok) design = colRes.design;

  const widgetRes = upsertUiDesignDashboardWidget(design, {
    id: 'orders-kpi',
    title: 'Open Orders',
    kind: 'Kpi',
    resourceId: 'orders',
    span: 4,
  });
  assert.equal(widgetRes.ok, true);
  if (widgetRes.ok) design = widgetRes.design;

  design = updateUiDesignTheme(design, { preset: 'Compact', density: 'compact' });
  design = preserveCustomSlot(design, 'erp.orders.footer');

  const updatedIr = withUpdatedUiDesign(baseIr, design);
  const reloaded = deriveDefaultUiDesign(updatedIr);
  assert.equal(reloaded.pages.some(p => p.id === 'orders-overview'), true);
  assert.equal(reloaded.formFields.some(f => f.id === 'orders-ref'), true);
  assert.equal(reloaded.tableColumns.some(c => c.id === 'orders-ref-col'), true);
  assert.equal(reloaded.dashboardWidgets.some(w => w.id === 'orders-kpi'), true);
  assert.equal(reloaded.theme.preset, 'Compact');
  assert.deepEqual(reloaded.preservedSlots, ['erp.orders.footer']);
});

test('GAD-T05: component library regions add, reorder, remove, and update layout shell immutably', () => {
  assert.equal(APP_COMPONENT_LIBRARY.length, 14);
  assert.equal(COMPONENT_REGISTRIES.length, 7);
  const coveredRegistries = new Set(APP_COMPONENT_LIBRARY.map(item => item.registry));
  for (const reg of COMPONENT_REGISTRIES) {
    assert.equal(coveredRegistries.has(reg), true, `Missing registry: ${reg}`);
  }
  let design = deriveDefaultUiDesign({ entities: [{ id: 'orders', name: 'Order', fields: [] }] });
  const layoutId = design.layouts[0].id;

  design = addLayoutRegion(design, layoutId, 'empty-state');
  assert.equal(resolveLayoutRegions(design, layoutId).includes('empty-state'), true);

  const beforeMove = resolveLayoutRegions(design, layoutId);
  const idx = beforeMove.indexOf('empty-state');
  design = moveLayoutRegion(design, layoutId, 'empty-state', 'up');
  assert.equal(resolveLayoutRegions(design, layoutId).indexOf('empty-state'), idx - 1);

  design = removeLayoutRegion(design, layoutId, 'empty-state');
  assert.equal(resolveLayoutRegions(design, layoutId).includes('empty-state'), false);

  design = setLayoutShell(design, layoutId, 'TopNav');
  assert.equal(design.layouts.find(l => l.id === layoutId)?.shell, 'TopNav');

  const resolved = resolveGeneratedLayout(design, layoutId);
  assert.equal(resolved.shell, 'TopNav');
  assert.equal(resolved.regions.includes('data-table'), true);

  const pageId = design.pages[0].id;
  design = addPageCustomSlot(design, pageId, 'tremor:area-chart');
  design = addPageCustomSlot(design, pageId, 'blocks-so:stats-01');
  assert.deepEqual(design.pages[0].customSlots, ['tremor:area-chart', 'blocks-so:stats-01']);
  design = movePageCustomSlot(design, pageId, 'blocks-so:stats-01', 'up');
  assert.deepEqual(design.pages[0].customSlots, ['blocks-so:stats-01', 'tremor:area-chart']);
  design = removePageCustomSlot(design, pageId, 'tremor:area-chart');
  assert.deepEqual(design.pages[0].customSlots, ['blocks-so:stats-01']);

  const catalogUrl = new URL('../../src/features/generation/ui-library-catalog.generated.json', import.meta.url);
  const catalog = JSON.parse(fs.readFileSync(catalogUrl, 'utf8'));
  assert.equal(catalog.total > 1400, true);
  for (const reg of COMPONENT_REGISTRIES) {
    assert.equal((catalog.counts[reg] ?? 0) > 0, true, `Catalog missing registry ${reg}`);
  }
});
