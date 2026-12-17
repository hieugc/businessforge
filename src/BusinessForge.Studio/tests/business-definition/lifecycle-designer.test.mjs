import test from 'node:test';
import assert from 'node:assert/strict';
import { addWorkflowTransition } from '../../src/features/business-definition/LifecycleDesignerView.tsx';

test('ST-11: addWorkflowTransition appends valid transition and rejects unknown state', () => {
  const workflows = [
    {
      id: 'CRM.LEADS.LIFECYCLE',
      name: 'LeadLifecycle',
      entityId: 'Lead',
      statusType: 'LeadStatus',
      stateField: 'Status',
      initialStateId: 'New',
      states: [{ id: 'New', terminal: false }, { id: 'Qualified', terminal: false }],
      transitions: [{ id: 'QUALIFY', fromStateId: 'New', toStateId: 'Qualified', triggerId: 'CRM.LEADS.QUALIFY' }],
    },
  ];

  const bad = addWorkflowTransition(workflows, 'CRM.LEADS.LIFECYCLE', {
    id: 'BAD',
    fromStateId: 'New',
    toStateId: 'MissingState',
    triggerId: 'CRM.LEADS.BAD',
  });
  assert.equal(bad.ok, false);

  const good = addWorkflowTransition(workflows, 'CRM.LEADS.LIFECYCLE', {
    id: 'reopen',
    fromStateId: 'Qualified',
    toStateId: 'New',
    triggerId: 'CRM.LEADS.REOPEN',
  });
  assert.equal(good.ok, true);
  if (good.ok) {
    assert.equal(good.workflows[0].transitions.length, 2);
    assert.equal(good.workflows[0].transitions[1].id, 'REOPEN');
  }
});
