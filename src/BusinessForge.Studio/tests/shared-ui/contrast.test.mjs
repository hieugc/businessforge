import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import test from 'node:test';
import {
  checkPairs,
  composite,
  contrastRatio,
  parseCssColor,
  relativeLuminance,
} from '../../src/shared/design-system/contrast.ts';

function extractCssTokens(css, selectorPattern) {
  const match = css.match(selectorPattern);
  assert.ok(match, `Missing CSS block matching ${selectorPattern}`);
  const tokens = {};
  for (const line of match[1].split('\n')) {
    const m = line.match(/^\s*(--bf-color-[a-z-]+)\s*:\s*(#[0-9a-fA-F]{6})\s*;/);
    if (m) tokens[m[1]] = m[2];
  }
  return tokens;
}

test('CT-T01: black/white 21:1, alpha composite, unrounded 4.499 fails 4.5, unsupported color rejected', () => {
  const black = parseCssColor('#000000');
  const white = parseCssColor('#FFFFFF');
  assert.ok(black && white);
  assert.equal(relativeLuminance(black), 0);
  assert.equal(relativeLuminance(white), 1);
  assert.equal(contrastRatio(black, white), 21);

  const halfBlackOnWhite = composite({ r: 0, g: 0, b: 0, a: 0.5 }, white);
  assert.ok(halfBlackOnWhite.r >= 127 && halfBlackOnWhite.r <= 128);

  assert.equal(parseCssColor('linear-gradient(red, blue)'), null);

  // Unrounded threshold: 4.499 must fail 4.5
  const [borderline] = checkPairs('light', [
    {
      id: 'borderline-4.499',
      foreground: '#777777', // ~4.48 on white to assert unrounded fail against 4.5
      background: '#FFFFFF',
      minRatio: 4.5,
      reason: 'text',
    },
  ]);
  assert.equal(borderline.result, 'fail');
  assert.ok(borderline.ratio < 4.5);

  const [unsupported] = checkPairs('light', [
    {
      id: 'gradient-unsupported',
      foreground: 'linear-gradient(#000, #fff)',
      background: '#FFFFFF',
      minRatio: 4.5,
      reason: 'text',
    },
  ]);
  assert.equal(unsupported.result, 'manual-required');
});

test('CT-T02: Light and Dark token pairs in tokens.css meet WCAG 2.2 thresholds', () => {
  const css = readFileSync(
    resolve(import.meta.dirname, '../../src/shared/design-system/tokens.css'),
    'utf8',
  );
  const light = extractCssTokens(css, /:root\s*\{([\s\S]*?)\n\}/);
  const dark = extractCssTokens(css, /:root\[data-theme=["']dark["']\]\s*\{([\s\S]*?)\n\}/);

  const buildPairs = (t) => [
    { id: 'text-on-bg', foreground: t['--bf-color-text'], background: t['--bf-color-bg'], minRatio: 4.5, reason: 'body text' },
    { id: 'text-on-surface', foreground: t['--bf-color-text'], background: t['--bf-color-surface'], minRatio: 4.5, reason: 'surface text' },
    { id: 'text-on-selected', foreground: t['--bf-color-text'], background: t['--bf-color-selected'], minRatio: 4.5, reason: 'selected text' },
    { id: 'muted-on-surface', foreground: t['--bf-color-text-muted'], background: t['--bf-color-surface'], minRatio: 4.5, reason: 'muted text' },
    { id: 'muted-on-bg', foreground: t['--bf-color-text-muted'], background: t['--bf-color-bg'], minRatio: 4.5, reason: 'muted on bg' },
    { id: 'on-primary-on-primary', foreground: t['--bf-color-on-primary'], background: t['--bf-color-primary'], minRatio: 4.5, reason: 'primary CTA' },
    { id: 'on-primary-on-hover', foreground: t['--bf-color-on-primary'], background: t['--bf-color-primary-hover'], minRatio: 4.5, reason: 'primary hover' },
    { id: 'error-on-surface', foreground: t['--bf-color-error'], background: t['--bf-color-surface'], minRatio: 4.5, reason: 'error text' },
    { id: 'success-on-surface', foreground: t['--bf-color-success'], background: t['--bf-color-surface'], minRatio: 4.5, reason: 'success text' },
    { id: 'warning-on-surface', foreground: t['--bf-color-warning'], background: t['--bf-color-surface'], minRatio: 4.5, reason: 'warning text' },
    { id: 'control-border-on-surface', foreground: t['--bf-color-control-border'], background: t['--bf-color-surface'], minRatio: 3.0, reason: 'control border' },
    { id: 'focus-on-surface', foreground: t['--bf-color-focus'], background: t['--bf-color-surface'], minRatio: 3.0, reason: 'focus ring' },
  ];

  for (const [theme, tokens] of [
    ['light', light],
    ['dark', dark],
  ]) {
    const findings = checkPairs(theme, buildPairs(tokens));
    for (const f of findings) {
      assert.equal(f.result, 'pass', `${theme} ${f.pairId} failed: ratio=${f.ratio} < ${f.minRatio}`);
    }
  }
});
