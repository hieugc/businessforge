import assert from 'node:assert/strict';
import { test } from 'node:test';
import parser from '@typescript-eslint/parser';
import { Linter } from 'eslint';
import { studioDesignTokens } from './studio-design-tokens.mjs';

function codes(body, file = 'features/standards/Proof.tsx') {
  const config = [{
    files: ['**/*.tsx'],
    languageOptions: { parser, parserOptions: { ecmaFeatures: { jsx: true } } },
    plugins: { businessforge: { rules: { 'studio-design-tokens': studioDesignTokens } } },
    rules: { 'businessforge/studio-design-tokens': 'error' },
  }];
  return new Linter().verify('const ui = ' + body, config,
    { filename: 'src/BusinessForge.Studio/src/' + file }).map(message => message.messageId ?? message.message);
}

test('inline and SVG paint names require registered tokens, including ternary values', () => {
  assert.deepEqual(codes('<><div style={{color:cond ? "#fff" : "inherit",background:"var(--bf-color-unknown)"}}/><path fill="rgb(1 2 3)"/></>'),
    ['rawPaint', 'unknownToken', 'rawPaint']);
});

test('conditional and logical style object expressions are checked without double reporting', () => {
  assert.deepEqual(
    codes('<><div style={cond ? { color: "#fff" } : { background: "#000" }} /><div style={active && { borderColor: "var(--bf-color-missing)" }} /></>'),
    ['rawPaint', 'rawPaint', 'unknownToken']
  );
});

test('registered fallback, currentColor and URL fragments remain valid', () => {
  assert.deepEqual(codes('<><div style={{border:"1px solid var(--bf-color-border, #223344)",boxShadow:"var(--bf-shadow-2, 0 1px 4px rgb(0 0 0 / 20%))"}}/><path fill="url(#abc)" stroke="currentColor"/></>'), []);
});

test('inline style spreads traverse static object, ternary and logical branches', () => {
  assert.deepEqual(codes(`<div style={{
    ...{ borderInlineStartColor: '#aabbcc' },
    ...(active ? { backgroundColor: 'var(--bf-color-missing)' } : { color: '#fff' }),
    ...(active && { ...{ outlineColor: 'var(--bf-color-nope)' } }),
    ...(active || { fill: 'var(--bf-color-text)', stroke: 'url(#abc)' }),
    ...dynamicStyles,
  }}/>`), ['rawPaint', 'unknownToken', 'rawPaint', 'unknownToken']);
});

test('TypeScript wrappers preserve static style objects and paint values', () => {
  assert.deepEqual(codes(`<div style={({
    ...({ color: '#fff' } as const),
    backgroundColor: ('var(--bf-color-missing)' as string)!,
  } satisfies CSSProperties)} />`), ['rawPaint', 'unknownToken']);
});

test('generator exemption is exact; standalone or other files are not grandfathered', () => {
  assert.deepEqual(codes('<div style={{color:"#fff"}}/>', 'features/template-catalog/CreateForm.tsx'), []);
  assert.deepEqual(codes('<div style={{color:"#fff"}}/>', 'features/template-catalog/OtherCreateForm.tsx'), ['rawPaint']);
});
