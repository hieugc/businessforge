import {useEffect, useMemo, useState} from 'react';
import type {BusinessGraph} from './graph-views';
import {
  computeReverseImpact,
  loadPinnedSourceSpan,
  type PinnedSourceLocation,
  type PinnedSourcePreview,
} from './impact-analysis';

export interface ImpactPanelProps {
  readonly graph: BusinessGraph | null;
  readonly selectedNodeId?: string;
  readonly sourceLocations?: Readonly<Record<string, PinnedSourceLocation>>;
  readonly onFocusNode?: (nodeId: string) => void;
  readonly readSourceBlob?: (location: PinnedSourceLocation, signal: AbortSignal) => Promise<string | null>;
}

export function ImpactPanel({
  graph,
  selectedNodeId,
  sourceLocations = {},
  onFocusNode,
  readSourceBlob,
}: ImpactPanelProps) {
  const [drawerTab, setDrawerTab] = useState<'impact' | 'source'>('impact');
  const [preview, setPreview] = useState<PinnedSourcePreview | null>(null);

  const impact = useMemo(
    () => (graph && selectedNodeId ? computeReverseImpact(graph, selectedNodeId) : null),
    [graph, selectedNodeId],
  );
  const activeLocation = selectedNodeId ? sourceLocations[selectedNodeId] : undefined;

  useEffect(() => {
    if (drawerTab !== 'source' || !activeLocation) {
      setPreview(null);
      return;
    }
    const controller = new AbortController();
    const reader = readSourceBlob ?? (async () => null);
    void loadPinnedSourceSpan(activeLocation, reader, controller.signal).then((result) => {
      if (!controller.signal.aborted) setPreview(result);
    });
    return () => controller.abort();
  }, [drawerTab, activeLocation, readSourceBlob]);

  return (
    <aside className="panel designer-panel" aria-label="Impact and pinned source inspector">
      <div className="workbench-heading">
        <div>
          <h3>Inspector</h3>
          <p className="muted">{selectedNodeId ?? 'Select a node to trace reverse impact and pinned source.'}</p>
        </div>
        {selectedNodeId && onFocusNode && (
          <button type="button" className="button-secondary" onClick={() => onFocusNode(selectedNodeId)}>
            Focus node
          </button>
        )}
      </div>

      <div className="tabs" role="tablist" aria-label="Inspector tabs">
        <button type="button" className={drawerTab === 'impact' ? 'tab active' : 'tab'} onClick={() => setDrawerTab('impact')}>
          Impact ({impact?.paths.length ?? 0})
        </button>
        <button type="button" className={drawerTab === 'source' ? 'tab active' : 'tab'} onClick={() => setDrawerTab('source')}>
          Source
        </button>
      </div>

      {drawerTab === 'impact' ? (
        !impact ? (
          <p className="muted">Select a node on the graph or keyboard list.</p>
        ) : impact.paths.length === 0 ? (
          <p className="muted">No upstream features depend on this node.</p>
        ) : (
          <ul className="field-list">
            {impact.paths.map((item, idx) => (
              <li key={`${item.featureId}-${idx}`} className="relationship-row">
                <strong>{item.featureId}</strong>
                <span>{item.nodeIds.join(' <- ')}</span>
                <small>Evidence: {item.evidence.join(', ')}</small>
              </li>
            ))}
            {impact.truncated && <li className="error">Impact traversal truncated at safety bound.</li>}
          </ul>
        )
      ) : !activeLocation ? (
        <p className="muted">No pinned SourceLocation attached to the selected node.</p>
      ) : preview?.status === 'ready' ? (
        <div>
          <p className="muted">
            {activeLocation.path}:{activeLocation.startLine}:{activeLocation.startColumn} @ {activeLocation.commitSha.slice(0, 8)}
          </p>
          <pre className="json-editor" aria-readonly="true">
            {preview.text}
          </pre>
        </div>
      ) : (
        <p role="status" className="error">
          {preview?.reason ?? 'Source span unavailable — reindex required.'}
        </p>
      )}
    </aside>
  );
}
