import test from 'node:test';
import assert from 'node:assert/strict';
import { deriveDefaultUiDesign } from '../../src/features/generation/generated-app-designer.ts';
import { duplicateLayoutRegion } from '../../src/features/generation/app-component-library.ts';
import {
  layoutCssVars,
  resolveLayoutStyle,
  resolveRegionStyle,
  spanToGridColumn,
  updateLayoutStyle,
  updateRegionStyle,
  updateThemeTokens,
} from '../../src/features/generation/app-layout-styles.ts';

test('updateLayoutStyle and updateRegionStyle mutate layout tokens immutably', () => {
  const base = deriveDefaultUiDesign({
    project: { id: 'hrm', name: 'HRM' },
    entities: [{ name: 'Employee', fields: [{ name: 'FullName', type: 'string' }] }],
  });
  const layoutId = base.layouts[0].id;

  const withGrid = updateLayoutStyle(base, layoutId, {
    layoutMode: 'grid',
    columns: 3,
    gap: 'spacious',
    padding: 'compact',
  });
  assert.deepEqual(resolveLayoutStyle(withGrid.layouts[0]), {
    layoutMode: 'grid',
    columns: 3,
    gap: 'spacious',
    padding: 'compact',
  });

  const withSpan = updateRegionStyle(withGrid, layoutId, 'kpi-row', { span: 'half', hidden: true });
  assert.deepEqual(resolveRegionStyle(withSpan.layouts[0], 'kpi-row'), {
    span: 'half',
    hidden: true,
  });
  assert.equal(spanToGridColumn('half', 3), 'span 2');
  assert.equal(spanToGridColumn('full', 3), '1 / -1');
});

test('updateThemeTokens and duplicateLayoutRegion preserve schema compatibility', () => {
  const base = deriveDefaultUiDesign({
    project: { id: 'hrm', name: 'HRM' },
    entities: [{ name: 'Employee', fields: [{ name: 'FullName', type: 'string' }] }],
  });
  const layoutId = base.layouts[0].id;

  const themed = updateThemeTokens(base, { radius: 'pill', density: 'compact', colorMode: 'dark' });
  assert.equal(themed.theme.radiusPx, 16);
  assert.equal(themed.theme.density, 'compact');
  assert.equal(themed.theme.colorMode, 'dark');

  const vars = layoutCssVars(themed.layouts[0], themed.theme);
  assert.equal(vars.radiusPx, 16);

  const duped = duplicateLayoutRegion(themed, layoutId, 'kpi-row');
  const kpiCount = duped.layouts[0].regions.filter((r) => r === 'kpi-row').length;
  assert.equal(kpiCount, 2);
});
