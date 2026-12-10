import '@xyflow/react/dist/style.css';
import { useEffect, useState, type Dispatch, type SetStateAction } from 'react';
import { Background, Controls, MiniMap, ReactFlow } from '@xyflow/react';
import type { VisualGraph } from './graph-views';
import {
  addFlowNode,
  connectFlowNodes,
  createEmptyFlowDraft,
  FLOW_OPERATORS,
  type FlowConditionSpec,
  type FlowDraftState,
  type FlowNodeKind,
  type FlowOperator,
  moveFlowNode,
  toReactFlowNodesAndEdges,
  undoFlowLayout,
  undoFlowSemantic,
  updateFlowNodeCondition,
} from './flow-canvas';
import { simulateFlowViaApi, validateFlowViaApi } from './flow-api';

export interface FlowCanvasProps {
  visual: VisualGraph | null;
  selectedId?: string;
  onSelectNode: (nodeId: string) => void;
  projectId?: string;
  bearer?: string;
  draft?: FlowDraftState;
  onDraftChange?: Dispatch<SetStateAction<FlowDraftState>>;
  onUpdateCondition?: (nodeId: string, spec: FlowConditionSpec) => void;
}

export function FlowCanvas({
  visual,
  selectedId,
  onSelectNode,
  projectId,
  bearer,
  draft,
  onUpdateCondition,
  onDraftChange,
}: FlowCanvasProps) {
  const [localDraft, setLocalDraft] = useState<FlowDraftState>(() => createEmptyFlowDraft());
  const activeDraft = draft ?? localDraft;
  const changeDraft = onDraftChange ?? setLocalDraft;
  const [statusMessage, setStatusMessage] = useState<string | null>(null);
  const [connectBranch, setConnectBranch] = useState<'default' | 'true' | 'false'>('default');
  const [sourceId,setSourceId]=useState('');
  const [targetId,setTargetId]=useState('');
  const [localSelectedId, setLocalSelectedId] = useState<string | undefined>(selectedId);
  const effectiveSelectedId = localSelectedId ?? selectedId;
  const { nodes, edges } = toReactFlowNodesAndEdges(visual, effectiveSelectedId, activeDraft);
  const selectedDraftNode = activeDraft.nodes.find(
    (n) => n.id === effectiveSelectedId && (n.kind === 'If' || n.kind === 'While' || n.kind === 'DoWhile')
  );
  const [leftOperand, setLeftOperand] = useState(selectedDraftNode?.conditionSpec?.leftOperand ?? '');
  const [operator, setOperator] = useState<FlowOperator>(selectedDraftNode?.conditionSpec?.operator ?? '>');
  const [rightOperand, setRightOperand] = useState(selectedDraftNode?.conditionSpec?.rightOperand ?? '');

  useEffect(() => {
    setLeftOperand(selectedDraftNode?.conditionSpec?.leftOperand ?? '');
    setOperator(selectedDraftNode?.conditionSpec?.operator ?? '>');
    setRightOperand(selectedDraftNode?.conditionSpec?.rightOperand ?? '');
  }, [selectedDraftNode]);

  function connect(source: string,target: string,handle?: string|null) {
    const node=activeDraft.nodes.find(item=>item.id===source);
    if(!node||node.kind==='End'||source===target||!activeDraft.nodes.some(item=>item.id===target&&item.kind!=='Start')) {
      setStatusMessage('Không thể nối cổng này.');
      return;
    }
    const branch=handle==='true'||handle==='false'?handle:connectBranch==='default'?undefined:connectBranch;
    if(node.kind==='If'&&!branch) {setStatusMessage('Chọn nhánh Đúng hoặc Sai trước khi nối If.');return;}
    changeDraft(previous=>connectFlowNodes(previous,source,target,branch));
  }

  async function handleValidate() {
    if (!projectId || !bearer || !draft) return;
    try {
      const res = await validateFlowViaApi(projectId, draft, bearer);
      setStatusMessage(res.valid ? 'Flow hợp lệ.' : `Lỗi: ${res.diagnostics.map((d) => d.message).join('; ')}`);
    } catch (error) { setStatusMessage(String(error)); }
  }

  async function handleSimulate() {
    if (!projectId || !bearer || !draft) return;
    try {
      const res = await simulateFlowViaApi(projectId, draft, {}, bearer);
      setStatusMessage(`${res.status}: ${res.trace.join(' -> ')}`);
    } catch (error) { setStatusMessage(String(error)); }
  }

  function handleAddNode(kind: FlowNodeKind) {
    const next = addFlowNode(activeDraft, kind);
    changeDraft(next);
    const created = next.nodes[next.nodes.length - 1];
    if (created) {
      setLocalSelectedId(created.id);
      onSelectNode(created.id);
    }
  }

  return (
    <div style={{ display: 'grid', gap: '10px' }}>
      <div className="bf-flow-toolbar" data-tour="flow-palette">
        <div className="bf-flow-toolbar__group">
          <button type="button" className="bf-button bf-button--secondary bf-button--sm" onClick={() => handleAddNode('If')}>+ If</button>
          <button type="button" className="bf-button bf-button--secondary bf-button--sm" onClick={() => handleAddNode('While')}>+ While</button>
          <button type="button" className="bf-button bf-button--secondary bf-button--sm" onClick={() => handleAddNode('DoWhile')}>+ DoWhile</button>
          <button type="button" className="bf-button bf-button--secondary bf-button--sm" onClick={() => handleAddNode('End')}>+ End</button>
          <label style={{ display: 'inline-flex', alignItems: 'center', gap: '6px', fontSize: '12px', color: 'var(--bf-color-text-muted)' }}>
            Nhánh nối
            <select className="bf-flow-select" value={connectBranch} onChange={(e) => setConnectBranch(e.target.value as 'default' | 'true' | 'false')}>
              <option value="default">Mặc định</option>
              <option value="true">Đúng (true)</option>
              <option value="false">Sai (false)</option>
            </select>
          </label>
        </div>
        <div className="bf-flow-toolbar__group">
          <button type="button" className="bf-button bf-button--ghost bf-button--sm" onClick={() => changeDraft((prev) => undoFlowLayout(prev))}>Hoàn tác bố cục</button>
          <button type="button" className="bf-button bf-button--ghost bf-button--sm" onClick={() => changeDraft((prev) => undoFlowSemantic(prev))}>Hoàn tác luồng</button>
          {projectId && bearer ? (
            <>
              <button type="button" className="bf-button bf-button--secondary bf-button--sm" onClick={handleValidate}>Validate Flow</button>
              <button type="button" className="bf-button bf-button--primary bf-button--sm" onClick={handleSimulate}>Simulate Flow</button>
            </>
          ) : null}
        </div>
      </div>
      <details data-tour="flow-connect"><summary>Nối khối bằng bàn phím</summary>
        <label>Khối nguồn<select value={sourceId} onChange={event=>setSourceId(event.target.value)}><option value="">Chọn khối</option>
          {activeDraft.nodes.filter(node=>node.kind!=='End').map(node=><option key={node.id} value={node.id}>{node.label}</option>)}
        </select></label>
        <label>Khối đích<select value={targetId} onChange={event=>setTargetId(event.target.value)}><option value="">Chọn khối</option>
          {activeDraft.nodes.filter(node=>node.kind!=='Start'&&node.id!==sourceId).map(node=><option key={node.id} value={node.id}>{node.label}</option>)}
        </select></label>
        <button type="button" disabled={!sourceId||!targetId} onClick={()=>connect(sourceId,targetId)}>Nối khối</button>
      </details>
      {statusMessage ? <span role="status" className="bf-status bf-status--info">{statusMessage}</span> : null}
      <div style={{ display: 'grid', gridTemplateColumns: selectedDraftNode ? 'repeat(auto-fit, minmax(min(100%, 290px), 1fr))' : '1fr', gap: '12px' }}>
        <div style={{ width: '100%', height: 'var(--bf-flow-canvas-height, 380px)', border: '1px solid var(--bf-color-border)', borderRadius: 'var(--bf-radius-md)', overflow: 'hidden', background: 'var(--bf-color-surface)' }}>
          <ReactFlow
            nodes={nodes}
            edges={edges}
            fitView
            onNodeClick={(_, node) => {
              setLocalSelectedId(node.id);
              onSelectNode(node.id);
            }}
            onConnect={conn=>{if(conn.source&&conn.target)connect(conn.source,conn.target,conn.sourceHandle);}}
            onNodeDragStop={(_, node) => {
              changeDraft((prev) => moveFlowNode(prev, node.id, node.position.x, node.position.y));
            }}
          >
            <Background />
            <Controls />
            <MiniMap />
          </ReactFlow>
        </div>
        {selectedDraftNode ? (
          <aside aria-label="Condition inspector" data-tour="flow-condition" className="bf-flow-inspector">
            <strong style={{ fontSize: '14px' }}>Điều kiện ({selectedDraftNode.kind})</strong>
            <label>
              Toán hạng trái
              <input className="bf-flow-input" type="text" value={leftOperand} onChange={(e) => setLeftOperand(e.target.value)} placeholder="VD: TongTien" />
            </label>
            <label>
              Toán tử
              <select className="bf-flow-select" value={operator} onChange={(e) => setOperator(e.target.value as FlowOperator)}>
                {FLOW_OPERATORS.map((op) => (
                  <option key={op} value={op}>{op}</option>
                ))}
              </select>
            </label>
            {operator !== 'is null' && operator !== 'is not null' ? (
              <label>
                Toán hạng phải
                <input className="bf-flow-input" type="text" value={rightOperand} onChange={(e) => setRightOperand(e.target.value)} placeholder="VD: 10000000" />
              </label>
            ) : null}
            <button
              type="button"
              className="bf-button bf-button--primary bf-button--sm"
              onClick={() => {
                const spec = { leftOperand, operator, rightOperand };
                changeDraft((prev) => updateFlowNodeCondition(prev, selectedDraftNode.id, spec));
                onUpdateCondition?.(selectedDraftNode.id, spec);
                setStatusMessage(`Đã áp dụng: ${leftOperand} ${operator} ${rightOperand}`.trim());
              }}
            >
              Áp dụng điều kiện
            </button>
          </aside>
        ) : null}
      </div>
    </div>
  );
}
