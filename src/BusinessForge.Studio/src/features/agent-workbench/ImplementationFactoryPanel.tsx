import { useState } from 'react';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { Panel } from '../../shared/ui/Panel';
import { Tabs } from '../../shared/ui/Tabs';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import {
  agentWorkbenchApi,
  type ImplementationTaskItem,
  type SpecificationTaskItem,
} from '../../shared/api/agent-platform-api';

type ImplSubView =
  | 'approved-specs'
  | 'plans'
  | 'dag'
  | 'board'
  | 'assignment'
  | 'worktree'
  | 'monitor'
  | 'build-test'
  | 'code-review'
  | 'evidence'
  | 'releases';

const IMPL_VIEWS: { id: ImplSubView; label: string }[] = [
  { id: 'approved-specs', label: '1. Approved Specs' },
  { id: 'plans', label: '2. Impl Plans' },
  { id: 'dag', label: '3. Dependency DAG' },
  { id: 'board', label: '4. Task Board' },
  { id: 'assignment', label: '5. Agent Assignment' },
  { id: 'worktree', label: '6. Worktrees' },
  { id: 'monitor', label: '7. Execution Monitor' },
  { id: 'build-test', label: '8. Build & Tests' },
  { id: 'code-review', label: '9. Code Review' },
  { id: 'evidence', label: '10. Evidence' },
  { id: 'releases', label: '11. Releases' },
];

export interface ImplementationFactoryPanelProps {
  token: string;
  specs: SpecificationTaskItem[];
  impls: ImplementationTaskItem[];
  canEdit: boolean;
  isAdmin: boolean;
  initialSpecId?: string;
  onRefresh: () => Promise<void>;
}

