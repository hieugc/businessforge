import type { Project } from '../../shared/api/session-api';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import { Modal } from '../../shared/ui/Modal';
import { OnboardingWizard } from './OnboardingWizard';

export interface WizardCreatedResult {
  project: Project;
  enqueuedJobId?: string;
}

export interface OnboardingModalProps {
  open: boolean;
  token: string;
  mode?: 'create' | 'edit';
  initialProject?: Project;
  onClose: () => void;
  onCreated: (signal: AbortSignal, created?: WizardCreatedResult) => Promise<void>;
  onOpenStudio?: (project: Project) => void;
  onOpenTemplates?: () => void;
  onSignOut: () => void;
}

/** Accessible Modal hosting the streamlined project creation form. */
export function OnboardingModal({
  open,
  token,
  mode = 'create',
  initialProject,
  onClose,
  onCreated,
  onOpenStudio,
  onOpenTemplates,
  onSignOut,
}: OnboardingModalProps) {
  const { locale } = usePreferences();
  const isVi = locale === 'vi';
  return (
    <Modal
      open={open}
      title={mode === 'edit' ? (isVi ? 'Cập nhật cấu hình project' : 'Edit project settings') : (isVi ? 'Tạo project mới' : 'New project')}
      closeLabel={isVi ? 'Đóng' : 'Close'}
      onClose={onClose}
    >
      <div className="flex flex-col gap-3 w-full" data-tour="onboarding-wizard">
        {open ? (
          <OnboardingWizard
            key={`${mode}-${initialProject?.id ?? 'new'}`}
            token={token}
            mode={mode}
            initialProject={initialProject}
            onCreated={async (signal, created) => {
              await onCreated(signal, created);
              onClose();
            }}
            onOpenStudio={(project) => {
              onClose();
              onOpenStudio?.(project);
            }}
            onOpenTemplates={onOpenTemplates ? () => {
              onClose();
              onOpenTemplates();
            } : undefined}
            onSignOut={onSignOut}
          />
        ) : null}
      </div>
    </Modal>
  );
}
