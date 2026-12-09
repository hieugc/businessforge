export type GenerationStageStatus = 'Pending' | 'Running' | 'Passed' | 'Failed' | 'Skipped';

export interface GenerationStageReceipt {
  stageId: string;
  title: string;
  status: GenerationStageStatus;
  outputSha256?: string;
  durationMs?: number;
  error?: string;
}

export const DEFAULT_FACTORY_STAGES: readonly GenerationStageReceipt[] = [
  { stageId: 'schema-validation', title: 'Schema Validation', status: 'Pending' },
  { stageId: 'business-ir', title: 'Business IR', status: 'Pending' },
  { stageId: 'generation-plan', title: 'Generation Plan', status: 'Pending' },
  { stageId: 'database-gen', title: 'Database Generation', status: 'Pending' },
  { stageId: 'backend-gen', title: 'Backend Generation', status: 'Pending' },
  { stageId: 'frontend-gen', title: 'Frontend Generation', status: 'Pending' },
  { stageId: 'build-release', title: 'Build Release', status: 'Pending' },
  { stageId: 'cleanroom-accept', title: 'Clean-Room Acceptance', status: 'Pending' },
];

export function applyStageReceipt(
  stages: readonly GenerationStageReceipt[],
  receipt: GenerationStageReceipt
): GenerationStageReceipt[] {
  const index = stages.findIndex((s) => s.stageId === receipt.stageId);
  if (index === -1) {
    return [...stages, receipt];
  }
  return stages.map((s, i) => (i === index ? { ...s, ...receipt } : s));
}

export function summarizeStagePipeline(stages: readonly GenerationStageReceipt[]): {
  total: number;
  passed: number;
  failed: number;
  buildPassed: boolean;
  cleanroomPassed: boolean;
} {
  const passed = stages.filter((s) => s.status === 'Passed').length;
  const failed = stages.filter((s) => s.status === 'Failed').length;
  const buildStage = stages.find((s) => s.stageId === 'build-release');
  const cleanroomStage = stages.find((s) => s.stageId === 'cleanroom-accept');

  return {
    total: stages.length,
    passed,
    failed,
    buildPassed: buildStage?.status === 'Passed',
    cleanroomPassed: cleanroomStage?.status === 'Passed',
  };
}
