import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import type { Session } from '../../shared/api/session-api';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { DataTable } from '../../shared/ui/DataTable';
import type { DataTableColumn } from '../../shared/ui/DataTable';
import { FormField } from '../../shared/ui/FormField';
import { Modal } from '../../shared/ui/Modal';
import { PageHeader } from '../../shared/ui/PageHeader';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { createWorkspace, isUnauthorizedError, listWorkspaces, switchWorkspace } from './workspaces-api';
import type { WorkspaceSummary } from './workspaces-api';

interface WorkspacesViewProps {
  session: Session;
  onSessionChange?: (next: Session) => void;
  onSignOut: () => void;
}

export function WorkspacesView({ session, onSessionChange, onSignOut }: WorkspacesViewProps) {
  const { locale } = usePreferences();
  const isVi = locale === 'vi';
  const isAdmin = session.role === 'Admin';
  const [workspaces, setWorkspaces] = useState<WorkspaceSummary[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [createOpen, setCreateOpen] = useState(false);
  const [name, setName] = useState('');
  const [slug, setSlug] = useState('');
  const [region, setRegion] = useState('ap-southeast-1');
  const [busyId, setBusyId] = useState<string | null>(null);

  const load = useCallback(async (signal?: AbortSignal) => {
    setLoading(true);
    setError('');
    try {
      const list = await listWorkspaces(session.token, signal);
      setWorkspaces(list);
    } catch (err) {
      if (err instanceof Error && err.name === 'AbortError') return;
      if (isUnauthorizedError(err)) {
        onSignOut();
        return;
      }
      setError(err instanceof Error ? err.message : (isVi ? 'Không thể tải danh sách workspace.' : 'Failed to load workspaces.'));
    } finally {
      setLoading(false);
    }
  }, [isVi, onSignOut, session.token]);

  useEffect(() => {
    const controller = new AbortController();
    void load(controller.signal);
    return () => controller.abort();
  }, [load]);

  async function handleCreate(event: FormEvent) {
    event.preventDefault();
    if (!name.trim() || !isAdmin) return;
    const effectiveSlug = (slug.trim() || name.trim().toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, ''));
    setBusyId('create');
    setError('');
    setNotice('');
    try {
      const created = await createWorkspace(session.token, {
        name: name.trim(),
        slug: effectiveSlug,
        region,
        defaultTargetStack: '.NET 10 + React + PostgreSQL',
      });
      setWorkspaces(prev => [...prev, created]);
      setName('');
      setSlug('');
      setCreateOpen(false);
      setNotice(isVi ? `Đã tạo workspace ${created.name}.` : `Created workspace ${created.name}.`);
    } catch (err) {
      if (isUnauthorizedError(err)) {
        onSignOut();
        return;
      }
      setError(err instanceof Error ? err.message : (isVi ? 'Không thể tạo workspace.' : 'Failed to create workspace.'));
    } finally {
      setBusyId(null);
    }
  }

  async function handleSwitch(target: WorkspaceSummary) {
    if (target.id === session.workspaceId) return;
    setBusyId(target.id);
    setError('');
    setNotice('');
    try {
      const switched = await switchWorkspace(session.token, target.id);
      onSessionChange?.({
        ...session,
        token: switched.token,
        workspaceId: switched.workspaceId,
        role: switched.role,
      });
      setNotice(isVi ? `Đã chuyển sang workspace ${target.name}.` : `Switched to workspace ${target.name}.`);
    } catch (err) {
      if (isUnauthorizedError(err)) {
        onSignOut();
        return;
      }
      setError(err instanceof Error ? err.message : (isVi ? 'Không thể chuyển workspace.' : 'Failed to switch workspace.'));
    } finally {
      setBusyId(null);
    }
  }

  const columns: readonly DataTableColumn<WorkspaceSummary>[] = [
    {
      key: 'name',
      header: 'Workspace',
      render: row => (
        <div>
          <strong>{row.name}</strong>
          <div className="muted">/{row.slug} · {row.region}</div>
        </div>
      ),
    },
    {
      key: 'stack',
      header: 'Stack',
      render: row => <span>{row.defaultTargetStack}</span>,
    },
    {
      key: 'role',
      header: isVi ? 'Vai trò' : 'Role',
      render: row => <Badge tone="neutral">{row.role}</Badge>,
    },
    {
      key: 'action',
      header: isVi ? 'Trạng thái' : 'Action',
      render: row =>
        row.id === session.workspaceId ? (
          <Badge tone="success">{isVi ? 'Đang hoạt động' : 'Active'}</Badge>
        ) : (
          <Button
            label={busyId === row.id ? (isVi ? 'Đang chuyển…' : 'Switching…') : (isVi ? 'Chuyển sang' : 'Switch')}
            variant="secondary"
            disabled={busyId !== null}
            onActivate={() => void handleSwitch(row)}
          />
        ),
    },
  ];

  return (
    <>
      <PageHeader
        eyebrow="TENANT ISOLATION"
        title={isVi ? 'Không gian làm việc (Workspaces)' : 'Workspaces'}
        description={
          isVi
            ? 'Danh sách workspace mà tài khoản được cấp quyền; chuyển workspace cấp token phạm vi mới.'
            : 'Workspaces accessible to your account; switching issues a workspace-scoped session token.'
        }
        action={
          isAdmin ? (
            <Button label={isVi ? 'Tạo Workspace' : 'Create Workspace'} icon="plus" onActivate={() => setCreateOpen(true)} />
          ) : undefined
        }
      />

      <StatusMessage kind="status" message={loading ? (isVi ? 'Đang tải danh sách workspace…' : 'Loading workspaces…') : ''} />
      <StatusMessage kind="status" message={notice} />
      <StatusMessage kind="error" message={error} />

      <div className="bf-kpi-strip" aria-label="Workspace summary">
        <div className="bf-kpi-card">
          <span className="bf-kpi-card__label">{isVi ? 'Tổng Workspace' : 'Total Workspaces'}</span>
          <strong className="bf-kpi-card__value">{workspaces.length}</strong>
        </div>
        <div className="bf-kpi-card">
          <span className="bf-kpi-card__label">{isVi ? 'Đang hoạt động' : 'Active Workspace'}</span>
          <strong className="bf-kpi-card__value">{session.workspaceId.slice(0, 8)}</strong>
        </div>
        <div className="bf-kpi-card">
          <span className="bf-kpi-card__label">{isVi ? 'Vai trò phiên' : 'Session Role'}</span>
          <strong className="bf-kpi-card__value">{session.role}</strong>
        </div>
      </div>

      <Panel heading={isVi ? 'Danh sách Workspace' : 'Workspace Directory'}>
        <DataTable
          caption={isVi ? 'Danh sách Workspace' : 'Workspace Directory'}
          hideCaption
          columns={columns}
          rows={workspaces}
          rowKey={row => row.id}
          emptyMessage={isVi ? 'Không có workspace khả dụng.' : 'No workspaces available.'}
        />
      </Panel>

      <Modal open={createOpen} title={isVi ? 'Tạo Workspace mới' : 'Create Workspace'} onClose={() => setCreateOpen(false)}>
        <form onSubmit={e => void handleCreate(e)} className="bf-form-stack">
          <FormField
            id="bf-ws-name"
            label={isVi ? 'Tên Workspace' : 'Workspace Name'}
            required
            value={name}
            onValueChange={setName}
            placeholder="e.g. APAC Retail Operations"
          />
          <FormField
            id="bf-ws-slug"
            label="Slug"
            value={slug}
            onValueChange={setSlug}
            placeholder="apac-retail-operations"
          />
          <label htmlFor="bf-ws-region">
            <span>Region</span>
            <select id="bf-ws-region" value={region} onChange={e => setRegion(e.target.value)}>
              <option value="ap-southeast-1">ap-southeast-1</option>
              <option value="ap-northeast-1">ap-northeast-1</option>
              <option value="us-central1">us-central1</option>
            </select>
          </label>
          <div className="bf-modal-actions">
            <Button label={isVi ? 'Hủy' : 'Cancel'} variant="secondary" onActivate={() => setCreateOpen(false)} />
            <Button label={busyId === 'create' ? (isVi ? 'Đang tạo…' : 'Creating…') : (isVi ? 'Tạo' : 'Create')} type="submit" disabled={busyId !== null} />
          </div>
        </form>
      </Modal>
    </>
  );
}
