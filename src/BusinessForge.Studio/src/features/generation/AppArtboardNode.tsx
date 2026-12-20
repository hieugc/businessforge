import { memo } from 'react';
import { Handle, Position, type NodeProps } from '@xyflow/react';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import type { AppUiBlockId } from './app-component-library';
import type {
  UiDesignDashboardWidget,
  UiDesignFormField,
  UiDesignLayout,
  UiDesignPage,
  UiDesignTableColumn,
} from './generated-app-designer';

export interface AppArtboardNodeData extends Record<string, unknown> {
  page: UiDesignPage;
  shell: UiDesignLayout['shell'];
  regions: readonly AppUiBlockId[];
  selected: boolean;
  selectedBlock?: AppUiBlockId | null;
  mobileFrame: boolean;
  brandColor: string;
  widgets: readonly UiDesignDashboardWidget[];
  columns: readonly UiDesignTableColumn[];
  fields: readonly UiDesignFormField[];
  canEdit?: boolean;
  onSelectBlock?: (pageId: string, blockId: AppUiBlockId) => void;
  onDropComponent?: (pageId: string, blockId: AppUiBlockId) => void;
  onDropCustomSlot?: (pageId: string, slotId: string) => void;
  onMoveCustomSlot?: (pageId: string, slotId: string, dir: 'up' | 'down') => void;
  onRemoveCustomSlot?: (pageId: string, slotId: string) => void;
}

const VALID_BLOCKS = new Set<string>([
  'app-shell', 'page-header', 'tabs-bar', 'kpi-row', 'filter-bar',
  'data-table', 'detail-card', 'form-drawer', 'status-alert', 'empty-state',
  'storefront-header', 'category-menu', 'hero-banner', 'product-grid',
]);

/**
 * Figma-style Artboard ReactFlow node rendering an assembled standard application UI
 * driven directly by Business IR uiDesign (layout.shell, layout.regions, widgets, columns, fields).
 */
