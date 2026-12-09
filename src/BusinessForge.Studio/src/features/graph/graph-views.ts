export interface RevisionRef {
  readonly projectId: string;
  readonly repositoryId: string;
  readonly commitSha: string;
  readonly manifestSha256: string;
}

export interface BusinessGraphNode {
  readonly id: string;
  readonly kind: string;
  readonly label: string;
  readonly stableId?: string;
}

export interface BusinessGraphEdge {
  readonly id: string;
  readonly fromId: string;
  readonly toId: string;
  readonly kind: string;
  readonly evidence: 'declared' | 'static' | 'runtime';
  readonly evidenceRef: string;
  readonly cardinality?: 'one-to-one' | 'one-to-many' | 'many-to-one' | 'many-to-many';
  readonly fkFieldIds?: readonly string[];
}

export interface BusinessGraph {
  readonly schemaVersion: string;
  readonly revision: RevisionRef;
  readonly partial: boolean;
  readonly missingInputs: readonly string[];
  readonly nodes: readonly BusinessGraphNode[];
  readonly edges: readonly BusinessGraphEdge[];
}

export interface GraphViewState {
  readonly view: 'business' | 'erd' | 'sequence';
  readonly revision: RevisionRef;
  readonly selectedId?: string;
  readonly zoom: number;
  readonly filters: readonly string[];
}

export interface LayoutNode {
  readonly id: string;
  readonly label: string;
  readonly x: number;
  readonly y: number;
  readonly width: number;
  readonly height: number;
}

export interface ViewEdge {
  readonly id: string;
  readonly source: string;
  readonly target: string;
  readonly cardinality?: 'one-to-one' | 'one-to-many' | 'many-to-one' | 'many-to-many';
  readonly fkFieldIds?: readonly string[];
}

export interface VisualGraph {
  readonly revision: RevisionRef;
  readonly nodes: readonly LayoutNode[];
  readonly edges: readonly ViewEdge[];
}

export interface SequenceProjection {
  readonly revision: RevisionRef;
  readonly mermaidText?: string;
  readonly errorCode?: string;
  readonly evidenceKinds: readonly string[];
}

const NODE_WIDTH = 200;
const NODE_HEIGHT = 64;
const COL_GAP = 260;
const ROW_GAP = 96;

export function sameRevision(left: RevisionRef, right: RevisionRef): boolean {
  return (
    left.projectId === right.projectId &&
    left.repositoryId === right.repositoryId &&
    left.commitSha === right.commitSha &&
    left.manifestSha256 === right.manifestSha256
  );
}

export function reconcileSelection(
  previousState: GraphViewState,
  nextGraph: BusinessGraph,
): string | undefined {
  if (!previousState.selectedId) return undefined;
  if (sameRevision(previousState.revision, nextGraph.revision)) {
    return previousState.selectedId;
  }
  return nextGraph.nodes.some(node => node.id === previousState.selectedId)
    ? previousState.selectedId
    : undefined;
}

export function escapeMermaidLabel(text: string): string {
  return text
    .replace(/;/g, ' ')
    .replace(/\r\n|\r|\n/g, ' ')
    .replace(/%%/g, ' ')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, "'")
    .trim();
}

