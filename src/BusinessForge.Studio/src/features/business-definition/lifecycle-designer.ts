export interface LifecycleState {
  id: string;
  terminal?: boolean;
  terminalErrorCode?: string;
}

export interface LifecycleTransition {
  id: string;
  fromStateId: string;
  toStateId: string;
  triggerId: string;
  guardIds?: string[];
}

export interface EntityWorkflow {
  id: string;
  name: string;
  entityId: string;
  statusType: string;
  stateField: string;
  initialStateId: string;
  states: LifecycleState[];
  transitions: LifecycleTransition[];
}

export function addWorkflowTransition(
  workflows: readonly EntityWorkflow[],
  workflowId: string,
  transition: LifecycleTransition,
): { ok: true; workflows: EntityWorkflow[] } | { ok: false; error: string } {
  const target = workflows.find(w => w.id === workflowId);
  if (!target) return { ok: false, error: 'Workflow not found.' };
  const stateIds = new Set(target.states.map(s => s.id));
  if (!stateIds.has(transition.fromStateId) || !stateIds.has(transition.toStateId)) {
    return { ok: false, error: 'Transition states must exist in workflow states.' };
  }
  if (!transition.id.trim() || !transition.triggerId.trim()) {
    return { ok: false, error: 'Transition ID and trigger ID are required.' };
  }
  if (target.transitions.some(t => t.id === transition.id.trim())) {
    return { ok: false, error: `Transition '${transition.id.trim()}' already exists.` };
  }
  const updated = workflows.map(w =>
    w.id === workflowId
      ? {
          ...w,
          transitions: [
            ...w.transitions,
            {
              id: transition.id.trim().toUpperCase(),
              fromStateId: transition.fromStateId,
              toStateId: transition.toStateId,
              triggerId: transition.triggerId.trim(),
              guardIds: transition.guardIds ?? [],
            },
          ],
        }
      : w,
  );
  return { ok: true, workflows: updated };
}

export function addWorkflowState(
  workflows: readonly EntityWorkflow[],
  workflowId: string,
  state: LifecycleState,
): { ok: true; workflows: EntityWorkflow[] } | { ok: false; error: string } {
  const target = workflows.find(w => w.id === workflowId);
  if (!target) return { ok: false, error: 'Workflow not found.' };
  const cleanId = state.id.trim();
  if (!cleanId) return { ok: false, error: 'State ID is required.' };
  if (target.states.some(s => s.id.toLowerCase() === cleanId.toLowerCase())) {
    return { ok: false, error: `State '${cleanId}' already exists.` };
  }
  const updated = workflows.map(w =>
    w.id === workflowId
      ? {
          ...w,
          states: [
            ...w.states,
            {
              id: cleanId,
              terminal: Boolean(state.terminal),
              ...(state.terminalErrorCode ? { terminalErrorCode: state.terminalErrorCode.trim() } : {}),
            },
          ],
        }
      : w,
  );
  return { ok: true, workflows: updated };
}
