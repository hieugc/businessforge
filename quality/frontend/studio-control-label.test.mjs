import assert from 'node:assert/strict';
import { test } from 'node:test';
import { Linter } from 'eslint';
import studioConfig from './eslint.config.mjs';

const configured = studioConfig.find(config => config.plugins?.businessforge);
const rule = 'businessforge/studio-control-label';

function missingNames(source) {
  const reports = new Linter().verify(source, [{
    files: ['**/*.tsx'],
    plugins: { businessforge: configured.plugins.businessforge },
    languageOptions: {
      parser: configured.languageOptions.parser,
      parserOptions: { ecmaFeatures: { jsx: true } },
    },
    rules: configured.rules[rule] ? { [rule]: configured.rules[rule] } : {},
  }], { filename: 'src/BusinessForge.Studio/src/features/example/Controls.tsx' });
  assert.ok(reports.every(report => report.message.startsWith('BFUI102:')), JSON.stringify(reports));
  return reports.length;
}

test('a dangling or empty ID reference and placeholder alone do not name a control', () => {
  assert.equal(missingNames(`const View = () => <>
    <input placeholder="Account" />
    <select aria-labelledby="missing"><option>Value</option></select>
    <textarea aria-labelledby="blank" /><span id="blank" />
  </>;`), 3);
});

test('labels and ID references in a different component or render tree do not count', () => {
  assert.equal(missingNames(`
    const Other = () => <><label htmlFor="name">Name</label><span id="hint">Notes</span></>;
    function View() {
      const unused = <label htmlFor="amount">Amount</label>;
      return <><input id="name"/><textarea aria-labelledby="hint"/><input id="amount"/></>;
    }
  `), 3);
});

test('same useId binding, usable IDREF and visible localized labels name native fields', () => {
  assert.equal(missingNames(`
    import { useId } from 'react';
    function View() {
      const name = useId();
      return <>
        <label htmlFor={name}>{t('name')}</label><input id={name} />
        <span id="note" hidden>Notes</span><textarea aria-labelledby="absent note" />
        <label><span>{t('language')}</span><select><option>English</option></select></label>
        <label><input type="checkbox" />Enable</label>
      </>;
    }
  `), 0);
});

test('a label needs its own visible name and can only label the associated control', () => {
  assert.equal(missingNames(`const View = () => <>
    <label><span aria-hidden="true">Fake label</span><input /></label>
    <label><select><option>Option is not a label</option></select></label>
    <label htmlFor="other">Wrong target<input id="actual" /></label>
    <label>First<input /><input /></label>
  </>;`), 4);
});

test('targets must render when the control does', () => {
  assert.equal(missingNames(`const View = ({ ready }) => <>
    {ready ? <label htmlFor="name">Name</label> : <input id="name" />}
    {ready ? <span id="note">Notes</span> : <textarea aria-labelledby="note" />}
    {ready && <label htmlFor="conditional">Conditional</label>}<input id="conditional" />
    {ready && <><label htmlFor="both">Both</label><input id="both" /></>}
    <Widget unused={<span id="attribute">Unused</span>}><input aria-labelledby="attribute" /></Widget>
    <Widget {...{ unused: <span id="spread">Unused</span> }}><input aria-labelledby="spread" /></Widget>
    <button id="caption">Amount</button><input aria-labelledby="caption" />
  </>;`), 5);
});

test('a local imitation of React useId cannot prove a named association', () => {
  assert.equal(missingNames(`
    function View() {
      const useId = () => '';
      const id = useId();
      return <><label htmlFor={id}>Name</label><input id={id} /></>;
    }
  `), 1);
});

test('blank and list-valued IDs cannot prove that a label exists', () => {
  assert.equal(missingNames(`
    import { useId as reactId } from 'react';
    function View() {
      const empty = '';
      const invalid = 'a b';
      const declared = 'valid';
      const generated = reactId();
      return <>
        <label htmlFor={empty}>Empty</label><input id={empty} />
        <span id={invalid}>Invalid</span><textarea aria-labelledby={invalid} />
        <label htmlFor="valid">Valid</label><input id={declared} />
        <span id={generated}>Generated</span><textarea aria-labelledby={generated} />
      </>;
    }
  `), 2);
});

test('native submit/reset defaults and button values remain valid, image inputs need a name', () => {
  assert.equal(missingNames(`const View = () => <>
    <input type="hidden" />
    <input type="submit" /><input type="reset" value="" />
    <input type="button" value="Apply" /><input type="button" />
    <input type="image" alt="Search" src="search.svg" />
    <input type="image" aria-label="Search" src="search.svg" />
    <input type="image" alt="" src="search.svg" />
  </>;`), 2);
});
