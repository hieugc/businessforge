import assert from 'node:assert/strict';
import test from 'node:test';

test('onboarding-tour module exposes localized Driver.js steps without Three.js', async () => {
  const { readFileSync } = await import('node:fs');
  const { resolve } = await import('node:path');
  const source = readFileSync(
    resolve(import.meta.dirname, '../../src/features/guide/onboarding-tour.ts'),
    'utf8',
  );
  const stepsSource = readFileSync(
    resolve(import.meta.dirname, '../../src/shared/ui/feature-tour-steps.ts'),
    'utf8',
  );
  assert.ok(source.includes("from 'driver.js'"));
  assert.equal(source.includes('three'), false);
  assert.ok(source.includes('[data-tour="'));
  assert.ok(stepsSource.includes("'sidebar-nav'"));
  assert.ok(stepsSource.includes("'project-generation'"));
});
