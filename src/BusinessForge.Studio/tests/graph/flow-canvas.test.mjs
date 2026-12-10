import test from 'node:test';
import assert from 'node:assert/strict';
import {
  addFlowNode,
  connectFlowNodes,
  createEmptyFlowDraft,
  moveFlowNode,
  simulateFlowDraft,
  toReactFlowNodesAndEdges,
  undoFlowLayout,
  undoFlowSemantic,
  updateFlowNodeCondition,
  validateFlowDraft,
} from '../../src/features/graph/flow-canvas.ts';
import { simulateFlowViaApi, validateFlowViaApi } from '../../src/features/graph/flow-api.ts';

test('toReactFlowNodesAndEdges maps VisualGraph nodes, edges, and selected state', () => {
  const result = toReactFlowNodesAndEdges(
    {
      nodes: [
        { id: 'n1', label: 'Start', x: 10, y: 20, width: 160, height: 60 },
        { id: 'n2', label: 'Lead', x: 240, y: 20, width: 160, height: 60 },
      ],
      edges: [{ id: 'e1', source: 'n1', target: 'n2', cardinality: '1..*' }],
    },
    'n2'
  );

  assert.equal(result.nodes.length, 2);
  assert.equal(result.nodes[1].selected, true);
  assert.equal(result.edges[0].source, 'n1');
  assert.equal(result.edges[0].target, 'n2');
  assert.equal(result.edges[0].label, '1..*');
});

test('AC-F02/F03: add/connect/move/undo separates layout from semantic and simulates branch trace', () => {
  let draft = createEmptyFlowDraft();
  draft = addFlowNode(draft, 'If', 'Check Qualified', 'isQualified');
  draft = addFlowNode(draft, 'End', 'Approved');
  draft = addFlowNode(draft, 'End', 'Rejected');
  draft = connectFlowNodes(draft, 'node-start', 'node-if-2');
  draft = connectFlowNodes(draft, 'node-if-2', 'node-end-3', 'true');
  draft = connectFlowNodes(draft, 'node-if-2', 'node-end-4', 'false');

  // Layout move does not alter semantic history; undoFlowLayout restores coordinates only
  draft = moveFlowNode(draft, 'node-if-2', 300, 220);
  assert.equal(draft.nodes[1].x, 300);
  draft = undoFlowLayout(draft);
  assert.equal(draft.nodes[1].x, 240);
  assert.equal(draft.edges.length, 3);

  const validation = validateFlowDraft(draft);
  assert.equal(validation.valid, true);

  const simTrue = simulateFlowDraft(draft, { isQualified: true });
  assert.equal(simTrue.status, 'Completed');
  assert.equal(simTrue.branchTaken, 'true');
  assert.deepEqual(simTrue.trace, ['node-start', 'node-if-2', 'node-end-3']);

  const simFalse = simulateFlowDraft(draft, { isQualified: false });
  assert.equal(simFalse.branchTaken, 'false');
  assert.deepEqual(simFalse.trace, ['node-start', 'node-if-2', 'node-end-4']);

  draft = undoFlowSemantic(draft);
  assert.equal(draft.edges.length, 2);
});

test('AC-F01: validateFlowViaApi and simulateFlowViaApi call scoped FlowEndpoints with bearer', async () => {
  const originalFetch = globalThis.fetch;
  const calls = [];
  globalThis.fetch = async (url, init) => {
    calls.push({ url, init });
    return new Response(
      JSON.stringify(
        url.endsWith('/simulate')
          ? { status: 'Completed', projectId: 'crm', trace: ['node-start'], branchTaken: 'true' }
          : { valid: true, projectId: 'crm', diagnostics: [] }
      ),
      { status: 200, headers: { 'Content-Type': 'application/json' } }
    );
  };

  try {
    const draft = createEmptyFlowDraft();
    const val = await validateFlowViaApi('crm', draft, 'tok-1');
    assert.equal(val.valid, true);
    const sim = await simulateFlowViaApi('crm', draft, { isQualified: true }, 'tok-1');
    assert.equal(sim.status, 'Completed');
    assert.equal(calls.length, 2);
    assert.equal(calls[0].url, '/api/projects/crm/flows/validate');
    assert.equal(calls[1].url, '/api/projects/crm/flows/simulate');
    assert.equal(calls[0].init.headers.Authorization, 'Bearer tok-1');
  } finally {
    globalThis.fetch = originalFetch;
  }
});

test('If/While conditionSpec evaluates leftOperand operator rightOperand (TongTien > 10000000)', () => {
  let draft = createEmptyFlowDraft();
  draft = addFlowNode(draft, 'If', 'Check Amount');
  draft = addFlowNode(draft, 'End', 'High Value');
  draft = addFlowNode(draft, 'End', 'Normal');
  draft = connectFlowNodes(draft, 'node-start', 'node-if-2');
  draft = connectFlowNodes(draft, 'node-if-2', 'node-end-3', 'true');
  draft = connectFlowNodes(draft, 'node-if-2', 'node-end-4', 'false');
  draft = updateFlowNodeCondition(draft, 'node-if-2', {
    leftOperand: 'TongTien',
    operator: '>',
    rightOperand: '10000000',
  });

  const simHigh = simulateFlowDraft(draft, { TongTien: 15000000 });
  assert.equal(simHigh.branchTaken, 'true');
  assert.deepEqual(simHigh.trace, ['node-start', 'node-if-2', 'node-end-3']);

  const simLow = simulateFlowDraft(draft, { TongTien: 5000000 });
  assert.equal(simLow.branchTaken, 'false');
  assert.deepEqual(simLow.trace, ['node-start', 'node-if-2', 'node-end-4']);
});
