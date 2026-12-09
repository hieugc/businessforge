import test from 'node:test';
import assert from 'node:assert/strict';
import { nextTabIndex } from '../../src/shared/ui/ui-primitives.ts';

function buildWorkbenchTabs(canEdit) {
  return [
    { id: 'model', label: 'Data model' },
    { id: 'features', label: 'Features & rules' },
    { id: 'graph', label: 'Graph & impact' },
    ...(canEdit ? [{ id: 'testing', label: 'Rule tests' }] : []),
    { id: 'json', label: 'JSON source' },
  ];
}

test('ProjectWorkbench tabs exclude Rule tests for Viewer and support keyboard cycling', () => {
  const viewerTabs = buildWorkbenchTabs(false);
  assert.equal(viewerTabs.some((t) => t.id === 'testing'), false);
  assert.equal(nextTabIndex(viewerTabs, 2, 'ArrowRight'), 3);
  assert.equal(viewerTabs[3].id, 'json');

  const editorTabs = buildWorkbenchTabs(true);
  assert.equal(editorTabs.some((t) => t.id === 'testing'), true);
  assert.equal(nextTabIndex(editorTabs, 2, 'ArrowRight'), 3);
  assert.equal(editorTabs[3].id, 'testing');
});
