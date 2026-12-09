import '@xyflow/react/dist/style.css';
import { Background, Controls, MiniMap, ReactFlow } from '@xyflow/react';
import type { VisualGraph } from './graph-views';
import { toReactFlowNodesAndEdges } from './flow-canvas';

export interface FlowCanvasProps {
  visual: VisualGraph | null;
  selectedId?: string;
  onSelectNode: (nodeId: string) => void;
}

export function FlowCanvas({ visual, selectedId, onSelectNode }: FlowCanvasProps) {
  const { nodes, edges } = toReactFlowNodesAndEdges(visual, selectedId);

  return (
    <div style={{ width: '100%', height: '380px', border: '1px solid var(--bf-color-border, #dfe5ee)', borderRadius: '8px', overflow: 'hidden' }}>
      <ReactFlow
        nodes={nodes}
        edges={edges}
        fitView
        onNodeClick={(_, node) => onSelectNode(node.id)}
      >
        <Background />
        <Controls />
        <MiniMap />
      </ReactFlow>
    </div>
  );
}
