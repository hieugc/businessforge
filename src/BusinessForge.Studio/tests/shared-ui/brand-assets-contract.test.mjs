import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const publicRoot = path.resolve(here, '../../public');

function readSvg(relativePath) {
  const file = path.join(publicRoot, relativePath);
  assert.ok(fs.existsSync(file), 'Expected SVG asset: ' + relativePath);
  const source = fs.readFileSync(file, 'utf8');
  assert.match(source, /<svg\b/, relativePath + ' must be SVG');
  assert.match(source, /viewBox=/, relativePath + ' must declare a viewBox');
  assert.doesNotMatch(source, /<script\b|<foreignObject\b|<image\b/i, relativePath + ' must stay self-contained and vector-based');
  return source;
}

test('BusinessForge brand mark, wordmark and app icon are self-contained SVG assets', () => {
  readSvg('brand/businessforge-mark.svg');
  readSvg('brand/businessforge-logo.svg');
  readSvg('brand/app-icon.svg');
});

test('icon sprite exposes the navigation and feedback symbols used by Studio', () => {
  const sprite = readSvg('assets/icons.svg');
  for (const name of [
    'home', 'folder', 'layers', 'network', 'play', 'package',
    'book-open', 'settings', 'user', 'plus', 'search', 'bell',
    'refresh', 'log-out', 'sun', 'moon', 'monitor', 'shield',
  ]) {
    assert.match(sprite, new RegExp('<symbol id="' + name + '"'));
  }
});

test('empty-state illustrations are available as separate vector assets', () => {
  readSvg('illustrations/empty-projects.svg');
  readSvg('illustrations/empty-search.svg');
  readSvg('illustrations/empty-generation.svg');
});
