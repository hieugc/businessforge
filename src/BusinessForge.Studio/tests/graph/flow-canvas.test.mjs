import test from 'node:test';
import assert from 'node:assert/strict';
import { toReactFlowNodesAndEdges } from '../../src/features/graph/flow-canvas.ts';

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
