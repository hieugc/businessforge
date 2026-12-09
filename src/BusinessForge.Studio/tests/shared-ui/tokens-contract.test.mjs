import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const tokensPath = path.resolve(__dirname, '../../src/shared/design-system/tokens.css');

test('tokens.css defines required DS-01 v1 light baseline variables', () => {
  const css = fs.readFileSync(tokensPath, 'utf8');
  const required = [
    ['--bf-color-bg', '#f5f7fb'],
    ['--bf-color-surface', '#ffffff'],
    ['--bf-color-text', '#162239'],
    ['--bf-color-text-muted', '#56657b'],
    ['--bf-color-border', '#dfe5ee'],
    ['--bf-color-control-border', '#6b7c94'],
    ['--bf-color-primary', '#3157a7'],
    ['--bf-color-primary-hover', '#244b9a'],
    ['--bf-color-on-primary', '#ffffff'],
    ['--bf-color-selected', '#eaf1ff'],
    ['--bf-color-error', '#b42318'],
    ['--bf-color-success', '#067647'],
    ['--bf-color-warning', '#8f4b00'],
    ['--bf-color-focus', '#3157a7'],
    ['--bf-color-disabled-text', '#56657b'],
    ['--bf-color-disabled-bg', '#eef2f7'],
    ['--bf-radius-md', '8px'],
    ['--bf-radius-lg', '12px'],
    ['--bf-space-4', '16px'],
    ['--bf-space-6', '24px'],
  ];

  for (const [name, value] of required) {
    assert.match(css, new RegExp(`${name}:\\s*${value}\\s*;`), `Missing or mismatched ${name}: ${value}`);
  }
});
