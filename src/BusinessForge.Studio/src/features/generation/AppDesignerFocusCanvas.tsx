import type { CSSProperties } from 'react';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { APP_COMPONENT_LIBRARY, type AppUiBlockId } from './app-component-library';
import { layoutCssVars, resolveRegionStyle, spanToGridColumn } from './app-layout-styles';
import type {
  GeneratedAppUiDesign,
  UiDesignLayout,
  UiDesignPage,
} from './generated-app-designer';

export type DeviceViewport = 'desktop' | 'tablet' | 'mobile';

export interface AppDesignerFocusCanvasProps {
  isVi: boolean;
  canEdit: boolean;
  busy: boolean;
  design: GeneratedAppUiDesign;
  page: UiDesignPage;
  layout: UiDesignLayout | undefined;
  regions: readonly AppUiBlockId[];
  selectedBlock: AppUiBlockId | null;
  device: DeviceViewport;
  onSelectBlock: (blockId: AppUiBlockId) => void;
  onMoveBlock: (blockId: AppUiBlockId, direction: 'up' | 'down') => void;
  onDuplicateBlock: (blockId: AppUiBlockId) => void;
  onRemoveBlock: (blockId: AppUiBlockId) => void;
  onDropComponent: (blockId: AppUiBlockId) => void;
  onDropCustomSlot?: (slotId: string) => void;
  onMoveCustomSlot?: (slotId: string, direction: 'up' | 'down') => void;
  onRemoveCustomSlot?: (slotId: string) => void;
}

