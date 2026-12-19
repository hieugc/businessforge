import {featureTours} from '../../shared/ui/feature-tour-steps';
import {usePreferences} from '../../shared/preferences/PreferencesProvider';
import { useEffect, useRef } from 'react';
import type { Project } from '../../shared/api/session-api';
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

/** Accessible <dialog> modal hosting the shared create/edit Process Panel. */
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
  const {locale}=usePreferences();
  const dialogRef = useRef<HTMLDialogElement | null>(null);
  const openerRef = useRef<HTMLElement | null>(null);
  const wasOpenRef = useRef(false);

  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) return;
    if (open) {
      if (!wasOpenRef.current) {
        openerRef.current = document.activeElement instanceof HTMLElement ? document.activeElement : null;
      }
      if (!dialog.open) dialog.showModal();
    } else if (wasOpenRef.current) {
      if (dialog.open) dialog.close();
      if (openerRef.current?.isConnected) openerRef.current.focus({ preventScroll: true });
      openerRef.current = null;
    }
    wasOpenRef.current = open;
  }, [open]);

  return (
    <dialog
      ref={dialogRef}
      aria-label="Wizard khởi tạo ứng dụng (Quick Start / Advanced)"
      onCancel={(event) => {
        event.preventDefault();
        onClose();
      }}
      onMouseDown={(event) => {
        if (event.target === dialogRef.current) onClose();
      }}
      style={{
        width: 'min(1040px, 95vw)',
        margin: 'auto',
        padding: 0,
        border: '1px solid var(--bf-color-border, #334155)',
        borderRadius: '14px',
        background: 'var(--bf-color-surface, #ffffff)',
        color: 'var(--bf-color-text, #162239)',
        boxShadow: 'var(--bf-shadow-2, 0 18px 42px rgb(0 0 0 / 28%))',
      }}
    >
      <div style={{ display: 'flex', justifyContent: 'flex-end', padding: '12px 16px 0' }}>
        <button
          type="button"
          className="bf-button bf-button--secondary bf-button--sm"
          onClick={onClose}
        >
          Đóng (Esc)
        </button>
      </div>
      <div style={{ padding: '4px 16px 16px' }} data-tour="onboarding-wizard">
        <details><summary>{locale==='en'?'Feature guide':'Hướng dẫn tính năng'}</summary>
          <ol>{featureTours.wizard.map(([id,vi,en])=><li key={id}>{locale==='en'?en:vi}</li>)}</ol>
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
    </dialog>
  );
}
