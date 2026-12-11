import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { copyFileSync, mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { test } from 'node:test';

const browserGate = 'scripts/quality/verify-studio-browser.sh';
const scopeGate = 'scripts/quality/verify-studio-scope.sh';

function workspace(t) {
  const root = mkdtempSync(join(tmpdir(), 'bf-browser-gate-'));
  t.after(() => rmSync(root, { recursive: true, force: true }));
  function put(file, contents) {
    const destination = join(root, file);
    mkdirSync(dirname(destination), { recursive: true });
    writeFileSync(destination, contents, { mode: 0o755 });
  }
  function copy(file) {
    put(file, '');
    copyFileSync(new URL('../../' + file, import.meta.url), join(root, file));
  }
  function run(file, args = [], env = {}) {
    return spawnSync('bash', [file, ...args], {
      cwd: root, encoding: 'utf8',
      env: { ...process.env, BF_STUDIO_VERIFY_BASE: '', BF_STUDIO_VERIFY_HEAD: '', BF_STUDIO_VERIFY_GIT_REPO: '', ...env },
    });
  }
  copy('scripts/quality/node22.sh');
  return { root, put, copy, run };
}

test('shared-ui verification invokes the browser gate after dependency preparation', t => {
  const repo = workspace(t);
  repo.copy(scopeGate);
  repo.put('bin/pnpm', '#!/bin/bash\necho "pnpm $*"\n');
  repo.put('scripts/quality/frontend-lint.sh', 'echo lint\n');
  repo.put('scripts/quality/studio-tests.sh', 'echo "studio-tests $*"\n');
  repo.put(browserGate, 'echo browser-gate\n');
  const result = repo.run(scopeGate, ['shared-ui'], { PATH: join(repo.root, 'bin') + ':' + process.env.PATH });
  assert.equal(result.status, 0, result.stderr);
  assert.match(result.stdout, /pnpm .* install[^\n]*\n(?:.*\n)*browser-gate/);
  assert.match(result.stdout, /studio-tests shared-ui/);
});

test('browser gate selects a changed Studio stylesheet and preserves BLOCKED and failure statuses', t => {
  const repo = workspace(t);
  repo.copy(browserGate);
  const git = (...args) => execFileSync('git', ['-C', repo.root, ...args], { encoding: 'utf8' }).trim();
  git('init', '--quiet');
  git('config', 'user.name', 'Fixture');
  git('config', 'user.email', 'fixture@example.invalid');
  const head = git('commit-tree', git('write-tree'), '-m', 'Fixture base');
  git('update-ref', 'HEAD', head);
  repo.put('tests/E2E/studio-a11y-browser.cjs', "console.log('a11y fixture'); process.exitCode = Number(process.env.FIXTURE_A11Y ?? 0);");
  repo.put('tests/E2E/studio-contrast-browser.cjs', "console.log('contrast fixture');");
  git('add', 'tests/E2E', browserGate);
  git('update-ref', 'HEAD', git('commit-tree', git('write-tree'), '-p', head, '-m', 'Install fixtures'));
  repo.put('docs/notes.md', 'Unrelated change');
  const skipped = repo.run(browserGate);
  assert.equal(skipped.status, 0, skipped.stderr);
  assert.doesNotMatch(skipped.stdout, /a11y fixture|contrast fixture/);

  const stylesheet = 'src/BusinessForge.Studio/src/shared/design-system/example.css';
  repo.put(stylesheet, 'body { color: currentColor; }');
  for (const expected of [0, 1, 2]) {
    const result = repo.run(browserGate, [], { FIXTURE_A11Y: String(expected) });
    assert.equal(result.status, expected, result.stderr);
    assert.match(result.stdout, /a11y fixture/);
    assert.match(result.stdout, /contrast fixture/);
  }

  const before = git('rev-parse', 'HEAD');
  git('add', stylesheet);
  const after = git('commit-tree', git('write-tree'), '-p', before, '-m', 'Change Studio CSS');
  const archive = workspace(t);
  archive.copy(browserGate);
  archive.put('tests/E2E/studio-a11y-browser.cjs', "console.log('archived a11y');");
  archive.put('tests/E2E/studio-contrast-browser.cjs', "console.log('archived contrast');");
  const archived = archive.run(browserGate, [], {
    BF_STUDIO_VERIFY_GIT_REPO: repo.root, BF_STUDIO_VERIFY_BASE: before, BF_STUDIO_VERIFY_HEAD: after,
  });
  assert.equal(archived.status, 0, archived.stderr);
  assert.match(archived.stdout, /archived a11y/);
  assert.match(archived.stdout, /archived contrast/);
});
