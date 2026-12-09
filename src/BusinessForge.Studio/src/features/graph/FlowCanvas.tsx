import '@xyflow/react/dist/style.css';
import { useState } from 'react';
import { Background, Controls, MiniMap, ReactFlow } from '@xyflow/react';
import type { VisualGraph } from './graph-views';
import { type FlowDraftState, toReactFlowNodesAndEdges } from './flow-canvas';
import { simulateFlowViaApi, validateFlowViaApi } from './flow-api';

export interface FlowCanvasProps {
  visual: VisualGraph | null;
  selectedId?: string;
  onSelectNode: (nodeId: string) => void;
  projectId?: string;
  bearer?: string;
  draft?: FlowDraftState;
}

export function FlowCanvas({ visual, selectedId, onSelectNode, projectId, bearer, draft }: FlowCanvasProps) {
  const { nodes, edges } = toReactFlowNodesAndEdges(visual, selectedId);
  const [statusMessage, setStatusMessage] = useState<string | null>(null);

  async function handleValidate() {
    if (!projectId || !bearer || !draft) return;
    const res = await validateFlowViaApi(projectId, draft, bearer);
    setStatusMessage(res.valid ? 'Flow hợp lệ.' : `Lỗi: ${res.diagnostics.map((d) => d.message).join('; ')}`);
  }

  async function handleSimulate() {
    if (!projectId || !bearer || !draft) return;
    const res = await simulateFlowViaApi(projectId, draft, {}, bearer);
    setStatusMessage(`${res.status}: ${res.trace.join(' -> ')}`);
  }

  return (
    <div style={{ display: 'grid', gap: '8px' }}>
      {projectId && bearer && draft ? (
        <div style={{ display: 'flex', gap: '8px', alignItems: 'center' }}>
          <button type="button" onClick={handleValidate}>Validate Flow</button>
          <button type="button" onClick={handleSimulate}>Simulate Flow</button>
          {statusMessage ? <span role="status">{statusMessage}</span> : null}
        </div>
      ) : null}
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
    </div>
  );
}
