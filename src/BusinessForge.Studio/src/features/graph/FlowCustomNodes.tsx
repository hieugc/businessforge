import { Handle, Position, type NodeProps } from '@xyflow/react';

export interface FlowCustomNodeData extends Record<string, unknown> {
  label: string;
  kind?: string;
  condition?: string;
  isReject?: boolean;
}

export function FlowStartNode({ data, selected }: NodeProps) {
  const d = data as FlowCustomNodeData;
  return (
    <div className={`bf-flow-cnode bf-flow-cnode--start ${selected ? 'is-selected' : ''}`}>
      <span>{d.label || 'Start'}</span>
      <Handle type="source" position={Position.Bottom} />
    </div>
  );
}

export function FlowIfNode({ data, selected }: NodeProps) {
  const d = data as FlowCustomNodeData;
  return (
    <div className={`bf-flow-cnode bf-flow-cnode--if ${selected ? 'is-selected' : ''}`}>
      <Handle type="target" position={Position.Top} />
      <div className="bf-flow-cnode__diamond" aria-hidden="true" />
      <div className="bf-flow-cnode__if-label">
        <strong>If</strong>
        {d.condition && <span>{d.condition}</span>}
      </div>
      <Handle type="source" id="true" position={Position.Left} className="bf-flow-handle--true" />
      <span className="bf-flow-port-tag bf-flow-port-tag--true">TRUE</span>
      <Handle type="source" id="false" position={Position.Right} className="bf-flow-handle--false" />
      <span className="bf-flow-port-tag bf-flow-port-tag--false">FALSE</span>
    </div>
  );
}

export function FlowEndNode({ data, selected }: NodeProps) {
  const d = data as FlowCustomNodeData;
  const label = d.label || 'End';
  const isReject = d.isReject ?? /reject|fail|error|deny|cancel/i.test(label);
  return (
    <div
      className={`bf-flow-cnode ${isReject ? 'bf-flow-cnode--end-reject' : 'bf-flow-cnode--end-success'} ${selected ? 'is-selected' : ''}`}
    >
      <Handle type="target" position={Position.Top} />
      <span>{label}</span>
    </div>
  );
}

export function FlowLoopNode({ data, selected }: NodeProps) {
  const d = data as FlowCustomNodeData;
  return (
    <div
      className={`bf-flow-cnode bf-flow-cnode--loop ${selected ? 'is-selected' : ''}`}
      title="Preview only — loop blocks are visual placeholders and not executed in Simulate"
    >
      <Handle type="target" position={Position.Top} />
      <div className="bf-flow-cnode__loop-head">
        <strong>{d.label || d.kind || 'Loop'}</strong>
        <span className="bf-flow-cnode__preview-pill">Preview only</span>
      </div>
      <Handle type="source" position={Position.Bottom} />
    </div>
  );
}

export const flowCustomNodeTypes = {
  flowStart: FlowStartNode,
  flowIf: FlowIfNode,
  flowEnd: FlowEndNode,
  flowLoop: FlowLoopNode,
};
