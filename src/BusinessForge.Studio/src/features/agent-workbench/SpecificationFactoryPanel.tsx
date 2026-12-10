import { useState } from 'react';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { Panel } from '../../shared/ui/Panel';
import { Tabs } from '../../shared/ui/Tabs';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import {
  agentWorkbenchApi,
  type SpecificationTaskItem,
} from '../../shared/api/agent-platform-api';

type SpecSubView =
  | 'inbox'
  | 'analysis'
  | 'research'
  | 'arena'
  | 'candidates'
  | 'review'
  | 'prototype'
  | 'editor'
  | 'validation'
  | 'approval'
  | 'plan';

const SPEC_VIEWS: { id: SpecSubView; label: string }[] = [
  { id: 'inbox', label: '1. Inbox' },
  { id: 'analysis', label: '2. Analysis' },
  { id: 'research', label: '3. Research' },
  { id: 'arena', label: '4. Arena' },
  { id: 'candidates', label: '5. Candidates' },
  { id: 'review', label: '6. Review' },
  { id: 'prototype', label: '7. Prototype' },
  { id: 'editor', label: '8. Spec Editor' },
  { id: 'validation', label: '9. Validation' },
  { id: 'approval', label: '10. Approval & History' },
  { id: 'plan', label: '11. Execution Plan' },
];

export interface SpecificationFactoryPanelProps {
  token: string;
  projectId: string;
  specs: SpecificationTaskItem[];
  canEdit: boolean;
  isAdmin: boolean;
  onRefresh: () => Promise<void>;
  onHandoffToImpl: (specId: string) => void;
}

