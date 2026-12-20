import type { Edge, Node } from '@xyflow/react';
import type { EntityWorkflow, LifecycleState } from './lifecycle-designer';

export interface LifecycleNodeData extends Record<string, unknown> {
  state: LifecycleState;
  isInitial: boolean;
  isActiveSim: boolean;
  selected: boolean;
}

/**
 * Projects a Business IR EntityWorkflow into ReactFlow nodes and directed transition edges.
 */
export function toLifecycleNodesAndEdges(
  workflow: EntityWorkflow,
  selectedStateId: string,
  simStateId: string,
): { nodes: Node<LifecycleNodeData>[]; edges: Edge[] } {
  const cols = Math.max(2, Math.min(4, Math.ceil(Math.sqrt(workflow.states.length || 1))));
  const nodes: Node<LifecycleNodeData>[] = workflow.states.map((state, idx) => {
    const col = idx % cols;
    const row = Math.floor(idx / cols);
    const isInitial = state.id === workflow.initialStateId;
    const isActiveSim = state.id === simStateId;
    const selected = state.id === selectedStateId;
    return {
      id: state.id,
      position: { x: 40 + col * 240, y: 40 + row * 150 },
      selected,
      data: {
        label: `${state.id}${isInitial ? ' [Initial]' : ''}${state.terminal ? ' [Terminal]' : ''}`,
        state,
        isInitial,
        isActiveSim,
        selected,
      },
      style: {
        borderRadius: 10,
        padding: '10px 14px',
        fontWeight: 600,
        fontSize: 13,
        border: isActiveSim
          ? '2px solid #22c55e'
          : selected
            ? '2px solid var(--bf-color-primary)'
            : state.terminal
              ? '1.5px solid #f59e0b'
              : '1px solid var(--bf-color-control-border)',
        background: isActiveSim
          ? 'color-mix(in srgb, #22c55e 16%, var(--bf-color-surface))'
          : state.terminal
            ? 'color-mix(in srgb, #f59e0b 14%, var(--bf-color-surface))'
            : 'var(--bf-color-surface)',
        color: 'var(--bf-color-text)',
        minWidth: 160,
        textAlign: 'center',
      },
    };
  });

  const edges: Edge[] = workflow.transitions.map(tr => ({
    id: tr.id,
    source: tr.fromStateId,
    target: tr.toStateId,
    label: `${tr.id}: ${tr.triggerId}`,
    animated: tr.fromStateId === simStateId,
    style: {
      stroke: tr.fromStateId === simStateId ? '#0f766e' : '#3157a7',
      strokeWidth: tr.fromStateId === simStateId ? 2.5 : 1.75,
    },
    labelStyle: { fontSize: 11, fontWeight: 600, fill: '#0f172a' },
    labelBgStyle: { fill: '#f8fafc', fillOpacity: 0.92 },
    labelBgPadding: [4, 2] as [number, number],
    labelBgBorderRadius: 4,
  }));

  return { nodes, edges };
}
