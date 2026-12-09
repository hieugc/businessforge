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
import type {PinnedSourceLocation} from './impact-analysis';

export interface GraphViewsProps {
  readonly graph: BusinessGraph | null;
  readonly sourceLocations?: Readonly<Record<string, PinnedSourceLocation>>;
  readonly readSourceBlob?: (location: PinnedSourceLocation, signal: AbortSignal) => Promise<string | null>;
}

export function GraphViews({graph, sourceLocations, readSourceBlob}: GraphViewsProps) {
  const [view, setView] = useState<'business' | 'erd' | 'sequence'>('business');
  const [selectedId, setSelectedId] = useState<string | undefined>(undefined);
  const [zoom, setZoom] = useState<number>(1);
  const [visual, setVisual] = useState<VisualGraph | null>(null);
  const [layoutError, setLayoutError] = useState<string>('');
  const optionRefs = useRef<Record<string, HTMLButtonElement | null>>({});

  const activeSelectedId = useMemo(() => {
    if (!graph) return undefined;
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
    if (!graph || view === 'sequence') {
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
        <div className="revision-meta">
          <span>{'Declared (-->>) / Static (-->>) / Runtime (->>)'}</span>
          <button type="button" className="button-secondary" onClick={() => setZoom((z) => Math.max(0.5, Number((z - 0.1).toFixed(1))))}>
            Zoom -
          </button>
          <button type="button" className="button-secondary" onClick={() => setZoom(1)}>
            Fit ({Math.round(zoom * 100)}%)
          </button>
          <button type="button" className="button-secondary" onClick={() => setZoom((z) => Math.min(2, Number((z + 0.1).toFixed(1))))}>
            Zoom +
          </button>
        </div>
      </div>

      {graph.partial && (
        <p role="status" className="muted">
          Partial graph: missing {graph.missingInputs.join(', ') || 'optional producer inputs'}.
        </p>
      )}
      {layoutError && <p role="alert" className="error">{layoutError}</p>}

      <div className="designer-grid">
        <div className="panel designer-panel">
          {view === 'sequence' ? (
            sequence?.mermaidText ? (
              <pre aria-label="Mermaid sequence projection">{sequence.mermaidText}</pre>
            ) : (
              <p className="muted">Select a Feature node to view its escaped sequence projection.</p>
            )
          ) : (
            <>
              <div style={{overflowX: 'auto', background: '#f5f7fb', border: '1px solid #dfe5ee', borderRadius: '8px', padding: '12px'}}>
                <svg
                  role="img"
                  aria-label={`${view.toUpperCase()} graph canvas`}
                  width={Math.max(520, (visual?.nodes.reduce((m, n) => Math.max(m, n.x + n.width), 0) ?? 480) + 40)}
                  height={Math.max(240, (visual?.nodes.reduce((m, n) => Math.max(m, n.y + n.height), 0) ?? 200) + 40)}
                  style={{transform: `scale(${zoom})`, transformOrigin: 'top left'}}
                >
                  {(visual?.edges ?? []).map((edge) => {
                    const src = visual?.nodes.find((n) => n.id === edge.source);
                    const dst = visual?.nodes.find((n) => n.id === edge.target);
                    if (!src || !dst) return null;
                    const x1 = src.x + src.width;
                    const y1 = src.y + src.height / 2;
                    const x2 = dst.x;
                    const y2 = dst.y + dst.height / 2;
                    return (
                      <g key={edge.id}>
                        <line x1={x1} y1={y1} x2={x2} y2={y2} stroke="#9daac0" strokeWidth={1.5} />
                        {edge.cardinality && (
                          <text x={(x1 + x2) / 2} y={(y1 + y2) / 2 - 4} fontSize={11} fill="#3157a7">
                            {edge.cardinality}
                          </text>
                        )}
                      </g>
                    );
                  })}
                  {(visual?.nodes ?? []).map((node) => {
                    const selected = node.id === activeSelectedId;
                    return (
                      <g key={node.id} style={{cursor: 'pointer'}} onClick={() => setSelectedId(node.id)}>
                        <rect
                          x={node.x}
                          y={node.y}
                          width={node.width}
                          height={node.height}
                          rx={8}
                          fill="#ffffff"
                          stroke={selected ? '#3157a7' : '#dfe5ee'}
                          strokeWidth={selected ? 2.5 : 1}
                        />
                        <text x={node.x + 12} y={node.y + 36} fontSize={13} fill="#162239">
                          {node.label}
                        </text>
                      </g>
                    );
                  })}
                </svg>
              </div>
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
              </div>
            </>
          )}
        </div>

        <ImpactPanel
          graph={graph}
          selectedNodeId={activeSelectedId}
          sourceLocations={sourceLocations}
          readSourceBlob={readSourceBlob}
          onFocusNode={(id) => setSelectedId(id)}
        />
      </div>
    </section>
  );
}
