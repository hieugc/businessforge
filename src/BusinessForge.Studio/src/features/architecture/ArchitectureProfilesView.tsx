import { useCallback, useEffect, useState } from 'react';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { DataTable } from '../../shared/ui/DataTable';
import type { DataTableColumn } from '../../shared/ui/DataTable';
import { PageHeader } from '../../shared/ui/PageHeader';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import {
  getProjectSettings,
  isUnauthorizedError,
  listArchitectureProfiles,
  updateProjectSettings,
} from './profiles-api';
import type { ArchitectureProfileSummary, ProjectSettingsDto } from './profiles-api';

interface ArchitectureProfilesViewProps {
  token: string;
  role: string;
  projectId?: string;
  projectName?: string;
  onSignOut: () => void;
}

export function ArchitectureProfilesView({
  token,
  role,
  projectId,
  projectName,
  onSignOut,
}: ArchitectureProfilesViewProps) {
  const { locale } = usePreferences();
  const isVi = locale === 'vi';
  const canEdit = role === 'Admin' || role === 'Editor';
  const [profiles, setProfiles] = useState<ArchitectureProfileSummary[]>([]);
  const [settings, setSettings] = useState<ProjectSettingsDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');

  const load = useCallback(async (signal?: AbortSignal) => {
    setLoading(true);
    setError('');
    try {
      const catalog = await listArchitectureProfiles(token, signal);
      setProfiles(catalog);
      if (projectId) {
        const current = await getProjectSettings(token, projectId, signal);
        setSettings(current);
      } else {
        setSettings(null);
      }
    } catch (err) {
      if (err instanceof Error && err.name === 'AbortError') return;
      if (isUnauthorizedError(err)) {
        onSignOut();
        return;
      }
      setError(err instanceof Error ? err.message : (isVi ? 'Không thể tải danh mục profile.' : 'Failed to load profiles.'));
    } finally {
      setLoading(false);
    }
  }, [isVi, onSignOut, projectId, token]);

  useEffect(() => {
    const controller = new AbortController();
    void load(controller.signal);
    return () => controller.abort();
  }, [load]);

  async function handlePin(profile: ArchitectureProfileSummary) {
    if (!projectId || !canEdit) return;
    setSaving(true);
    setError('');
    setNotice('');
    try {
      const updated = await updateProjectSettings(token, projectId, {
        architectureProfileId: profile.id,
        architectureProfileVersion: profile.version,
      });
      setSettings(updated);
      setNotice(
        isVi
          ? `Đã ghim profile ${updated.architectureProfileId}@${updated.architectureProfileVersion} cho ${projectName ?? projectId}.`
          : `Pinned ${updated.architectureProfileId}@${updated.architectureProfileVersion} for ${projectName ?? projectId}.`,
      );
    } catch (err) {
      if (isUnauthorizedError(err)) {
        onSignOut();
        return;
      }
      setError(err instanceof Error ? err.message : (isVi ? 'Không thể cập nhật profile.' : 'Failed to update profile.'));
    } finally {
      setSaving(false);
    }
  }

  const columns: readonly DataTableColumn<ArchitectureProfileSummary>[] = [
    {
      key: 'id',
      header: 'Profile',
      render: row => (
        <div>
          <strong>{row.id}</strong>
          <div className="muted">v{row.version} · {row.sha256.slice(0, 12)}</div>
        </div>
      ),
    },
    {
      key: 'stack',
      header: isVi ? 'Kiến trúc & Stack' : 'Architecture & Stack',
      render: row => (
        <div>
          <div>{row.applicationArchitecture} · {row.domainModel}</div>
          <div className="muted">{row.apiPresentation} + {row.frontendPresentation} + {row.persistenceProvider}</div>
        </div>
      ),
    },
    {
      key: 'capabilities',
      header: isVi ? 'Capabilities' : 'Capabilities',
      render: row => <Badge tone="neutral">{row.enabledCapabilities.length} enabled</Badge>,
    },
    {
      key: 'pin',
      header: isVi ? 'Trạng thái Project' : 'Project Pin',
      render: row => {
        if (!projectId) {
          return <Badge tone="neutral">{isVi ? 'Chưa chọn project' : 'No project selected'}</Badge>;
        }
        const pinned =
          settings?.architectureProfileId === row.id &&
          settings?.architectureProfileVersion === row.version;
        if (pinned) {
          return <Badge tone="success">{isVi ? 'Đang ghim' : 'Pinned'}</Badge>;
        }
        return canEdit ? (
          <Button
            label={saving ? (isVi ? 'Đang lưu…' : 'Saving…') : (isVi ? 'Ghim cho project' : 'Pin to project')}
            variant="secondary"
            disabled={saving}
            onActivate={() => void handlePin(row)}
          />
        ) : (
          <Badge tone="neutral">{isVi ? 'Chỉ đọc' : 'Read-only'}</Badge>
        );
      },
    },
  ];

  return (
    <>
      <PageHeader
        eyebrow="ARCHITECTURE"
        title={isVi ? 'Architecture Profiles' : 'Architecture Profiles'}
        description={
          isVi
            ? 'Danh mục profile kiến trúc bất biến từ Control API và cấu hình profile đang ghim cho project.'
            : 'Immutable architecture profiles from Control API and active project pin configuration.'
        }
      />

      <StatusMessage kind="status" message={loading ? (isVi ? 'Đang tải danh mục profile…' : 'Loading profiles…') : ''} />
      <StatusMessage kind="status" message={notice} />
      <StatusMessage kind="error" message={error} />

      {profiles.length > 0 && (
        <div className="bf-card-grid" aria-label="Architecture profile cards">
          {profiles.map(p => {
            const pinned = settings?.architectureProfileId === p.id && settings?.architectureProfileVersion === p.version;
            return (
              <div key={`${p.id}@${p.version}`} className={pinned ? 'bf-profile-card is-selected' : 'bf-profile-card'}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8 }}>
                  <strong>{p.id}</strong>
                  <Badge tone={pinned ? 'success' : 'neutral'}>{pinned ? 'Pinned' : `v${p.version}`}</Badge>
                </div>
                <small className="muted">{p.deploymentTopology} · {p.applicationArchitecture}</small>
                <div style={{ display: 'flex', flexWrap: 'wrap', gap: 4 }}>
                  <Badge tone="info">{p.persistenceProvider}</Badge>
                  <Badge tone="neutral">{p.frontendPresentation}</Badge>
                </div>
                {canEdit && projectId && !pinned && (
                  <Button
                    size="sm"
                    variant="secondary"
                    disabled={saving}
                    label={isVi ? 'Ghim cho project' : 'Pin to project'}
                    onActivate={() => void handlePin(p)}
                  />
                )}
              </div>
            );
          })}
        </div>
      )}

      <Panel heading={isVi ? 'Danh mục ArchitectureProfileCatalog' : 'ArchitectureProfileCatalog'}>
        <DataTable
          caption={isVi ? 'Danh mục Architecture Profiles' : 'Architecture Profiles'}
          hideCaption
          columns={columns}
          rows={profiles}
          rowKey={row => `${row.id}@${row.version}`}
          emptyMessage={isVi ? 'Không có profile nào trong catalog.' : 'No profiles registered.'}
        />
      </Panel>
    </>
  );
}