export function AppDesignerFocusCanvas({
  isVi, canEdit, busy, design, page, layout, regions, selectedBlock, device,
  onSelectBlock, onMoveBlock, onDuplicateBlock, onRemoveBlock, onDropComponent,
  onDropCustomSlot, onMoveCustomSlot, onRemoveCustomSlot,
}: AppDesignerFocusCanvasProps) {
  const vars = layoutCssVars(layout, design.theme);
  const cols = design.tableColumns.filter((c) => !page.resourceId || c.resourceId === page.resourceId);
  const fields = design.formFields.filter((f) => !page.resourceId || f.resourceId === page.resourceId);
  const widgets = design.dashboardWidgets.filter((w) => !page.resourceId || w.resourceId === page.resourceId);
  const colorModeClass = design.theme.colorMode === 'light' ? 'is-light-preview' : design.theme.colorMode === 'dark' ? 'is-dark-preview' : '';

  const gridStyle: CSSProperties = {
    display: 'grid',
    gridTemplateColumns: vars.columns > 1 ? `repeat(${vars.columns}, minmax(0, 1fr))` : 'minmax(0, 1fr)',
    gap: `${vars.gapPx}px`,
    padding: `${vars.paddingPx}px`,
    ['--bf-preview-radius' as string]: `${vars.radiusPx}px`,
    ['--bf-preview-primary' as string]: design.theme.primaryColor,
  };

  return (
    <div
      className="bf-focus-stage"
      role="region"
      aria-label={isVi ? 'Khu vực thiết kế trang' : 'Focus page canvas'}
      onDragOver={(e) => {
        if (
          e.dataTransfer.types.includes('application/x-bf-block') ||
          e.dataTransfer.types.includes('application/x-bf-ui-slot')
        ) {
          e.preventDefault();
        }
      }}
      onDrop={(e) => {
        const slotId = e.dataTransfer.getData('application/x-bf-ui-slot');
        if (slotId && onDropCustomSlot) {
          e.preventDefault();
          onDropCustomSlot(slotId);
          return;
        }
        const blockId = e.dataTransfer.getData('application/x-bf-block') as AppUiBlockId;
        if (blockId) {
          e.preventDefault();
          onDropComponent(blockId);
        }
      }}
    >
      <div className={`bf-focus-device is-${device} ${colorModeClass}`}>
        <div className="bf-focus-chrome">
          <div className="bf-focus-chrome__title">
            <strong>{page.title}</strong>
            <code>{page.route}</code>
          </div>
          <div className="bf-focus-chrome__meta">
            <Badge tone="info">{layout?.shell ?? 'Sidebar'}</Badge>
            <Badge tone="neutral">{design.theme.density}</Badge>
          </div>
        </div>

        <div className="bf-focus-grid" style={gridStyle}>
          {regions.map((blockId, idx) => {
            const regionStyle = resolveRegionStyle(layout, blockId);
            if (regionStyle.hidden) return null;
            const meta = APP_COMPONENT_LIBRARY.find((c) => c.id === blockId);
            const isSelected = selectedBlock === blockId;
            return (
              <div
                key={`${blockId}-${idx}`}
                className={`bf-focus-block ${isSelected ? 'is-selected' : ''}`}
                style={{ gridColumn: spanToGridColumn(regionStyle.span, vars.columns), borderRadius: `${vars.radiusPx}px` }}
                onClick={() => onSelectBlock(blockId)}
                role="button"
                tabIndex={0}
                onKeyDown={(e) => {
                  if (e.key === 'Enter' || e.key === ' ') {
                    e.preventDefault();
                    onSelectBlock(blockId);
                  }
                }}
              >
                {isSelected && (
                  <div className="bf-focus-floating-bar">
                    <span>{meta ? (isVi ? meta.labelVi : meta.label) : blockId}</span>
                    {canEdit && !busy && (
                      <div className="bf-focus-floating-bar__actions">
                        <Button size="sm" variant="quiet" label="↑" ariaLabel="Move up" onActivate={() => onMoveBlock(blockId, 'up')} />
                        <Button size="sm" variant="quiet" label="↓" ariaLabel="Move down" onActivate={() => onMoveBlock(blockId, 'down')} />
                        <Button size="sm" variant="quiet" label="Duplicate" onActivate={() => onDuplicateBlock(blockId)} />
                        <Button size="sm" variant="quiet" label="Remove" onActivate={() => onRemoveBlock(blockId)} />
                      </div>
                    )}
                  </div>
                )}

                <div className="bf-focus-block__inner">
                  {blockId === 'app-shell' && (
                    <div className="bf-preview-shell">
                      <span className="bf-preview-brand" style={{ background: design.theme.primaryColor }} />
                      <strong>{design.theme.brandName || 'Workspace'}</strong>
                      <span className="muted">{layout?.shell ?? 'Sidebar'} Navigation</span>
                    </div>
                  )}
                  {blockId === 'page-header' && (
                    <div className="bf-preview-header">
                      <div>
                        <h3>{page.title}</h3>
                        <small>{page.route}</small>
                      </div>
                      <span className="bf-preview-cta" style={{ background: design.theme.primaryColor }}>+ New</span>
                    </div>
                  )}
                  {blockId === 'tabs-bar' && (
                    <div className="bf-preview-tabs">
                      <span className="is-active">All</span>
                      <span>Active</span>
                      <span>Archived</span>
                    </div>
                  )}
                  {blockId === 'kpi-row' && (
                    <div className="bf-preview-kpis">
                      {(widgets.length > 0 ? widgets.slice(0, 3) : [{ id: '1', title: 'Total', span: 1 }, { id: '2', title: 'Active', span: 1 }, { id: '3', title: 'Pending', span: 1 }]).map((w, i) => (
                        <div key={w.id} className="bf-preview-kpi">
                          <small>{w.title}</small>
                          <strong>{[128, 94, 12][i % 3]}</strong>
                        </div>
                      ))}
                    </div>
                  )}
                  {blockId === 'filter-bar' && (
                    <div className="bf-preview-filter">
                      <span>{design.theme.searchPlaceholder || `Search ${page.resourceId || 'records'}…`}</span>
                      <Badge tone="neutral">Filter</Badge>
                    </div>
                  )}
                  {blockId === 'data-table' && (
                    <div className="bf-preview-table">
                      <div className="bf-preview-table__head">
                        {(cols.length > 0 ? cols.slice(0, 4) : [{ id: 'c1', header: 'ID' }, { id: 'c2', header: 'Name' }, { id: 'c3', header: 'Status' }]).map((c) => (
                          <span key={c.id}>{c.header}</span>
                        ))}
                      </div>
                      <div className="bf-preview-table__row">
                        {(cols.length > 0 ? cols.slice(0, 4) : [{ id: 'c1' }, { id: 'c2' }, { id: 'c3' }]).map((c, ci) => (
                          <span key={c.id}>{ci === 0 ? '#001' : ci === 1 ? 'Sample item' : 'Active'}</span>
                        ))}
                      </div>
                    </div>
                  )}
                  {blockId === 'form-drawer' && (
                    <div className="bf-preview-form">
                      {(fields.length > 0 ? fields.slice(0, 4) : [{ id: 'f1', label: 'Name', control: 'Text' }, { id: 'f2', label: 'Status', control: 'Select' }]).map((f) => (
                        <div key={f.id} className="bf-preview-field">
                          <small>{f.label}</small>
                          <div className="bf-preview-input">{f.control}</div>
                        </div>
                      ))}
                    </div>
                  )}
                  {(blockId === 'detail-card' || blockId === 'status-alert' || blockId === 'empty-state' ||
                    blockId === 'storefront-header' || blockId === 'category-menu' ||
                    blockId === 'hero-banner' || blockId === 'product-grid') && (
                    <div className="bf-preview-card">
                      <strong>{meta ? (isVi ? meta.labelVi : meta.label) : blockId}</strong>
                      <small>{meta?.description}</small>
                    </div>
                  )}
                </div>
              </div>
            );
          })}
          {(page.customSlots ?? []).map((slotId) => {
            const [reg, ...rest] = slotId.split(':');
            const label = rest.join(':') || slotId;
            return (
              <div key={slotId} className="bf-focus-block" style={{ gridColumn: '1 / -1' }}>
                <div className="bf-focus-block__inner flex items-center justify-between gap-2 p-3">
                  <div className="flex items-center gap-2 min-w-0">
                    <Badge tone="info">{reg}</Badge>
                    <strong className="text-xs truncate">{label}</strong>
                  </div>
                  {canEdit && (
                    <div className="flex items-center gap-1 shrink-0">
                      {onMoveCustomSlot && (
                        <>
                          <Button size="sm" variant="quiet" disabled={busy} label="↑" onActivate={() => onMoveCustomSlot(slotId, 'up')} />
                          <Button size="sm" variant="quiet" disabled={busy} label="↓" onActivate={() => onMoveCustomSlot(slotId, 'down')} />
                        </>
                      )}
                      {onRemoveCustomSlot && (
                        <Button size="sm" variant="quiet" disabled={busy} label="Remove" onActivate={() => onRemoveCustomSlot(slotId)} />
                      )}
                    </div>
                  )}
                </div>
              </div>
            );
          })}
        </div>
      </div>
    </div>
  );
}
