import test from 'node:test';
import assert from 'node:assert/strict';
import { addWorkflowState, addWorkflowTransition } from '../../src/features/business-definition/lifecycle-designer.ts';
import { toLifecycleNodesAndEdges } from '../../src/features/business-definition/lifecycle-graph.ts';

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

test('ST-11: addWorkflowState adds unique state and toLifecycleNodesAndEdges projects graph', () => {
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
  const dup = addWorkflowState(workflows, 'CRM.LEADS.LIFECYCLE', { id: 'new', terminal: false });
  assert.equal(dup.ok, false);
  const added = addWorkflowState(workflows, 'CRM.LEADS.LIFECYCLE', { id: 'Converted', terminal: true });
  assert.equal(added.ok, true);
  if (added.ok) {
    const { nodes, edges } = toLifecycleNodesAndEdges(added.workflows[0], 'Converted', 'New');
    assert.equal(nodes.length, 3);
    assert.equal(edges.length, 1);
    assert.equal(nodes[0].data.isInitial, true);
    assert.equal(nodes[0].data.isActiveSim, true);
    assert.equal(nodes[2].data.selected, true);
    assert.equal(edges[0].animated, true);
  }
});
