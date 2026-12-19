import type { FlowDraftEdge, FlowDraftNode, FlowDraftState } from './flow-canvas';

const studioFlowId = 'studio-flow';
const stableId = /^[A-Za-z][A-Za-z0-9_.-]{0,95}$/;
const nodeOperators = { Start: 'start', End: 'end', If: 'if', While: 'while', DoWhile: 'doWhile', Switch: 'switch' } as const;
const conditionalOperators = new Set(['if', 'while', 'doWhile', 'switch']);
const operatorToKind: Record<string, FlowDraftNode['kind']> = {
  if: 'If',
  while: 'While',
  doWhile: 'DoWhile',
  switch: 'Switch',
};

function record(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function exactKeys(value: Record<string, unknown>, keys: string[]): boolean {
  return Object.keys(value).length === keys.length && keys.every(key => Object.hasOwn(value, key));
}

function isId(value: unknown): value is string {
  return typeof value === 'string' && stableId.test(value);
}

function decode(value: Record<string, unknown>): FlowDraftState | null {
  if (value.version !== '1.0' || !exactKeys(value, ['id', 'version', 'inputs', 'nodes', 'edges']) ||
    !Array.isArray(value.inputs) || !Array.isArray(value.nodes) || !Array.isArray(value.edges)) return null;

  const inputs = new Set<string>();
  for (const input of value.inputs) {
    if (!record(input) || !exactKeys(input, ['id', 'type']) || !isId(input.id) || input.type !== 'bool' || inputs.has(input.id)) return null;
    inputs.add(input.id);
  }

  const usedInputs = new Set<string>();
  const nodes: FlowDraftNode[] = [];
  for (const [index, node] of value.nodes.entries()) {
    if (!record(node) || !isId(node.id)) return null;
    const position = { x: 80 + (index % 3) * 220, y: 80 + Math.floor(index / 3) * 106 };
    if ((node.operator === 'start' || node.operator === 'end') && exactKeys(node, ['id', 'operator'])) {
      const kind = node.operator === 'start' ? 'Start' : 'End';
      nodes.push({ id: node.id, kind, label: kind, ...position });
    } else if (typeof node.operator === 'string' && conditionalOperators.has(node.operator) && isId(node.input) && inputs.has(node.input)) {
      usedInputs.add(node.input);
      const kind = operatorToKind[node.operator];
      nodes.push({
        id: node.id,
        kind,
        label: kind,
        ...position,
        condition: `${node.input} == true`,
        conditionSpec: { leftOperand: node.input, operator: '==', rightOperand: 'true' },
      });
    } else return null;
  }
  if (usedInputs.size !== inputs.size) return null;

  const edges: FlowDraftEdge[] = [];
  for (const edge of value.edges) {
    if (!record(edge) || !exactKeys(edge, ['id', 'from', 'to', 'branch']) || !isId(edge.id) || !isId(edge.from) || !isId(edge.to) ||
      (edge.branch !== 'next' && edge.branch !== 'true' && edge.branch !== 'false' && edge.branch !== 'loop' && edge.branch !== 'exit')) return null;
    edges.push({ id: edge.id, source: edge.from, target: edge.to, branch: edge.branch === 'next' ? undefined : edge.branch as FlowDraftEdge['branch'] });
  }
  return { nodes, edges, layoutHistory: [], semanticHistory: [] };
}

export function readStudioFlow(flows: unknown): { draft: FlowDraftState | null; editable: boolean } {
  if (flows === undefined) return { draft: null, editable: true };
  if (!Array.isArray(flows) || !flows.every(record)) return { draft: null, editable: false };
  const studio = flows.filter(flow => flow.id === studioFlowId);
  if (studio.length === 0) return { draft: null, editable: flows.length < 32 };
  const draft = studio.length === 1 ? decode(studio[0]) : null;
  return { draft, editable: draft !== null };
}

function encode(draft: FlowDraftState) {
  const inputs = new Set<string>();
  const nodes: Array<{ id: string; operator: 'start' | 'end' | 'if' | 'while' | 'doWhile' | 'switch'; input?: string }> = [];
  for (const node of draft.nodes) {
    if (!isId(node.id)) return null;
    if (node.kind === 'Start' || node.kind === 'End') {
      nodes.push({ id: node.id, operator: nodeOperators[node.kind] });
    } else if (node.kind === 'If' || node.kind === 'While' || node.kind === 'DoWhile' || node.kind === 'Switch') {
      const condition = node.conditionSpec;
      const input = condition?.leftOperand.trim();
      if (!isId(input) || condition?.operator !== '==' || condition.rightOperand.trim() !== 'true') return null;
      inputs.add(input);
      nodes.push({
        id: node.id,
        operator: nodeOperators[node.kind],
        input,
      });
    } else return null;
  }

  const edges = [];
  for (const edge of draft.edges) {
    if (!isId(edge.id) || !isId(edge.source) || !isId(edge.target) ||
      (edge.branch !== undefined && edge.branch !== 'true' && edge.branch !== 'false' && edge.branch !== 'loop' && edge.branch !== 'exit')) return null;
    edges.push({ id: edge.id, from: edge.source, to: edge.target, branch: edge.branch ?? 'next' });
  }
  return { id: studioFlowId, version: '1.0', inputs: Array.from(inputs, id => ({ id, type: 'bool' })), nodes, edges };
}

export function replaceStudioFlow(flows: unknown, draft: FlowDraftState): unknown[] | null {
  const current = readStudioFlow(flows);
  if (!current.editable) return null;
  const flow = encode(draft);
  if (!flow) return null;
  const retained = Array.isArray(flows) ? flows : [];
  // Keep original canonical bytes when only dialog layout has changed.
  if (current.draft && JSON.stringify(encode(current.draft)) === JSON.stringify(flow)) return retained;
  const index = retained.findIndex(item => record(item) && item.id === studioFlowId);
  return index < 0 ? [...retained, flow] : retained.map((item, offset) => offset === index ? flow : item);
}
