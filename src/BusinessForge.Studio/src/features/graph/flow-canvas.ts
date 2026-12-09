import type { Edge, Node } from '@xyflow/react';
import type { VisualGraph } from './graph-views';

export function toReactFlowNodesAndEdges(
  visual: VisualGraph | null,
  selectedId?: string
): { nodes: Node[]; edges: Edge[] } {
  if (!visual) return { nodes: [], edges: [] };

  const nodes: Node[] = visual.nodes.map((node) => ({
    id: node.id,
    position: { x: node.x, y: node.y },
    data: { label: node.label },
    selected: node.id === selectedId,
    style: {
      width: node.width,
      minHeight: node.height,
      borderRadius: 8,
      border: node.id === selectedId ? '2px solid #3157a7' : '1px solid #dfe5ee',
      background: '#ffffff',
      color: '#162239',
      fontSize: 13,
      padding: 8,
    },
  }));

  const edges: Edge[] = visual.edges.map((edge) => ({
    id: edge.id,
    source: edge.source,
    target: edge.target,
    label: edge.cardinality,
    animated: edge.id === selectedId,
  }));

  return { nodes, edges };
}

export type FlowNodeKind = 'Start' | 'End' | 'If' | 'Switch';

export interface FlowDraftNode {
  id: string;
  kind: FlowNodeKind;
  label: string;
  condition?: string;
  x: number;
  y: number;
}

export interface FlowDraftEdge {
  id: string;
  source: string;
  target: string;
  branch?: string;
}

export interface FlowDraftState {
  nodes: FlowDraftNode[];
  edges: FlowDraftEdge[];
  layoutHistory: Array<Record<string, { x: number; y: number }>>;
  semanticHistory: Array<{ nodes: FlowDraftNode[]; edges: FlowDraftEdge[] }>;
}

export interface FlowDiagnostic {
  nodeId?: string;
  message: string;
}

export function createEmptyFlowDraft(): FlowDraftState {
  return {
    nodes: [{ id: 'node-start', kind: 'Start', label: 'Start', x: 80, y: 80 }],
    edges: [],
    layoutHistory: [],
    semanticHistory: [],
  };
}

export function addFlowNode(
  state: FlowDraftState,
  kind: FlowNodeKind,
  label?: string,
  condition?: string
): FlowDraftState {
  const id = `node-${kind.toLowerCase()}-${state.nodes.length + 1}`;
  const nextNode: FlowDraftNode = {
    id,
    kind,
    label: label ?? kind,
    condition,
    x: 80 + state.nodes.length * 160,
    y: 80,
  };
  return {
    ...state,
    semanticHistory: [...state.semanticHistory, { nodes: state.nodes, edges: state.edges }],
    nodes: [...state.nodes, nextNode],
  };
}

export function connectFlowNodes(
  state: FlowDraftState,
  source: string,
  target: string,
  branch?: string
): FlowDraftState {
  if (source === target) return state;
  const duplicate = state.edges.some((e) => e.source === source && e.target === target && e.branch === branch);
  if (duplicate) return state;
  const edge: FlowDraftEdge = {
    id: `edge-${source}-${target}-${state.edges.length + 1}`,
    source,
    target,
    branch,
  };
  return {
    ...state,
    semanticHistory: [...state.semanticHistory, { nodes: state.nodes, edges: state.edges }],
    edges: [...state.edges, edge],
  };
}

export function moveFlowNode(state: FlowDraftState, nodeId: string, x: number, y: number): FlowDraftState {
  const snapshot: Record<string, { x: number; y: number }> = {};
  for (const n of state.nodes) snapshot[n.id] = { x: n.x, y: n.y };
  return {
    ...state,
    layoutHistory: [...state.layoutHistory, snapshot],
    nodes: state.nodes.map((n) => (n.id === nodeId ? { ...n, x, y } : n)),
  };
}

export function undoFlowLayout(state: FlowDraftState): FlowDraftState {
  if (state.layoutHistory.length === 0) return state;
  const previous = state.layoutHistory[state.layoutHistory.length - 1];
  return {
    ...state,
    layoutHistory: state.layoutHistory.slice(0, -1),
    nodes: state.nodes.map((n) => (previous[n.id] ? { ...n, ...previous[n.id] } : n)),
  };
}

export function undoFlowSemantic(state: FlowDraftState): FlowDraftState {
  if (state.semanticHistory.length === 0) return state;
  const previous = state.semanticHistory[state.semanticHistory.length - 1];
  return {
    ...state,
    semanticHistory: state.semanticHistory.slice(0, -1),
    nodes: previous.nodes,
    edges: previous.edges,
  };
}

export function validateFlowDraft(state: FlowDraftState): { valid: boolean; diagnostics: FlowDiagnostic[] } {
  const diagnostics: FlowDiagnostic[] = [];
  const starts = state.nodes.filter((n) => n.kind === 'Start');
  const ends = state.nodes.filter((n) => n.kind === 'End');
  if (starts.length !== 1) diagnostics.push({ message: 'Flow requires exactly one Start node.' });
  if (ends.length === 0) diagnostics.push({ message: 'Flow requires at least one End node.' });
  for (const node of state.nodes) {
    if ((node.kind === 'If' || node.kind === 'Switch') && !node.condition?.trim()) {
      diagnostics.push({ nodeId: node.id, message: `${node.kind} node requires a condition.` });
    }
  }
  return { valid: diagnostics.length === 0, diagnostics };
}

export function simulateFlowDraft(
  state: FlowDraftState,
  input: Record<string, unknown>
): { status: 'Completed' | 'Invalid'; trace: string[]; branchTaken?: string } {
  const validation = validateFlowDraft(state);
  if (!validation.valid) return { status: 'Invalid', trace: validation.diagnostics.map((d) => d.message) };
  const start = state.nodes.find((n) => n.kind === 'Start')!;
  const trace: string[] = [start.id];
  let current: FlowDraftNode | undefined = start;
  let branchTaken: string | undefined;
  for (let step = 0; step < 50 && current && current.kind !== 'End'; step++) {
    const outgoing = state.edges.filter((e) => e.source === current!.id);
    if (outgoing.length === 0) break;
    let chosen = outgoing[0];
    if (current.kind === 'If' && current.condition) {
      const condValue = Boolean(input[current.condition]);
      branchTaken = condValue ? 'true' : 'false';
      chosen = outgoing.find((e) => e.branch === branchTaken) ?? outgoing[0];
    }
    trace.push(chosen.target);
    current = state.nodes.find((n) => n.id === chosen.target);
  }
  return { status: 'Completed', trace, branchTaken };
}
