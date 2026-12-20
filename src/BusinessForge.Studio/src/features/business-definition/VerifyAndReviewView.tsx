import { useId } from 'react';
import type { Project, Session } from '../../shared/api/session-api';
import { Button } from '../../shared/ui/Button';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { Tabs } from '../../shared/ui/Tabs';
import type { ManifestDraft } from '../entity-designer/model-draft';
import { PermissionDiff } from '../review/PermissionDiff';
import { compareDeclaredPermissions } from '../review/permission-diff';
import { StoredRevisionReview } from '../review/StoredRevisionReview';
import { ScenarioDesigner } from '../testing/ScenarioDesigner';

export type VerifySubTab = 'testing' | 'diff' | 'review';

export interface VerifyAndReviewViewProps {
  session: Session;
  project: Project;
  activeTab: VerifySubTab;
  revisionId: string | null;
  digest: string;
  parsed: ManifestDraft | null;
  baseDraft: ManifestDraft | null;
  isDirty: boolean;
  canEdit: boolean;
  busy: boolean;
  hasParseError: boolean;
  onSelectTab: (tab: VerifySubTab) => void;
  onSave: () => void;
  onSignOut: () => void;
}

export function VerifyAndReviewView({
  session, project, activeTab, revisionId, digest, parsed, baseDraft,
  isDirty, canEdit, busy, hasParseError, onSelectTab, onSave, onSignOut,
}: VerifyAndReviewViewProps) {
  const id = useId();
  const canReviewStored = ['editor', 'admin'].includes(session.role.toLowerCase());
  const needsSave = isDirty || !revisionId;
  const effectiveTab: VerifySubTab = activeTab === 'testing' && !canEdit ? 'diff' : activeTab;

  const saveBanner = needsSave ? (
    <div className="panel designer-panel" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '12px', flexWrap: 'wrap' }}>
      <StatusMessage
        kind="status"
        message={isDirty ? 'Có thay đổi chưa lưu. Lưu Revision để chạy Rule Tests và Revision Review.' : 'Chưa có Revision đã lưu.'}
      />
      {canEdit && (
        <Button
          size="sm"
          variant="primary"
          disabled={busy || hasParseError}
          label="Save Revision"
          onActivate={onSave}
        />
      )}
    </div>
  ) : null;

  return (
    <div className="bf-canvas-board-wrap">
      <div className="bf-canvas-board">
        <div className="bf-canvas-subnav">
          <Tabs
            label="Verify & Review"
            idBase={id + '-verify-tabs'}
            activeId={effectiveTab}
            items={[
              ...(canEdit ? [{ id: 'testing' as const, label: 'Rule Tests' }] : []),
              { id: 'diff', label: 'Permission Diff' },
              { id: 'review', label: 'Revision Review' },
            ]}
            onChange={onSelectTab}
          />
          <div className="revision-meta">
            <span>Revision: {revisionId ?? 'Uncommitted'}</span>
            <span>SHA: {digest.slice(0, 12)}…</span>
          </div>
        </div>

        {effectiveTab === 'testing' && canEdit && (
          revisionId && !isDirty ? (
            <ScenarioDesigner
              key={JSON.stringify([session.workspaceId, session.userId, revisionId])}
              session={session} projectId={project.id} revisionId={revisionId} digest={digest} onSignOut={onSignOut}
            />
          ) : saveBanner
        )}

        {effectiveTab === 'diff' && (
          baseDraft && parsed ? (
            <PermissionDiff before={baseDraft} after={parsed} compare={compareDeclaredPermissions} />
          ) : (
            <StatusMessage kind="status" message="Chưa có dữ liệu Permission Diff cho bản nháp hiện tại." />
          )
        )}

        {effectiveTab === 'review' && (
          revisionId && !isDirty ? (
            canReviewStored ? (
              <div data-tour="project-review">
                <StoredRevisionReview
                  key={JSON.stringify([session.workspaceId, session.userId, revisionId])}
                  session={session} projectId={project.id} revisionId={revisionId} digest={digest} onSignOut={onSignOut}
                />
              </div>
            ) : (
              <StatusMessage kind="status" message="Chỉ Editor hoặc Admin mới có quyền duyệt Revision." />
            )
          ) : saveBanner
        )}
      </div>
    </div>
  );
}
