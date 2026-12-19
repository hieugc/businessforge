import { useId, useState } from 'react';
import type { FormEvent } from 'react';
import { PreferencesControls } from '../../shared/preferences/PreferencesControls';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import { PageHeader } from '../../shared/ui/PageHeader';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';

const SETTINGS_STORAGE_KEY = 'bf.studio.workspaceSettings';

interface WorkspaceSettingsState {
  defaultProfile: string;
  autoValidateOnSave: boolean;
  strictCleanRoomChecks: boolean;
}

function loadSettings(): WorkspaceSettingsState {
  try {
    const raw = localStorage.getItem(SETTINGS_STORAGE_KEY);
    if (!raw) return { defaultProfile: 'modular-monolith-clean-ddd-vslice@1.0.0', autoValidateOnSave: true, strictCleanRoomChecks: true };
    const parsed = JSON.parse(raw) as Partial<WorkspaceSettingsState>;
    return {
      defaultProfile: typeof parsed.defaultProfile === 'string' ? parsed.defaultProfile : 'modular-monolith-clean-ddd-vslice@1.0.0',
      autoValidateOnSave: parsed.autoValidateOnSave ?? true,
      strictCleanRoomChecks: parsed.strictCleanRoomChecks ?? true,
    };
  } catch {
    return { defaultProfile: 'modular-monolith-clean-ddd-vslice@1.0.0', autoValidateOnSave: true, strictCleanRoomChecks: true };
  }
}

export function WorkspaceSettingsView({ workspaceId }: { workspaceId: string }) {
  const { locale } = usePreferences();
  const isVi = locale === 'vi';
  const id = useId();
  const [settings, setSettings] = useState<WorkspaceSettingsState>(loadSettings);
  const [savedNotice, setSavedNotice] = useState('');

  function handleSave(event: FormEvent) {
    event.preventDefault();
    try {
      localStorage.setItem(SETTINGS_STORAGE_KEY, JSON.stringify(settings));
      setSavedNotice(isVi ? 'Đã lưu cấu hình Workspace.' : 'Workspace settings saved.');
    } catch {
      setSavedNotice(isVi ? 'Không thể lưu cấu hình vào trình duyệt.' : 'Could not persist settings.');
    }
  }

  return (
    <div className="grid gap-4">
      <PageHeader
        eyebrow="WORKSPACE · ST-06"
        title={isVi ? 'Cài đặt không gian làm việc' : 'Workspace Settings'}
        description={isVi ? `Cấu hình ngôn ngữ, giao diện và tùy chọn biên dịch cho workspace ${workspaceId.slice(0, 8)}.` : `Preferences and compiler defaults for workspace ${workspaceId.slice(0, 8)}.`}
      />

      <Panel>
        <h2 className="text-base font-semibold mb-3">{isVi ? 'Ngôn ngữ & Giao diện' : 'Language & Appearance'}</h2>
        <PreferencesControls />
      </Panel>

      <Panel>
        <h2 className="text-base font-semibold mb-3">{isVi ? 'Tùy chọn biên dịch & Sinh mã' : 'Compiler & Generation Defaults'}</h2>
        <form className="grid gap-3 max-w-2xl" onSubmit={handleSave}>
          <FormField
            id={`${id}-profile`}
            label={isVi ? 'Architecture Profile mặc định' : 'Default Architecture Profile'}
            value={settings.defaultProfile}
            onValueChange={(v) => setSettings((s) => ({ ...s, defaultProfile: v }))}
          />
          <div className="flex flex-wrap gap-2">
            <Button
              type="button"
              size="sm"
              variant={settings.autoValidateOnSave ? 'primary' : 'secondary'}
              label={`${isVi ? 'Tự động kiểm tra IR khi lưu' : 'Auto-validate IR on save'}: ${settings.autoValidateOnSave ? 'ON' : 'OFF'}`}
              onActivate={() => setSettings((s) => ({ ...s, autoValidateOnSave: !s.autoValidateOnSave }))}
            />
            <Button
              type="button"
              size="sm"
              variant={settings.strictCleanRoomChecks ? 'primary' : 'secondary'}
              label={`${isVi ? 'Bắt buộc clean-room trước ZIP' : 'Require clean-room before ZIP'}: ${settings.strictCleanRoomChecks ? 'ON' : 'OFF'}`}
              onActivate={() => setSettings((s) => ({ ...s, strictCleanRoomChecks: !s.strictCleanRoomChecks }))}
            />
          </div>
          <StatusMessage kind="success" message={savedNotice} />
          <div>
            <Button type="submit" variant="primary" label={isVi ? 'Lưu cài đặt' : 'Save settings'} />
          </div>
        </form>
      </Panel>
    </div>
  );
}
