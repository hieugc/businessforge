import { useState } from 'react';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { Panel } from '../../shared/ui/Panel';
import { Tabs } from '../../shared/ui/Tabs';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { ApiError } from '../../shared/api/api-error';
import {
  agentWorkbenchApi,
  type AgentRecordItem,
  type ImplementationTaskItem,
  type SpecificationTaskItem,
} from '../../shared/api/agent-platform-api';
import {
  hasLinkedEvidence,
  resolveImplementationViewState,
  resolveLinkedTaskContext,
} from './implementation-task-state';
import { TaskKanbanBoard } from './TaskKanbanBoard';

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
  agents?: AgentRecordItem[];
  loading?: boolean;
  loadError?: string | null;
  canEdit: boolean;
  isAdmin: boolean;
  initialSpecId?: string;
  onRefresh: () => Promise<void>;
}

function statusTone(status: string): 'success' | 'danger' | 'warning' | 'neutral' {
  if (status === 'Accepted' || status === 'Released') return 'success';
  if (status === 'Failed' || status === 'Rejected') return 'danger';
  if (status === 'Blocked' || status === 'Paused') return 'warning';
  return 'neutral';
}

export function ImplementationFactoryPanel({
  token,
  specs,
  impls,
  agents = [],
  loading = false,
  loadError = null,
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

  const targetSpec = approvedSpecs.find(spec => spec.id === (specTaskId || approvedSpecs[0]?.id));
  const approval = targetSpec && targetSpec.approvedSpecVersion === targetSpec.version &&
    targetSpec.approvedSpecSha256 && /^[a-f0-9]{64}$/.test(targetSpec.approvedSpecSha256)
    ? { expectedSpecVersion: targetSpec.version, expectedSpecSha256: targetSpec.approvedSpecSha256 }
    : null;
  const selected = impls.find(t => t.id === selectedImplId) ?? impls[0] ?? null;
  const viewState = resolveImplementationViewState({ loading, loadError, taskCount: impls.length });
  const linked = selected ? resolveLinkedTaskContext(selected, agents) : null;
  const evidencePresent = selected ? hasLinkedEvidence(selected) : false;

  async function handleCreateImpl(e: React.FormEvent) {
    e.preventDefault();
    if (!canEdit || busy || loading || loadError || !targetSpec || !approval || !title.trim()) return;
    setSpecTaskId(targetSpec.id);
    setBusy(true);
    setMsg(null);
    try {
      const created = await agentWorkbenchApi.createImpl(token, {
        specTaskId: targetSpec.id,
        ...approval,
        title: title.trim(),
        assignedAgentId: agentId.trim() || undefined,
        worktreePath: worktreePath.trim() || undefined,
      });
      setTitle('');
      setSelectedImplId(created.id);
      await onRefresh();
      setMsg({ kind: 'success', text: `Planned implementation task "${created.title}".` });
    } catch (err) {
      if (err instanceof ApiError && err.status === 409) {
        setMsg({ kind: 'error', text: 'Phê duyệt spec đã thay đổi. Kiểm tra bản duyệt hiện tại trước khi thử lại.' });
        await onRefresh();
      } else {
        setMsg({ kind: 'error', text: err instanceof Error ? err.message : 'Failed to create implementation task.' });
      }
    } finally {
      setBusy(false);
    }
  }

  async function runActionForTask(taskId: string, action: string, extra: Record<string, unknown> = {}) {
    setBusy(true);
    setMsg(null);
    try {
      const updated = await agentWorkbenchApi.transitionImpl(token, taskId, {
        action,
        ...extra,
      });
      setSelectedImplId(taskId);
      await onRefresh();
      setMsg({ kind: 'success', text: `Task "${updated.title}" -> ${updated.status} (retries=${updated.retryCount}).` });
    } catch (err) {
      setMsg({ kind: 'error', text: err instanceof Error ? err.message : `Action "${action}" failed.` });
    } finally {
      setBusy(false);
    }
  }

  async function runAction(action: string, extra: Record<string, unknown> = {}) {
    if (!selected) return;
    await runActionForTask(selected.id, action, extra);
  }

  return (
    <div style={{ display: 'grid', gap: '16px' }}>
      {msg && <StatusMessage kind={msg.kind} message={msg.text} />}
      <Tabs idBase="impl-factory-views" label="Implementation Factory Views" activeId={subView} items={IMPL_VIEWS} onChange={setSubView} />
      {subView === 'board' && viewState === 'ready' && (
        <TaskKanbanBoard
          tasks={impls}
          selectedId={selected?.id ?? ''}
          canEdit={canEdit}
          isAdmin={isAdmin}
          busy={busy}
          onSelect={setSelectedImplId}
          onAction={(taskId, action) => void runActionForTask(taskId, action)}
        />
      )}

      <div className="bf-impl-grid">
        <Panel heading="Danh sách Task triển khai" variant="surface">
          {canEdit && (
            <form onSubmit={handleCreateImpl} style={{ display: 'grid', gap: '8px', marginBottom: '12px' }}>
              <label>
                <span>Approved Spec</span>
                <select className="bf-impl-input" value={targetSpec?.id ?? ''} onChange={e => setSpecTaskId(e.target.value)}>
                  <option value="" disabled>{approvedSpecs.length === 0 ? 'Chưa có spec đã duyệt' : 'Chọn spec đã duyệt'}</option>
                  {approvedSpecs.map(s => <option key={s.id} value={s.id}>{s.title} (v{s.version})</option>)}
                </select>
              </label>
              <label>
                <span>Implementation Task</span>
                <input className="bf-impl-input" value={title} onChange={e => setTitle(e.target.value)} placeholder="e.g. Implement API + tests" required />
              </label>
              {targetSpec && !approval && <StatusMessage kind="status" message="Spec này cần được duyệt lại để khóa version và SHA-256." />}
              <Button type="submit" variant="primary" disabled={busy || loading || !!loadError || !approval} label="Generate Plan Task" />
            </form>
          )}

          {viewState === 'loading' && (
            <div role="status" className="bf-impl-state-card">
              <span>Đang tải danh sách task từ Control API...</span>
            </div>
          )}

          {viewState === 'error' && (
            <StatusMessage kind="error" message={`Không thể tải Implementation Tasks: ${loadError}`} />
          )}

          {viewState === 'empty-no-task' && (
            <div className="bf-impl-state-card" data-testid="empty-no-task">
              <img className="bf-impl-state-img" src="/assets/empty-no-task.png" alt="" />
              <div>
                <strong>Chưa có task triển khai</strong>
                <p style={{ margin: '4px 0 0', fontSize: '13px', opacity: 0.85 }}>
                  Hàng đợi và DAG triển khai hiện đang trống. {canEdit ? 'Chọn một Specification đã duyệt để tạo task đầu tiên.' : 'Liên hệ Editor hoặc Admin để lập kế hoạch triển khai.'}
                </p>
              </div>
            </div>
          )}

          {viewState === 'ready' && (
            <div style={{ display: 'grid', gap: '8px' }} role="list" aria-label="Implementation Tasks">
              {impls.map(t => (
                <button
                  key={t.id}
                  type="button"
                  onClick={() => setSelectedImplId(t.id)}
                  className={t.id === selected?.id ? 'bf-impl-task-btn is-selected' : 'bf-impl-task-btn'}
                >
                  <div style={{ display: 'flex', justifyContent: 'space-between', gap: '8px', alignItems: 'center' }}>
                    <strong>{t.title}</strong>
                    <Badge tone={statusTone(t.status)}>{t.status}</Badge>
                  </div>
                  <div style={{ fontSize: '12px', opacity: 0.8, marginTop: '4px' }}>
                    Agent: {t.assignedAgentId || 'Chưa liên kết'} · Retries: {t.retryCount}
                  </div>
                </button>
              ))}
            </div>
          )}
        </Panel>

        <Panel heading={subView === 'approved-specs' ? '1. Approved Specs' : 'Chi tiết Task'} variant="surface">
          {subView === 'approved-specs' && (
            <div style={{ display: 'grid', gap: '8px' }}>
              {approvedSpecs.length === 0 ? <p className="bf-muted">Chưa có Specification nào ở trạng thái Approved hoặc HandedOff.</p> : approvedSpecs.map(s => (
                <div key={s.id} style={{ padding: '10px', border: '1px solid var(--bf-color-border, #dfe5ee)', borderRadius: '6px' }}>
                  <strong>{s.title}</strong> — <Badge tone="success">{s.status}</Badge> (v{s.version})
                </div>
              ))}
            </div>
          )}

          {subView !== 'approved-specs' && viewState === 'loading' && (
            <div role="status" className="bf-impl-state-card">
              <span>Đang tải chi tiết task...</span>
            </div>
          )}

          {subView !== 'approved-specs' && viewState === 'error' && (
            <StatusMessage kind="error" message={`Lỗi tải chi tiết task: ${loadError}`} />
          )}

          {subView !== 'approved-specs' && viewState === 'empty-no-task' && (
            <div className="bf-impl-state-card">
              <div>
                <strong>Chưa chọn task</strong>
                <p style={{ margin: '4px 0 0', fontSize: '13px', opacity: 0.85 }}>Chưa có task nào trong danh sách để hiển thị chi tiết.</p>
              </div>
            </div>
          )}

          {subView !== 'approved-specs' && viewState === 'ready' && selected && (
            <div style={{ display: 'grid', gap: '12px' }}>
              <div style={{ display: 'flex', gap: '10px', flexWrap: 'wrap', alignItems: 'center' }}>
                <Badge tone={statusTone(selected.status)}>{selected.status}</Badge>
                <span>Agent: <strong>{selected.assignedAgentId || 'Chưa liên kết'}</strong></span>
                <span>Worktree: <code>{selected.worktreePath || 'Chưa liên kết'}</code></span>
                <span>Retries: {selected.retryCount}</span>
              </div>

              <div className="bf-impl-meta-grid" style={{ fontSize: '13px' }}>
                <div><strong>Bước cuối thành công:</strong> {linked?.lastCompletedAction ?? 'Chưa liên kết'}</div>
                <div><strong>Trạng thái Agent:</strong> {linked?.agentStatus ?? 'Chưa liên kết'}</div>
                <div><strong>Spec:</strong> {selected.specVersion != null && selected.specSha256
                  ? <>v{selected.specVersion} · <code title={selected.specSha256}>{selected.specSha256.slice(0,12)}</code></>
                  : 'Chưa ghi khóa phê duyệt'}</div>
              </div>

              {linked?.blocked && (
                <div className="bf-impl-state-card is-blocked" role="alert" data-testid="state-task-blocked">
                  <img className="bf-impl-state-img" src="/assets/state-task-blocked.png" alt="" />
                  <div>
                    <Badge tone="warning">Blocked</Badge>
                    <p style={{ margin: '6px 0 0' }}><strong>Nguyên nhân:</strong> {linked.blockerReason}</p>
                    <p style={{ margin: '4px 0 0', fontSize: '13px' }}>
                      <strong>Bước kế tiếp:</strong> {linked.nextAction ?? 'Chưa liên kết'}
                    </p>
                  </div>
                </div>
              )}

              {!evidencePresent ? (
                <div className="bf-impl-state-card" data-testid="empty-no-evidence">
                  <img className="bf-impl-state-img" src="/assets/empty-no-evidence.png" alt="" />
                  <div>
                    <strong>Chưa có bằng chứng</strong>
                    <p style={{ margin: '4px 0 0', fontSize: '13px', opacity: 0.85 }}>
                      Chưa có bằng chứng kiểm thử hoặc nghiệm thu liên kết với task này.
                    </p>
                  </div>
                </div>
              ) : (
                <div style={{ fontSize: '13px' }}>
                  <strong>Bằng chứng nghiệm thu:</strong> <code>{selected.acceptanceEvidenceJson}</code>
                </div>
              )}

              <div style={{ fontSize: '12px', opacity: 0.85, display: 'grid', gap: '4px' }}>
                <div><strong>Changed Files:</strong> <code>{selected.changedFilesJson}</code></div>
                <div><strong>Tests:</strong> <code>{selected.testSummaryJson}</code></div>
              </div>

              {canEdit && (
                <>
                  <div className="bf-impl-meta-grid">
                    <label>
                      <span>Assigned Agent</span>
                      <input className="bf-impl-input" value={agentId} onChange={e => setAgentId(e.target.value)} />
                    </label>
                    <label>
                      <span>Worktree Path</span>
                      <input className="bf-impl-input" value={worktreePath} onChange={e => setWorktreePath(e.target.value)} />
                    </label>
                  </div>
                  <label>
                    <span>Code Review / Evidence Notes</span>
                    <textarea className="bf-impl-input" rows={3} value={reviewNotes} onChange={e => setReviewNotes(e.target.value)} />
                  </label>
                  <div style={{ display: 'flex', gap: '8px', flexWrap: 'wrap' }}>
                    <Button variant="secondary" disabled={busy} label="Assign" onActivate={() => runAction('assign', {
                      assignedAgentId: agentId.trim() || undefined, worktreePath: worktreePath.trim() || undefined,
                    })} />
                    <Button variant="primary" disabled={busy} label="Start" onActivate={() => runAction('start')} />
                    <Button variant="secondary" disabled={busy} label="Pause" onActivate={() => runAction('pause')} />
                    <Button variant="secondary" disabled={busy} label="Resume" onActivate={() => runAction('resume')} />
                    <Button variant="secondary" disabled={busy} label="Retry" onActivate={() => runAction('retry')} />
                    <Button variant="secondary" disabled={busy} label="Submit Review" onActivate={() => runAction('submit-review', { codeReviewNotes: reviewNotes.trim() || undefined })} />
                    {isAdmin && (
                      <>
                        <Button variant="primary" disabled={busy} label="Accept" onActivate={() => runAction('accept', { codeReviewNotes: reviewNotes.trim() || undefined })} />
                        <Button variant="secondary" disabled={busy} label="Reject" onActivate={() => runAction('reject', { codeReviewNotes: reviewNotes || 'Rejected' })} />
                        <Button variant="primary" disabled={busy || selected.status !== 'Accepted'} label="Release" onActivate={() => runAction('release')} />
                      </>
                    )}
                  </div>
                </>
              )}
            </div>
          )}
        </Panel>
      </div>
    </div>
  );
}
