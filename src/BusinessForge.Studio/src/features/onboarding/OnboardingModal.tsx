import { featureTours } from '../../shared/ui/feature-tour-steps';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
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

/** Accessible Modal hosting the shared create/edit Process Panel. */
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

  return (
    <Modal
      open={open}
      title="Wizard khởi tạo ứng dụng (Quick Start / Advanced)"
      onClose={onClose}
    >
      <div className="grid gap-3" data-tour="onboarding-wizard">
        <details className="text-xs text-[var(--bf-color-text-muted)]">
          <summary className="cursor-pointer font-medium">
            {locale === 'en' ? 'Feature guide' : 'Hướng dẫn tính năng'}
          </summary>
          <ol className="mt-1 list-decimal pl-5">
            {featureTours.wizard.map(([id, vi, en]) => (
              <li key={id}>{locale === 'en' ? en : vi}</li>
            ))}
          </ol>
        </details>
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
