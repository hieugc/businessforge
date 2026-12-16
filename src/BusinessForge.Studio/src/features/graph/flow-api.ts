import type { FlowDiagnostic, FlowDraftState } from './flow-canvas';

export interface FlowValidationResponse {
  valid: boolean;
  projectId: string;
  diagnostics: FlowDiagnostic[];
}

export interface FlowSimulationResponse {
  status: 'Completed' | 'Invalid' | 'Blocked' | 'Failed';
  projectId: string;
  trace: (string | FlowDiagnostic)[];
  branchTaken?: string | null;
  errorCode?: string | null;
}

export async function validateFlowViaApi(
  projectId: string,
  draft: FlowDraftState,
  bearer: string,
  signal?: AbortSignal
): Promise<FlowValidationResponse> {
  const response = await fetch(`/api/projects/${encodeURIComponent(projectId)}/flows/validate`, {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      Authorization: `Bearer ${bearer}`,
    },
    body: JSON.stringify({ nodes: draft.nodes, edges: draft.edges }),
    signal,
  });

  if (!response.ok && response.status !== 422) {
    throw new Error(`Flow validation failed with HTTP ${response.status}`);
  }
  return (await response.json()) as FlowValidationResponse;
}

export async function simulateFlowViaApi(
  projectId: string,
  draft: FlowDraftState,
  input: Record<string, unknown>,
  bearer: string,
  signal?: AbortSignal
): Promise<FlowSimulationResponse> {
  const response = await fetch(`/api/projects/${encodeURIComponent(projectId)}/flows/simulate`, {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      Authorization: `Bearer ${bearer}`,
    },
    body: JSON.stringify({ nodes: draft.nodes, edges: draft.edges, input }),
    signal,
  });

  if (!response.ok && response.status !== 422) {
    throw new Error(`Flow simulation failed with HTTP ${response.status}`);
  }
  return (await response.json()) as FlowSimulationResponse;
}