export function ImplementationFactoryPanel({
  token,
  specs,
  impls,
  canEdit,
  isAdmin,
  initialSpecId,
  onRefresh,
}: ImplementationFactoryPanelProps) {
  const approvedSpecs = specs.filter(s => s.status === 'Approved' || s.status === 'HandedOff');
  const [subView, setSubView] = useState<ImplSubView>('board');
  const [specTaskId, setSpecTaskId] = useState(initialSpecId || approvedSpecs[0]?.id || '');
  const [selectedImplId, setSelectedImplId] = useState(impls[0]?.id ?? '');
  const [title, setTitle] = useState('');
  const [agentId, setAgentId] = useState('coder-1');
  const [worktreePath, setWorktreePath] = useState('/tmp/wt-impl');
  const [reviewNotes, setReviewNotes] = useState('');
  const [busy, setBusy] = useState(false);
  const [msg, setMsg] = useState<{ kind: 'success' | 'error'; text: string } | null>(null);

  const selected = impls.find(t => t.id === selectedImplId) ?? impls[0] ?? null;

  async function handleCreateImpl(e: React.FormEvent) {
    e.preventDefault();
    const targetSpecId = specTaskId || approvedSpecs[0]?.id;
    if (!targetSpecId || !title.trim()) return;
    setBusy(true);
    setMsg(null);
    try {
      const created = await agentWorkbenchApi.createImpl(token, {
        specTaskId: targetSpecId,
        title: title.trim(),
        assignedAgentId: agentId.trim() || undefined,
        worktreePath: worktreePath.trim() || undefined,
      });
      setTitle('');
      setSelectedImplId(created.id);
      await onRefresh();
      setMsg({ kind: 'success', text: `Planned implementation task "${created.title}".` });
    } catch (err) {
      setMsg({ kind: 'error', text: err instanceof Error ? err.message : 'Failed to create implementation task.' });
    } finally {
      setBusy(false);
    }
  }

  async function runAction(action: string, extra: Record<string, unknown> = {}) {
    if (!selected) return;
    setBusy(true);
    setMsg(null);
    try {
      const updated = await agentWorkbenchApi.transitionImpl(token, selected.id, {
        action,
        assignedAgentId: agentId.trim() || undefined,
        worktreePath: worktreePath.trim() || undefined,
        ...extra,
      });
      await onRefresh();
      setMsg({ kind: 'success', text: `Task "${updated.title}" -> ${updated.status} (retries=${updated.retryCount}).` });
    } catch (err) {
      setMsg({ kind: 'error', text: err instanceof Error ? err.message : `Action "${action}" failed.` });
    } finally {
      setBusy(false);
    }
  }

  return (
    <div style={{ display: 'grid', gap: '16px' }}>
      {msg && <StatusMessage kind={msg.kind} message={msg.text} />}
      <Tabs idBase="impl-factory-views" label="Implementation Factory Views" activeId={subView} items={IMPL_VIEWS} onChange={setSubView} />

      <div style={{ display: 'grid', gridTemplateColumns: 'minmax(260px, 1fr) minmax(360px, 2fr)', gap: '16px' }}>
        <Panel heading="Plan & Task Queue" variant="surface">
          <form onSubmit={handleCreateImpl} style={{ display: 'grid', gap: '8px', marginBottom: '12px' }}>
            <label>
              <span>Approved Spec</span>
              <select value={specTaskId || approvedSpecs[0]?.id || ''} onChange={e => setSpecTaskId(e.target.value)} style={{ width: '100%' }}>
                {approvedSpecs.length === 0 ? (
                  <option value="">No Approved/HandedOff specs</option>
                ) : (
                  approvedSpecs.map(s => (
                    <option key={s.id} value={s.id}>{s.title} (v{s.version})</option>
                  ))
                )}
              </select>
            </label>
            <label>
              <span>Implementation Task</span>
              <input value={title} onChange={e => setTitle(e.target.value)} placeholder="e.g. Implement API + tests" required style={{ width: '100%' }} />
            </label>
            <Button type="submit" variant="primary" disabled={!canEdit || busy || approvedSpecs.length === 0} label="Generate Plan Task" />
          </form>

          <div style={{ display: 'grid', gap: '8px' }}>
            {impls.map(t => (
              <button
                key={t.id}
                type="button"
                onClick={() => setSelectedImplId(t.id)}
                style={{
                  textAlign: 'left',
                  padding: '8px',
                  borderRadius: '8px',
                  border: t.id === selected?.id ? '2px solid var(--bf-accent, #2563eb)' : '1px solid var(--bf-border, #d1d5db)',
                  background: 'transparent',
                  cursor: 'pointer',
                }}
              >
                <div style={{ display: 'flex', justifyContent: 'space-between', gap: '8px' }}>
                  <strong>{t.title}</strong>
                  <Badge tone={t.status === 'Accepted' || t.status === 'Released' ? 'success' : t.status === 'Failed' || t.status === 'Rejected' ? 'danger' : 'neutral'}>
                    {t.status}
                  </Badge>
                </div>
                <div style={{ fontSize: '12px', opacity: 0.75 }}>
                  Agent: {t.assignedAgentId || 'unassigned'} · Retries: {t.retryCount}
                </div>
              </button>
            ))}
          </div>
        </Panel>

        <Panel heading={IMPL_VIEWS.find(v => v.id === subView)?.label ?? 'Execution'} variant="surface">
          {subView === 'approved-specs' && (
            <div style={{ display: 'grid', gap: '8px' }}>
              {approvedSpecs.length === 0 ? <p className="bf-muted">Approve a specification first.</p> : approvedSpecs.map(s => (
                <div key={s.id} style={{ padding: '8px', border: '1px solid var(--bf-border, #d1d5db)', borderRadius: '6px' }}>
                  <strong>{s.title}</strong> — <Badge tone="success">{s.status}</Badge> (v{s.version})
                </div>
              ))}
            </div>
          )}

          {subView !== 'approved-specs' && !selected && <p className="bf-muted">Select or create an implementation task.</p>}

          {selected && subView !== 'approved-specs' && (
            <div style={{ display: 'grid', gap: '12px' }}>
              <div style={{ display: 'flex', gap: '10px', flexWrap: 'wrap', alignItems: 'center' }}>
                <Badge tone="neutral">{selected.status}</Badge>
                <span>Worktree: <code>{selected.worktreePath || 'none'}</code></span>
                <span>Retries: {selected.retryCount}</span>
              </div>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '8px' }}>
                <label>
                  <span>Assigned Agent</span>
                  <input value={agentId} onChange={e => setAgentId(e.target.value)} style={{ width: '100%' }} />
                </label>
                <label>
                  <span>Worktree Path</span>
                  <input value={worktreePath} onChange={e => setWorktreePath(e.target.value)} style={{ width: '100%' }} />
                </label>
              </div>
              <label>
                <span>Code Review / Evidence Notes</span>
                <textarea rows={3} value={reviewNotes} onChange={e => setReviewNotes(e.target.value)} style={{ width: '100%' }} />
              </label>
              <div style={{ fontSize: '12px', opacity: 0.85 }}>
                <div><strong>Changed Files:</strong> <code>{selected.changedFilesJson}</code></div>
                <div><strong>Tests:</strong> <code>{selected.testSummaryJson}</code></div>
                <div><strong>Evidence:</strong> <code>{selected.acceptanceEvidenceJson}</code></div>
              </div>
              <div style={{ display: 'flex', gap: '8px', flexWrap: 'wrap' }}>
                <Button variant="secondary" disabled={!canEdit || busy} label="Assign" onActivate={() => runAction('assign')} />
                <Button variant="primary" disabled={!canEdit || busy} label="Start" onActivate={() => runAction('start')} />
                <Button variant="secondary" disabled={!canEdit || busy} label="Pause" onActivate={() => runAction('pause')} />
                <Button variant="secondary" disabled={!canEdit || busy} label="Resume" onActivate={() => runAction('resume')} />
                <Button variant="secondary" disabled={!canEdit || busy} label="Retry" onActivate={() => runAction('retry')} />
                <Button variant="secondary" disabled={!canEdit || busy} label="Submit Review" onActivate={() => runAction('submit-review', { changedFilesJson: JSON.stringify(['Program.cs']), testSummaryJson: JSON.stringify({ passed: 1, failed: 0 }) })} />
                <Button variant="primary" disabled={!isAdmin || busy} label="Accept" onActivate={() => runAction('accept', { codeReviewNotes: reviewNotes || 'Accepted', acceptanceEvidenceJson: JSON.stringify({ verified: true }) })} />
                <Button variant="secondary" disabled={!isAdmin || busy} label="Reject" onActivate={() => runAction('reject', { codeReviewNotes: reviewNotes || 'Rejected' })} />
                <Button variant="primary" disabled={!isAdmin || busy || selected.status !== 'Accepted'} label="Release" onActivate={() => runAction('release')} />
              </div>
            </div>
          )}
        </Panel>
      </div>
    </div>
  );
}
