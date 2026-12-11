import { useEffect, useId, useRef } from 'react';

interface DraftDiscardDialogProps {
  action: 'back' | 'reload';
  onCancel: () => void;
  onDiscard: () => void;
}

export function DraftDiscardDialog({ action, onCancel, onDiscard }: DraftDiscardDialogProps) {
  const titleId = useId();
  const messageId = useId();
  const dialog = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const element = dialog.current;
    if (!element) return;
    const opener = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    element.showModal();
    return () => {
      if (element.open) element.close();
      if (opener?.isConnected) {
        opener.focus({ preventScroll: true });
      } else {
        document.querySelector<HTMLElement>('main h1, [data-tour="sidebar-nav"] button, main')?.focus?.({ preventScroll: true });
      }
    };
  }, []);

  function finish(callback: () => void) {
    dialog.current?.close();
    callback();
  }

  return (
    <dialog
      ref={dialog}
      className="draft-discard panel"
      aria-labelledby={titleId}
      aria-describedby={messageId}
      onCancel={event => { event.preventDefault(); finish(onCancel); }}
    >
      <h2 id={titleId}>Bản nháp chưa lưu</h2>
      <p id={messageId}>
        {action === 'back'
          ? 'Quay về Projects sẽ bỏ các chỉnh sửa chưa lưu.'
          : 'Tải lại phiên bản đã lưu sẽ thay thế bản nháp hiện tại.'}
      </p>
      <div className="draft-discard-actions">
        <button type="button" className="button-secondary" autoFocus onClick={() => finish(onCancel)}>
          Giữ bản nháp
        </button>
        <button type="button" onClick={() => finish(onDiscard)}>Bỏ bản nháp</button>
      </div>
    </dialog>
  );
}
