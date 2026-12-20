import { useState } from 'react';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { Modal } from '../../shared/ui/Modal';
import { AppDesignerVisualPreview } from './AppDesignerVisualPreview';
import type { GeneratedAppUiDesign, UiDesignScreenflowEdge } from './generated-app-designer';

export interface AppPrototypeModalProps {
  open: boolean;
  design: GeneratedAppUiDesign;
  screenflows: readonly UiDesignScreenflowEdge[];
  initialPageId?: string;
  isVi: boolean;
  onClose: () => void;
}

/** Interactive click-through prototype runner for Screenflow transitions. */
export function AppPrototypeModal({
  open,
  design,
  screenflows,
  initialPageId,
  isVi,
  onClose,
}: AppPrototypeModalProps) {
  const [currentPageId, setCurrentPageId] = useState(initialPageId || design.pages[0]?.id || '');
  const activePage = design.pages.find((p) => p.id === currentPageId) ?? design.pages[0];
  const outgoing = screenflows.filter((e) => e.fromPageId === activePage?.id);

  return (
    <Modal
      open={open}
      title={isVi ? 'Chạy thử Prototype (Screenflow)' : 'Interactive Screenflow Prototype'}
      className="w-[min(1040px,94vw)] max-h-[90vh]"
      onClose={onClose}
    >
      <div className="grid gap-4">
        <div className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-[var(--bf-color-border)] bg-[var(--bf-color-bg)] p-3">
          <div className="flex flex-wrap items-center gap-2">
            <Badge tone="info">{activePage?.title ?? 'No Page'}</Badge>
            <code className="text-xs">{activePage?.route ?? '/'}</code>
          </div>
          <div className="flex flex-wrap items-center gap-2">
            {outgoing.length > 0 ? outgoing.map((edge) => {
              const target = design.pages.find((p) => p.id === edge.toPageId);
              return (
                <Button
                  key={edge.id}
                  size="sm"
                  variant="primary"
                  label={`${edge.label || edge.trigger} → ${target?.title ?? edge.toPageId}`}
                  onActivate={() => setCurrentPageId(edge.toPageId)}
                />
              );
            }) : (
              <span className="text-xs text-[var(--bf-color-text-muted)]">
                {isVi ? 'Chưa có Screenflow đi ra từ màn hình này.' : 'No outgoing Screenflow transitions from this screen.'}
              </span>
            )}
          </div>
        </div>

        <AppDesignerVisualPreview
          design={{
            ...design,
            pages: activePage ? [activePage] : design.pages,
          }}
          activeSection={activePage?.id ?? 'pages'}
          isVi={isVi}
        />
      </div>
    </Modal>
  );
}
