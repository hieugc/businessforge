import test from 'node:test';
import assert from 'node:assert/strict';
import { readdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import {
  STUDIO_COMPONENT_CATALOG,
  validateComponentCatalog,
} from '../../src/shared/ui/component-catalog.ts';

function collectFiles(dir) {
  const results = [];
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    const full = join(dir, entry.name);
    if (entry.isDirectory()) results.push(...collectFiles(full));
    else results.push(full);
  }
  return results;
}

test('CC-T01: generated frontend templates have zero Studio imports', () => {
  const templatesDir = resolve(import.meta.dirname, '../../../BusinessForge.ModelGen/templates/frontend');
  const files = collectFiles(templatesDir).filter((f) => /\.(ts|tsx|js|jsx|css|sbn)$/.test(f));
  assert.ok(files.length > 0, 'Expected generated frontend templates');
  for (const file of files) {
    const content = readFileSync(file, 'utf8');
    assert.equal(
      /BusinessForge\.Studio\/src\/(shared\/ui|features|app)/.test(content) || content.includes('../../shared/ui/'),
      false,
      `Generated template must not import Studio UI/app/feature internals: ${file}`,
    );
  }
});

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
