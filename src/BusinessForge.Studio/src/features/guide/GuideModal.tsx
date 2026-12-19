import { useEffect, useState } from 'react';
import { Modal } from '../../shared/ui/Modal';
import type { GuideStep } from './guide-schema';
import { DEFAULT_GUIDE_SECTIONS } from './default-guide-sections';
import {
  computeCalloutPosition,
  resolveInitialSectionId,
} from './guide-modal';
import type { CalloutPlacement, TargetRect } from './guide-modal';
import { UserGuideWorkbench } from './UserGuideWorkbench';

export interface GuideModalProps {
  open: boolean;
  contextTab?: string;
  onClose: () => void;
}

export function GuideModal({ open, contextTab, onClose }: GuideModalProps) {
  const [activeStep, setActiveStep] = useState<GuideStep | undefined>(undefined);
  const [targetRect, setTargetRect] = useState<TargetRect | null>(null);
  const [callout, setCallout] = useState<CalloutPlacement | null>(null);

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

  const initialSectionId = resolveInitialSectionId(DEFAULT_GUIDE_SECTIONS, contextTab);

  return (
    <Modal
      open={open}
      title="Hướng dẫn sử dụng BusinessForge Studio"
      closeLabel="Đóng (Esc)"
      className="w-[min(1120px,94vw)] max-h-[90vh] p-0 overflow-auto"
      onClose={onClose}
    >
      {targetRect && callout?.mode === 'anchored' && (
        <div
          aria-hidden="true"
          className="pointer-events-none fixed z-40 rounded-lg border-[3px]"
          style={{
            top: targetRect.top - 4,
            left: targetRect.left - 4,
            width: targetRect.width + 8,
            height: targetRect.height + 8,
            borderColor: 'var(--bf-color-focus, #3157a7)',
          }}
        />
      )}
      {activeStep?.targetSelector && (
        <div
          role="status"
          className="px-4 py-2 text-[13px]"
          style={{
            background: 'var(--bf-color-selected, #eaf1ff)',
            color: 'var(--bf-color-primary-hover, #244b9a)',
          }}
        >
          {targetRect
            ? `Đang trỏ tới nút: ${activeStep.title} (${activeStep.targetSelector})`
            : `Nút mục tiêu (${activeStep.targetSelector}) hiện chưa hiển thị trên màn hình này.`}
        </div>
      )}
      <UserGuideWorkbench
        initialSectionId={initialSectionId}
        onStepChange={setActiveStep}
        onBack={onClose}
      />
    </Modal>
  );
}
