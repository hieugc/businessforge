import test from 'node:test';
import assert from 'node:assert/strict';
import { parseDescriptor } from './descriptor-guard.ts';

test('parseDescriptor accepts valid Descriptor and rejects unknown structured results', () => {
  const valid = parseDescriptor({
    project: { workspace_id: 'ws-1', project_id: 'crm' },
    manifest_sha256: 'abc123',
    entity_count: 2,
    task_ids: ['BE-01'],
  });
  assert.ok(valid);
  assert.equal(valid.project.project_id, 'crm');

  assert.equal(parseDescriptor(null), null);
  assert.equal(parseDescriptor({ unexpected: true }), null);
  assert.equal(parseDescriptor({ project: { workspace_id: '', project_id: 'crm' } }), null);
});
