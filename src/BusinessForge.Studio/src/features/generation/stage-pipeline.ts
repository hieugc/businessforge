export type GenerationStageStatus = 'Pending' | 'Running' | 'Passed' | 'Failed' | 'Skipped' | 'NotRun';

export interface GenerationStageReceipt {
  stageId: string;
  title: string;
  status: GenerationStageStatus;
  attemptNumber?: number;
  outputSha256?: string;
  durationMs?: number;
  error?: string;
}

export const DEFAULT_FACTORY_STAGES: readonly GenerationStageReceipt[] = [
  { stageId: 'schema-validation', title: 'Schema Validation', status: 'NotRun' },
  { stageId: 'business-ir', title: 'Business IR', status: 'NotRun' },
  { stageId: 'generation-plan', title: 'Generation Plan', status: 'NotRun' },
  { stageId: 'database-gen', title: 'Database Generation', status: 'NotRun' },
  { stageId: 'backend-gen', title: 'Backend Generation', status: 'NotRun' },
  { stageId: 'frontend-gen', title: 'Frontend Generation', status: 'NotRun' },
  { stageId: 'build-release', title: 'Build Release', status: 'NotRun' },
  { stageId: 'test-domain', title: 'Domain Tests', status: 'NotRun' },
  { stageId: 'cleanroom-accept', title: 'Clean-Room Acceptance', status: 'NotRun' },
];

export function buildAttemptStagePipeline(
  attemptNumber: number,
  artifactRefs: readonly { kind: string; relativePath: string; sha256: string }[],
  jobStatus: string,
  verifiedReceipts?: { buildPassed?: boolean; testsPassed?: boolean; cleanroomPassed?: boolean },
): GenerationStageReceipt[] {
  const prefix = attemptNumber > 0 ? `attempt-${String(attemptNumber).padStart(6, '0')}/` : '';
  const scoped = prefix
    ? artifactRefs.filter((a) => a.relativePath.startsWith(prefix))
    : artifactRefs;
  const byKind = new Map(scoped.map((a) => [a.kind, a]));
  const has = (kind: string) => byKind.get(kind);
  const fallbackStatus: GenerationStageStatus = jobStatus === 'Running' ? 'Running' : 'NotRun';
  const resolveReportStatus = (
    kind: string,
    verifiedFlag?: boolean,
  ): GenerationStageStatus => {
    if (!has(kind)) return 'NotRun';
    if (verifiedFlag === true) return 'Passed';
    if (verifiedFlag === false || jobStatus === 'Failed') return 'Failed';
    return jobStatus === 'Completed' ? 'Passed' : 'Pending';
  };

  return [
    { stageId: 'schema-validation', title: 'Schema Validation', attemptNumber, status: has('manifest') ? 'Passed' : fallbackStatus, outputSha256: has('manifest')?.sha256 },
    { stageId: 'business-ir', title: 'Business IR', attemptNumber, status: has('architecture-report') ? 'Passed' : fallbackStatus, outputSha256: has('architecture-report')?.sha256 },
    { stageId: 'generation-plan', title: 'Generation Plan', attemptNumber, status: has('generation-plan') ? 'Passed' : fallbackStatus, outputSha256: has('generation-plan')?.sha256 },
    { stageId: 'database-gen', title: 'Database Generation', attemptNumber, status: has('source-inventory') ? 'Passed' : fallbackStatus, outputSha256: has('source-inventory')?.sha256 },
    { stageId: 'backend-gen', title: 'Backend Generation', attemptNumber, status: has('starter-source') ? 'Passed' : fallbackStatus, outputSha256: has('starter-source')?.sha256 },
    { stageId: 'frontend-gen', title: 'Frontend Generation', attemptNumber, status: has('starter-source') ? 'Passed' : fallbackStatus, outputSha256: has('starter-source')?.sha256 },
    { stageId: 'build-release', title: 'Build Release', attemptNumber, status: resolveReportStatus('build-report', verifiedReceipts?.buildPassed), outputSha256: has('build-report')?.sha256 },
    { stageId: 'test-domain', title: 'Domain Tests', attemptNumber, status: resolveReportStatus('test-report', verifiedReceipts?.testsPassed), outputSha256: has('test-report')?.sha256 },
    { stageId: 'cleanroom-accept', title: 'Clean-Room Acceptance', attemptNumber, status: verifiedReceipts?.cleanroomPassed ? 'Passed' : 'NotRun' },
  ];
}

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
