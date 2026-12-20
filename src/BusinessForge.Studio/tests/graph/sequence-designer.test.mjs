import test from 'node:test';
import assert from 'node:assert/strict';
import {
  buildSequenceForFeature,
  extractSequenceFeatures,
  sequenceToMermaid,
} from '../../src/features/graph/sequence-designer.ts';

test('extractSequenceFeatures falls back to AssignLead when model is null or empty', () => {
  const features = extractSequenceFeatures(null);
  assert.equal(features.length, 1);
  assert.equal(features[0].id, 'AssignLead');
});

test('buildSequenceForFeature and sequenceToMermaid project 4 participants and 6 messages', () => {
  const features = extractSequenceFeatures({
    features: [{ id: 'CreateOrder', label: 'CreateOrder', operations: [{ id: 'CreateOrder', api: { method: 'POST', path: '/api/orders' } }] }],
  });
  const state = buildSequenceForFeature(features[0]);
  assert.equal(state.participants.length, 4);
  assert.equal(state.messages.length, 6);
  const mmd = sequenceToMermaid(state);
  assert.match(mmd, /sequenceDiagram/);
  assert.match(mmd, /POST \/api\/orders/);
});
