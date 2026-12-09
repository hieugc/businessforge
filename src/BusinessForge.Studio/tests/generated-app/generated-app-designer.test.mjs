import test from 'node:test';
import assert from 'node:assert/strict';
import { planGeneratedAppScreens } from '../../src/features/generation/generated-app-designer.ts';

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
