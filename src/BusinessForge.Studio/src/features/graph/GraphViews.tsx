import {useEffect, useId, useMemo, useRef, useState, type KeyboardEvent} from 'react';
import {
  reconcileSelection,
  renderSequence,
  toFlowGraph,
  type BusinessGraph,
  type GraphViewState,
  type VisualGraph,
} from './graph-views';
import {ImpactPanel} from './ImpactPanel';
import {SequenceDiagramSvg} from './SequenceDiagramSvg';
import '@xyflow/react/dist/style.css';
import {Background, Controls, ReactFlow} from '@xyflow/react';
import {FlowCanvas} from './FlowCanvas';
import {createEmptyFlowDraft, toReactFlowNodesAndEdges, type FlowDraftState} from './flow-canvas';
import type {PinnedSourceLocation} from './impact-analysis';
import {Button} from '../../shared/ui/Button';
import {FormField} from '../../shared/ui/FormField';
import './graph-views.css';

export interface GraphViewsProps {
  readonly graph: BusinessGraph | null;
  readonly flowAccess?: {projectId:string;bearer:string};
  readonly flowDraft?: FlowDraftState | null;
  readonly flowRevisionBlocked?: boolean;
  readonly initialGraphView?: 'business' | 'erd' | 'sequence' | 'flow';
  readonly allowedViews?: readonly ('business' | 'erd' | 'sequence' | 'flow')[];
  readonly hideToolbar?: boolean;
  readonly navigationRevision?: number;
  readonly onApplyFlow?: (draft:FlowDraftState)=>boolean;
  readonly onPreviewFlow?: (draft:FlowDraftState)=>void;
  readonly sourceLocations?: Readonly<Record<string, PinnedSourceLocation>>;
  readonly readSourceBlob?: (location: PinnedSourceLocation, signal: AbortSignal) => Promise<string | null>;
}

