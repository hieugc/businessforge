import type { ReactNode } from 'react';
import { Modal } from '../Modal';
import './fullscreen-workspace.css';

export interface FullscreenWorkspaceOverlayProps {
  open: boolean;
  title: string;
  onClose: () => void;
  closeLabel?: string;
  headerActions?: ReactNode;
  footer?: ReactNode;
  children: ReactNode;
}

/**
 * Full-screen Figma/draw.io-style workspace dialog built on the shared Modal primitive.
 */
export function FullscreenWorkspaceOverlay({
  open,
  title,
  onClose,
  closeLabel = 'Đóng',
  headerActions,
  footer,
  children,
}: FullscreenWorkspaceOverlayProps) {
  if (!open) return null;
  return (
    <Modal
      open={open}
      title={title}
      onClose={onClose}
      closeLabel={closeLabel}
      closeOnBackdrop={false}
      className="bf-modal--fullscreen"
      headerActions={headerActions}
      footer={footer}
    >
      <div className="bf-fullscreen-workspace">{children}</div>
    </Modal>
  );
}
