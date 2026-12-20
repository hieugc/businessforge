import test from 'node:test';
import assert from 'node:assert/strict';
import {
  defaultToastDuration,
  dismissToastItem,
  enqueueToast,
} from '../../src/shared/ui/toast-store.ts';

test('TS-01: defaultToastDuration uses 4000ms for success/info and 8000ms for error', () => {
  assert.equal(defaultToastDuration('success'), 4000);
  assert.equal(defaultToastDuration('info'), 4000);
  assert.equal(defaultToastDuration('error'), 8000);
});

test('TS-02: enqueueToast deduplicates recent identical notices, caps stack at 4, and dismisses by id', () => {
  let items = enqueueToast([], { kind: 'success', message: 'Revision đã được lưu: rev-1' }, 1000);
  assert.equal(items.length, 1);

  items = enqueueToast(items, { kind: 'success', message: 'Revision đã được lưu: rev-1' }, 1500);
  assert.equal(items.length, 1);
  assert.equal(items[0].createdAt, 1500);

  for (let i = 2; i <= 5; i += 1) {
    items = enqueueToast(items, { kind: 'info', message: `Notice ${i}` }, 2000 + i);
  }
  assert.equal(items.length, 4);
  assert.equal(items[0].message, 'Notice 2');
  assert.equal(items[3].message, 'Notice 5');

  const removedId = items[1].id;
  items = dismissToastItem(items, removedId);
  assert.equal(items.length, 3);
  assert.equal(items.some((item) => item.id === removedId), false);
});
