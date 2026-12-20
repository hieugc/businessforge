import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { DataTable } from '../../shared/ui/DataTable';
import type { DataTableColumn } from '../../shared/ui/DataTable';
import { EmptyState } from '../../shared/ui/EmptyState';
import { FormField } from '../../shared/ui/FormField';
import { Modal } from '../../shared/ui/Modal';
import { PageHeader } from '../../shared/ui/PageHeader';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { createReleaseCandidate, isUnauthorizedError, listReleases, publishRelease } from './releases-api';
import type { ProjectReleaseSummary } from './releases-api';

interface ReleasesViewProps {
  token: string;
  role: string;
  projectId?: string;
  projectName?: string;
  onSignOut: () => void;
}

export function ReleasesView({ token, role, projectId, projectName, onSignOut }: ReleasesViewProps) {
  const { locale } = usePreferences();
  const isVi = locale === 'vi';
  const canCreate = role === 'Admin' || role === 'Editor';
  const isAdmin = role === 'Admin';
  const [releases, setReleases] = useState<ProjectReleaseSummary[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [createOpen, setCreateOpen] = useState(false);
  const [versionTag, setVersionTag] = useState('');
  const [jobId, setJobId] = useState('');
  const [artifactId, setArtifactId] = useState('');
  const [artifactSha, setArtifactSha] = useState('');
  const [notes, setNotes] = useState('');
  const [commitShaInput, setCommitShaInput] = useState('');
  const [busy, setBusy] = useState(false);

  const load = useCallback(async (signal?: AbortSignal) => {
    if (!projectId) {
      setReleases([]);
      return;
    }
    setLoading(true);
    setError('');
    try {
      setReleases(await listReleases(token, projectId, signal));
    } catch (err) {
      if (err instanceof Error && err.name === 'AbortError') return;
      if (isUnauthorizedError(err)) {
        onSignOut();
        return;
      }
      setError(err instanceof Error ? err.message : (isVi ? 'Không thể tải danh sách release.' : 'Failed to load releases.'));
    } finally {
      setLoading(false);
    }
  }, [isVi, onSignOut, projectId, token]);

  useEffect(() => {
    const controller = new AbortController();
    void load(controller.signal);
    return () => controller.abort();
  }, [load]);

  async function handleCreate(event: FormEvent) {
    event.preventDefault();
    if (!projectId || !canCreate) return;
    setBusy(true);
    setError('');
    setNotice('');
    try {
      const created = await createReleaseCandidate(token, projectId, {
        versionTag: versionTag.trim(),
        generationJobId: jobId.trim(),
        artifactId: artifactId.trim(),
        artifactSha256: artifactSha.trim(),
        notes: notes.trim(),
      });
      setReleases(prev => [created, ...prev]);
      setVersionTag('');
      setJobId('');
      setArtifactId('');
      setArtifactSha('');
      setNotes('');
      setCreateOpen(false);
      setNotice(isVi ? `Đã tạo release candidate ${created.versionTag}.` : `Created release candidate ${created.versionTag}.`);
    } catch (err) {
      if (isUnauthorizedError(err)) {
        onSignOut();
        return;
      }
      setError(err instanceof Error ? err.message : (isVi ? 'Không thể tạo release candidate.' : 'Failed to create release candidate.'));
    } finally {
      setBusy(false);
    }
  }

  async function handlePublish(release: ProjectReleaseSummary) {
    if (!projectId || !isAdmin) return;
    const verifiedCommitSha = commitShaInput.trim();
    if (!/^[0-9a-fA-F]{40}$/.test(verifiedCommitSha)) {
      setError(
        isVi
          ? 'Cần nhập Commit SHA 40 ký tự hợp lệ từ biên bản publish Git (không tự cắt từ artifact SHA-256).'
          : 'Enter a valid 40-character Git commit SHA from the publisher receipt.',
      );
      return;
    }
    setBusy(true);
    setError('');
    setNotice('');
    try {
      const updated = await publishRelease(token, projectId, release.id, release.version, verifiedCommitSha);
      setReleases(prev => prev.map(r => (r.id === updated.id ? updated : r)));
      setCommitShaInput('');
      setNotice(isVi ? `Đã publish ${updated.versionTag}.` : `Published ${updated.versionTag}.`);
    } catch (err) {
      if (isUnauthorizedError(err)) {
        onSignOut();
        return;
      }
      setError(err instanceof Error ? err.message : (isVi ? 'Không thể publish release.' : 'Failed to publish release.'));
    } finally {
      setBusy(false);
    }
  }

  const columns: readonly DataTableColumn<ProjectReleaseSummary>[] = [
    {
      key: 'tag',
      header: 'Version',
      render: row => (
        <div>
          <strong>{row.versionTag}</strong>
          <div className="muted">v{row.version} · Job {row.generationJobId.slice(0, 8)}</div>
        </div>
      ),
    },
    {
      key: 'artifact',
      header: 'Artifact SHA-256',
      render: row => <span className="muted">{row.artifactSha256.slice(0, 16)}…</span>,
    },
    {
      key: 'status',
      header: isVi ? 'Trạng thái' : 'Status',
      render: row => (
        <Badge tone={row.status === 'Published' ? 'success' : 'neutral'}>
          {row.status}{row.publishedCommitSha ? ` (${row.publishedCommitSha.slice(0, 7)})` : ''}
        </Badge>
      ),
    },
    {
      key: 'actions',
      header: isVi ? 'Thao tác' : 'Actions',
      render: row =>
        row.status === 'Candidate' && isAdmin ? (
          <Button
            label={isVi ? 'Publish (Admin)' : 'Publish (Admin)'}
            variant="secondary"
            disabled={busy}
            onActivate={() => void handlePublish(row)}
          />
        ) : (
          <span className="muted">{row.status === 'Published' ? 'Done' : '—'}</span>
        ),
    },
  ];

  return (
    <>
      <PageHeader
        eyebrow="PRODUCT RELEASES"
        title={isVi ? 'Phát hành sản phẩm (Releases)' : 'Product Releases'}
        description={
          isVi
            ? 'Tách bạch giữa Task Release (Agent Workbench), ZIP Artifact (Generation Explorer) và Product Release.'
            : 'Separates Task Release, ZIP Artifacts, and Product Release promotion.'
        }
        action={
          projectId && canCreate ? (
            <Button label={isVi ? 'Tạo Release Candidate' : 'Create Release Candidate'} icon="plus" onActivate={() => setCreateOpen(true)} />
          ) : undefined
        }
      />

      <StatusMessage kind="status" message={loading ? (isVi ? 'Đang tải danh sách release…' : 'Loading releases…') : ''} />
      <StatusMessage kind="status" message={notice} />
      <StatusMessage kind="error" message={error} />

      {projectId && (
        <div className="bf-kpi-strip" aria-label="Releases summary">
          <div className="bf-kpi-card">
            <span className="bf-kpi-card__label">{isVi ? 'Tổng Release' : 'Total Releases'}</span>
            <strong className="bf-kpi-card__value">{releases.length}</strong>
          </div>
          <div className="bf-kpi-card">
            <span className="bf-kpi-card__label">Published</span>
            <strong className="bf-kpi-card__value">{releases.filter(r => r.status === 'Published').length}</strong>
          </div>
          <div className="bf-kpi-card">
            <span className="bf-kpi-card__label">Candidate</span>
            <strong className="bf-kpi-card__value">{releases.filter(r => r.status !== 'Published').length}</strong>
          </div>
        </div>
      )}

      {!projectId ? (
        <EmptyState
          illustration="projects"
          title={isVi ? 'Chọn project để quản lý Releases' : 'Select a project'}
          description={isVi ? 'Release candidate gắn với generation job và artifact SHA-256 của project.' : 'Release candidates belong to a workspace project.'}
        />
      ) : (
        <Panel heading={projectName ?? projectId}>
          {isAdmin && (
            <div style={{ marginBottom: 12 }}>
              <FormField
                id="bf-rel-commit-sha"
                label={isVi ? 'Verified Git Commit SHA (40 hex từ IMainPublisherPort)' : 'Verified Git Commit SHA (40 hex)'}
                value={commitShaInput}
                onValueChange={setCommitShaInput}
                placeholder="e.g. 4ab3716deb12836434f4645925f8bd6f95dc9374"
                error={commitShaInput.trim().length > 0 && !/^[a-f0-9]{40}$/i.test(commitShaInput.trim())
                  ? (isVi ? 'SHA phải gồm đúng 40 ký tự hex (0-9, a-f).' : 'Commit SHA must be exactly 40 hex characters.')
                  : undefined}
              />
            </div>
          )}
          <DataTable
            caption={isVi ? 'Danh sách Product Releases' : 'Product Releases'}
            hideCaption
            columns={columns}
            rows={releases}
            rowKey={row => row.id}
            emptyMessage={isVi ? 'Chưa có release candidate nào. Gói ZIP chỉ là artifact build, chưa phải bản phát hành.' : 'No release candidates yet.'}
          />
        </Panel>
      )}

      <Modal open={createOpen} title={isVi ? 'Tạo Release Candidate' : 'Create Release Candidate'} onClose={() => setCreateOpen(false)}>
        <form onSubmit={e => void handleCreate(e)} className="bf-form-stack">
          <FormField id="bf-rel-tag" label="Version Tag" required value={versionTag} onValueChange={setVersionTag} placeholder="v1.0.0" />
          <FormField id="bf-rel-job" label="Generation Job ID (UUID)" required value={jobId} onValueChange={setJobId} />
          <FormField id="bf-rel-art" label="Artifact ID (UUID)" required value={artifactId} onValueChange={setArtifactId} />
          <FormField id="bf-rel-sha" label="Artifact SHA-256" required value={artifactSha} onValueChange={setArtifactSha} />
          <FormField id="bf-rel-notes" label="Notes" value={notes} onValueChange={setNotes} />
          <div className="bf-modal-actions">
            <Button label={isVi ? 'Hủy' : 'Cancel'} variant="secondary" onActivate={() => setCreateOpen(false)} />
            <Button label={busy ? (isVi ? 'Đang tạo…' : 'Creating…') : (isVi ? 'Tạo Candidate' : 'Create Candidate')} type="submit" disabled={busy} />
          </div>
        </form>
      </Modal>
    </>
  );
}
