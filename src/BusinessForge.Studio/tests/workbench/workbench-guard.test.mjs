import test from 'node:test';
import assert from 'node:assert/strict';
import { nextTabIndex } from '../../src/shared/ui/ui-primitives.ts';
import {
  modeToDefaultTab,
  resolveWorkbenchTab,
  tabToMode,
} from '../../src/features/business-definition/workbench-navigation.ts';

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

test('resolveWorkbenchTab maps ?tab=json to JSON modal and gates Rule tests for Viewer', () => {
  assert.deepEqual(resolveWorkbenchTab('json', true), { activeTab: 'model', openJson: true });
  assert.deepEqual(resolveWorkbenchTab('testing', false), { activeTab: 'diff', openJson: false });
  assert.deepEqual(resolveWorkbenchTab('testing', true), { activeTab: 'testing', openJson: false });
});

test('tabToMode and modeToDefaultTab map all 6 App Completion Flow steps cleanly', () => {
  assert.equal(tabToMode('model'), 'data');
  assert.equal(tabToMode('features'), 'rules');
  assert.equal(tabToMode('rules'), 'rules');
  assert.equal(tabToMode('permissions'), 'rules');
  assert.equal(tabToMode('graph'), 'flows');
  assert.equal(tabToMode('lifecycle'), 'flows');
  assert.equal(tabToMode('impact'), 'flows');
  assert.equal(tabToMode('app-designer'), 'ui-api');
  assert.equal(tabToMode('api'), 'ui-api');
  assert.equal(tabToMode('testing'), 'verify');
  assert.equal(tabToMode('diff'), 'verify');
  assert.equal(tabToMode('review'), 'verify');
  assert.equal(tabToMode('generation'), 'build-release');
  assert.equal(tabToMode('releases'), 'build-release');

  assert.equal(modeToDefaultTab('data'), 'model');
  assert.equal(modeToDefaultTab('rules'), 'features');
  assert.equal(modeToDefaultTab('flows'), 'graph');
  assert.equal(modeToDefaultTab('ui-api'), 'app-designer');
  assert.equal(modeToDefaultTab('verify', true), 'testing');
  assert.equal(modeToDefaultTab('verify', false), 'diff');
  assert.equal(modeToDefaultTab('build-release'), 'generation');
});
