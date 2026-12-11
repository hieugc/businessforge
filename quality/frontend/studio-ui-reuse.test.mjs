import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { mkdtempSync, readdirSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { compareUiReuseBaseline, manualReuse, nativeReuse } from './studio-ui-reuse-policy.mjs';
import { test } from 'node:test';
import { ESLint, Linter } from 'eslint';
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
  const reports = lint('const ui = <><button className="bf-button"/><input/><input type="password"/><input type={"email"}/><input type={kind}/><input type="TEXT"/><table/><dialog/></>;');
  assert.equal(reports.length, 8);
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

test('handwritten shared code and generated-looking folders have no native control exemption', () => {
  const source = 'const ui = <button/>;';
  const rows = lint(source, 'shared/layout/MobileNav.tsx');
  assert.equal(rows[0]?.messageId, 'reuse');
  assert.match(rows[0].message, /import \{ Button \} from "\.\.\/ui\/Button"/);
  assert.match(rows[0].message, /label and onActivate/);
  const sibling = lint(source, 'shared/ui/Modal.tsx')[0];
  assert.equal(sibling?.messageId, 'reuse');
  assert.match(sibling.message, /from "\.\/Button"/);
  assert.equal(lint(source, 'shared/ui/other/Button.tsx')[0]?.messageId, 'reuse');
  assert.equal(lint(source, 'features/example/' + root + 'shared/ui/Button.tsx')[0]?.messageId, 'reuse');
  assert.equal(lint(source, 'features/example/generated/Handwritten.tsx')[0]?.messageId, 'reuse');
  assert.deepEqual(lint('const ui = <button role="tab"/>;', 'shared/ui/Tabs.tsx'), []);
  assert.deepEqual(lint('const ui = <button role={"tab"}/>;', 'shared/ui/Tabs.tsx'), []);
});

test('ESLint ignores verified generator outputs only', async () => {
  const cwd = fileURLToPath(new URL('../../', import.meta.url));
  const eslint = new ESLint({ cwd, overrideConfigFile: join(cwd, 'quality/frontend/eslint.config.mjs') });
  assert.equal(await eslint.isPathIgnored(root + 'features/example/generated/Handwritten.tsx'), false);
  assert.equal(await eslint.isPathIgnored(root + 'features/template-catalog/generated/Handwritten.tsx'), false);
  assert.equal(await eslint.isPathIgnored(root + 'features/template-catalog/generated/api-client.ts'), true);
  assert.equal(await eslint.isPathIgnored(root + 'features/template-catalog/CreateForm.tsx'), true);
});
test('inline disable does not suppress the reuse error', () => {
  const reports = lint('/* eslint-disable businessforge/reuse */ const ui = <button/>;');
  assert.equal(reports.filter(row => row.messageId === 'reuse').length, 1);
});

test('lint tells the agent the real component, prop migration and next check', () => {
  const rows = lint('const ui = <><button/><input/><table/><dialog/></>;');
  assert.equal(rows.length, 4);
  for (const [i, hints] of [
    ['Button.tsx', 'onActivate'],
    ['FormField.tsx', 'onValueChange'],
    ['DataTable.tsx', 'rowKey'],
    ['Modal.tsx', 'onClose'],
  ].entries()) {
    for (const hint of hints) assert.ok(rows[i].message.includes(hint), rows[i].message);
    assert.ok(rows[i].message.includes('BFUI001'));
    assert.ok(rows[i].message.includes('from "../../shared/ui/'));
    assert.ok(rows[i].message.includes('bash scripts/quality/frontend-lint.sh'));
    assert.equal(rows[i].fix, undefined);
  }
});

test('policy has guidance for every exported shared UI component file', () => {
  const files = readdirSync(new URL('../../src/BusinessForge.Studio/src/shared/ui/', import.meta.url))
    .filter(file => file.endsWith('.tsx')).map(file => file.slice(0, -4)).sort();
  const names = [...Object.values(nativeReuse).map(x => x.component), ...Object.keys(manualReuse)].sort();
  assert.deepEqual(names, files);
});

test('baseline must not add capacity by tag, file or rename even when totals are flat', () => {
  const existing = 'features/example/Legacy.tsx';
  const moved = 'features/example/Moved.tsx';
  const older = { [existing]: { button: 3 } };
  assert.deepEqual(compareUiReuseBaseline(older, { [existing]: { button: 2 } }), []);
  assert.deepEqual(compareUiReuseBaseline(older, {}), []);
  assert.deepEqual(compareUiReuseBaseline(older, { [existing]: { button: 4, input: 1 }, [moved]: { button: 2 } }), [
    { file: existing, tag: 'button', before: 3, after: 4, component: 'Button' },
    { file: existing, tag: 'input', before: 0, after: 1, component: 'FormField' },
    { file: moved, tag: 'button', before: 0, after: 2, component: 'Button' },
  ]);
  assert.equal(compareUiReuseBaseline(older, { [moved]: { button: 3 } }).length, 1);
  assert.throws(() => compareUiReuseBaseline(older, { [existing]: { button: '4' } }), /invalid allowance/);
});

test('a migrated file must shrink the allowance to the actual native count', () => {
  const file = 'features/example/Legacy.tsx';
  const rule = createStudioUiReuseRule({ [file]: { button: 2, input: 1 } });
  const reports = lint('const ui = <><button/><FormField/></>;', file, rule);
  assert.equal(reports.length, 2);
  assert.ok(reports.every(row => row.messageId === 'staleAllowance' && row.message.includes('BFUI002')));
  assert.ok(reports.some(row => row.message.includes('reserves 2 native <button> but uses 1')));
  assert.ok(reports.some(row => row.message.includes('reserves 1 native <input> but uses 0')));
  assert.deepEqual(lint('const ui = <><button/><FormField/></>;', file,
    createStudioUiReuseRule({ [file]: { button: 1 } })), []);
});

test('work push enforces the main fork and the previous remote allowance independently', t => {
  const repo = mkdtempSync(join(tmpdir(), 'bf-reuse-history-'));
  t.after(() => rmSync(repo, { recursive: true, force: true }));
  const file = 'quality/frontend/studio-ui-reuse-baseline.json';
  const controlFile = 'features/example/Legacy.tsx';
  const git = (args, input) => execFileSync('git', ['-C', repo, ...args], { encoding: 'utf8', input }).trim();
  git(['init', '--quiet']);
  git(['config', 'user.name', 'Fixture']);
  git(['config', 'user.email', 'fixture@example.invalid']);
  const component = git(['hash-object', '-w', '--stdin'], 'export const Legacy = () => <button/>;');
  git(['update-index', '--add', '--cacheinfo', '100644,' + component + ',' + root + controlFile]);
  function commit(count, message, parent) {
    const blob = git(['hash-object', '-w', '--stdin'], JSON.stringify(count ? { [controlFile]: { button: count } } : {}));
    git(['update-index', '--add', '--cacheinfo', '100644,' + blob + ',' + file]);
    const tree = git(['write-tree']);
    return git(['commit-tree', tree, '-m', message, ...(parent ? ['-p', parent] : [])]);
  }
  const main = commit(2, 'main');
  git(['update-ref', 'refs/remotes/origin/main', main]);
  const inherited = commit(3, 'unreviewed first work commit', main);
  const second = commit(3, 'second commit, same allowance', inherited);
  const reduced = commit(1, 'reduced work allowance', main);
  const regrown = commit(2, 'regrowth within main cap', reduced);
  const empty = commit(0, 'remove last allowance', reduced);
  const script = fileURLToPath(new URL('../../scripts/quality/check-studio-ui-reuse-baseline.sh', import.meta.url));
  const check = (candidate, before) => spawnSync('bash', [script, '--work-push', candidate, before, repo], { encoding: 'utf8' });
  const noPrevious = '0'.repeat(40);

  for (const [candidate, before, diagnostic] of [
    [second, inherited, /allowance grew from 2 to 3/],
    [regrown, reduced, /allowance grew from 1 to 2/],
    [inherited, noPrevious, /allowance grew from 2 to 3/],
  ]) {
    const result = check(candidate, before);
    assert.equal(result.status, 1, result.stderr);
    assert.match(result.stderr, diagnostic);
  }
  assert.equal(check(reduced, noPrevious).status, 0);
  assert.equal(check(empty, reduced).status, 0);
});
