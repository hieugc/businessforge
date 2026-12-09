import type {BusinessGraph, BusinessGraphEdge, BusinessGraphNode, RevisionRef} from './graph-views';

export interface ReverseImpactPath {
  readonly featureId: string;
  readonly nodeIds: readonly string[];
  readonly edgeIds: readonly string[];
  readonly evidence: readonly ('declared' | 'static' | 'runtime')[];
}

export interface ReverseImpactResult {
  readonly rootId: string;
  readonly revision: RevisionRef;
  readonly paths: readonly ReverseImpactPath[];
  readonly affectedIds: readonly string[];
  readonly truncated: boolean;
}

export interface PinnedSourceLocation {
  readonly repositoryId: string;
  readonly commitSha: string;
  readonly path: string;
  readonly startLine: number;
  readonly startColumn: number;
  readonly endLine: number;
  readonly endColumn: number;
}

export interface PinnedSourcePreview {
  readonly status: 'ready' | 'unavailable';
  readonly location: PinnedSourceLocation;
  readonly text?: string;
  readonly reason?: string;
}

export function computeReverseImpact(
  graph: BusinessGraph,
  rootId: string,
  maxDepth = 6,
  maxNodes = 200,
  maxPathsPerFeature = 4,
): ReverseImpactResult {
  const nodeMap = new Map<string, BusinessGraphNode>(graph.nodes.map((n) => [n.id, n]));
  if (!nodeMap.has(rootId) || maxDepth <= 0 || maxNodes <= 0 || maxPathsPerFeature <= 0) {
    return {rootId, revision: graph.revision, paths: [], affectedIds: [], truncated: false};
  }

  const inbound = new Map<string, BusinessGraphEdge[]>();
  for (const edge of graph.edges) {
    const list = inbound.get(edge.toId) ?? [];
    list.push(edge);
    inbound.set(edge.toId, list);
  }

  const queue: Array<{
    readonly nodeId: string;
    readonly nodeIds: readonly string[];
    readonly edgeIds: readonly string[];
    readonly evidence: readonly ('declared' | 'static' | 'runtime')[];
  }> = [{nodeId: rootId, nodeIds: [rootId], edgeIds: [], evidence: []}];

  const paths: ReverseImpactPath[] = [];
  const countPerFeature = new Map<string, number>();
  const affectedIds = new Set<string>();
  const visitedStates = new Set<string>();
  let expandedNodes = 0;
  let truncated = false;

  while (queue.length > 0) {
    const current = queue.shift()!;
    expandedNodes += 1;
    if (expandedNodes > maxNodes) {
      truncated = true;
      break;
    }

    const incomingEdges = inbound.get(current.nodeId) ?? [];
    if (current.edgeIds.length >= maxDepth) {
      if (incomingEdges.length > 0) truncated = true;
      continue;
    }

    for (const edge of incomingEdges) {
      const upstream = edge.fromId;
      // Prevent infinite cycles by rejecting already-visited nodes on this path.
      if (current.nodeIds.includes(upstream)) continue;

      const nextNodes = [...current.nodeIds, upstream];
      const nextEdges = [...current.edgeIds, edge.id];
      const nextEvidence = [...current.evidence, edge.evidence];
      const upstreamNode = nodeMap.get(upstream);
      if (!upstreamNode) continue;

      affectedIds.add(upstream);
      if (upstreamNode.kind === 'Feature') {
        const key = upstreamNode.stableId ?? upstreamNode.id;
        const count = countPerFeature.get(key) ?? 0;
        if (count < maxPathsPerFeature) {
          countPerFeature.set(key, count + 1);
          paths.push({featureId: key, nodeIds: nextNodes, edgeIds: nextEdges, evidence: nextEvidence});
        } else {
          truncated = true;
        }
      }

      const stateKey = `${upstream}:${nextEdges.length}`;
      if (!visitedStates.has(stateKey) || upstreamNode.kind !== 'Feature') {
        visitedStates.add(stateKey);
        queue.push({nodeId: upstream, nodeIds: nextNodes, edgeIds: nextEdges, evidence: nextEvidence});
      }
    }
  }

  return {
    rootId,
    revision: graph.revision,
    paths,
    affectedIds: [...affectedIds].sort(),
    truncated,
  };
}

export async function loadPinnedSourceSpan(
  location: PinnedSourceLocation,
  reader: (loc: PinnedSourceLocation, signal: AbortSignal) => Promise<string | null>,
  signal: AbortSignal,
): Promise<PinnedSourcePreview> {
  if (
    !location.commitSha ||
    !location.path ||
    location.path.startsWith('/') ||
    /^[A-Za-z]:/.test(location.path) ||
    location.path.includes('\\') ||
    location.path.includes('..') ||
    /%2e/i.test(location.path)
  ) {
    return {status: 'unavailable', location, reason: 'Invalid repository-relative pinned source reference.'};
  }
  const text = await reader(location, signal);
  if (text === null) {
    return {
      status: 'unavailable',
      location,
      reason: `Pinned blob missing at ${location.commitSha.slice(0, 8)}:${location.path}. Reindex required.`,
    };
  }
  return {status: 'ready', location, text};
}
