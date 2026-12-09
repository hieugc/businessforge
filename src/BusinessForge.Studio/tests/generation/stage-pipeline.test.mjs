import test from 'node:test';
import assert from 'node:assert/strict';
import {
  applyStageReceipt,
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
