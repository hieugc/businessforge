import test from 'node:test';
import assert from 'node:assert/strict';
import {
  applyStageReceipt,
  buildAttemptStagePipeline,
  DEFAULT_FACTORY_STAGES,
  summarizeStagePipeline,
} from '../../src/features/generation/stage-pipeline.ts';

test('BF-FACTORY-PIPELINE-01: applyStageReceipt updates stage with SHA-256 and keeps buildPassed distinct from cleanroomPassed', () => {
  let stages = [...DEFAULT_FACTORY_STAGES];
  stages = applyStageReceipt(stages, {
    stageId: 'build-release',
    title: 'Build Release',
    status: 'Passed',
    outputSha256: 'abc123',
    durationMs: 1200,
  });

  const midSummary = summarizeStagePipeline(stages);
  assert.equal(midSummary.buildPassed, true);
  assert.equal(midSummary.cleanroomPassed, false);
  assert.equal(midSummary.passed, 1);

  stages = applyStageReceipt(stages, {
    stageId: 'cleanroom-accept',
    title: 'Clean-Room Acceptance',
    status: 'Failed',
    error: 'Missing migration file',
  });

  const finalSummary = summarizeStagePipeline(stages);
  assert.equal(finalSummary.failed, 1);
  assert.equal(finalSummary.cleanroomPassed, false);
});

test('BF-FACTORY-STAGE-RECEIPTS-01: buildAttemptStagePipeline scopes receipts to current attempt and marks missing as NotRun', () => {
  const artifacts = [
    { kind: 'build-report', relativePath: 'attempt-000001/build-report.json', sha256: 'old-attempt-1-sha' },
    { kind: 'manifest', relativePath: 'attempt-000002/manifest.json', sha256: 'attempt-2-manifest-sha' },
  ];
  const stages = buildAttemptStagePipeline(2, artifacts, 'Completed');
  const schemaStage = stages.find((s) => s.stageId === 'schema-validation');
  const buildStage = stages.find((s) => s.stageId === 'build-release');
  const cleanroomStage = stages.find((s) => s.stageId === 'cleanroom-accept');

  assert.equal(schemaStage?.status, 'Passed');
  assert.equal(schemaStage?.outputSha256, 'attempt-2-manifest-sha');
  assert.equal(buildStage?.status, 'NotRun', 'Must not mix attempt 1 build-report into attempt 2');
  assert.equal(buildStage?.outputSha256, undefined);
  assert.equal(cleanroomStage?.status, 'NotRun');
});
