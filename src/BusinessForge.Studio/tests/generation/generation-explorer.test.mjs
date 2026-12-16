import test from 'node:test';
import assert from 'node:assert/strict';
import crypto from 'node:crypto';
import {
  createGenerationExplorerGateway,
  MAX_INLINE_PREVIEW_BYTES,
  parseBuildTestReport,
  StaleArtifactError,
} from '../../src/features/generation/generation-explorer.ts';

const session = {token: 'tok-1', userId: 'u1', workspaceId: 'ws-1', role: 'Viewer'};
const job1 = '11111111-1111-4111-8111-111111111111';
const job2 = '22222222-2222-4222-8222-222222222222';
const art1 = 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa';

function sha256(text) {
  return crypto.createHash('sha256').update(text, 'utf8').digest('hex');
}

test('ST-06: watch polls until terminal status and aborts cleanly when job selection changes', async () => {
  let pollsJob1 = 0;
  const gateway = createGenerationExplorerGateway({
    load: async (_token, id) => {
      if (id === job1) {
        pollsJob1++;
        return {
          id: job1,
          status: pollsJob1 < 2 ? 'Running' : 'Completed',
          projectId: 'crm',
          manifestVersion: '1.0',
          manifestSha256: 'a'.repeat(64),
          artifactRefs: [],
        };
      }
      return {
        id: job2,
        status: 'Failed',
        projectId: 'inventory',
        manifestVersion: '1.0',
        manifestSha256: 'b'.repeat(64),
        artifactRefs: [],
      };
    },
    readJson: async () => ({}),
    download: async () => new Response(''),
  });

  const c1 = new AbortController();
  const seen = [];
  for await (const view of gateway.watch(session, job1, {pollMs: 25}, c1.signal)) {
    seen.push(view.job.status);
  }
  assert.deepEqual(seen, ['Running', 'Completed']);
  assert.equal(pollsJob1, 2);

  // Aborting when switching to job2 prevents any further poll on job1.
  const cSwitch = new AbortController();
  const switched = [];
  for await (const view of gateway.watch(session, job2, {pollMs: 25}, cSwitch.signal)) {
    switched.push(view.job.id);
    cSwitch.abort();
  }
  assert.deepEqual(switched, [job2]);
});

test('ST-06: openArtifact rejects modified/stale SHA-256 and oversized previews', async () => {
  const payload = JSON.stringify({status: 'Failed', steps: [{name: 'UnitTests', status: 'Failed'}]});
  const goodSha = sha256(payload);
  let servedPayload = payload;
  let sizeBytes = Buffer.byteLength(payload);

  const gateway = createGenerationExplorerGateway({
    load: async () => ({
      id: job1,
      status: 'Failed',
      projectId: 'crm',
      manifestVersion: '1.0',
      manifestSha256: 'a'.repeat(64),
      artifactRefs: [{id: art1, kind: 'report', relativePath: 'reports/test.json', sha256: goodSha, sizeBytes}],
    }),
    readJson: async () => JSON.parse(servedPayload),
    download: async () => new Response(servedPayload),
  });

  const ok = await gateway.openArtifact(
    session,
    {jobId: job1, artifactId: art1, expectedSha256: goodSha, view: 'json'},
    new AbortController().signal,
  );
  assert.equal(ok.kind, 'json');
  assert.equal(ok.data.status, 'Failed');

  // If the artifact bytes change after the build snapshot, SHA mismatch is caught and rejected.
  servedPayload = JSON.stringify({status: 'Passed', steps: []});
  await assert.rejects(
    () => gateway.openArtifact(session, {jobId: job1, artifactId: art1, expectedSha256: goodSha, view: 'json'}, new AbortController().signal),
    err => err instanceof StaleArtifactError && err.code === 'ARTIFACT_SHA_MISMATCH',
  );

  // Oversized preview is blocked from inline JSON/text view.
  sizeBytes = MAX_INLINE_PREVIEW_BYTES + 1;
  await assert.rejects(
    () => gateway.openArtifact(session, {jobId: job1, artifactId: art1, expectedSha256: goodSha, view: 'json'}, new AbortController().signal),
    err => err instanceof StaleArtifactError && err.code === 'PREVIEW_TOO_LARGE',
  );
});

test('ST-06: build/test report keeps NotRun distinct from Failed and only includes real source links', () => {
  const report = parseBuildTestReport({
    status: 'Failed',
    steps: [
      {name: 'Build', status: 'Passed'},
      {name: 'UnitTests', status: 'Failed', message: '1 assertion failed', sourcePath: 'tests/LeadTests.cs', line: 42},
      {name: 'E2E', status: 'NotRun', message: 'Browser missing'},
      {name: 'Optional checks', status: 'Skipped'},
    ],
  });

  assert.equal(report.overallStatus, 'Failed');
  assert.deepEqual(report.counts, {passed: 1, failed: 1, skipped: 1, notRun: 1});
  assert.equal(report.checks[1].sourcePath, 'tests/LeadTests.cs');
  assert.equal(report.checks[1].line, 42);
  assert.equal('sourcePath' in report.checks[2], false);
});
