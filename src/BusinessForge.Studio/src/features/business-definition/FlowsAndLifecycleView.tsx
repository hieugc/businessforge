import { useId, useState } from 'react';
import { Tabs } from '../../shared/ui/Tabs';
import type { FlowDraftState } from '../graph/flow-canvas';
import type { BusinessGraph } from '../graph/graph-views';
import { GraphViews } from '../graph/GraphViews';
import { SequenceDesignerView } from '../graph/SequenceDesignerView';
import { LifecycleDesignerView } from './LifecycleDesignerView';

export type FlowsSubTab = 'graph' | 'lifecycle' | 'impact';

export interface FlowsAndLifecycleViewProps {
  activeTab: FlowsSubTab;
  model: Record<string, unknown> | null;
  graph: BusinessGraph | null;
  flowDraft: FlowDraftState | null;
  flowRevisionBlocked: boolean;
  initialGraphView: 'business' | 'erd' | 'sequence' | 'flow';
  navigationRevision: number;
  canEdit: boolean;
  busy: boolean;
  flowAccess?: { projectId: string; bearer: string };
  onSelectTab: (tab: FlowsSubTab) => void;
  onApplyDraft: (nextJson: string) => void;
  onApplyFlow: (next: FlowDraftState) => boolean;
  onPreviewFlow: (next: FlowDraftState) => void;
}

export function FlowsAndLifecycleView({
  activeTab, model, graph, flowDraft, flowRevisionBlocked, initialGraphView, navigationRevision,
  canEdit, busy, flowAccess, onSelectTab, onApplyDraft, onApplyFlow, onPreviewFlow,
}: FlowsAndLifecycleViewProps) {
  const id = useId();
  const [showBusinessGraph, setShowBusinessGraph] = useState(initialGraphView === 'business');

  return (
    <div className="bf-canvas-board-wrap">
      <div className="bf-canvas-board">
        <div className="bf-canvas-subnav">
          <Tabs
            label="Flows & Lifecycle"
            idBase={id + '-flows-tabs'}
            activeId={activeTab}
            items={[
              { id: 'graph', label: 'Execution Flow' },
              { id: 'lifecycle', label: 'Entity Lifecycle' },
              { id: 'impact', label: 'Impact & Sequence' },
            ]}
            onChange={onSelectTab}
          />
        </div>

        {activeTab === 'graph' && (
          <GraphViews
            graph={graph}
            flowDraft={flowDraft}
            initialGraphView="flow"
            allowedViews={['flow']}
            hideToolbar
            navigationRevision={navigationRevision}
            flowRevisionBlocked={flowRevisionBlocked}
            onApplyFlow={onApplyFlow}
            onPreviewFlow={onPreviewFlow}
            flowAccess={flowAccess}
          />
        )}

        {activeTab === 'lifecycle' && (
          <LifecycleDesignerView model={model} canEdit={canEdit} busy={busy} onApplyDraft={onApplyDraft} />
        )}

        {activeTab === 'impact' && (
          showBusinessGraph ? (
            <GraphViews
              graph={graph}
              initialGraphView="business"
              allowedViews={['business', 'sequence']}
              navigationRevision={navigationRevision}
            />
          ) : (
            <SequenceDesignerView
              model={model}
              canEdit={canEdit}
              busy={busy}
              onApplyDraft={onApplyDraft}
              onOpenBusinessGraph={() => setShowBusinessGraph(true)}
            />
          )
        )}
      </div>
    </div>
  );
}
