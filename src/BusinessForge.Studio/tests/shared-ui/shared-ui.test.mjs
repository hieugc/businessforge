import test from 'node:test';
import assert from 'node:assert/strict';
import {
  isButtonInteractive,
  buildDescribedBy,
  nextTabIndex,
} from '../../src/shared/ui/ui-primitives.ts';

test('isButtonInteractive blocks disabled or busy buttons', () => {
  assert.equal(isButtonInteractive({ disabled: false, busy: false }), true);
  assert.equal(isButtonInteractive({ disabled: true, busy: false }), false);
  assert.equal(isButtonInteractive({ disabled: false, busy: true }), false);
});

test('buildDescribedBy links hint and error IDs in order', () => {
  assert.equal(buildDescribedBy('slug', undefined, undefined), undefined);
  assert.equal(buildDescribedBy('slug', 'Hint text', undefined), 'slug-hint');
  assert.equal(buildDescribedBy('slug', 'Hint text', 'Invalid'), 'slug-hint slug-error');
});

test('nextTabIndex wraps around enabled tabs for ArrowRight/ArrowLeft/Home/End', () => {
  const items = [
    { id: 'a', label: 'A' },
    { id: 'b', label: 'B', disabled: true },
    { id: 'c', label: 'C' },
  ];
  assert.equal(nextTabIndex(items, 0, 'ArrowRight'), 2);
  assert.equal(nextTabIndex(items, 2, 'ArrowRight'), 0);
  assert.equal(nextTabIndex(items, 0, 'ArrowLeft'), 2);
  assert.equal(nextTabIndex(items, 0, 'End'), 2);
  assert.equal(nextTabIndex(items, 2, 'Home'), 0);
});
