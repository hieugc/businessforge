import { parseApiError } from './api-error.ts';

export interface SpecificationTaskItem {
  id: string;
  workspaceId: string;
  projectId: string;
  title: string;
  requirementSummary: string;
  status: string;
  assignedAgentId: string | null;
  modelId: string | null;
  loadedSkillsJson: string;
  researchNotes: string;
  architectureCandidatesJson: string;
  prototypeSummaryJson: string;
  specContent: string;
  validationStatus: string;
  version: number;
  reviewDecision: string | null;
  reviewerId: string | null;
  reviewNotes: string;
  executionPlanJson: string;
  createdAt: string;
  updatedAt: string;
  approvedAt: string | null;
  approvedSpecVersion: number | null;
  approvedSpecSha256: string | null;
}

export interface ImplementationTaskItem {
  id: string;
  workspaceId: string;
  specTaskId: string;
  specVersion: number | null;
  specSha256: string | null;
  projectId: string;
  title: string;
  status: string;
  dependsOnJson: string;
  assignedAgentId: string | null;
  worktreePath: string | null;
  changedFilesJson: string;
  testSummaryJson: string;
  codeReviewNotes: string;
  acceptanceEvidenceJson: string;
  checkpointJson: string;
  retryCount: number;
  createdAt: string;
  updatedAt: string;
}

export interface AgentRecordItem {
  id: string;
  workspaceId: string;
  agentKey: string;
  role: string;
  modelId: string;
  currentWorkflow: string;
  currentTaskId: string | null;
  status: string;
  loadedSkillsJson: string;
  availableToolsJson: string;
  contextTokensUsed: number;
  contextTokenBudget: number;
  currentCheckpoint: string;
  lastCompletedAction: string;
  currentBlocker: string | null;
  nextAction: string;
  updatedAt: string;
}

export interface AgentExecutionEventItem {
  id: string;
  workspaceId: string;
  agentKey: string;
  taskId: string;
  workflowKind: string;
  eventType: string;
  toolName: string | null;
  summary: string;
  durationMs: number | null;
  createdAt: string;
}

export interface EvaluationModelItem {
  id: string;
  modelId: string;
  provider: string;
  displayName: string;
  tier: string;
  inputCostPer1K: number;
  outputCostPer1K: number;
  maxContextTokens: number;
  enabled: boolean;
  createdAt: string;
}

export interface BenchmarkScenarioItem {
  id: string;
  code: string;
  title: string;
  description: string;
  inputRequirement: string;
  approvedSpecRef: string;
  expectedChecksJson: string;
  createdAt: string;
}

export interface EvaluationDimensionScores {
  requirementUnderstanding: number;
  specificationCompleteness: number;
  architectureCorrectness: number;
  interfaceCompliance: number;
  businessLogicCorrectness: number;
  codeQuality: number;
  testQuality: number;
  security: number;
  runtimeCorrectness: number;
  uiUxCompliance: number;
  toolUsageEfficiency: number;
  tokenEfficiency: number;
  executionTimeEfficiency: number;
  retryEfficiency: number;
  regressionStability: number;
}

export interface EvaluationRunItem {
  id: string;
  scenarioId: string;
  modelId: string;
  skillMode: 'None' | 'SingleRelevant' | 'MultipleRelevant';
  loadedSkillsJson: string;
  worktreeId: string;
  status: string;
  dimensionScoresJson: string;
  weightedScore: number;
  accepted: boolean;
  criticalFailure: boolean;
  promptTokens: number;
  completionTokens: number;
  tokenSource: 'ProviderReported' | 'Estimated';
  estimatedCostUsd: number;
  durationMs: number;
  retryCount: number;
  regressionCount: number;
  evidenceJson: string;
  createdAt: string;
}

export interface ModelComparisonRow {
  modelId: string;
  totalRuns: number;
  acceptedRuns: number;
  passRate: number;
  avgWeightedScore: number;
  tokensPerAcceptedTask: number;
  costPerAcceptedTaskUsd: number;
  totalTokens: number;
  totalCostUsd: number;
  avgDurationMs: number;
  retryRate: number;
  regressionRate: number;
  criticalFailures: number;
}

export interface SkillEffectivenessRow {
  skillMode: string;
  runCount: number;
  passRate: number;
  avgWeightedScore: number;
  avgTokens: number;
  avgDurationMs: number;
}

export interface WorkflowCheckpointItem {
  id: string;
  taskId: string;
  agentKey: string;
  workflowStage: string;
  revisionSha: string;
  decisionsJson: string;
  artifactsJson: string;
  resumed: boolean;
  createdAt: string;
  expiresAt: string;
}

export interface ToolPermissionPolicyItem {
  id: string;
  toolName: string;
  allowedRolesJson: string;
  requiresWorktreeIsolation: boolean;
  rateLimitPerMinute: number;
  enabled: boolean;
  updatedAt: string;
}

