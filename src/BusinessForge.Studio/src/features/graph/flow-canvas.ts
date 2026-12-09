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
