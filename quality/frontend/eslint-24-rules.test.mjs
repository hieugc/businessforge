import assert from 'node:assert/strict';
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { test } from 'node:test';
import { ESLint } from 'eslint';
import config from './eslint.config.mjs';

const EXPECTED_RULES = [
  // Group A (8)
  'no-debugger',
  'no-dupe-else-if',
  'no-constant-binary-expression',
  'no-unsafe-finally',
  'no-unreachable',
  'no-fallthrough',
  'react-hooks/rules-of-hooks',
  'react-hooks/exhaustive-deps',
  // Group B (5)
  '@typescript-eslint/no-unused-vars',
  '@typescript-eslint/no-explicit-any',
  '@typescript-eslint/consistent-type-imports',
  '@typescript-eslint/no-floating-promises',
  '@typescript-eslint/no-misused-promises',
  // Group C (8)
  'jsx-a11y/alt-text',
  'jsx-a11y/aria-props',
  'jsx-a11y/aria-unsupported-elements',
  'jsx-a11y/click-events-have-key-events',
  'jsx-a11y/interactive-supports-focus',
  'jsx-a11y/label-has-associated-control',
  'jsx-a11y/control-has-associated-label',
  'jsx-a11y/no-static-element-interactions',
  // Group D (4: 3 target + studio-control-label)
  'businessforge/studio-boundaries',
  'businessforge/studio-control-label',
  'businessforge/studio-ui-reuse',
  'businessforge/studio-design-tokens',
];

test('eslint.config.mjs configures all 25 unique rules (24 target + studio-control-label)', () => {
  const ruleEntries = config.flatMap((entry) => Object.keys(entry.rules ?? {}));
  const unique = [...new Set(ruleEntries)];
  assert.equal(ruleEntries.length, 25, `Expected 25 rule entries, got ${ruleEntries.length}`);
  assert.equal(unique.length, 25, `Expected 25 unique rules, got ${unique.length}`);
  assert.deepEqual(unique.sort(), [...EXPECTED_RULES].sort());
});

test('all 24 rules fire on negative fixtures and pass on positive fixtures', async () => {
  const studioRoot = resolve(import.meta.dirname, '../../src/BusinessForge.Studio');
  const tempDir = mkdtempSync(join(studioRoot, 'src/features/__eslint_probe_'));
  try {
    const badFile = join(tempDir, 'Bad.tsx');
    writeFileSync(badFile, `
import { useEffect, ReactNode } from 'react';
import { AppShell } from '../../app/shell/WorkspaceDashboard';
export function Bad(props: any): ReactNode {
  debugger;
  if (props) {} else if (props) {}
  const c = true && false;
  switch (c) { case true: props(); case false: break; }
  try { return null; } finally { return null; }
  useEffect(() => { console.log(props); }, []);
  Promise.resolve(1);
  const fn: () => void = async () => {};
  const unused = 1;
  return (
    <div onClick={fn}>
      <div role="button" onClick={fn} />
      <img src="/x.png" />
      <span aria-bogus="1" />
      <meta aria-label="x" />
      <input placeholder="No label" />
      <label>Empty</label>
      <button type="button" />
      <span style={{ color: '#ff0000' }} />
    </div>
  );
}
export function Unreachable() { return 1; return 2; }
export function BadHook(flag: boolean) { if (flag) { useEffect(() => {}, []); } return <AppShell>{null}</AppShell>; }
`);
    const goodFile = join(tempDir, 'Good.tsx');
    writeFileSync(goodFile, `
import type { ReactNode } from 'react';
import { Button } from '../../shared/ui/Button';
export function Good({ label }: { label: string }): ReactNode {
  return (
    <div>
      <img src="/a.png" alt="" />
      <label htmlFor="g1">Choice</label>
      <select id="g1"><option>A</option></select>
      <Button label={label} onActivate={() => {}} />
      <span style={{ color: 'var(--bf-color-text)' }} />
    </div>
  );
}
`);
    const eslint = new ESLint({ overrideConfigFile: resolve(import.meta.dirname, 'eslint.config.mjs') });
    const [badResult, goodResult] = await eslint.lintFiles([badFile, goodFile]);
    const fired = new Set(badResult.messages.map((m) => m.ruleId));
    for (const rule of EXPECTED_RULES) {
      assert.ok(fired.has(rule), `Expected rule ${rule} to fire on negative fixture; fired: ${[...fired].join(', ')}`);
    }
    assert.deepEqual(goodResult.messages, [], `Expected 0 errors on positive fixture, got: ${JSON.stringify(goodResult.messages)}`);
  } finally {
    rmSync(tempDir, { recursive: true, force: true });
  }
});
