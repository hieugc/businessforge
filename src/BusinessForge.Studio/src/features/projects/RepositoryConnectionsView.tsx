import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import type { Session } from '../../shared/api/session-api';
import type { RepositoryBinding, Versioned } from '../../shared/contracts/studio-authoring';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { EmptyState } from '../../shared/ui/EmptyState';
import { FormField } from '../../shared/ui/FormField';
import { Modal } from '../../shared/ui/Modal';
import { PageHeader } from '../../shared/ui/PageHeader';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import {
  deleteRepositoryBinding,
  loadRepositoryBinding,
  saveRepositoryBinding,
} from './project-catalog';

interface RepositoryConnectionsViewProps {
  session: Session;
  projectId?: string;
  projectName?: string;
  onBindingChange?: (binding: Versioned<RepositoryBinding> | null) => void;
  onSignOut: () => void;
}

export function RepositoryConnectionsView({
  session,
  projectId,
  projectName,
  onBindingChange,
  onSignOut,
}: RepositoryConnectionsViewProps) {
  const { locale } = usePreferences();
  const isVi = locale === 'vi';
  const canEdit = session.role === 'Admin' || session.role === 'Editor';
  const isAdmin = session.role === 'Admin';
  const [binding, setBinding] = useState<Versioned<RepositoryBinding> | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [modalOpen, setModalOpen] = useState(false);
  const [remoteUrl, setRemoteUrl] = useState('');
  const [branch, setBranch] = useState('main');
  const [projectRoot, setProjectRoot] = useState('');
  const [saving, setSaving] = useState(false);

  const load = useCallback(async (signal: AbortSignal) => {
    if (!projectId) {
      setBinding(null);
      onBindingChange?.(null);
      return;
    }
    setLoading(true);
    setError('');
    try {
      const loaded = await loadRepositoryBinding(session, projectId, signal);
      setBinding(loaded);
      onBindingChange?.(loaded);
    } catch (err) {
      if (err instanceof Error && err.name === 'AbortError') return;
      if ((err as { status?: number })?.status === 401) {
        onSignOut();
        return;
      }
      setError(err instanceof Error ? err.message : (isVi ? 'Không thể tải repository binding.' : 'Failed to load repository binding.'));
    } finally {
      setLoading(false);
    }
  }, [isVi, onBindingChange, onSignOut, projectId, session]);

  useEffect(() => {
    const controller = new AbortController();
    void load(controller.signal);
    return () => controller.abort();
  }, [load]);

  function openEditor() {
    setRemoteUrl(binding?.value.remoteUrl ?? '');
    setBranch(binding?.value.branch ?? 'main');
    setProjectRoot(binding?.value.projectRoot ?? (projectId ? `generated-apps/${projectId}` : ''));
    setError('');
    setNotice('');
    setModalOpen(true);
  }

  async function handleSave(event: FormEvent) {
    event.preventDefault();
    if (!projectId || !remoteUrl.trim()) return;
    setSaving(true);
    setError('');
    setNotice('');
    const controller = new AbortController();
    try {
      const saved = await saveRepositoryBinding(
        session,
        projectId,
        {
          remoteUrl: remoteUrl.trim(),
          branch: branch.trim() || 'main',
          projectRoot: projectRoot.trim() || `generated-apps/${projectId}`,
        },
        binding?.version ?? '',
        controller.signal,
      );
      setBinding(saved);
      onBindingChange?.(saved);
      setModalOpen(false);
      setNotice(
        isVi
          ? `Đã lưu repository binding phiên bản v${saved.version}.`
          : `Saved repository binding v${saved.version}.`,
      );
    } catch (err) {
      if ((err as { status?: number })?.status === 401) {
        onSignOut();
        return;
      }
      setError(err instanceof Error ? err.message : (isVi ? 'Không thể lưu repository binding.' : 'Failed to save repository binding.'));
    } finally {
      setSaving(false);
    }
  }

  async function handleDelete() {
    if (!projectId || !isAdmin) return;
    setSaving(true);
    setError('');
    setNotice('');
    try {
      await deleteRepositoryBinding(session, projectId);
      setBinding(null);
      onBindingChange?.(null);
      setNotice(isVi ? 'Đã gỡ repository binding.' : 'Removed repository binding.');
    } catch (err) {
      if ((err as { status?: number })?.status === 401) {
        onSignOut();
        return;
      }
      setError(err instanceof Error ? err.message : (isVi ? 'Không thể gỡ repository binding.' : 'Failed to delete repository binding.'));
    } finally {
      setSaving(false);
    }
  }

  return (
    <>
      <PageHeader
        eyebrow="WORKSPACE"
        title={isVi ? 'Kết nối kho mã (Repositories)' : 'Repository Connections'}
        description={
          isVi
            ? 'Cấu hình kho Git đích cho project đang chọn để xuất mã nguồn và kiểm soát phiên bản.'
            : 'Configure the target Git repository binding for the active project.'
        }
        action={
          projectId && canEdit ? (
            <Button
              label={binding ? (isVi ? 'Cập nhật kết nối' : 'Update Binding') : (isVi ? 'Kết nối kho mã' : 'Connect Repository')}
              icon="plus"
              onActivate={openEditor}
            />
          ) : undefined
        }
      />

      <StatusMessage kind="status" message={loading ? (isVi ? 'Đang kiểm tra repository binding…' : 'Loading repository binding…') : ''} />
      <StatusMessage kind="status" message={notice} />
      <StatusMessage kind="error" message={error} />

      {!projectId ? (
        <EmptyState
          illustration="projects"
          title={isVi ? 'Chọn project để cấu hình kho mã' : 'Select a project'}
          description={isVi ? 'Mỗi repository binding gắn với một project thuộc workspace hiện tại.' : 'Each repository binding belongs to an active workspace project.'}
        />
      ) : (
        <Panel heading={projectName ?? projectId}>
          {binding ? (
            <div className="bf-form-stack">
              <div>
                <Badge tone="success">Configured · v{binding.version}</Badge>{' '}
                <strong>{binding.value.remoteUrl}</strong>
              </div>
              <div className="muted">
                Branch: {binding.value.branch} · Root: {binding.value.projectRoot}
              </div>
              {isAdmin && (
                <div>
                  <Button
                    label={isVi ? 'Gỡ kết nối' : 'Remove Binding'}
                    variant="secondary"
                    disabled={saving}
                    onActivate={() => void handleDelete()}
                  />
                </div>
              )}
            </div>
          ) : (
            <EmptyState
              illustration="projects"
              title={isVi ? 'Chưa cấu hình repository binding' : 'Unconfigured repository binding'}
              description={
                isVi
                  ? 'Project này chưa gắn kho Git đích. Trạng thái được đọc trực tiếp từ Control API.'
                  : 'No repository binding configured for this project.'
              }
              compact
            />
          )}
        </Panel>
      )}

      <Modal
        open={modalOpen}
        title={isVi ? 'Cấu hình Repository Binding' : 'Configure Repository Binding'}
        onClose={() => setModalOpen(false)}
      >
        <form onSubmit={e => void handleSave(e)} className="bf-form-stack">
          <FormField
            id="bf-repo-remote-url"
            label="Remote URL"
            required
            value={remoteUrl}
            onValueChange={setRemoteUrl}
            placeholder="https://github.com/org/repo.git"
          />
          <FormField
            id="bf-repo-branch"
            label="Main Branch"
            required
            value={branch}
            onValueChange={setBranch}
          />
          <FormField
            id="bf-repo-root"
            label="Project Root"
            value={projectRoot}
            onValueChange={setProjectRoot}
          />
          <div className="bf-modal-actions">
            <Button label={isVi ? 'Hủy' : 'Cancel'} variant="secondary" onActivate={() => setModalOpen(false)} />
            <Button label={saving ? (isVi ? 'Đang lưu…' : 'Saving…') : (isVi ? 'Lưu binding' : 'Save Binding')} type="submit" disabled={saving} />
          </div>
        </form>
      </Modal>
    </>
  );
}
