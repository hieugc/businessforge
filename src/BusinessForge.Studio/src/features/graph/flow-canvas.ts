import type { Edge, Node } from '@xyflow/react';
import type { VisualGraph } from './graph-views';

export function toReactFlowNodesAndEdges(
  visual: VisualGraph | null,
  selectedId?: string,
  flowDraft?: FlowDraftState
): { nodes: Node[]; edges: Edge[] } {
  const baseNodes: Node[] = visual
    ? visual.nodes.map((node) => ({
        id: node.id,
        position: { x: node.x, y: node.y },
        data: { label: node.label },
        selected: node.id === selectedId,
        style: {
          width: node.width,
          minHeight: node.height,
          borderRadius: 8,
          border: node.id === selectedId ? '2px solid var(--bf-color-primary)' : '1px solid var(--bf-color-border)',
          background: node.id === selectedId ? 'var(--bf-color-selected)' : 'var(--bf-color-surface)',
          color: 'var(--bf-color-text)',
          fontSize: 13,
          fontWeight: 600,
          padding: 10,
        },
      }))
    : [];

  const baseEdges: Edge[] = visual
    ? visual.edges.map((edge) => ({
        id: edge.id,
        source: edge.source,
        target: edge.target,
        label: edge.cardinality,
        animated: edge.id === selectedId,
      }))
    : [];

  if (flowDraft) {
    const existingIds = new Set(baseNodes.map((n) => n.id));
    for (const fNode of flowDraft.nodes) {
      if (existingIds.has(fNode.id)) continue;
      if (fNode.id === 'node-start' && flowDraft.nodes.length === 1 && baseNodes.length > 0) continue;
      const customType =
        fNode.kind === 'Start' ? 'flowStart'
        : fNode.kind === 'If' ? 'flowIf'
        : fNode.kind === 'End' ? 'flowEnd'
        : fNode.kind === 'While' || fNode.kind === 'DoWhile' ? 'flowLoop'
        : undefined;
      baseNodes.push({
        id: fNode.id,
        type: customType,
        position: { x: fNode.x, y: fNode.y },
        data: {
          label: fNode.condition ? `${fNode.kind}: ${fNode.condition}` : fNode.label,
          kind: fNode.kind,
          condition: fNode.condition,
          isReject: /reject|fail|error|deny|cancel/i.test(fNode.label),
        },
        selected: fNode.id === selectedId,
      });
    }
    const existingEdgeIds = new Set(baseEdges.map((e) => e.id));
    for (const fEdge of flowDraft.edges) {
      if (existingEdgeIds.has(fEdge.id)) continue;
      const isTrue = fEdge.branch === 'true';
      const isFalse = fEdge.branch === 'false';
      baseEdges.push({
        id: fEdge.id,
        source: fEdge.source,
        target: fEdge.target,
        sourceHandle: isTrue ? 'true' : isFalse ? 'false' : undefined,
        label: isTrue ? 'TRUE' : isFalse ? 'FALSE' : fEdge.branch,
        style: isTrue ? { stroke: '#22c55e', strokeWidth: 2 } : isFalse ? { stroke: '#f59e0b', strokeWidth: 2 } : undefined,
      });
    }
  }

  return { nodes: baseNodes, edges: baseEdges };
}

export type FlowNodeKind = 'Start' | 'End' | 'If' | 'Switch' | 'While' | 'DoWhile';

export type FlowOperator =
  | '=='
  | '!='
  | '>'
  | '<'
  | '>='
  | '<='
  | 'contains'
  | 'startsWith'
  | 'endsWith'
  | 'is null'
  | 'is not null';

export interface FlowConditionSpec {
  leftOperand: string;
  operator: FlowOperator;
  rightOperand: string;
}

export const FLOW_OPERATORS: readonly FlowOperator[] = [
  '==',
  '!=',
  '>',
  '<',
  '>=',
  '<=',
  'contains',
  'startsWith',
  'endsWith',
  'is null',
  'is not null',
];