export interface OperationsObservabilityResponse {
  totalEvents: number;
  errorCount: number;
  toolCalls: number;
  events: AgentExecutionEventItem[];
}

export interface OperationsHealthResponse {
  status: string;
  databaseReachable: boolean;
  pendingGenerationJobs: number | null;
  runningGenerationJobs: number | null;
  activeAgents: number | null;
  resumableCheckpoints: number | null;
  checkedAtUtc: string;
}

async function apiJson<T>(path: string, token: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers);
  headers.set('accept', 'application/json, application/problem+json');
  if (init.body) headers.set('content-type', 'application/json');
  headers.set('authorization', 'Bearer ' + token);
  const res = await fetch(path, { ...init, headers, cache: 'no-store' });
  if (!res.ok) throw await parseApiError(res);
  return res.json() as Promise<T>;
}

export const agentWorkbenchApi = {
  listSpecs: (token: string) => apiJson<SpecificationTaskItem[]>('/api/agent/specifications', token),
  createSpec: (token: string, body: { projectId: string; title: string; requirementSummary: string; modelId?: string; skills?: string[] }) =>
    apiJson<SpecificationTaskItem>('/api/agent/specifications', token, { method: 'POST', body: JSON.stringify(body) }),
  transitionSpec: (token: string, id: string, body: Record<string, unknown>) =>
    apiJson<SpecificationTaskItem>(`/api/agent/specifications/${id}/transition`, token, { method: 'POST', body: JSON.stringify(body) }),
  listImpls: (token: string) => apiJson<ImplementationTaskItem[]>('/api/agent/implementations', token),
  createImpl: (token: string, body: { specTaskId: string; title: string; expectedSpecVersion: number; expectedSpecSha256: string;
    dependsOn?: string[]; assignedAgentId?: string; worktreePath?: string }) =>
    apiJson<ImplementationTaskItem>('/api/agent/implementations', token, { method: 'POST', body: JSON.stringify(body) }),
  transitionImpl: (token: string, id: string, body: Record<string, unknown>) =>
    apiJson<ImplementationTaskItem>(`/api/agent/implementations/${id}/transition`, token, { method: 'POST', body: JSON.stringify(body) }),
  listAgents: (token: string) => apiJson<AgentRecordItem[]>('/api/agent/agents', token),
  upsertAgent: (token: string, body: Record<string, unknown>) =>
    apiJson<AgentRecordItem>('/api/agent/agents', token, { method: 'POST', body: JSON.stringify(body) }),
  getAgentHistory: (token: string, agentKey: string) =>
    apiJson<AgentExecutionEventItem[]>(`/api/agent/agents/${encodeURIComponent(agentKey)}/history`, token),
};

export const agentEvaluationApi = {
  listModels: (token: string) => apiJson<EvaluationModelItem[]>('/api/evaluation/models', token),
  registerModel: (token: string, body: Record<string, unknown>) =>
    apiJson<EvaluationModelItem>('/api/evaluation/models', token, { method: 'POST', body: JSON.stringify(body) }),
  listScenarios: (token: string) => apiJson<BenchmarkScenarioItem[]>('/api/evaluation/scenarios', token),
  createScenario: (token: string, body: Record<string, unknown>) =>
    apiJson<BenchmarkScenarioItem>('/api/evaluation/scenarios', token, { method: 'POST', body: JSON.stringify(body) }),
  listRuns: (token: string) => apiJson<EvaluationRunItem[]>('/api/evaluation/runs', token),
  executeRun: (token: string, body: Record<string, unknown>) =>
    apiJson<EvaluationRunItem>('/api/evaluation/runs', token, { method: 'POST', body: JSON.stringify(body) }),
  getComparison: (token: string) => apiJson<ModelComparisonRow[]>('/api/evaluation/comparison', token),
  getSkillEffectiveness: (token: string) => apiJson<SkillEffectivenessRow[]>('/api/evaluation/skills', token),
};

export const operationsApi = {
  listCheckpoints: (token: string) => apiJson<WorkflowCheckpointItem[]>('/api/operations/checkpoints', token),
  saveCheckpoint: (token: string, body: Record<string, unknown>) =>
    apiJson<WorkflowCheckpointItem>('/api/operations/checkpoints', token, { method: 'POST', body: JSON.stringify(body) }),
  resumeCheckpoint: (token: string, id: string) =>
    apiJson<WorkflowCheckpointItem>(`/api/operations/checkpoints/${id}/resume`, token, { method: 'POST' }),
  getObservability: (token: string) => apiJson<OperationsObservabilityResponse>('/api/operations/observability', token),
  listPolicies: (token: string) => apiJson<ToolPermissionPolicyItem[]>('/api/operations/policies', token),
  upsertPolicy: (token: string, body: Record<string, unknown>) =>
    apiJson<ToolPermissionPolicyItem>('/api/operations/policies', token, { method: 'PUT', body: JSON.stringify(body) }),
  getHealth: (token: string) => apiJson<OperationsHealthResponse>('/api/operations/health', token),
};