export function SpecificationFactoryPanel({
  token,
  projectId,
  specs,
  canEdit,
  isAdmin,
  onRefresh,
  onHandoffToImpl,
}: SpecificationFactoryPanelProps) {
  const [subView, setSubView] = useState<SpecSubView>('inbox');
  const [selectedId, setSelectedId] = useState<string>(specs[0]?.id ?? '');
  const [title, setTitle] = useState('');
  const [requirement, setRequirement] = useState('');
  const [modelId, setModelId] = useState('gemini-hydrogen-medium');
  const [skillsText, setSkillsText] = useState('businessforge-spec, businessforge-dotnet-architecture');
  const [agentId, setAgentId] = useState('spec-architect-1');
  const [researchNotes, setResearchNotes] = useState('');
  const [specContent, setSpecContent] = useState('');
  const [reviewNotes, setReviewNotes] = useState('');
  const [busy, setBusy] = useState(false);
  const [statusMsg, setStatusMsg] = useState<{ kind: 'success' | 'error'; text: string } | null>(null);

  const selected = specs.find(s => s.id === selectedId) ?? specs[0] ?? null;

  async function handleCreate(e: React.FormEvent) {
    e.preventDefault();
    if (!title.trim()) return;
    setBusy(true);
    setStatusMsg(null);
    try {
      const created = await agentWorkbenchApi.createSpec(token, {
        projectId: projectId || 'default-project',
        title: title.trim(),
        requirementSummary: requirement.trim(),
        modelId: modelId.trim() || undefined,
        skills: skillsText.split(',').map(s => s.trim()).filter(Boolean),
      });
      setTitle('');
      setRequirement('');
      setSelectedId(created.id);
      await onRefresh();
      setStatusMsg({ kind: 'success', text: `Created specification task "${created.title}".` });
    } catch (err) {
      setStatusMsg({ kind: 'error', text: err instanceof Error ? err.message : 'Failed to create specification task.' });
    } finally {
      setBusy(false);
    }
  }

  async function runTransition(action: string, extra: Record<string, unknown> = {}) {
    if (!selected) return;
    setBusy(true);
    setStatusMsg(null);
    try {
      const updated = await agentWorkbenchApi.transitionSpec(token, selected.id, {
        action,
        agentId: agentId.trim() || undefined,
        modelId: modelId.trim() || undefined,
        skills: skillsText.split(',').map(s => s.trim()).filter(Boolean),
        ...extra,
      });
      await onRefresh();
      setStatusMsg({ kind: 'success', text: `Transition "${action}" -> ${updated.status} (v${updated.version}).` });
      if (action === 'handoff') onHandoffToImpl(updated.id);
    } catch (err) {
      setStatusMsg({ kind: 'error', text: err instanceof Error ? err.message : `Failed action ${action}.` });
    } finally {
      setBusy(false);
    }
  }

  return (
    <div style={{ display: 'grid', gap: '16px' }}>
      {statusMsg && <StatusMessage kind={statusMsg.kind} message={statusMsg.text} />}
      <Tabs idBase="spec-factory-views" label="Specification Factory Stages" activeId={subView} items={SPEC_VIEWS} onChange={setSubView} />

      <div style={{ display: 'grid', gridTemplateColumns: 'minmax(260px, 1fr) minmax(360px, 2fr)', gap: '16px' }}>
        <Panel heading="Specification Tasks" variant="surface">
          <div style={{ display: 'grid', gap: '8px' }}>
            {specs.length === 0 ? (
              <p className="bf-muted">No specification tasks yet. Create one in Requirement Inbox.</p>
            ) : (
              specs.map(item => (
                <button
                  key={item.id}
                  type="button"
                  onClick={() => {
                    setSelectedId(item.id);
                    setResearchNotes(item.researchNotes || '');
                    setSpecContent(item.specContent || '');
                  }}
                  style={{
                    textAlign: 'left',
                    padding: '10px',
                    borderRadius: '8px',
                    border: item.id === selected?.id ? '2px solid var(--bf-accent, #2563eb)' : '1px solid var(--bf-border, #d1d5db)',
                    background: 'transparent',
                    cursor: 'pointer',
                  }}
                >
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '8px' }}>
                    <strong>{item.title}</strong>
                    <Badge tone={item.status === 'Approved' || item.status === 'HandedOff' ? 'success' : item.status === 'Rejected' ? 'danger' : 'neutral'}>
                      {item.status}
                    </Badge>
                  </div>
                  <div style={{ fontSize: '12px', opacity: 0.75, marginTop: '4px' }}>
                    v{item.version} · {item.modelId || 'unassigned'} · val: {item.validationStatus}
                  </div>
                </button>
              ))
            )}
          </div>
        </Panel>

        <Panel heading={SPEC_VIEWS.find(v => v.id === subView)?.label ?? 'Stage'} variant="surface">
          {subView === 'inbox' && (
            <form onSubmit={handleCreate} style={{ display: 'grid', gap: '10px' }}>
              <label>
                <span>Task Title</span>
                <input value={title} onChange={e => setTitle(e.target.value)} placeholder="e.g. Customer CSV Export" required style={{ width: '100%' }} />
              </label>
              <label>
                <span>Requirement Summary</span>
                <textarea rows={3} value={requirement} onChange={e => setRequirement(e.target.value)} placeholder="Describe business goal and acceptance constraints..." style={{ width: '100%' }} />
              </label>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '8px' }}>
                <label>
                  <span>Model</span>
                  <input value={modelId} onChange={e => setModelId(e.target.value)} style={{ width: '100%' }} />
                </label>
                <label>
                  <span>Skills (comma-separated)</span>
                  <input value={skillsText} onChange={e => setSkillsText(e.target.value)} style={{ width: '100%' }} />
                </label>
              </div>
              <Button type="submit" variant="primary" disabled={!canEdit || busy} label="Create Specification Task" />
            </form>
          )}

          {subView !== 'inbox' && !selected && <p className="bf-muted">Select or create a specification task first.</p>}

          {selected && subView !== 'inbox' && (
            <div style={{ display: 'grid', gap: '12px' }}>
              <div style={{ display: 'flex', gap: '8px', flexWrap: 'wrap', alignItems: 'center' }}>
                <Badge tone="neutral">{selected.status}</Badge>
                <span>Version v{selected.version}</span>
                <span>Validation: <strong>{selected.validationStatus}</strong></span>
                <span>Agent: <strong>{selected.assignedAgentId || 'none'}</strong></span>
              </div>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '8px' }}>
                <label>
                  <span>Assign Agent</span>
                  <input value={agentId} onChange={e => setAgentId(e.target.value)} style={{ width: '100%' }} />
                </label>
                <label>
                  <span>Model</span>
                  <input value={modelId} onChange={e => setModelId(e.target.value)} style={{ width: '100%' }} />
                </label>
              </div>

              {(subView === 'analysis' || subView === 'research') && (
                <label>
                  <span>Research & Requirement Analysis Notes</span>
                  <textarea rows={4} value={researchNotes} onChange={e => setResearchNotes(e.target.value)} style={{ width: '100%' }} />
                </label>
              )}

              {(subView === 'editor' || subView === 'validation' || subView === 'arena' || subView === 'candidates' || subView === 'prototype' || subView === 'plan') && (
                <label>
                  <span>Specification / Candidates / Plan Content</span>
                  <textarea rows={5} value={specContent} onChange={e => setSpecContent(e.target.value)} placeholder="# Specification\n## Acceptance Criteria" style={{ width: '100%' }} />
                </label>
              )}

              {(subView === 'review' || subView === 'approval') && (
                <label>
                  <span>Review / Approval Notes</span>
                  <textarea rows={3} value={reviewNotes} onChange={e => setReviewNotes(e.target.value)} placeholder="Independent reviewer decision notes..." style={{ width: '100%' }} />
                </label>
              )}

              <div style={{ display: 'flex', gap: '8px', flexWrap: 'wrap' }}>
                <Button variant="secondary" disabled={!canEdit || busy} label="Analyze" onActivate={() => runTransition('analyze', { researchNotes })} />
                <Button variant="secondary" disabled={!canEdit || busy} label="Start Research" onActivate={() => runTransition('research', { researchNotes })} />
                <Button variant="secondary" disabled={!canEdit || busy} label="Architecture Arena" onActivate={() => runTransition('arena', { architectureCandidatesJson: JSON.stringify([{ id: 'arch-a', summary: specContent || '5-layer .NET + React' }]) })} />
                <Button variant="secondary" disabled={!canEdit || busy} label="Prototype" onActivate={() => runTransition('prototype', { prototypeSummaryJson: JSON.stringify({ verified: true }) })} />
                <Button variant="secondary" disabled={!canEdit || busy} label="Cross-Model Review" onActivate={() => runTransition('review', { reviewNotes })} />
                <Button variant="secondary" disabled={!canEdit || busy} label="Validate" onActivate={() => runTransition('validate', { specContent: specContent || selected.specContent || '# Validated Spec' })} />
                <Button variant="secondary" disabled={!canEdit || busy} label="New Version" onActivate={() => runTransition('version', { specContent })} />
                <Button variant="primary" disabled={!isAdmin || busy} label="Approve" onActivate={() => runTransition('approve', { reviewNotes: reviewNotes || 'Approved' })} />
                <Button variant="secondary" disabled={!isAdmin || busy} label="Reject" onActivate={() => runTransition('reject', { reviewNotes: reviewNotes || 'Rejected' })} />
                <Button variant="primary" disabled={!canEdit || busy || selected.status !== 'Approved'} label="Hand Off to Implementation" onActivate={() => runTransition('handoff')} />
              </div>
            </div>
          )}
        </Panel>
      </div>
    </div>
  );
}
