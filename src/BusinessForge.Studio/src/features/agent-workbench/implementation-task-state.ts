import type { AgentRecordItem, ImplementationTaskItem } from '../../shared/api/agent-platform-api';

export type ImplementationViewState = 'loading' | 'error' | 'empty-no-task' | 'ready';

export interface LinkedTaskContext {
  agentLinked: boolean;
  agentStatus: string | null;
  lastCompletedAction: string | null;
  blocked: boolean;
  blockerReason: string | null;
  nextAction: string | null;
}

export function resolveImplementationViewState(opts: {
  loading: boolean;
  loadError: string | null;
  taskCount: number;
}): ImplementationViewState {
  if (opts.loading) return 'loading';
  if (opts.loadError) return 'error';
  if (opts.taskCount === 0) return 'empty-no-task';
  return 'ready';
}

export function hasLinkedEvidence(task: ImplementationTaskItem): boolean {
  const raw = (task.acceptanceEvidenceJson ?? '').trim();
  if (!raw || raw === '{}' || raw === '[]' || raw === 'null') return false;
  try {
    const parsed: unknown = JSON.parse(raw);
    if (Array.isArray(parsed)) return parsed.length > 0;
    if (parsed && typeof parsed === 'object') return Object.keys(parsed as Record<string, unknown>).length > 0;
    return Boolean(parsed);
  } catch {
    return raw.length > 0;
  }
}

export function resolveLinkedTaskContext(
  task: ImplementationTaskItem,
  agents: readonly AgentRecordItem[],
): LinkedTaskContext {
  const agent = task.assignedAgentId
    ? agents.find(a => a.agentKey === task.assignedAgentId) ?? null
    : null;
  const blocker = agent?.currentBlocker?.trim() || null;
  const isBlockedStatus = task.status === 'Blocked' || (agent?.status === 'Blocked' && task.status !== 'Running');
  return {
    agentLinked: Boolean(agent),
    agentStatus: agent?.status ?? null,
    lastCompletedAction: agent?.lastCompletedAction?.trim() || null,
    blocked: Boolean(blocker) || isBlockedStatus,
    blockerReason: blocker || (isBlockedStatus ? 'Task hoặc agent được liên kết đang ở trạng thái Blocked.' : null),
    nextAction: agent?.nextAction?.trim() || null,
  };
}
