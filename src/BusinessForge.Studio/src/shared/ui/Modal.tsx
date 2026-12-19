import { useEffect, useId, useRef } from 'react';
import type { ReactNode } from 'react';
import { Button } from './Button';

export interface ModalProps {
  open: boolean;
  title: string;
  onClose: () => void;
  children: ReactNode;
  footer?: ReactNode;
  className?: string;
  headerActions?: ReactNode;
  closeLabel?: string;
  closeOnBackdrop?: boolean;
}

function restoreFocus(opener: HTMLElement | null) {
  if (opener?.isConnected) {
    opener.focus({ preventScroll: true });
    return;
  }
  const fallback = document.querySelector<HTMLElement>('main h1, [data-tour="sidebar-nav"] button, main');
  fallback?.focus?.({ preventScroll: true });
}

export function Modal({
  open, title, onClose, children, footer, className, headerActions, closeLabel = 'Đóng', closeOnBackdrop = true,
}: ModalProps) {
  const ref = useRef<HTMLDialogElement | null>(null);
  const openerRef = useRef<HTMLElement | null>(null);
  const wasOpenRef = useRef(false);
  const titleId = useId();

  useEffect(() => {
    const el = ref.current;
    if (!el) return;
    if (open) {
      if (!wasOpenRef.current) {
        openerRef.current = document.activeElement instanceof HTMLElement ? document.activeElement : null;
      }
      if (!el.open) el.showModal();
    } else if (wasOpenRef.current) {
      if (el.open) el.close();
      restoreFocus(openerRef.current);
      openerRef.current = null;
    }
    wasOpenRef.current = open;
    return () => {
      if (el.open) el.close();
      if (open && !el.isConnected) restoreFocus(openerRef.current);
    };
  }, [open]);

  return (
    <dialog
      ref={ref}
      className={className ? `bf-modal rounded-xl shadow-2xl backdrop:bg-slate-950/60 ${className}` : 'bf-modal rounded-xl shadow-2xl backdrop:bg-slate-950/60'}
      aria-modal="true"
      aria-labelledby={titleId}
      onCancel={(e) => {
        e.preventDefault();
        onClose();
      }}
      onMouseDown={(e) => {
        if (closeOnBackdrop && e.target === ref.current) onClose();
      }}
    >
      <div className="bf-modal__header">
        <h2 id={titleId}>{title}</h2>
        {headerActions}
        <Button variant="quiet" size="sm" label={closeLabel} onActivate={onClose} />
      </div>
      {open ? <div className="bf-modal__body">{children}</div> : null}
      {open && footer ? <div className="bf-modal__footer">{footer}</div> : null}
    </dialog>
  );
}
