import { Button } from '../../shared/ui/Button';
import { Modal } from '../../shared/ui/Modal';

interface DraftDiscardDialogProps {
  action: 'back' | 'reload' | 'leave';
  returnFocus?: HTMLElement;
  onCancel: () => void;
  onDiscard: () => void;
}

export function DraftDiscardDialog({ action, returnFocus: _returnFocus, onCancel, onDiscard }: DraftDiscardDialogProps) {
  return (
    <Modal
      open
      title="Bản nháp chưa lưu"
      onClose={onCancel}
    >
      <div className="grid gap-4">
        <p className="text-sm text-[var(--bf-color-text-muted)]">
          {action === 'reload'
            ? 'Tải lại phiên bản đã lưu sẽ thay thế bản nháp hiện tại.'
            : action === 'back'
              ? 'Quay về Projects sẽ bỏ các chỉnh sửa chưa lưu.'
              : 'Rời bản nháp này sẽ bỏ các chỉnh sửa chưa lưu.'}
        </p>
        <div className="flex flex-wrap gap-3">
          <Button variant="secondary" label="Giữ bản nháp" onActivate={onCancel} />
          <Button variant="primary" label="Bỏ bản nháp" onActivate={onDiscard} />
        </div>
      </div>
    </Modal>
  );
}
