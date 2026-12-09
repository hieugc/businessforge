import { useEffect, useRef } from 'react';
import type { ReactNode } from 'react';

export interface ModalProps {
  open: boolean;
  title: string;
  onClose: () => void;
  children: ReactNode;
}

export function Modal({ open, title, onClose, children }: ModalProps) {
  const ref = useRef<HTMLDialogElement | null>(null);

  useEffect(() => {
    const el = ref.current;
    if (!el) return;
    if (open && !el.open) el.showModal();
    else if (!open && el.open) el.close();
  }, [open]);

  if (!open) return null;

  return (
    <dialog
      ref={ref}
      aria-modal="true"
      aria-label={title}
      onCancel={(e) => {
        e.preventDefault();
        onClose();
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
        <strong>{title}</strong>
        <button type="button" className="button-secondary" onClick={onClose}>
          Đóng
        </button>
      </div>
      {children}
    </dialog>
  );
}
