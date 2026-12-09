import test from 'node:test';
import assert from 'node:assert/strict';
import {
  STUDIO_COMPONENT_CATALOG,
  validateComponentCatalog,
} from '../../src/shared/ui/component-catalog.ts';

test('CC-T02: STUDIO_COMPONENT_CATALOG is valid and rejects duplicates or disallowed licenses', () => {
  const ok = validateComponentCatalog(STUDIO_COMPONENT_CATALOG);
  assert.equal(ok.valid, true);

  const dup = validateComponentCatalog([
    ...STUDIO_COMPONENT_CATALOG,
    { ...STUDIO_COMPONENT_CATALOG[0], license: 'GPL-3.0' },
  ]);
  assert.equal(dup.valid, false);
  assert.ok(dup.errors.some((e) => e.includes('Duplicate')));
  assert.ok(dup.errors.some((e) => e.includes('Disallowed license')));
});