export interface FlowDraftNode {
  id: string;
  kind: FlowNodeKind;
  label: string;
  condition?: string;
  conditionSpec?: FlowConditionSpec;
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

export function updateFlowNodeCondition(
  state: FlowDraftState,
  nodeId: string,
  spec: FlowConditionSpec
): FlowDraftState {
  const expr =
    spec.operator === 'is null' || spec.operator === 'is not null'
      ? `${spec.leftOperand} ${spec.operator}`.trim()
      : `${spec.leftOperand} ${spec.operator} ${spec.rightOperand}`.trim();
  return {
    ...state,
    semanticHistory: [...state.semanticHistory, { nodes: state.nodes, edges: state.edges }],
    nodes: state.nodes.map((n) =>
      n.id === nodeId ? { ...n, conditionSpec: spec, condition: expr } : n
    ),
  };
}

export function validateFlowDraft(state: FlowDraftState): { valid: boolean; diagnostics: FlowDiagnostic[] } {
  const diagnostics: FlowDiagnostic[] = [];
  const starts = state.nodes.filter((n) => n.kind === 'Start');
  const ends = state.nodes.filter((n) => n.kind === 'End');
  if (starts.length !== 1) diagnostics.push({ message: 'Flow requires exactly one Start node.' });
  if (ends.length === 0) diagnostics.push({ message: 'Flow requires at least one End node.' });
  for (const node of state.nodes) {
    if (
      (node.kind === 'If' || node.kind === 'Switch' || node.kind === 'While' || node.kind === 'DoWhile')
      && !node.condition?.trim()
    ) {
      diagnostics.push({ nodeId: node.id, message: `${node.kind} node requires a condition.` });
    }
  }
  return { valid: diagnostics.length === 0, diagnostics };
}

function evaluateConditionSpec(spec: FlowConditionSpec, input: Record<string, unknown>): boolean {
  const rawLeft = input[spec.leftOperand];
  if (spec.operator === 'is null') return rawLeft === null || rawLeft === undefined;
  if (spec.operator === 'is not null') return rawLeft !== null && rawLeft !== undefined;
  const numLeft = Number(rawLeft);
  const numRight = Number(spec.rightOperand);
  const bothNumeric = rawLeft !== undefined && rawLeft !== null && !Number.isNaN(numLeft) && !Number.isNaN(numRight);
  switch (spec.operator) {
    case '>': return bothNumeric ? numLeft > numRight : String(rawLeft ?? '') > spec.rightOperand;
    case '<': return bothNumeric ? numLeft < numRight : String(rawLeft ?? '') < spec.rightOperand;
    case '>=': return bothNumeric ? numLeft >= numRight : String(rawLeft ?? '') >= spec.rightOperand;
    case '<=': return bothNumeric ? numLeft <= numRight : String(rawLeft ?? '') <= spec.rightOperand;
    case '==': return String(rawLeft ?? '') === spec.rightOperand;
    case '!=': return String(rawLeft ?? '') !== spec.rightOperand;
    case 'contains': return String(rawLeft ?? '').includes(spec.rightOperand);
    case 'startsWith': return String(rawLeft ?? '').startsWith(spec.rightOperand);
    case 'endsWith': return String(rawLeft ?? '').endsWith(spec.rightOperand);
    default: return false;
  }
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
    if ((current.kind === 'If' || current.kind === 'While' || current.kind === 'DoWhile') && (current.conditionSpec || current.condition)) {
      const condValue = current.conditionSpec
        ? evaluateConditionSpec(current.conditionSpec, input)
        : Boolean(input[current.condition!]);
      branchTaken = condValue ? 'true' : 'false';
      chosen = outgoing.find((e) => e.branch === branchTaken) ?? outgoing[0];
    }
    trace.push(chosen.target);
    current = state.nodes.find((n) => n.id === chosen.target);
  }
  return { status: 'Completed', trace, branchTaken };
}