export const AppArtboardNode = memo(function AppArtboardNode({ data }: NodeProps) {
  const {
    page,
    shell,
    regions,
    selected,
    selectedBlock,
    mobileFrame,
    brandColor,
    widgets,
    columns,
    fields,
    canEdit,
    onSelectBlock,
    onDropComponent,
    onDropCustomSlot,
    onMoveCustomSlot,
    onRemoveCustomSlot,
  } = data as AppArtboardNodeData;

  function blockClass(id: AppUiBlockId) {
    const active = selected && selectedBlock === id;
    return `bf-app-artboard__section${active ? ' is-block-selected' : ''}`;
  }

  function renderBlock(blockId: AppUiBlockId) {
    return (
      <div
        key={blockId}
        role="button"
        tabIndex={0}
        className={blockClass(blockId)}
        onClick={() => onSelectBlock?.(page.id, blockId)}
        onKeyDown={(e) => {
          if (e.key === 'Enter' || e.key === ' ') {
            e.preventDefault();
            onSelectBlock?.(page.id, blockId);
          }
        }}
      >
        {renderBlockContent(blockId)}
      </div>
    );
  }

  function renderBlockContent(blockId: AppUiBlockId) {
    if (blockId === 'app-shell') {
      return (
        <div className="bf-app-mock-shell" style={{ borderLeft: shell === 'Sidebar' ? `18px solid ${brandColor}` : undefined }}>
          <div className="bf-app-mock-topbar">
            <span className="font-semibold truncate">{shell === 'Sidebar' ? 'Workspace' : page.title}</span>
            <span className="opacity-70">{shell}</span>
          </div>
        </div>
      );
    }

    if (blockId === 'page-header') {
      return (
        <div className="flex items-center justify-between gap-2">
          <div className="min-w-0">
            <div className="text-[11px] font-bold truncate">{page.title}</div>
            <div className="text-[9px] text-[var(--bf-color-text-muted)] truncate">{page.route}</div>
          </div>
          <span className="rounded px-1.5 py-0.5 text-[9px] font-semibold text-white shrink-0" style={{ background: brandColor }}>
            + New
          </span>
        </div>
      );
    }

    if (blockId === 'tabs-bar') {
      return (
        <div className="flex gap-1 border-b border-[var(--bf-color-border)] pb-1 text-[9px]">
          <span className="rounded px-1.5 py-0.5 font-semibold text-white" style={{ background: brandColor }}>Overview</span>
          <span className="px-1.5 py-0.5 text-[var(--bf-color-text-muted)]">Details</span>
          <span className="px-1.5 py-0.5 text-[var(--bf-color-text-muted)]">History</span>
        </div>
      );
    }

    if (blockId === 'kpi-row') {
      const kpis = widgets.length > 0
        ? widgets.slice(0, 3).map((w, i) => ({ id: w.id, title: w.title, val: String((i + 1) * 24) }))
        : [
            { id: 'k1', title: 'Total', val: '128' },
            { id: 'k2', title: 'Active', val: '94' },
            { id: 'k3', title: 'Pending', val: '12' },
          ];
      return (
        <div className="grid grid-cols-3 gap-1">
          {kpis.map((k) => (
            <div key={k.id} className="rounded border border-[var(--bf-color-border)] bg-[var(--bf-color-bg)] px-1.5 py-1">
              <div className="text-[8px] text-[var(--bf-color-text-muted)] truncate">{k.title}</div>
              <div className="text-[11px] font-bold">{k.val}</div>
            </div>
          ))}
        </div>
      );
    }

    if (blockId === 'filter-bar') {
      return (
        <div className="flex items-center gap-1.5">
          <div className="flex-1 rounded border border-[var(--bf-color-border)] bg-[var(--bf-color-bg)] px-2 py-0.5 text-[9px] text-[var(--bf-color-text-muted)]">
            Search {page.resourceId}…
          </div>
          <span className="rounded border border-[var(--bf-color-border)] px-1.5 py-0.5 text-[9px]">Filter</span>
        </div>
      );
    }

    if (blockId === 'data-table') {
      const cols = columns.slice(0, 4);
      return (
        <div className="rounded border border-[var(--bf-color-border)] bg-[var(--bf-color-bg)] overflow-hidden">
          <div className="grid grid-cols-4 gap-1 border-b border-[var(--bf-color-border)] bg-[var(--bf-color-surface)] px-1.5 py-1 text-[8px] font-bold uppercase text-[var(--bf-color-text-muted)]">
            {(cols.length > 0 ? cols : [{ id: 'c1', header: 'Name' }, { id: 'c2', header: 'Status' }, { id: 'c3', header: 'Owner' }, { id: 'c4', header: 'Updated' }]).map((c) => (
              <span key={c.id} className="truncate">{c.header}</span>
            ))}
          </div>
          {[1, 2].map((row) => (
            <div key={row} className="grid grid-cols-4 gap-1 border-b last:border-b-0 border-[var(--bf-color-border)] px-1.5 py-1 text-[9px]">
              <span className="truncate font-medium">Item #{row}</span>
              <span className="truncate text-[var(--bf-color-success)]">Active</span>
              <span className="truncate text-[var(--bf-color-text-muted)]">Admin</span>
              <span className="truncate text-[var(--bf-color-text-muted)]">Today</span>
            </div>
          ))}
        </div>
      );
    }

    if (blockId === 'detail-card') {
      return (
        <div className="grid grid-cols-2 gap-1 rounded border border-[var(--bf-color-border)] bg-[var(--bf-color-bg)] p-1.5 text-[9px]">
          <div><span className="text-[var(--bf-color-text-muted)]">Code:</span> <strong>#001</strong></div>
          <div><span className="text-[var(--bf-color-text-muted)]">State:</span> <strong>Ready</strong></div>
        </div>
      );
    }

    if (blockId === 'form-drawer') {
      const shownFields = fields.slice(0, 4);
      return (
        <div className="rounded border border-[var(--bf-color-border)] bg-[var(--bf-color-bg)] p-1.5">
          <div className="mb-1 flex items-center justify-between text-[9px] font-semibold">
            <span>Form ({fields.length} fields)</span>
            <span className="rounded px-1.5 py-0.5 text-[8px] text-white" style={{ background: brandColor }}>Save</span>
          </div>
          <div className="grid grid-cols-2 gap-1">
            {(shownFields.length > 0 ? shownFields : [{ id: 'f1', label: 'Name', control: 'Text' }, { id: 'f2', label: 'Active', control: 'Toggle' }]).map((f) => (
              <div key={f.id} className="rounded border border-[var(--bf-color-border)] bg-[var(--bf-color-surface)] px-1.5 py-0.5 text-[8px] flex justify-between">
                <span className="truncate">{f.label}</span>
                <span className="opacity-60">{f.control}</span>
              </div>
            ))}
          </div>
        </div>
      );
    }

    if (blockId === 'status-alert') {
      return (
        <div className="rounded border border-[var(--bf-color-primary)] bg-[var(--bf-color-info-bg)] px-2 py-1 text-[9px]">
          Synced with Business IR
        </div>
      );
    }

    if (blockId === 'storefront-header') {
      return (
        <div className="flex items-center justify-between gap-1.5 rounded px-2 py-1.5 text-[9px] text-white" style={{ background: brandColor }}>
          <strong className="truncate">STORE</strong>
          <span className="rounded bg-white/20 px-1.5 py-0.5">Categories</span>
          <span className="flex-1 rounded bg-white px-1.5 py-0.5 text-[8px] text-slate-600 truncate">Search products…</span>
          <span>Cart (0)</span>
        </div>
      );
    }

    if (blockId === 'category-menu') {
      return (
        <div className="grid grid-cols-3 gap-1 rounded border border-[var(--bf-color-border)] bg-[var(--bf-color-bg)] p-1.5 text-[8px]">
          <span className="truncate">Phones &amp; Tablets</span>
          <span className="truncate">Laptops</span>
          <span className="truncate">Accessories</span>
        </div>
      );
    }

    if (blockId === 'hero-banner') {
      return (
        <div className="rounded border border-[var(--bf-color-border)] p-2 text-center text-[9px]" style={{ background: `color-mix(in srgb, ${brandColor} 16%, transparent)` }}>
          <strong>Hero Banner · Flash Deals</strong>
          <div className="text-[8px] opacity-75">Featured promotions &amp; carousel</div>
        </div>
      );
    }

    if (blockId === 'product-grid') {
      return (
        <div className="grid grid-cols-3 gap-1">
          {['Flagship Pro', 'Ultrabook X', 'Smart Watch'].map((prod, idx) => (
            <div key={prod} className="rounded border border-[var(--bf-color-border)] bg-[var(--bf-color-bg)] p-1 text-[8px]">
              <div className="font-semibold truncate">{prod}</div>
              <div className="font-bold" style={{ color: brandColor }}>{(idx + 1) * 9}.990.000đ</div>
            </div>
          ))}
        </div>
      );
    }

    return (
      <div className="rounded border border-dashed border-[var(--bf-color-border)] p-2 text-center text-[9px] text-[var(--bf-color-text-muted)]">
        No {page.resourceId} records yet · <Button unstyled label="Create" onActivate={() => onSelectBlock?.(page.id, blockId)} />
      </div>
    );
  }

  return (
    <div
      role="region"
      aria-label={`Artboard ${page.title}`}
      className={`bf-app-artboard${selected ? ' is-selected' : ''}${mobileFrame ? ' is-mobile' : ''}`}
      data-artboard-id={page.id}
      onDragOver={(e) => {
        if (!canEdit) return;
        e.preventDefault();
        e.dataTransfer.dropEffect = 'copy';
      }}
      onDrop={(e) => {
        if (!canEdit) return;
        const slotId = e.dataTransfer.getData('application/x-bf-ui-slot');
        if (slotId && onDropCustomSlot) {
          e.preventDefault();
          e.stopPropagation();
          onDropCustomSlot(page.id, slotId);
          return;
        }
        const blockId = e.dataTransfer.getData('application/x-bf-ui-component');
        if (onDropComponent && VALID_BLOCKS.has(blockId)) {
          e.preventDefault();
          e.stopPropagation();
          onDropComponent(page.id, blockId as AppUiBlockId);
        }
      }}
    >
      <Handle type="target" position={Position.Left} className="bf-erd-handle" />
      <div className="bf-app-artboard__header" style={{ borderTop: `3px solid ${brandColor}` }}>
        <div className="min-w-0">
          <strong className="block truncate">{page.title}</strong>
          <small className="block truncate opacity-75">{page.route}</small>
        </div>
        <Badge tone={selected ? 'info' : 'neutral'}>{shell}</Badge>
      </div>

      <div className="bf-app-artboard__body">
        {regions.map((blockId) => (
          <div
            key={blockId}
            role="button"
            tabIndex={0}
            className={blockClass(blockId)}
            onClick={() => onSelectBlock?.(page.id, blockId)}
            onKeyDown={(e) => {
              if (e.key === 'Enter' || e.key === ' ') {
                e.preventDefault();
                onSelectBlock?.(page.id, blockId);
              }
            }}
          >
            {renderBlock(blockId)}
          </div>
        ))}
        {(page.customSlots ?? []).length > 0 && (
          <div className="grid gap-1 pt-1 border-t border-[var(--bf-color-border)]">
            <div className="text-[9px] font-bold uppercase text-[var(--bf-color-text-muted)]">
              Library Components ({page.customSlots?.length})
            </div>
            {(page.customSlots ?? []).map((slotId) => {
              const [reg, ...rest] = slotId.split(':');
              const label = rest.join(':') || slotId;
              return (
                <div key={slotId} className="flex items-center justify-between gap-1 rounded border border-[var(--bf-color-border)] bg-[var(--bf-color-bg)] px-1.5 py-1 text-[9px]">
                  <div className="flex items-center gap-1 min-w-0">
                    <Badge tone="info">{reg}</Badge>
                    <span className="truncate font-medium">{label}</span>
                  </div>
                  {canEdit && (
                    <div className="flex items-center gap-0.5 shrink-0">
                      {onMoveCustomSlot && (
                        <>
                          <Button size="sm" variant="quiet" label="↑" onActivate={() => onMoveCustomSlot(page.id, slotId, 'up')} />
                          <Button size="sm" variant="quiet" label="↓" onActivate={() => onMoveCustomSlot(page.id, slotId, 'down')} />
                        </>
                      )}
                      {onRemoveCustomSlot && (
                        <Button size="sm" variant="quiet" label="×" onActivate={() => onRemoveCustomSlot(page.id, slotId)} />
                      )}
                    </div>
                  )}
                </div>
              );
            })}
          </div>
        )}
      </div>
      <Handle type="source" position={Position.Right} className="bf-erd-handle" />
    </div>
  );
});
