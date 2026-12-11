import assert from 'node:assert/strict';
import { test } from 'node:test';
import { Linter } from 'eslint';
import parser from '@typescript-eslint/parser';
import { createStudioUiReuseRule, studioUiReuse } from './studio-ui-reuse.mjs';

const root = 'src/BusinessForge.Studio/src/';
function lint(source, file = 'features/new/Example.tsx', rule = studioUiReuse) {
  return new Linter().verify(source, [{
    files: ['**/*.tsx'],
    languageOptions: { parser },
    linterOptions: { noInlineConfig: true },
    plugins: { businessforge: { rules: { reuse: rule } } },
    rules: { 'businessforge/reuse': 'error' },
  }], { filename: root + file });
}

test('a new screen cannot duplicate existing controls or a known CSS class', () => {
  const reports = lint('const ui = <><button className="bf-button"/><input/><input type="password"/><input type={"email"}/><input type={kind}/><table/><dialog/></>;');
  assert.equal(reports.length, 7);
  assert.ok(reports.every(row => row.messageId === 'reuse' && row.severity === 2));
});
test('composition and unsupported native control types remain available', () => {
  assert.deepEqual(lint('const ui = <><Button/><FormField/><DataTable/><Modal/><input type="checkbox"/><input type={"file"}/><select/><textarea/></>;'), []);
});
test('legacy is capped to a specific file and control type', () => {
  const file = 'features/old/Legacy.tsx';
  const rule = createStudioUiReuseRule({ [file]: { button: 1 } });
  assert.equal(lint('const ui = <button/>;', file, rule).length, 0);
  assert.equal(lint('const ui = <><button/><button/><table/></>;', file, rule).length, 2);
  assert.equal(lint('const ui = <button/>;', 'features/new/Copied.tsx', rule).length, 1);
});
test('migrated Entity Designer cannot return to native buttons or text fields', () => {
  const file = 'features/entity-designer/EntityDesigner.tsx';
  assert.equal(lint('const ui = <><button/><input/></>;', file).length, 2);
});
test('component internals and exact generator-owned catalog form are exempt', () => {
  assert.deepEqual(lint('const ui = <button/>;', 'shared/ui/Button.tsx'), []);
  assert.deepEqual(lint('const ui = <button/>;', 'features/template-catalog/CreateForm.tsx'), []);
  assert.equal(lint('const ui = <button/>;', 'features/template-catalog/OtherCreateForm.tsx').length, 1);
});
test('inline disable does not suppress the reuse error', () => {
  const reports = lint('/* eslint-disable businessforge/reuse */ const ui = <button/>;');
  assert.equal(reports.filter(row => row.messageId === 'reuse').length, 1);
});