export async function toFlowGraph(
  graph: BusinessGraph,
  state: GraphViewState,
  signal: AbortSignal,
): Promise<VisualGraph> {
  if (signal.aborted) throw new DOMException('Aborted', 'AbortError');
  if (!sameRevision(graph.revision, state.revision)) {
    throw new Error('RevisionMismatch');
  }

  const activeFilter = new Set(state.filters);
  const filteredNodes = graph.nodes.filter(node => {
    if (state.view === 'erd' && node.kind !== 'Entity') return false;
    if (activeFilter.size > 0 && !activeFilter.has(node.kind)) return false;
    return true;
  });

  const nodeIds = new Set(filteredNodes.map(node => node.id));
  const filteredEdges = graph.edges.filter(edge => {
    if (!nodeIds.has(edge.fromId) || !nodeIds.has(edge.toId)) return false;
    if (state.view === 'erd' && !edge.cardinality) return false;
    return true;
  });

  // Deterministic cycle-safe Kahn layering (MIT pure-TS layout, zero copyleft dependencies).
  const inDegree = new Map<string, number>(filteredNodes.map(n => [n.id, 0]));
  const outgoing = new Map<string, string[]>(filteredNodes.map(n => [n.id, []]));
  for (const edge of filteredEdges) {
    if (edge.fromId === edge.toId) continue;
    outgoing.get(edge.fromId)!.push(edge.toId);
    inDegree.set(edge.toId, (inDegree.get(edge.toId) ?? 0) + 1);
  }

  const layerByNode = new Map<string, number>();
  const queue = filteredNodes.filter(n => (inDegree.get(n.id) ?? 0) === 0).map(n => n.id);
  const visited = new Set<string>();
  while (queue.length > 0) {
    if (signal.aborted) throw new DOMException('Aborted', 'AbortError');
    const current = queue.shift()!;
    visited.add(current);
    const baseLayer = layerByNode.get(current) ?? 0;
    for (const next of outgoing.get(current) ?? []) {
      const candidate = baseLayer + 1;
      if ((layerByNode.get(next) ?? 0) < candidate) layerByNode.set(next, candidate);
      const rem = (inDegree.get(next) ?? 1) - 1;
      inDegree.set(next, rem);
      if (rem === 0 && !visited.has(next)) queue.push(next);
    }
  }

  for (const node of filteredNodes) {
    if (!layerByNode.has(node.id)) layerByNode.set(node.id, 0);
  }

  const rowsInLayer = new Map<number, number>();
  const layoutNodes: LayoutNode[] = [...filteredNodes]
    .sort((a, b) => a.id.localeCompare(b.id))
    .map(node => {
      const col = layerByNode.get(node.id) ?? 0;
      const row = rowsInLayer.get(col) ?? 0;
      rowsInLayer.set(col, row + 1);
      return {
        id: node.id,
        label: node.label,
        x: col * COL_GAP,
        y: row * ROW_GAP,
        width: NODE_WIDTH,
        height: NODE_HEIGHT,
      };
    });

  const viewEdges: ViewEdge[] = filteredEdges.map(edge => ({
    id: edge.id,
    source: edge.fromId,
    target: edge.toId,
    ...(edge.cardinality ? {cardinality: edge.cardinality} : {}),
    ...(edge.fkFieldIds ? {fkFieldIds: [...edge.fkFieldIds]} : {}),
  }));

  return {revision: graph.revision, nodes: layoutNodes, edges: viewEdges};
}

export function renderSequence(featureId: string, graph: BusinessGraph): SequenceProjection {
  const root = graph.nodes.find(node => node.stableId === featureId || node.id === featureId);
  if (!root) {
    return {revision: graph.revision, errorCode: 'UNKNOWN_FEATURE', evidenceKinds: []};
  }

  const nodeById = new Map(graph.nodes.map(n => [n.id, n]));
  const direct = graph.edges.filter(edge => edge.fromId === root.id || edge.toId === root.id);
  const hop1Targets = new Set(direct.filter(edge => edge.fromId === root.id).map(edge => edge.toId));
  const isSequenceHop = (edge: BusinessGraphEdge): boolean =>
    !edge.cardinality && edge.kind !== 'relationship' && !edge.kind.startsWith('rel:');

  const seenEdgeIds = new Set<string>();
  const related: BusinessGraphEdge[] = [];
  for (const edge of direct) {
    if (!seenEdgeIds.has(edge.id)) {
      seenEdgeIds.add(edge.id);
      related.push(edge);
    }
  }
  for (const edge of graph.edges) {
    if (edge.fromId !== root.id && hop1Targets.has(edge.fromId) && isSequenceHop(edge) && !seenEdgeIds.has(edge.id)) {
      seenEdgeIds.add(edge.id);
      related.push(edge);
    }
  }

  const participantIds = new Map<string, string>();
  const ensureAlias = (nodeId: string): string => {
    const existing = participantIds.get(nodeId);
    if (existing) return existing;
    const alias = `P${participantIds.size}`;
    participantIds.set(nodeId, alias);
    return alias;
  };

  ensureAlias(root.id);
  for (const edge of related) {
    ensureAlias(edge.fromId);
    ensureAlias(edge.toId);
  }

  const lines = ['sequenceDiagram'];
  for (const [nodeId, alias] of participantIds.entries()) {
    const label = escapeMermaidLabel(nodeById.get(nodeId)?.label ?? nodeId);
    lines.push(`  participant ${alias} as ${label}`);
  }
  const evidenceKinds = new Set<string>();
  for (const edge of related) {
    evidenceKinds.add(edge.evidence);
    const fromAlias = ensureAlias(edge.fromId);
    const toAlias = ensureAlias(edge.toId);
    const arrow = edge.evidence === 'runtime' ? '->>' : '-->>';
    lines.push(`  ${fromAlias}${arrow}${toAlias}: ${escapeMermaidLabel(`${edge.kind} (${edge.evidence})`)}`);
  }

  return {
    revision: graph.revision,
    mermaidText: lines.join('\n'),
    evidenceKinds: [...evidenceKinds].sort(),
  };
}
