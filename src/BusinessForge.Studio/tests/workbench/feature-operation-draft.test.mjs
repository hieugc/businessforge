import test from 'node:test';
import assert from 'node:assert/strict';
import { upsertFeatureOperation } from '../../src/features/business-definition/feature-operation-draft.ts';

test('BD-T02: upsertFeatureOperation adds/updates operation immutably and rejects duplicate operationId', () => {
  const base = {
    features: [
      { id: 'f-1', operationId: 'CRM.LEADS.LIST', featureId: 'leads', kind: 'query', method: 'GET', path: '/api/leads', implementation: 'generated' },
    ],
  };

  const dup = upsertFeatureOperation(base, {
    id: 'f-2',
    featureId: 'leads',
    operationId: 'CRM.LEADS.LIST',
    kind: 'command',
    method: 'POST',
    path: '/api/leads',
    implementation: 'generated',
  });
  assert.equal(dup.ok, false);
  assert.equal(base.features.length, 1);

  const added = upsertFeatureOperation(base, {
    id: 'f-2',
    featureId: 'leads',
    operationId: 'CRM.LEADS.CREATE',
    kind: 'command',
    method: 'POST',
    path: '/api/leads',
    implementation: 'generated',
  });
  assert.equal(added.ok, true);
  assert.equal(base.features.length, 1);
  if (added.ok) {
    assert.equal(added.manifest.features.length, 2);
  }
});