export function GraphViews({graph, flowAccess, flowDraft, flowRevisionBlocked, initialGraphView, allowedViews, hideToolbar = false, navigationRevision, onApplyFlow, onPreviewFlow, sourceLocations, readSourceBlob}: GraphViewsProps) {
  const visibleViews = useMemo(
    () => allowedViews ?? (['business', 'erd', 'sequence', 'flow'] as const),
    [allowedViews],
  );
  const fallbackView = visibleViews[0] ?? 'erd';
  const [view, setView] = useState<'business' | 'erd' | 'sequence' | 'flow'>(
    initialGraphView && visibleViews.includes(initialGraphView) ? initialGraphView : fallbackView,
  );
  useEffect(() => {
    if (initialGraphView && visibleViews.includes(initialGraphView)) setView(initialGraphView);
  }, [initialGraphView, navigationRevision, visibleViews]);
  const [localFlowDraft, setLocalFlowDraft] = useState<FlowDraftState>(() => createEmptyFlowDraft());
  const activeFlowDraft = flowDraft ?? localFlowDraft;
  function handleFlowDraftChange(nextOrUpdater: FlowDraftState | ((prev: FlowDraftState) => FlowDraftState)) {
    const next = typeof nextOrUpdater === 'function' ? nextOrUpdater(activeFlowDraft) : nextOrUpdater;
    setLocalFlowDraft(next);
    onPreviewFlow?.(next);
    onApplyFlow?.(next);
  }
  const [selectedId, setSelectedId] = useState<string | undefined>(undefined);
  const zoom=1;
  const [visual, setVisual] = useState<VisualGraph | null>(null);
  const [layoutError, setLayoutError] = useState<string>('');
  const [entityQuery, setEntityQuery] = useState('');
  const queryId = useId();
  const optionRefs = useRef<Record<string, HTMLElement | null>>({});
  const isErd = view === 'erd';
  const query = isErd ? entityQuery.trim().toLowerCase() : '';
  const visibleNodes = (visual?.nodes ?? []).filter(node => node.label.toLowerCase().includes(query));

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
    const nodes = visibleNodes;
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

  const nodeList = <div className="field-list" role="listbox" aria-label="Accessible graph nodes"
    tabIndex={0} onKeyDown={handleListKeyDown}>
    {visibleNodes.map(node => <div
      key={node.id}
      ref={element => { optionRefs.current[node.id] = element; }}
      role="option"
      tabIndex={-1}
      data-node-id={node.id}
      aria-selected={node.id === activeSelectedId}
      className={node.id === activeSelectedId ? 'tab active cursor-pointer' : 'tab cursor-pointer'}
      onClick={() => setSelectedId(node.id)}
      onKeyDown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); setSelectedId(node.id); } }}
    >{node.label}</div>)}
  </div>;
  const inspector = <>
    {graph.partial&&<p>Thiếu dữ liệu: {graph.missingInputs.join(', ')}.</p>}
    <ImpactPanel
      graph={graph}
      selectedNodeId={activeSelectedId}
      sourceLocations={sourceLocations}
      readSourceBlob={readSourceBlob}
      onFocusNode={setSelectedId}
    />
  </>;

  return (
    <section className="workbench" aria-label="Business-to-Code graph explorer">
      {!hideToolbar && (
        <div className="workbench-toolbar">
          <div className="tabs" role="tablist" aria-label="Graph view mode">
            {visibleViews.includes('business') && (
              <Button unstyled className={view === 'business' ? 'tab active' : 'tab'} label="Business graph" onActivate={() => setView('business')} />
            )}
            {visibleViews.includes('erd') && (
              <Button unstyled className={view === 'erd' ? 'tab active' : 'tab'} label="ERD" onActivate={() => setView('erd')} />
            )}
            {visibleViews.includes('sequence') && (
              <Button unstyled className={view === 'sequence' ? 'tab active' : 'tab'} label="Sequence" onActivate={() => setView('sequence')} />
            )}
          </div>
          {visibleViews.includes('flow') && (
            <Button unstyled className={view==='flow'?'tab active':'tab'} label="Flow" onActivate={()=>setView('flow')} />
          )}
        </div>
      )}

      {layoutError && <p role="alert" className="error">{layoutError}</p>}

      <div className={isErd ? 'bf-erd-layout' : undefined}>
        {isErd && <section className="panel designer-panel bf-erd-palette" aria-label="Entity palette">
          <h2>Entities</h2>
          <FormField id={queryId} label="Find entities" type="search" value={entityQuery} onValueChange={setEntityQuery} />
          {nodeList}
          {query && visibleNodes.length === 0 && <p role="status">No matching entities.</p>}
        </section>}
        <div className="panel designer-panel">
          {view === 'sequence' ? (
            sequence?.mermaidText ? (
              <SequenceDiagramSvg mermaidText={sequence.mermaidText} />
            ) : (
              <p className="muted">Select a Feature node to view its escaped sequence projection.</p>
            )
          ) : (
            <>
              {view==='flow' ? (
                !flowDraft && flowRevisionBlocked ? (
                  <p>Flow đã lưu cần được xem hoặc chỉnh sửa trong Business Definition JSON.</p>
                ) : flowAccess && onApplyFlow ? (
                  <FlowCanvas
                    visual={null}
                    selectedId={activeSelectedId}
                    onSelectNode={setSelectedId}
                    projectId={flowAccess.projectId}
                    bearer={flowAccess.bearer}
                    draft={activeFlowDraft}
                    onDraftChange={handleFlowDraftChange}
                  />
                ) : !flowDraft ? (
                  <p>Chưa có Flow trong bản nháp Project.</p>
                ) : (
                  <div className="bf-graph-preview">
                    <ReactFlow key={view} {...toReactFlowNodesAndEdges(null,activeSelectedId,flowDraft)}
                      nodesDraggable={false} nodesConnectable={false} deleteKeyCode={null} fitView onNodeClick={(_,node)=>setSelectedId(node.id)}>
                      <Background /><Controls showInteractive={false} />
                    </ReactFlow>
                  </div>
                )
              ) : (
                <div className="bf-graph-preview">
                  <ReactFlow key={view} {...toReactFlowNodesAndEdges(visual,activeSelectedId,undefined)}
                    nodesDraggable={false} nodesConnectable={false} deleteKeyCode={null} fitView onNodeClick={(_,node)=>setSelectedId(node.id)}>
                    <Background /><Controls showInteractive={false} />
                  </ReactFlow>
                </div>
              )}
              {view==='business'&&<details><summary>Danh sách khối</summary>{nodeList}</details>}
            </>
          )}
        </div>

        {isErd ? <div className="bf-erd-inspector">{inspector}</div> :
          view!=='flow'&&<details><summary>Chi tiết kỹ thuật</summary>{inspector}</details>}
      </div>
    </section>
  );
}
