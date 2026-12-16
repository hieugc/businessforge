import test from 'node:test';
import assert from 'node:assert/strict';
import {
  isTextArtifactPath,
  MAX_INLINE_PREVIEW_BYTES,
  parseBuildTestReport,
} from '../../src/features/generation/generation-explorer.ts';

test('isTextArtifactPath fences inline preview to safe text extensions', () => {
  assert.equal(isTextArtifactPath('src/Domain/Lead.cs'), true);
  assert.equal(isTextArtifactPath('reports/build-test-report.json'), true);
  assert.equal(isTextArtifactPath('artifacts/app.zip'), false);
  assert.equal(isTextArtifactPath('bin/app.dll'), false);
  assert.ok(MAX_INLINE_PREVIEW_BYTES > 0);
});

test('parseBuildTestReport rejects non-objects and parses valid report object', () => {
  assert.equal(parseBuildTestReport('not-object'), null);
  const parsed = parseBuildTestReport({
    status: 'passed',
    checks: [{ name: 'build', status: 'passed' }],
  });
  assert.ok(parsed);
});

test('real worker report counters keep skipped tests separate from not run', () => {
  const result = parseBuildTestReport({status: 'Failed', executed: true, passed: 9, failed: 1, skipped: 2});
  assert.deepEqual(result?.counts, {passed: 9, failed: 1, skipped: 2, notRun: 0});
  assert.equal(result?.overallStatus, 'Failed');
});
