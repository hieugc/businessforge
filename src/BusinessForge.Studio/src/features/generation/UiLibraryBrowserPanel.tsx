import { useId, useMemo, useState } from 'react';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import type { ComponentRegistrySource } from './app-component-library';
import uiLibraryCatalog from './ui-library-catalog.generated.json';

export interface UiCatalogEntry {
  readonly id: string;
  readonly name: string;
  readonly registry: string;
  readonly category: string;
  readonly license: string;
  readonly sourcePath: string;
}

const ALL_ITEMS = uiLibraryCatalog.items as readonly UiCatalogEntry[];

export interface UiLibraryBrowserPanelProps {
  isVi: boolean;
  canEdit: boolean;
  registryFilter: 'all' | ComponentRegistrySource;
  onAddSlot: (slotId: string) => void;
}

/**
 * Searchable, paginated browser over all 1,481+ components scanned from the 7 downloaded UI libraries.
 */
export function UiLibraryBrowserPanel({
  isVi,
  canEdit,
  registryFilter,
  onAddSlot,
}: UiLibraryBrowserPanelProps) {
  const searchId = useId();
  const [query, setQuery] = useState('');
  const [limit, setLimit] = useState(24);

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase();
    return ALL_ITEMS.filter((item) => {
      if (registryFilter !== 'all' && item.registry !== registryFilter) return false;
      if (!q) return true;
      return (
        item.name.toLowerCase().includes(q) ||
        item.category.toLowerCase().includes(q) ||
        item.registry.toLowerCase().includes(q)
      );
    });
  }, [query, registryFilter]);

  const visible = filtered.slice(0, limit);

  return (
    <div className="border-t border-[var(--bf-color-border)] pt-3 grid gap-2">
      <div className="flex items-center justify-between gap-1">
        <strong className="text-[10px] uppercase tracking-wider text-[var(--bf-color-text-muted)]">
          {isVi ? `Thư viện 7 kho (${filtered.length})` : `7-Repo Catalog (${filtered.length})`}
        </strong>
      </div>
      <FormField
        id={searchId}
        type="search"
        label={isVi ? 'Tìm trong thư viện 7 kho' : 'Search 7-repo catalog'}
        placeholder={isVi ? `Tìm trong ${uiLibraryCatalog.total} component…` : `Search ${uiLibraryCatalog.total} components…`}
        value={query}
        onValueChange={(next) => {
          setQuery(next);
          setLimit(24);
        }}
      />
      <div className="grid gap-1">
        {visible.map((item, idx) => (
          <div
            key={`${item.id}-${idx}`}
            role="button"
            tabIndex={0}
            draggable={canEdit}
            onDragStart={(e) => e.dataTransfer.setData('application/x-bf-ui-slot', item.id)}
            onKeyDown={(e) => {
              if ((e.key === 'Enter' || e.key === ' ') && canEdit) {
                e.preventDefault();
                onAddSlot(item.id);
              }
            }}
            className="flex items-center justify-between gap-1 rounded border border-[var(--bf-color-border)] bg-[var(--bf-color-bg)] px-2 py-1 text-xs cursor-grab"
            title={`${item.registry} · ${item.category} (${item.license})\n${item.sourcePath}`}
          >
            <div className="min-w-0 flex flex-col">
              <span className="truncate font-medium text-[11px]">{item.name}</span>
              <span className="truncate text-[9px] text-[var(--bf-color-text-muted)]">{item.registry} · {item.category}</span>
            </div>
            {canEdit && (
              <Button size="sm" variant="quiet" label="+ Add" onActivate={() => onAddSlot(item.id)} />
            )}
          </div>
        ))}
      </div>
      {filtered.length > visible.length && (
        <Button
          size="sm"
          variant="secondary"
          label={isVi ? `Xem thêm (${filtered.length - visible.length})` : `Show more (${filtered.length - visible.length})`}
          onActivate={() => setLimit((prev) => prev + 24)}
        />
      )}
    </div>
  );
}
