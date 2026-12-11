import { useEffect, useId, useRef } from 'react';
import type { ReactNode } from 'react';
import { Button } from './Button';

export interface ModalProps {
  open: boolean;
  title: string;
  onClose: () => void;
  children: ReactNode;
  footer?: ReactNode;
}

function restoreFocus(opener: HTMLElement | null) {
  if (opener?.isConnected) {
    opener.focus({ preventScroll: true });
    return;
  }
  const fallback = document.querySelector<HTMLElement>('main h1, [data-tour="sidebar-nav"] button, main');
  fallback?.focus?.({ preventScroll: true });
}

export function Modal({ open, title, onClose, children, footer }: ModalProps) {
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
    };
  }, [open]);

  return (
    <dialog
      ref={ref}
      aria-modal="true"
      aria-labelledby={titleId}
      onCancel={(e) => {
        e.preventDefault();
        onClose();
      }}
      onMouseDown={(e) => {
        if (e.target === ref.current) onClose();
      }}
      style={{
        width: 'min(720px, 92vw)',
        borderRadius: 'var(--bf-radius-lg, 12px)',
        border: '1px solid var(--bf-color-border, #dfe5ee)',
        padding: '20px',
        background: 'var(--bf-color-surface, #ffffff)',
        color: 'var(--bf-color-text, #162239)',
      }}
    >
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '12px' }}>
        <h2 id={titleId} style={{ margin: 0, fontSize: '1.1rem' }}>{title}</h2>
        <Button unstyled className="button-secondary" label="Đóng" onActivate={onClose} />
      </div>
      {open ? children : null}
      {open && footer ? <div style={{ marginTop: '12px' }}>{footer}</div> : null}
    </dialog>
  );
}
