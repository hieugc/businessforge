import test from 'node:test';
import assert from 'node:assert/strict';
import {
  validateGuideSection,
  upsertGuideSection,
  deleteGuideSection,
  reorderGuideSections,
  exportGuideJson,
  importGuideJson,
} from '../../src/features/guide/guide-schema.ts';

const sampleSection = {
  id: 'sec-1',
  order: 1,
  title: 'Giới thiệu',
  category: 'Cơ bản',
  summary: 'Tổng quan về BusinessForge',
  scenePreset: 'architecture-layers',
  nodes: [],
  steps: [{ id: 'st-1', title: 'Bước 1', detail: 'Mở Studio' }],
};

test('validateGuideSection rejects missing title or steps', () => {
  const invalid = { ...sampleSection, title: '   ', steps: [] };
  const result = validateGuideSection(invalid);
  assert.equal(result.valid, false);
  assert.ok(result.errors.length >= 2);
});

test('upsertGuideSection adds and updates without mutating input', () => {
  const initial = [sampleSection];
  const added = upsertGuideSection(initial, { ...sampleSection, id: 'sec-2', order: 0, title: 'Entity' });
  assert.equal(initial.length, 1);
  assert.equal(added.length, 2);
  assert.equal(added[1].order, 2);

  const updated = upsertGuideSection(added, { ...added[1], title: 'Entity Updated' });
  assert.equal(updated[1].title, 'Entity Updated');
});

test('deleteGuideSection and reorderGuideSections re-index order', () => {
  const list = [
    sampleSection,
    { ...sampleSection, id: 'sec-2', order: 2, title: 'Hai' },
    { ...sampleSection, id: 'sec-3', order: 3, title: 'Ba' },
  ];
  const reordered = reorderGuideSections(list, 2, 0);
  assert.deepEqual(reordered.map((s) => s.id), ['sec-3', 'sec-1', 'sec-2']);
  assert.deepEqual(reordered.map((s) => s.order), [1, 2, 3]);

  const deleted = deleteGuideSection(reordered, 'sec-1');
  assert.deepEqual(deleted.map((s) => s.id), ['sec-3', 'sec-2']);
  assert.deepEqual(deleted.map((s) => s.order), [1, 2]);
});

test('exportGuideJson and importGuideJson round-trip and reject invalid JSON', () => {
  const json = exportGuideJson([sampleSection]);
  const ok = importGuideJson(json);
  assert.equal(ok.ok, true);
  if (ok.ok) {
    assert.equal(ok.sections[0].title, 'Giới thiệu');
  }

  const bad = importGuideJson('{"not":"an-array"}');
  assert.equal(bad.ok, false);
});
