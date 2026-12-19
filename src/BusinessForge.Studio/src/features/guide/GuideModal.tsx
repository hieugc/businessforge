import { useEffect, useRef, useState } from 'react';
import { Button } from '../../shared/ui/Button';
import type { GuideStep } from './guide-schema';
import { DEFAULT_GUIDE_SECTIONS } from './default-guide-sections';
import {
  computeCalloutPosition,
  resolveInitialSectionId,
  shouldCloseOnBackdropClick,
} from './guide-modal';
import type { CalloutPlacement, TargetRect } from './guide-modal';
import { UserGuideWorkbench } from './UserGuideWorkbench';

export interface GuideModalProps {
  open: boolean;
  contextTab?: string;
  onClose: () => void;
}

export function GuideModal({ open, contextTab, onClose }: GuideModalProps) {
  const dialogRef = useRef<HTMLDialogElement | null>(null);
  const openerRef = useRef<HTMLElement | null>(null);
  const wasOpenRef = useRef(false);
  const [activeStep, setActiveStep] = useState<GuideStep | undefined>(undefined);
  const [targetRect, setTargetRect] = useState<TargetRect | null>(null);
  const [callout, setCallout] = useState<CalloutPlacement | null>(null);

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

  useEffect(() => {
    if (!open || !activeStep?.targetSelector) {
      setTargetRect(null);
      setCallout(null);
      return;
    }
    const el = document.querySelector(activeStep.targetSelector);
    if (!el) {
      setTargetRect(null);
      setCallout(null);
      return;
    }
    el.scrollIntoView({ block: 'nearest', inline: 'nearest' });
    const rect = el.getBoundingClientRect();
    const measured: TargetRect = {
      top: rect.top,
      left: rect.left,
      width: rect.width,
      height: rect.height,
      bottom: rect.bottom,
      right: rect.right,
    };
    setTargetRect(measured);
    setCallout(
      computeCalloutPosition(measured, {
        width: window.innerWidth,
        height: window.innerHeight,
      })
    );
  }, [open, activeStep]);

  function closeGuide() {
    onClose();
  }

  const initialSectionId = resolveInitialSectionId(DEFAULT_GUIDE_SECTIONS, contextTab);

  return (
    <dialog
      ref={dialogRef}
      aria-modal="true"
      aria-labelledby="guide-modal-title"
      onCancel={(e) => {
        e.preventDefault();
        closeGuide();
      }}
      onMouseDown={(e) => {
        if (shouldCloseOnBackdropClick(e.target, dialogRef.current)) closeGuide();
      }}
      style={{
        width: 'min(1120px, 94vw)',
        maxHeight: '90vh',
        padding: 0,
        borderRadius: 'var(--bf-radius-lg, 12px)',
        border: '1px solid var(--bf-color-border, #dfe5ee)',
        boxShadow: 'var(--bf-shadow-2, 0 8px 24px rgb(21 41 68 / 14%))',
        background: 'var(--bf-color-surface, #ffffff)',
        color: 'var(--bf-color-text, #162239)',
        zIndex: 'var(--bf-z-dialog, 40)',
        overflow: 'auto',
      }}
    >
      {targetRect && callout?.mode === 'anchored' && (
        <div
          aria-hidden="true"
          style={{
            position: 'fixed',
            top: targetRect.top - 4,
            left: targetRect.left - 4,
            width: targetRect.width + 8,
            height: targetRect.height + 8,
            borderRadius: '8px',
            border: '3px solid var(--bf-color-focus, #3157a7)',
            pointerEvents: 'none',
            zIndex: 'var(--bf-z-dialog, 40)',
          }}
        />
      )}
      <div
        style={{
          display: 'flex',
          justifyContent: 'space-between',
          alignItems: 'center',
          padding: '12px 16px',
          borderBottom: '1px solid var(--bf-color-border, #dfe5ee)',
        }}
      >
        <h2 id="guide-modal-title" style={{ margin: 0, fontSize: '1.1rem' }}>Hướng dẫn sử dụng BusinessForge Studio</h2>
        <Button size="sm" variant="secondary" label="Đóng (Esc)" onActivate={closeGuide} />
      </div>
      {activeStep?.targetSelector && (
        <div
          role="status"
          style={{
            padding: '8px 16px',
            background: 'var(--bf-color-selected, #eaf1ff)',
            color: 'var(--bf-color-primary-hover, #244b9a)',
            fontSize: '13px',
          }}
        >
          {targetRect
            ? `Đang trỏ tới nút: ${activeStep.title} (${activeStep.targetSelector})`
            : `Nút mục tiêu (${activeStep.targetSelector}) hiện chưa hiển thị trên màn hình này.`}
        </div>
      )}
      {open ? (
        <UserGuideWorkbench
          initialSectionId={initialSectionId}
          onStepChange={setActiveStep}
          onBack={closeGuide}
        />
      ) : null}
    </dialog>
  );
}
