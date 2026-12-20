import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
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
import { createUser, deleteUser, isUnauthorizedError, listUsers, updateUserRole } from './users-api';
import type { WorkspaceRole, WorkspaceUser } from './users-api';

interface UsersAdminViewProps {
  token: string;
  currentUserId: string;
  onSignOut: () => void;
}

const ROLES: readonly WorkspaceRole[] = ['Viewer', 'Editor', 'Admin'];

export function UsersAdminView({ token, currentUserId, onSignOut }: UsersAdminViewProps) {
  const { locale } = usePreferences();
  const isVi = locale === 'vi';
  const [users, setUsers] = useState<WorkspaceUser[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [createOpen, setCreateOpen] = useState(false);
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [role, setRole] = useState<WorkspaceRole>('Editor');
  const [submitting, setSubmitting] = useState(false);
  const [busyUserId, setBusyUserId] = useState<string | null>(null);

  const load = useCallback(async (signal?: AbortSignal) => {
    setLoading(true);
    setError('');
    try {
      const list = await listUsers(token, signal);
      setUsers(list);
    } catch (err) {
      if (err instanceof Error && err.name === 'AbortError') return;
      if (isUnauthorizedError(err)) {
        onSignOut();
        return;
      }
      setError(err instanceof Error ? err.message : (isVi ? 'Không thể tải danh sách người dùng.' : 'Failed to load users.'));
    } finally {
      setLoading(false);
    }
  }, [isVi, onSignOut, token]);

  useEffect(() => {
    const controller = new AbortController();
    void load(controller.signal);
    return () => controller.abort();
  }, [load]);

  async function handleCreate(event: FormEvent) {
    event.preventDefault();
    if (!username.trim() || !password) return;
    setSubmitting(true);
    setError('');
    setNotice('');
    try {
      const created = await createUser(token, { username: username.trim(), password, role });
      setUsers(prev => [...prev, created]);
      setUsername('');
      setPassword('');
      setRole('Editor');
      setCreateOpen(false);
      setNotice(isVi ? `Đã tạo thành viên ${created.username}.` : `Created user ${created.username}.`);
    } catch (err) {
      if (isUnauthorizedError(err)) {
        onSignOut();
        return;
      }
      setError(err instanceof Error ? err.message : (isVi ? 'Không thể tạo người dùng.' : 'Failed to create user.'));
    } finally {
      setSubmitting(false);
    }
  }

  async function handleRoleChange(user: WorkspaceUser, nextRole: WorkspaceRole) {
    if (user.role === nextRole) return;
    setBusyUserId(user.id);
    setError('');
    setNotice('');
    try {
      const updated = await updateUserRole(token, user.id, nextRole);
      setUsers(prev => prev.map(item => (item.id === user.id ? updated : item)));
      setNotice(isVi ? `Đã cập nhật vai trò của ${updated.username} thành ${updated.role}.` : `Updated ${updated.username} role to ${updated.role}.`);
    } catch (err) {
      if (isUnauthorizedError(err)) {
        onSignOut();
        return;
      }
      setError(err instanceof Error ? err.message : (isVi ? 'Không thể đổi vai trò.' : 'Failed to update role.'));
    } finally {
      setBusyUserId(null);
    }
  }

  async function handleDelete(user: WorkspaceUser) {
    setBusyUserId(user.id);
    setError('');
    setNotice('');
    try {
      await deleteUser(token, user.id);
      setUsers(prev => prev.filter(item => item.id !== user.id));
      setNotice(isVi ? `Đã xóa ${user.username}.` : `Deleted ${user.username}.`);
    } catch (err) {
      if (isUnauthorizedError(err)) {
        onSignOut();
        return;
      }
      setError(err instanceof Error ? err.message : (isVi ? 'Không thể xóa người dùng.' : 'Failed to delete user.'));
    } finally {
      setBusyUserId(null);
    }
  }

  const columns: readonly DataTableColumn<WorkspaceUser>[] = [
    {
      key: 'username',
      header: isVi ? 'Tài khoản' : 'Username',
      render: row => (
        <div>
          <strong>{row.username}</strong>
          <div className="muted" title={row.id}>{row.id.slice(0, 8)}…</div>
        </div>
      ),
    },
    {
      key: 'role',
      header: isVi ? 'Vai trò' : 'Role',
      render: row => (
        <select
          aria-label={`Role for ${row.username || row.id}`}
          className="h-8 rounded-md border border-[var(--bf-color-border)] bg-[var(--bf-color-surface)] px-2.5 py-1 text-xs font-medium text-[var(--bf-color-text)]"
          value={row.role}
          disabled={busyUserId === row.id}
          onChange={e => void handleRoleChange(row, e.target.value as WorkspaceRole)}
        >
          {ROLES.map(r => (
            <option key={r} value={r}>{r}</option>
          ))}
        </select>
      ),
    },
    {
      key: 'scope',
      header: isVi ? 'Phạm vi' : 'Scope',
      render: row => <Badge tone="neutral" title={row.workspaceId}>{row.workspaceId.slice(0, 8)}…</Badge>,
    },
    {
      key: 'actions',
      header: isVi ? 'Thao tác' : 'Actions',
      render: row => (
        <Button
          label={isVi ? 'Xóa' : 'Delete'}
          variant="secondary"
          disabled={busyUserId === row.id || row.id === currentUserId}
          onActivate={() => void handleDelete(row)}
        />
      ),
    },
  ];

  return (
    <>
      <PageHeader
        eyebrow="WORKSPACE ADMIN"
        title={isVi ? 'Người dùng & quyền' : 'Users & Roles'}
        description={
          isVi
            ? 'Quản trị thành viên và vai trò RBAC trong workspace hiện tại (thực thi trực tiếp tại Control API).'
            : 'Manage workspace members and RBAC roles enforced by Control API.'
        }
        action={
          <Button
            label={isVi ? 'Thêm thành viên' : 'Add Member'}
            icon="plus"
            onActivate={() => setCreateOpen(true)}
          />
        }
      />

      <StatusMessage kind="status" message={loading ? (isVi ? 'Đang tải danh sách thành viên…' : 'Loading users…') : ''} />
      <StatusMessage kind="status" message={notice} />
      <StatusMessage kind="error" message={error} />

      <div className="bf-kpi-strip" aria-label="Users summary">
        <div className="bf-kpi-card">
          <span className="bf-kpi-card__label">{isVi ? 'Thành viên' : 'Members'}</span>
          <strong className="bf-kpi-card__value">{users.length}</strong>
        </div>
        <div className="bf-kpi-card">
          <span className="bf-kpi-card__label">Admin</span>
          <strong className="bf-kpi-card__value">{users.filter(u => u.role === 'Admin').length}</strong>
        </div>
        <div className="bf-kpi-card">
          <span className="bf-kpi-card__label">Editor</span>
          <strong className="bf-kpi-card__value">{users.filter(u => u.role === 'Editor').length}</strong>
        </div>
        <div className="bf-kpi-card">
          <span className="bf-kpi-card__label">Viewer</span>
          <strong className="bf-kpi-card__value">{users.filter(u => u.role === 'Viewer').length}</strong>
        </div>
      </div>

      <Panel heading={isVi ? 'Danh sách thành viên workspace' : 'Workspace members'}>
        <DataTable
          caption={isVi ? 'Thành viên workspace' : 'Workspace members'}
          hideCaption
          columns={columns}
          rows={users}
          rowKey={row => row.id}
          emptyMessage={isVi ? 'Chưa có thành viên nào trong workspace.' : 'No users in this workspace.'}
        />
      </Panel>

      <Modal
        open={createOpen}
        title={isVi ? 'Tạo thành viên mới' : 'Create Workspace User'}
        onClose={() => setCreateOpen(false)}
      >
        <form onSubmit={e => void handleCreate(e)} className="bf-form-stack">
          <FormField
            id="bf-create-username"
            label={isVi ? 'Tên đăng nhập' : 'Username'}
            required
            value={username}
            onValueChange={setUsername}
            placeholder="e.g. analyst-01"
          />
          <FormField
            id="bf-create-password"
            label={isVi ? 'Mật khẩu' : 'Password'}
            type="password"
            required
            value={password}
            onValueChange={setPassword}
          />
          <label htmlFor="bf-create-role">
            <span>{isVi ? 'Vai trò' : 'Role'}</span>
            <select
              id="bf-create-role"
              value={role}
              onChange={e => setRole(e.target.value as WorkspaceRole)}
            >
              {ROLES.map(r => (
                <option key={r} value={r}>{r}</option>
              ))}
            </select>
          </label>
          <div className="bf-modal-actions">
            <Button
              label={isVi ? 'Hủy' : 'Cancel'}
              variant="secondary"
              onActivate={() => setCreateOpen(false)}
            />
            <Button
              label={submitting ? (isVi ? 'Đang tạo…' : 'Creating…') : (isVi ? 'Tạo thành viên' : 'Create User')}
              type="submit"
              disabled={submitting}
            />
          </div>
        </form>
      </Modal>
    </>
  );
}
