import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const sourceRoot = path.resolve(here, '../../src');

test('Studio tokens define the same semantic palette for light, dark and system themes', () => {
  const tokens = fs.readFileSync(path.join(sourceRoot, 'shared/design-system/tokens.css'), 'utf8');
  for (const token of [
    '--bf-color-bg',
    '--bf-color-surface',
    '--bf-color-text',
    '--bf-color-text-muted',
    '--bf-color-border',
    '--bf-color-primary',
    '--bf-color-focus',
  ]) {
    assert.match(tokens, new RegExp(token.replaceAll('-', '\\-')));
  }
  assert.match(tokens, /:root\[data-theme="dark"\]/);
  assert.match(tokens, /:root\[data-theme="system"\]/);
  assert.match(tokens, /prefers-color-scheme:\s*dark/);
});

test('theme preference is persisted independently from the authenticated session', () => {
  const theme = fs.readFileSync(path.join(sourceRoot, 'shared/ui/theme.ts'), 'utf8');
  assert.match(theme, /businessforge\.theme/);
  assert.match(theme, /'light'\s*\|\s*'dark'\s*\|\s*'system'/);
  assert.match(theme, /document\.documentElement/);
  assert.doesNotMatch(theme, /session-api|fetch\(/);
});
