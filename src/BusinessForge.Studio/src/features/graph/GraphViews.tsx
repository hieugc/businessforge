import {useEffect, useMemo, useRef, useState, type KeyboardEvent} from 'react';
import {
  reconcileSelection,
  renderSequence,
  toFlowGraph,
  type BusinessGraph,
  type GraphViewState,
  type VisualGraph,
} from './graph-views';
import {ImpactPanel} from './ImpactPanel';
import '@xyflow/react/dist/style.css';
import {Background, Controls, ReactFlow} from '@xyflow/react';
import {FlowEditorDialog} from './FlowEditorDialog';
import {toReactFlowNodesAndEdges, type FlowDraftState} from './flow-canvas';
import type {PinnedSourceLocation} from './impact-analysis';

export interface GraphViewsProps {
  readonly graph: BusinessGraph | null;
  readonly flowAccess?: {projectId:string;bearer:string};
  readonly flowDraft?: FlowDraftState | null;
  readonly onApplyFlow?: (draft:FlowDraftState)=>void;
  readonly sourceLocations?: Readonly<Record<string, PinnedSourceLocation>>;
  readonly readSourceBlob?: (location: PinnedSourceLocation, signal: AbortSignal) => Promise<string | null>;
}

export function GraphViews({graph, flowAccess, flowDraft, onApplyFlow, sourceLocations, readSourceBlob}: GraphViewsProps) {
  const [view, setView] = useState<'business' | 'erd' | 'sequence' | 'flow'>('erd');
  const [editing,setEditing]=useState(false);
  const [selectedId, setSelectedId] = useState<string | undefined>(undefined);
  const zoom=1;
  const [visual, setVisual] = useState<VisualGraph | null>(null);
  const [layoutError, setLayoutError] = useState<string>('');
  const optionRefs = useRef<Record<string, HTMLButtonElement | null>>({});

  const activeSelectedId = useMemo(() => {
    if (!graph) return undefined;
    if (view==='flow') return undefined;
    return reconcileSelection({view, revision: graph.revision, selectedId, zoom, filters: []}, graph);
  }, [graph, view, selectedId, zoom]);

  const featureNodes = useMemo(
    () => (graph ? graph.nodes.filter((n) => n.kind === 'Feature') : []),
    [graph],
  );
  const activeFeatureId =
    graph?.nodes.find((n) => n.id === activeSelectedId && n.kind === 'Feature')?.stableId ??
    featureNodes[0]?.stableId ??
    featureNodes[0]?.id ??
    '';

  const sequence = useMemo(
    () => (graph && view === 'sequence' && activeFeatureId ? renderSequence(activeFeatureId, graph) : null),
    [graph, view, activeFeatureId],
  );

  useEffect(() => {
    if (!graph || view === 'sequence' || view === 'flow') {
      setVisual(null);
      return;
    }
    const controller = new AbortController();
    const state: GraphViewState = {view, revision: graph.revision, selectedId: activeSelectedId, zoom, filters: []};
    setLayoutError('');
    void toFlowGraph(graph, state, controller.signal)
      .then((projected) => {
        if (!controller.signal.aborted) setVisual(projected);
      })
      .catch((reason: unknown) => {
        if (!controller.signal.aborted) setLayoutError(reason instanceof Error ? reason.message : 'Layout failed.');
      });
    return () => controller.abort();
  }, [graph, view, activeSelectedId, zoom]);

  function handleListKeyDown(event: KeyboardEvent<HTMLDivElement>) {
    const nodes = visual?.nodes ?? [];
    if (nodes.length === 0) return;
    let nextIndex = -1;
    const currentIndex = nodes.findIndex((n) => n.id === activeSelectedId);
    if (event.key === 'ArrowDown') {
      nextIndex = currentIndex < 0 ? 0 : Math.min(nodes.length - 1, currentIndex + 1);
    } else if (event.key === 'ArrowUp') {
      nextIndex = currentIndex < 0 ? nodes.length - 1 : Math.max(0, currentIndex - 1);
    } else if (event.key === 'Home') {
      nextIndex = 0;
    } else if (event.key === 'End') {
      nextIndex = nodes.length - 1;
    } else {
      return;
    }
    event.preventDefault();
    const target = nodes[nextIndex];
    if (!target) return;
    setSelectedId(target.id);
    optionRefs.current[target.id]?.focus();
  }

  if (!graph) {
    return (
      <section className="panel designer-panel">
        <p className="muted">No Business-to-Code graph loaded for this revision yet.</p>
      </section>
    );
  }

  return (
    <section className="workbench" aria-label="Business-to-Code graph explorer">
      <div className="workbench-toolbar">
        <div className="tabs" role="tablist" aria-label="Graph view mode">
          <button type="button" className={view === 'business' ? 'tab active' : 'tab'} onClick={() => setView('business')}>
            Business graph
          </button>
          <button type="button" className={view === 'erd' ? 'tab active' : 'tab'} onClick={() => setView('erd')}>
            ERD
          </button>
          <button type="button" className={view === 'sequence' ? 'tab active' : 'tab'} onClick={() => setView('sequence')}>
            Sequence
          </button>
        </div>
        <button type="button" className={view==='flow'?'tab active':'tab'} onClick={()=>setView('flow')}>Flow</button>
      </div>

      {layoutError && <p role="alert" className="error">{layoutError}</p>}

      <div>
        <div className="panel designer-panel">
          {view === 'sequence' ? (
            sequence?.mermaidText ? (
              <pre aria-label="Mermaid sequence projection">{sequence.mermaidText}</pre>
            ) : (
              <p className="muted">Select a Feature node to view its escaped sequence projection.</p>
            )
          ) : (
            <>
              {view==='flow'&&!flowDraft?<p>Chưa có Flow trong phiên chỉnh sửa này.</p>:<div className="bf-graph-preview">
                <ReactFlow key={view} {...toReactFlowNodesAndEdges(view==='flow'?null:visual,activeSelectedId,view==='flow'?flowDraft??undefined:undefined)}
                  nodesDraggable={false} nodesConnectable={false} deleteKeyCode={null} fitView onNodeClick={(_,node)=>setSelectedId(node.id)}>
                  <Background /><Controls showInteractive={false} />
                </ReactFlow>
              </div>}
              {view==='flow'&&flowAccess&&onApplyFlow&&<button type="button" onClick={()=>setEditing(true)}>Chỉnh sửa Flow</button>}
              {view!=='flow'&&<details><summary>Danh sách khối</summary>
              <div
                className="field-list"
                role="listbox"
                aria-label="Accessible graph nodes"
                tabIndex={0}
                onKeyDown={handleListKeyDown}
              >
                {(visual?.nodes ?? []).map((node) => (
                  <button
                    key={node.id}
                    ref={(el) => {
                      optionRefs.current[node.id] = el;
                    }}
                    type="button"
                    role="option"
                    aria-selected={node.id === activeSelectedId}
                    className={node.id === activeSelectedId ? 'tab active' : 'tab'}
                    onClick={() => setSelectedId(node.id)}
                  >
                    {node.label} ({node.id})
                  </button>
                ))}
              </div></details>}
            </>
          )}
        </div>

        {view!=='flow'&&<details><summary>Chi tiết kỹ thuật</summary>
        {graph.partial&&<p>Thiếu dữ liệu: {graph.missingInputs.join(', ')}.</p>}
        <ImpactPanel
          graph={graph}
          selectedNodeId={activeSelectedId}
          sourceLocations={sourceLocations}
          readSourceBlob={readSourceBlob}
          onFocusNode={(id) => setSelectedId(id)}
        /></details>}
      </div>
      {editing&&flowAccess&&onApplyFlow&&<FlowEditorDialog {...flowAccess} initialDraft={flowDraft??null} onApply={onApplyFlow} onClose={()=>setEditing(false)} />}
    </section>
  );
}
