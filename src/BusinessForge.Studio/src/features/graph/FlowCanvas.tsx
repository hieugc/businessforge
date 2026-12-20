import '@xyflow/react/dist/style.css';
import './flow-editor.css';
import { useEffect, useEffectEvent, useId, useMemo, useRef, useState, type Dispatch, type DragEvent, type SetStateAction } from 'react';
import { Background, Controls, getViewportForBounds, MiniMap, ReactFlow, useNodesStore, useReactFlow, useViewportStore, type ReactFlowInstance } from '@xyflow/react';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { Tabs } from '../../shared/ui/Tabs';
import { useToast } from '../../shared/ui/ToastProvider';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import { flowCustomNodeTypes } from './FlowCustomNodes';
import { FlowBottomDrawer } from './FlowBottomDrawer';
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
  undoFlowSemantic,
  updateFlowNodeCondition,
} from './flow-canvas';
import { simulateFlowViaApi, validateFlowViaApi, type FlowSimulationResponse } from './flow-api';
import { FLOW_MERMAID_SAMPLES, flowDraftToMermaid, parseMermaidToFlowDraft } from './flow-mermaid';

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
  const { showToast } = useToast();
  const isVi = locale === 'vi';
  const [statusMessage, setStatusMessage] = useState<string | null>(null);
  useEffect(() => {
    if (statusMessage) showToast({ kind: 'info', message: statusMessage });
  }, [statusMessage, showToast]);
  const [simulation, setSimulation] = useState<{ draft: FlowDraftState; result: FlowSimulationResponse } | null>(null);
  const [validationResult, setValidationResult] = useState<{ valid: boolean; diagnostics: Array<{ nodeId?: string; message: string }> } | null>(null);
  const [bottomTab, setBottomTab] = useState<'validate' | 'trace'>('trace');
  const [sampleFlag, setSampleFlag] = useState<'true' | 'false'>('true');
  const pendingRequest = useRef<AbortController | null>(null);
  const trace = simulation?.draft === draft ? simulation?.result : undefined;
  useEffect(() => () => pendingRequest.current?.abort(), []);
  const [connectBranch, setConnectBranch] = useState<'default' | 'true' | 'false'>('default');
  const [sourceId,setSourceId]=useState('');
  const [targetId,setTargetId]=useState('');
  const [localSelectedId, setLocalSelectedId] = useState<string | undefined>(selectedId);
  const [leftOpen, setLeftOpen] = useState(true);
  const [rightOpen, setRightOpen] = useState(true);
  const [leftTab, setLeftTab] = useState<'shapes' | 'mermaid'>('shapes');
  const [mermaidCode, setMermaidCode] = useState(() => flowDraftToMermaid(activeDraft));
  const [mermaidError, setMermaidError] = useState<string | null>(null);
  const [mermaidEditing, setMermaidEditing] = useState(false);
  const [flowApi, setFlowApi] = useState<ReactFlowInstance | null>(null);
  const effectiveSelectedId = localSelectedId ?? selectedId;

  useEffect(() => {
    if (!mermaidEditing) {
      setMermaidCode(flowDraftToMermaid(activeDraft));
      setMermaidError(null);
    }
  }, [activeDraft, mermaidEditing]);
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
          setValidationResult(result);
          setBottomTab('validate');
          setStatusMessage(result.valid ? (isVi ? 'Flow hợp lệ.' : 'Flow is valid.') : result.diagnostics.map(item => item.message).join(' '));
        }
      } else {
        const result = await simulateFlowViaApi(projectId, draft, { flag: sampleFlag === 'true' }, bearer, controller.signal);
        if (!controller.signal.aborted) {
          setSimulation({ draft, result });
          setBottomTab('trace');
        }
      }
    } catch (error) {
      if (!controller.signal.aborted) setStatusMessage(String(error));
    }
  }

  function handleAddNode(kind: FlowNodeKind, pos?: { x: number; y: number }) {
    let next = addFlowNode(activeDraft, kind);
    const created = next.nodes[next.nodes.length - 1];
    if (created && pos) {
      next = {
        ...next,
        nodes: next.nodes.map((n) =>
          n.id === created.id ? { ...n, x: Math.round(pos.x), y: Math.round(pos.y) } : n
        ),
      };
    }
    if (
      created &&
      effectiveSelectedId &&
      activeDraft.nodes.some((n) => n.id === effectiveSelectedId && n.kind !== 'End')
    ) {
      next = connectFlowNodes(
        next,
        effectiveSelectedId,
        created.id,
        connectBranch === 'default' ? undefined : connectBranch
      );
    }
    changeDraft(next);
    if (created) {
      setLocalSelectedId(created.id);
      onSelectNode(created.id);
    }
  }

  function handleDrop(event: DragEvent<HTMLDivElement>) {
    event.preventDefault();
    const kind = event.dataTransfer.getData('application/bf-flow-kind') as FlowNodeKind;
    if (!kind) return;
    const pos = flowApi ? flowApi.screenToFlowPosition({ x: event.clientX, y: event.clientY }) : undefined;
    handleAddNode(kind, pos);
  }

  function handleMermaidChange(code: string) {
    setMermaidEditing(true);
    setMermaidCode(code);
    const parsed = parseMermaidToFlowDraft(code, activeDraft);
    if (parsed.ok) {
      setMermaidError(null);
      changeDraft(parsed.draft);
    } else {
      setMermaidError(parsed.error);
    }
  }

  return (
    <div className="bf-flow-editor">
      <div
        className="bf-flow-workspace"
        data-left-open={leftOpen ? 'true' : 'false'}
        data-right-open={rightOpen && Boolean(selectedDraftNode || trace) ? 'true' : 'false'}
      >
        {leftOpen && (
          <aside className="bf-flow-palette" aria-label={isVi ? 'Thư viện khối' : 'Node palette'} data-tour="flow-palette">
            <Tabs
              idBase={`${fieldsId}-left`}
              label={isVi ? 'Chế độ soạn thảo Flow' : 'Flow authoring mode'}
              activeId={leftTab}
              items={[
                { id: 'shapes', label: isVi ? 'Hình khối' : 'Shapes' },
                { id: 'mermaid', label: 'Mermaid' },
              ]}
              onChange={setLeftTab}
            />
            {leftTab === 'shapes' ? (
              <>
                <div className="bf-flow-palette__nodes">
                  {paletteKinds.map(kind => {
                    const isPreviewOnly = kind === 'While' || kind === 'DoWhile';
                    return (
                      <div
                        key={kind}
                        role="group"
                        aria-label={kind}
                        className="bf-flow-shape-item"
                        title={isPreviewOnly ? (isVi ? 'Chỉ xem trước — chưa thực thi khi Simulate' : 'Preview only — not executed in Simulate') : undefined}
                        draggable
                        onDragStart={event => event.dataTransfer.setData('application/bf-flow-kind', kind)}
                      >
                        <span className="bf-flow-shape-item__label">
                          {kind}
                          {isPreviewOnly && <Badge tone="neutral">Preview only</Badge>}
                        </span>
                        <Button variant="secondary" size="sm" label="+" onActivate={() => handleAddNode(kind)} />
                      </div>
                    );
                  })}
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
              </>
            ) : (
              <div className="bf-flow-mermaid">
                <div className="bf-flow-mermaid__samples">
                  {FLOW_MERMAID_SAMPLES.map(sample => (
                    <Button
                      key={sample.id}
                      variant="quiet"
                      size="sm"
                      label={sample.label}
                      onActivate={() => {
                        setMermaidEditing(false);
                        handleMermaidChange(sample.code);
                        setMermaidEditing(false);
                      }}
                    />
                  ))}
                </div>
                <textarea
                  className="bf-flow-mermaid__textarea"
                  aria-label="Mermaid flowchart"
                  value={mermaidCode}
                  onChange={event => handleMermaidChange(event.target.value)}
                  onBlur={() => setMermaidEditing(false)}
                  spellCheck={false}
                />
                {mermaidError && <StatusMessage kind="error" message={mermaidError} />}
              </div>
            )}
          </aside>
        )}
        <div
          role="application"
          aria-label={isVi ? 'Canvas Flow tương tác' : 'Interactive Flow Canvas'}
          className="bf-flow-canvas"
          onDragOver={event => event.preventDefault()}
          onDrop={handleDrop}
        >
          <div className="bf-flow-floating-bar" role="toolbar" aria-label={isVi ? 'Thanh công cụ Flow' : 'Flow toolbar'}>
            <Button variant="quiet" size="sm" label={leftOpen ? (isVi ? 'Ẩn Shapes' : 'Hide Shapes') : 'Shapes'} onActivate={() => setLeftOpen(open => !open)} />
            <Button variant="quiet" size="sm" label={rightOpen ? (isVi ? 'Ẩn Inspector' : 'Hide Inspector') : 'Inspector'} onActivate={() => setRightOpen(open => !open)} />
            <Button variant="quiet" size="sm" disabled={activeDraft.semanticHistory.length === 0} label={isVi ? 'Hoàn tác' : 'Undo'} onActivate={() => changeDraft(undoFlowSemantic)} />
          </div>
          <ReactFlow
            nodes={nodes}
            edges={edges}
            nodeTypes={flowCustomNodeTypes}
            className={resolvedTheme}
            minZoom={minCanvasZoom}
            onInit={setFlowApi}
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
        {rightOpen && selectedDraftNode && (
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
      <FlowBottomDrawer
        idBase={fieldsId}
        isVi={isVi}
        bottomTab={bottomTab}
        sampleFlag={sampleFlag}
        canRun={Boolean(projectId && bearer)}
        validationResult={validationResult}
        trace={trace}
        onTabChange={setBottomTab}
        onSampleFlagChange={setSampleFlag}
        onRun={(action) => void runFlow(action)}
      />
    </div>
  );
}
