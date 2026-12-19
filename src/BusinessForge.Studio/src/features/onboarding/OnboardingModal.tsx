import type { Project } from '../../shared/api/session-api';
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
  return (
    <Modal
      open={open}
      title={mode === 'edit' ? 'Cập nhật cấu hình project' : 'Tạo project mới'}
      onClose={onClose}
    >
      <div className="grid gap-3" data-tour="onboarding-wizard">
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
