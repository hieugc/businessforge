import test from 'node:test';
import assert from 'node:assert/strict';
import {
  computeErdAutoLayout,
  ensureUniqueEntityName,
  suggestRelationshipDraft,
  toErdNodesAndEdges,
} from '../../src/features/entity-designer/erd-layout.ts';

const entities = [
  { name: 'Customer', fields: [{ name: 'Id', type: 'uuid', required: true }, { name: 'Name', type: 'string', required: true }] },
  { name: 'Order', fields: [{ name: 'Id', type: 'uuid', required: true }, { name: 'CustomerId', type: 'uuid', required: false }] },
];

const relationships = [
  { name: 'CustomerOrders', from: 'Customer', to: 'Order', cardinality: 'oneToMany', foreignKey: 'CustomerId', inverseName: 'Customer' },
];

test('ensureUniqueEntityName normalizes and avoids case-insensitive collisions', () => {
  assert.equal(ensureUniqueEntityName('Product', entities), 'Product');
  assert.equal(ensureUniqueEntityName('customer', entities), 'Customer2');
  assert.equal(ensureUniqueEntityName('   ', entities), 'Entity');
});

test('computeErdAutoLayout preserves existing positions and places new entities deterministically', () => {
  const layout = computeErdAutoLayout(entities, { Customer: { x: 200, y: 120 } });
  assert.deepEqual(layout.Customer, { x: 200, y: 120 });
  assert.equal(typeof layout.Order.x, 'number');
  assert.equal(typeof layout.Order.y, 'number');
});

test('toErdNodesAndEdges projects ReactFlow nodes, selection state, and animated manyToMany edges', () => {
  const manyRel = { ...relationships[0], name: 'CustomerTags', cardinality: 'manyToMany' };
  const { nodes, edges } = toErdNodesAndEdges(entities, [relationships[0], manyRel], { Customer: { x: 10, y: 20 } }, 'Order');
  assert.equal(nodes.length, 2);
  assert.equal(nodes[0].id, 'Customer');
  assert.equal(nodes[0].selected, false);
  assert.equal(nodes[1].id, 'Order');
  assert.equal(nodes[1].selected, true);
  assert.deepEqual(nodes[0].position, { x: 10, y: 20 });
  assert.equal(edges.length, 2);
  assert.equal(edges[0].animated, false);
  assert.equal(edges[1].animated, true);
  assert.equal(edges[0].label, 'CustomerOrders (oneToMany)');
});

test('suggestRelationshipDraft detects existing FK on target entity and falls back to <From>Id', () => {
  const detected = suggestRelationshipDraft('Customer', 'Order', entities[1]);
  assert.deepEqual(detected, { name: 'CustomerOrders', foreignKey: 'CustomerId', inverseName: 'Customer' });

  const fallback = suggestRelationshipDraft('Account', 'Order', entities[1]);
  assert.deepEqual(fallback, { name: 'AccountOrders', foreignKey: 'AccountId', inverseName: 'Account' });
});
