import './sequence-designer.css';
import { useEffect, useMemo, useState } from 'react';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import {
  buildSequenceForFeature,
  extractSequenceFeatures,
  sequenceToMermaid,
  type SequenceDiagramState,
  type SequenceMessage,
} from './sequence-designer';

export interface SequenceDesignerViewProps {
  model: Record<string, unknown> | null;
  canEdit: boolean;
  busy: boolean;
  onApplyDraft?: (nextJson: string) => void;
  onOpenBusinessGraph?: () => void;
}

export function SequenceDesignerView({
  model,
  canEdit,
  busy,
  onApplyDraft,
  onOpenBusinessGraph,
}: SequenceDesignerViewProps) {
  const { locale } = usePreferences();
  const isVi = locale === 'vi';
  const features = useMemo(() => extractSequenceFeatures(model), [model]);
  const [selectedFeatureId, setSelectedFeatureId] = useState(features[0].id);
  const activeFeature = features.find((f) => f.id === selectedFeatureId) ?? features[0];

  const [diagram, setDiagram] = useState<SequenceDiagramState>(() => buildSequenceForFeature(activeFeature));
  const [history, setHistory] = useState<SequenceDiagramState[]>([]);
  const [selectedMessageId, setSelectedMessageId] = useState(diagram.messages[1]?.id ?? diagram.messages[0]?.id ?? '');
  const [showMermaid, setShowMermaid] = useState(false);

  useEffect(() => {
    const next = buildSequenceForFeature(activeFeature);
    setDiagram(next);
    setHistory([]);
    setSelectedMessageId(next.messages[1]?.id ?? next.messages[0]?.id ?? '');
  }, [activeFeature]);

  const activeMsg = diagram.messages.find((m) => m.id === selectedMessageId) ?? diagram.messages[0];
  const [draftMsg, setDraftMsg] = useState<SequenceMessage | null>(activeMsg ?? null);

  useEffect(() => {
    setDraftMsg(activeMsg ?? null);
  }, [activeMsg]);

  function pushState(next: SequenceDiagramState) {
    setHistory((prev) => [...prev.slice(-9), diagram]);
    setDiagram(next);
  }

  function handleAddParticipant() {
    const index = diagram.participants.length + 1;
    pushState({
      ...diagram,
      participants: [
        ...diagram.participants,
        { id: `svc-${index}`, label: `Service ${index}`, role: 'API' },
      ],
    });
  }

  function handleAddMessage() {
    if (diagram.participants.length < 2) return;
    const id = `msg-${Date.now().toString(36).slice(-4)}`;
    const nextMsg: SequenceMessage = {
      id,
      fromId: diagram.participants[1].id,
      toId: diagram.participants[2]?.id ?? diagram.participants[0].id,
      type: 'Request',
      label: 'New step',
      operation: activeFeature.operation,
      method: activeFeature.method,
      path: activeFeature.path,
      response: '200 OK',
    };
    pushState({ ...diagram, messages: [...diagram.messages, nextMsg] });
    setSelectedMessageId(id);
  }

  function handleApplyMessage() {
    if (!draftMsg) return;
    const next: SequenceDiagramState = {
      ...diagram,
      messages: diagram.messages.map((m) => (m.id === draftMsg.id ? draftMsg : m)),
    };
    pushState(next);
    if (model && onApplyDraft) {
      const updated = { ...model, sequencePreview: next };
      onApplyDraft(JSON.stringify(updated, null, 2));
    }
  }

  const colCount = Math.max(1, diagram.participants.length);
  const participantIndex = new Map(diagram.participants.map((p, idx) => [p.id, idx]));

  return (
    <div className="bf-seq-root">
      <div className="bf-seq-toolbar">
        <div className="bf-seq-toolbar__group">
          <strong>Sequence designer</strong>
          <label className="bf-flow-sample-label">
            <span>Feature</span>
            <select
              className="bf-flow-select"
              value={activeFeature.id}
              onChange={(e) => setSelectedFeatureId(e.target.value)}
            >
              {features.map((f) => (
                <option key={f.id} value={f.id}>
                  {f.label}
                </option>
              ))}
            </select>
          </label>
          <Badge tone="info">Design draft</Badge>
        </div>
        <div className="bf-seq-toolbar__group">
          <Button size="sm" variant="secondary" label="+ Participant" disabled={!canEdit || busy} onActivate={handleAddParticipant} />
          <Button size="sm" variant="secondary" label="+ Message" disabled={!canEdit || busy} onActivate={handleAddMessage} />
          <Button
            size="sm"
            variant="quiet"
            label={isVi ? 'Hoàn tác' : 'Undo'}
            disabled={history.length === 0}
            onActivate={() => {
              const prev = history[history.length - 1];
              if (prev) {
                setDiagram(prev);
                setHistory((h) => h.slice(0, -1));
              }
            }}
          />
          <Button
            size="sm"
            variant={showMermaid ? 'primary' : 'secondary'}
            label="</> Mermaid"
            onActivate={() => setShowMermaid((v) => !v)}
          />
          {onOpenBusinessGraph && (
            <Button size="sm" variant="quiet" label="Business Graph" onActivate={onOpenBusinessGraph} />
          )}
        </div>
      </div>

      <div className="bf-seq-workspace">
        <aside className="bf-seq-rail" aria-label="Participants and messages">
          <div className="bf-seq-rail__head">
            <span>Participants</span>
            <Badge tone="neutral">{diagram.participants.length}</Badge>
          </div>
          <div className="bf-seq-list">
            {diagram.participants.map((p) => (
              <div key={p.id} className="bf-seq-item">
                <span>{p.label}</span>
                {p.role === 'Actor' && <Badge tone="neutral">Actor</Badge>}
              </div>
            ))}
          </div>

          <div className="bf-seq-rail__head">
            <span>Messages</span>
            <Badge tone="neutral">{diagram.messages.length}</Badge>
          </div>
          <div className="bf-seq-list">
            {diagram.messages.map((m) => (
              <Button
                key={m.id}
                size="sm"
                variant={m.id === activeMsg?.id ? 'primary' : 'quiet'}
                className="bf-seq-item-btn"
                label={m.label}
                onActivate={() => setSelectedMessageId(m.id)}
              />
            ))}
          </div>
        </aside>

        <section className="bf-seq-canvas" aria-label="Sequence diagram canvas">
          {showMermaid ? (
            <pre className="bf-seq-mermaid-pre">{sequenceToMermaid(diagram)}</pre>
          ) : (
            <>
              <div
                className="bf-seq-lifelines-head"
                style={{ gridTemplateColumns: `repeat(${colCount}, minmax(120px, 1fr))` }}
              >
                {diagram.participants.map((p) => (
                  <div key={p.id} className="bf-seq-actor-box">
                    {p.label}
                  </div>
                ))}
              </div>
              <div className="bf-seq-diagram-body">
                <div
                  className="bf-seq-lifeline-cols"
                  style={{ gridTemplateColumns: `repeat(${colCount}, minmax(120px, 1fr))` }}
                >
                  {diagram.participants.map((p) => (
                    <div key={p.id} className="bf-seq-lifeline-col">
                      <div className="bf-seq-lifeline-line" />
                    </div>
                  ))}
                </div>
                <div className="bf-seq-rows">
                  {diagram.messages.map((m) => {
                    const fromIdx = participantIndex.get(m.fromId) ?? 0;
                    const toIdx = participantIndex.get(m.toId) ?? 1;
                    const leftPct = ((Math.min(fromIdx, toIdx) + 0.5) / colCount) * 100;
                    const widthPct = (Math.abs(toIdx - fromIdx) / colCount) * 100;
                    return (
                      <div
                        key={m.id}
                        role="button"
                        tabIndex={0}
                        aria-label={m.label}
                        className={`bf-seq-arrow-row ${m.type === 'Return' ? 'is-return' : ''} ${m.id === activeMsg?.id ? 'is-selected' : ''}`}
                        onClick={() => setSelectedMessageId(m.id)}
                        onKeyDown={(e) => {
                          if (e.key === 'Enter' || e.key === ' ') {
                            e.preventDefault();
                            setSelectedMessageId(m.id);
                          }
                        }}
                      >
                        <div
                          className="bf-seq-arrow-track"
                          style={{ left: `${leftPct}%`, width: `${Math.max(widthPct, 8)}%` }}
                        >
                          <span className="bf-seq-arrow-pill">{m.label}</span>
                        </div>
                      </div>
                    );
                  })}
                </div>
              </div>
            </>
          )}
        </section>

        <aside className="bf-seq-inspector" aria-label="Message properties">
          <div className="bf-seq-rail__head">
            <span>Message properties</span>
          </div>
          {draftMsg && (
            <>
              <label className="bf-seq-field">
                <span>From</span>
                <select
                  className="bf-flow-select"
                  value={draftMsg.fromId}
                  onChange={(e) => setDraftMsg({ ...draftMsg, fromId: e.target.value })}
                >
                  {diagram.participants.map((p) => (
                    <option key={p.id} value={p.id}>{p.label}</option>
                  ))}
                </select>
              </label>
              <label className="bf-seq-field">
                <span>To</span>
                <select
                  className="bf-flow-select"
                  value={draftMsg.toId}
                  onChange={(e) => setDraftMsg({ ...draftMsg, toId: e.target.value })}
                >
                  {diagram.participants.map((p) => (
                    <option key={p.id} value={p.id}>{p.label}</option>
                  ))}
                </select>
              </label>
              <label className="bf-seq-field">
                <span>Type</span>
                <select
                  className="bf-flow-select"
                  value={draftMsg.type}
                  onChange={(e) => setDraftMsg({ ...draftMsg, type: e.target.value as 'Request' | 'Return' })}
                >
                  <option value="Request">Request</option>
                  <option value="Return">Return</option>
                </select>
              </label>
              <FormField
                id="seq-msg-op"
                label="Operation"
                value={draftMsg.operation}
                onValueChange={(v) => setDraftMsg({ ...draftMsg, operation: v })}
              />
              <FormField
                id="seq-msg-path"
                label="Path"
                value={draftMsg.path}
                onValueChange={(v) => setDraftMsg({ ...draftMsg, path: v, label: `${draftMsg.method} ${v}` })}
              />
              <label className="bf-seq-field">
                <span>Response</span>
                <select
                  className="bf-flow-select"
                  value={draftMsg.response}
                  onChange={(e) => setDraftMsg({ ...draftMsg, response: e.target.value })}
                >
                  <option value="200 OK">200 OK</option>
                  <option value="201 Created">201 Created</option>
                  <option value="400 Bad Request">400 Bad Request</option>
                  <option value="409 Conflict">409 Conflict</option>
                </select>
              </label>
              <Button
                size="sm"
                variant="primary"
                label="Apply"
                disabled={!canEdit || busy}
                onActivate={handleApplyMessage}
              />
            </>
          )}
        </aside>
      </div>
    </div>
  );
}
