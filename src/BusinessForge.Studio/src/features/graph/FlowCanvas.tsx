import '@xyflow/react/dist/style.css';
import { useEffect, useEffectEvent, useId, useMemo, useRef, useState, type Dispatch, type SetStateAction } from 'react';
import { Background, Controls, getViewportForBounds, MiniMap, ReactFlow, useNodesStore, useReactFlow, useViewportStore } from '@xyflow/react';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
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
import { simulateFlowViaApi, validateFlowViaApi, type FlowSimulationResponse } from './flow-api';

const paletteKinds = ['If', 'While', 'DoWhile', 'End'] as const;
const minCanvasZoom = 0.25;

function FitFlowViewport({ nodeCount }: { nodeCount: number }) {
  const measured = useNodesStore(state => state.nodeLookup.size > 0 &&
    Array.from(state.nodeLookup.values()).every(node => !!node.measured.width && !!node.measured.height));
  const { getNodesBounds, getNodes, setViewport, viewportInitialized } = useReactFlow();
  const width = useViewportStore(state => state.width);
  const height = useViewportStore(state => state.height);
  const fitMeasuredNodes = useEffectEvent(() => {
    const bounds = getNodesBounds(getNodes());
    if (bounds.width && bounds.height) {
      void setViewport(getViewportForBounds(bounds, width, height, minCanvasZoom, 1, '12px'));
    }
  });

  useEffect(() => {
    if (!measured || !viewportInitialized || !width || !height) return;
    // The native modal and the condition inspector can change the measured canvas size.
    const frame = requestAnimationFrame(() => fitMeasuredNodes());
    return () => cancelAnimationFrame(frame);
  }, [height, measured, nodeCount, viewportInitialized, width]);
  return null;
}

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
  const fieldsId = useId();
  const { locale, resolvedTheme } = usePreferences();
  const isVi = locale === 'vi';
  const [statusMessage, setStatusMessage] = useState<string | null>(null);
  const [simulation, setSimulation] = useState<{ draft: FlowDraftState; result: FlowSimulationResponse } | null>(null);
  const pendingRequest = useRef<AbortController | null>(null);
  const trace = simulation?.draft === draft ? simulation?.result : undefined;
  useEffect(() => () => pendingRequest.current?.abort(), []);
  const [connectBranch, setConnectBranch] = useState<'default' | 'true' | 'false'>('default');
  const [sourceId,setSourceId]=useState('');
  const [targetId,setTargetId]=useState('');
  const [localSelectedId, setLocalSelectedId] = useState<string | undefined>(selectedId);
  const effectiveSelectedId = localSelectedId ?? selectedId;
  const { nodes, edges } = useMemo(() => toReactFlowNodesAndEdges(visual, effectiveSelectedId, activeDraft),
    [visual, effectiveSelectedId, activeDraft]);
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

  async function runFlow(action: 'validate' | 'simulate') {
    if (!projectId || !bearer || !draft) return;
    pendingRequest.current?.abort();
    const controller = new AbortController();
    pendingRequest.current = controller;
    setStatusMessage(null);
    setSimulation(null);
    try {
      if (action === 'validate') {
        const result = await validateFlowViaApi(projectId, draft, bearer, controller.signal);
        if (!controller.signal.aborted) {
          setStatusMessage(result.valid ? (isVi ? 'Flow hợp lệ.' : 'Flow is valid.') : result.diagnostics.map(item => item.message).join(' '));
        }
      } else {
        const result = await simulateFlowViaApi(projectId, draft, {}, bearer, controller.signal);
        if (!controller.signal.aborted) setSimulation({ draft, result });
      }
    } catch (error) {
      if (!controller.signal.aborted) setStatusMessage(String(error));
    }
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
    <div className="bf-flow-editor">
      <div className="bf-flow-toolbar">
        <div className="bf-flow-toolbar__group">
          <Button variant="quiet" size="sm" label={isVi ? 'Hoàn tác bố cục' : 'Undo layout'} onActivate={() => changeDraft(undoFlowLayout)} />
          <Button variant="quiet" size="sm" label={isVi ? 'Hoàn tác luồng' : 'Undo flow'} onActivate={() => changeDraft(undoFlowSemantic)} />
        </div>
        {projectId && bearer && <div className="bf-flow-toolbar__group">
          <Button variant="secondary" size="sm" label="Validate Flow" onActivate={() => void runFlow('validate')} />
          <Button size="sm" label="Simulate Flow" onActivate={() => void runFlow('simulate')} />
        </div>}
      </div>
      {statusMessage && <p role="status" className="bf-status bf-status--info">{statusMessage}</p>}
      <div className="bf-flow-workspace">
        <aside className="bf-flow-palette" aria-label={isVi ? 'Thư viện khối' : 'Node palette'} data-tour="flow-palette">
          <h3>{isVi ? 'Thư viện khối' : 'Node palette'}</h3>
          <div className="bf-flow-palette__nodes">
            {paletteKinds.map(kind =>
              <Button key={kind} variant="secondary" size="sm" label={'+ ' + kind} onActivate={() => handleAddNode(kind)} />)}
          </div>
          <label>
            {isVi ? 'Nhánh nối' : 'Connection branch'}
            <select className="bf-flow-select" value={connectBranch} onChange={event => setConnectBranch(event.target.value as typeof connectBranch)}>
              <option value="default">{isVi ? 'Mặc định' : 'Default'}</option>
              <option value="true">{isVi ? 'Đúng (true)' : 'True'}</option>
              <option value="false">{isVi ? 'Sai (false)' : 'False'}</option>
            </select>
          </label>
          <details data-tour="flow-connect">
            <summary>{isVi ? 'Nối khối bằng bàn phím' : 'Connect nodes with the keyboard'}</summary>
            <label>{isVi ? 'Khối nguồn' : 'Source node'}
              <select className="bf-flow-select" value={sourceId} onChange={event => setSourceId(event.target.value)}>
                <option value="">{isVi ? 'Chọn khối' : 'Choose a node'}</option>
                {activeDraft.nodes.filter(node => node.kind !== 'End').map(node => <option key={node.id} value={node.id}>{node.label}</option>)}
              </select>
            </label>
            <label>{isVi ? 'Khối đích' : 'Target node'}
              <select className="bf-flow-select" value={targetId} onChange={event => setTargetId(event.target.value)}>
                <option value="">{isVi ? 'Chọn khối' : 'Choose a node'}</option>
                {activeDraft.nodes.filter(node => node.kind !== 'Start' && node.id !== sourceId).map(node => <option key={node.id} value={node.id}>{node.label}</option>)}
              </select>
            </label>
            <Button variant="secondary" size="sm" disabled={!sourceId || !targetId}
              label={isVi ? 'Nối khối' : 'Connect nodes'} onActivate={() => connect(sourceId, targetId)} />
          </details>
        </aside>
        <div className="bf-flow-canvas">
          <ReactFlow
            nodes={nodes}
            edges={edges}
            className={resolvedTheme}
            minZoom={minCanvasZoom}
            onNodeClick={(_, node) => {
              setLocalSelectedId(node.id);
              onSelectNode(node.id);
            }}
            onConnect={connection => {
              if (connection.source && connection.target) connect(connection.source, connection.target, connection.sourceHandle);
            }}
            onNodeDragStop={(_, node) => {
              changeDraft(previous => moveFlowNode(previous, node.id, node.position.x, node.position.y));
            }}
          >
            <FitFlowViewport nodeCount={nodes.length} />
            <Background />
            <Controls />
            <MiniMap />
          </ReactFlow>
        </div>
        {selectedDraftNode && (
          <aside aria-label="Condition inspector" data-tour="flow-condition" className="bf-flow-inspector">
            <h3>{isVi ? 'Điều kiện' : 'Condition'} ({selectedDraftNode.kind})</h3>
            <FormField id={fieldsId + '-left'} label={isVi ? 'Toán hạng trái' : 'Left operand'} value={leftOperand} onValueChange={setLeftOperand} />
            <label>
              {isVi ? 'Toán tử' : 'Operator'}
              <select className="bf-flow-select" value={operator} onChange={event => setOperator(event.target.value as FlowOperator)}>
                {FLOW_OPERATORS.map(option => <option key={option} value={option}>{option}</option>)}
              </select>
            </label>
            {operator !== 'is null' && operator !== 'is not null' && (
              <FormField id={fieldsId + '-right'} label={isVi ? 'Toán hạng phải' : 'Right operand'} value={rightOperand} onValueChange={setRightOperand} />
            )}
            <Button size="sm" label={isVi ? 'Áp dụng điều kiện' : 'Apply condition'} onActivate={() => {
              const spec = { leftOperand, operator, rightOperand };
              changeDraft(previous => updateFlowNodeCondition(previous, selectedDraftNode.id, spec));
              onUpdateCondition?.(selectedDraftNode.id, spec);
              setStatusMessage((isVi ? 'Đã áp dụng: ' : 'Applied: ') + [leftOperand, operator, rightOperand].filter(Boolean).join(' '));
            }} />
          </aside>
        )}
      </div>
      <div aria-live="polite">
        {trace && <section className="bf-flow-trace" aria-label={isVi ? 'Kết quả mô phỏng' : 'Simulation results'}>
          <h3>{isVi ? 'Kết quả mô phỏng' : 'Simulation results'}</h3>
          <p><strong>{trace.status}</strong>{trace.branchTaken && (' · ' + (isVi ? 'Nhánh ' : 'Branch ') + trace.branchTaken)}</p>
          {trace.errorCode && <p><code>{trace.errorCode}</code></p>}
          <ol>{trace.trace.map((step, index) => typeof step === 'string'
            ? <li key={index} data-node-id={step}><code>{step}</code></li>
            : <li key={index}>{step.message}</li>)}</ol>
        </section>}
      </div>
    </div>
  );
}
