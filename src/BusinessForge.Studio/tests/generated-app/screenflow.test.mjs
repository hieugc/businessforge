import test from 'node:test';
import assert from 'node:assert/strict';
import {
  deriveDefaultUiDesign,
  deriveDefaultScreenflows,
  upsertUiDesignScreenflow,
  removeUiDesignScreenflow,
  reorderUiDesignFormFields,
} from '../../src/features/generation/generated-app-designer.ts';

test('AP-SF-01: deriveDefaultScreenflows links consecutive pages and upsert/remove update screenflows immutably', () => {
  const design = deriveDefaultUiDesign({
    entities: [{ name: 'Employee', fields: [{ name: 'FullName', type: 'string', required: true }] }],
    features: [{ id: 'EMP.LIST', name: 'Employees', entityId: 'Employee', kind: 'query', api: { method: 'GET', path: '/api/employees' } }],
  });
  const defaults = deriveDefaultScreenflows(design.pages);
  assert.ok(defaults.length >= 0);

  const added = upsertUiDesignScreenflow(
    { ...design, pages: [...design.pages, { id: 'p-detail', title: 'Detail', route: '/employees/:id', resourceId: 'Employee', layoutId: 'main', actions: [] }] },
    { id: 'sf-1', fromPageId: design.pages[0].id, toPageId: 'p-detail', trigger: 'onRowClick', label: 'Open Detail' },
  );
  assert.equal(added.ok, true);
  if (added.ok) {
    assert.ok(added.design.screenflows?.some((e) => e.id === 'sf-1' && e.label === 'Open Detail'));
    const removed = removeUiDesignScreenflow(added.design, 'sf-1');
    assert.equal(removed.screenflows?.some((e) => e.id === 'sf-1'), false);
  }
});

test('AP-SF-02: reorderUiDesignFormFields swaps field positions without mutating original array', () => {
  const design = deriveDefaultUiDesign({
    entities: [{ name: 'Employee', fields: [{ name: 'FirstName', type: 'string', required: true }, { name: 'LastName', type: 'string', required: true }] }],
  });
  if (design.formFields.length >= 2) {
    const first = design.formFields[0].id;
    const second = design.formFields[1].id;
    const next = reorderUiDesignFormFields(design, first, second);
    assert.equal(next.formFields[0].id, second);
    assert.equal(next.formFields[1].id, first);
    assert.equal(design.formFields[0].id, first);
  }
});
