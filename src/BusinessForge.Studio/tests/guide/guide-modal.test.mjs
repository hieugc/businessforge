import test from 'node:test';
import assert from 'node:assert/strict';
import {
  shouldCloseOnBackdropClick,
  resolveInitialSectionId,
  computeCalloutPosition,
} from '../../src/features/guide/guide-modal.ts';
import { buildGuideSection } from '../support/fixtures.ts';

test('shouldCloseOnBackdropClick returns true only when target equals dialog element', () => {
  const dialog = { nodeName: 'DIALOG' };
  const inner = { nodeName: 'DIV' };
  assert.equal(shouldCloseOnBackdropClick(dialog, dialog), true);
  assert.equal(shouldCloseOnBackdropClick(inner, dialog), false);
  assert.equal(shouldCloseOnBackdropClick(null, dialog), false);
});

test('resolveInitialSectionId matches targetTab or falls back to first section', () => {
  const sections = [
    buildGuideSection({ id: 'sec-overview', targetTab: 'projects' }),
    buildGuideSection({ id: 'sec-def', targetTab: 'business-definition' }),
  ];
  assert.equal(resolveInitialSectionId(sections, 'business-definition'), 'sec-def');
  assert.equal(resolveInitialSectionId(sections, 'unknown-tab'), 'sec-overview');
  assert.equal(resolveInitialSectionId([], 'projects'), '');
});

test('computeCalloutPosition anchors below or above target button and falls back to centered', () => {
  const centered = computeCalloutPosition(null, { width: 1280, height: 800 });
  assert.equal(centered.mode, 'centered');

  const topButton = computeCalloutPosition(
    { top: 40, left: 200, width: 140, height: 40, bottom: 80, right: 340 },
    { width: 1280, height: 800 }
  );
  assert.equal(topButton.mode, 'anchored');
  assert.equal(topButton.arrowDirection, 'up');
  assert.ok(topButton.top >= 80);

  const bottomButton = computeCalloutPosition(
    { top: 720, left: 200, width: 140, height: 40, bottom: 760, right: 340 },
    { width: 1280, height: 800 }
  );
  assert.equal(bottomButton.mode, 'anchored');
  assert.equal(bottomButton.arrowDirection, 'down');
  assert.ok(bottomButton.top < 720);
});
