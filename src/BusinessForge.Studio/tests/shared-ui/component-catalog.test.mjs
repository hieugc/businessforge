import assert from 'node:assert/strict';
import { readdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { test } from 'node:test';
import { STUDIO_COMPONENT_CATALOG, validateComponentCatalog } from '../../src/shared/ui/component-catalog.ts';

test('STUDIO_COMPONENT_CATALOG registers every shared/ui/*.tsx primitive with complete contract metadata', () => {
  const sharedUiDir = resolve(import.meta.dirname, '../../src/shared/ui');
  const sharedFiles = readdirSync(sharedUiDir)
    .filter((file) => file.endsWith('.tsx'))
    .map((file) => `src/shared/ui/${file}`)
    .sort();

  const catalogSources = STUDIO_COMPONENT_CATALOG.map((entry) => entry.source).sort();
  assert.deepEqual(catalogSources, sharedFiles);

  const validation = validateComponentCatalog(STUDIO_COMPONENT_CATALOG);
  assert.equal(validation.valid, true, validation.errors.join('; '));

  for (const entry of STUDIO_COMPONENT_CATALOG) {
    assert.ok(entry.name.trim().length > 0, `${entry.id} must define name`);
    assert.ok(Array.isArray(entry.states) && entry.states.length > 0, `${entry.id} must define states`);
    assert.ok(Array.isArray(entry.tokens) && entry.tokens.length > 0, `${entry.id} must define tokens`);
    assert.ok(entry.a11y.trim().length > 0, `${entry.id} must define a11y`);
  }
});
