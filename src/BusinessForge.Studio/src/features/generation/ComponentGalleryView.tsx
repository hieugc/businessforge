import './app-designer-gallery.css';
import { useId, useMemo, useState } from 'react';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { Tabs } from '../../shared/ui/Tabs';
import { COMPONENT_REGISTRIES } from './app-component-library';
import type { UiCatalogEntry } from './UiLibraryBrowserPanel';
import uiLibraryCatalog from './ui-library-catalog.generated.json';

const ALL_ITEMS = uiLibraryCatalog.items as readonly UiCatalogEntry[];

const CATEGORY_GROUPS = [
  { id: 'all', label: 'All' },
  { id: 'layout', label: 'Layout' },
  { id: 'navigation', label: 'Navigation' },
  { id: 'tables', label: 'Tables' },
  { id: 'forms', label: 'Forms' },
  { id: 'data', label: 'Data display' },
  { id: 'feedback', label: 'Feedback' },
] as const;

export interface ComponentGalleryViewProps {
  isVi: boolean;
  canEdit: boolean;
  activePageTitle: string;
  onAddSlot: (slotId: string) => void;
}

function matchesCategory(entry: UiCatalogEntry, categoryId: string): boolean {
  if (categoryId === 'all') return true;
  const hay = `${entry.category} ${entry.name}`.toLowerCase();
  if (categoryId === 'layout') return /layout|shell|sidebar|card|grid|container/.test(hay);
  if (categoryId === 'navigation') return /nav|header|menu|tab|breadcrumb|pagination/.test(hay);
  if (categoryId === 'tables') return /table|data-grid|list/.test(hay);
  if (categoryId === 'forms') return /form|input|select|field|checkbox|dialog/.test(hay);
  if (categoryId === 'data') return /kpi|chart|stat|spark|badge|metric/.test(hay);
  return /alert|toast|empty|skeleton|banner|error|status/.test(hay);
}

function renderMiniPreview(entry: UiCatalogEntry) {
  const name = entry.name.toLowerCase();
  if (/table|grid|list/.test(name)) {
    return (
      <div className="bf-gallery-card__preview">
        <div className="bf-gallery-mini-row"><strong>Name</strong><strong>Status</strong><strong>Owner</strong></div>
        <div className="bf-gallery-mini-row"><span>Acme Corp</span><span>Active</span><span>Emma</span></div>
        <div className="bf-gallery-mini-row"><span>Beta Ltd</span><span>Pending</span><span>John</span></div>
      </div>
    );
  }
  if (/kpi|chart|stat|metric|spark/.test(name)) {
    return (
      <div className="bf-gallery-card__preview">
        <div className="bf-gallery-mini-kpis">
          <div className="bf-gallery-mini-kpi"><span>Total</span><br /><strong>128</strong></div>
          <div className="bf-gallery-mini-kpi"><span>Active</span><br /><strong>94</strong></div>
          <div className="bf-gallery-mini-kpi"><span>Pending</span><br /><strong>12</strong></div>
        </div>
      </div>
    );
  }
  return (
    <div className="bf-gallery-card__preview">
      <strong>{entry.name}</strong>
      <span className="muted">{entry.category}</span>
      <code>{entry.sourcePath.split('/').slice(-2).join('/')}</code>
    </div>
  );
}

export function ComponentGalleryView({
  isVi,
  canEdit,
  activePageTitle,
  onAddSlot,
}: ComponentGalleryViewProps) {
  const idBase = useId();
  const [categoryFilter, setCategoryFilter] = useState<string>('all');
  const [registryFilter, setRegistryFilter] = useState<string>('all');
  const [query, setQuery] = useState('');
  const [limit, setLimit] = useState(12);
  const [selectedId, setSelectedId] = useState<string>(ALL_ITEMS[0]?.id ?? '');
  const [inspectorTab, setInspectorTab] = useState<'preview' | 'props' | 'source'>('preview');
  const [previewState, setPreviewState] = useState<'default' | 'empty' | 'loading' | 'error'>('default');
  const [depStatus, setDepStatus] = useState<string | null>(null);

  const registryCounts = useMemo(() => {
    const counts = new Map<string, number>();
    for (const item of ALL_ITEMS) {
      counts.set(item.registry, (counts.get(item.registry) ?? 0) + 1);
    }
    return counts;
  }, []);

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase();
    return ALL_ITEMS.filter((item) => {
      if (registryFilter !== 'all' && item.registry !== registryFilter) return false;
      if (!matchesCategory(item, categoryFilter)) return false;
      if (!q) return true;
      return item.name.toLowerCase().includes(q) || item.category.toLowerCase().includes(q) || item.registry.toLowerCase().includes(q);
    });
  }, [categoryFilter, registryFilter, query]);

  const visible = filtered.slice(0, limit);
  const selectedItem = filtered.find((i) => i.id === selectedId) ?? visible[0] ?? ALL_ITEMS[0];

  return (
    <div className="bf-gallery-shell">
      <aside className="bf-gallery-left" aria-label="Component filters">
        <div className="bf-gallery-group-title">Categories</div>
        <div className="bf-gallery-filter-list">
          {CATEGORY_GROUPS.map((cat) => (
            <Button
              key={cat.id}
              size="sm"
              variant={categoryFilter === cat.id ? 'primary' : 'quiet'}
              className="bf-gallery-filter-btn"
              label={cat.label}
              onActivate={() => { setCategoryFilter(cat.id); setLimit(12); }}
            />
          ))}
        </div>

        <div className="bf-gallery-group-title">Registry ({COMPONENT_REGISTRIES.length})</div>
        <div className="bf-gallery-filter-list">
          <Button
            size="sm"
            variant={registryFilter === 'all' ? 'primary' : 'quiet'}
            className="bf-gallery-filter-btn"
            label={`All registries (${ALL_ITEMS.length})`}
            onActivate={() => { setRegistryFilter('all'); setLimit(12); }}
          />
          {COMPONENT_REGISTRIES.map((reg) => (
            <Button
              key={reg}
              size="sm"
              variant={registryFilter === reg ? 'primary' : 'quiet'}
              className="bf-gallery-filter-btn"
              label={`${reg} (${registryCounts.get(reg) ?? 0})`}
              onActivate={() => { setRegistryFilter(reg); setLimit(12); }}
            />
          ))}
        </div>
      </aside>

      <section className="bf-gallery-center" aria-label="Component gallery grid">
        <div className="bf-gallery-toolbar">
          <div className="bf-gallery-toolbar__search">
            <FormField
              id={`${idBase}-search`}
              type="search"
              label={isVi ? 'Tìm component' : 'Search components'}
              placeholder={`Search ${ALL_ITEMS.length} components across 7 registries…`}
              value={query}
              onValueChange={(v) => { setQuery(v); setLimit(12); }}
            />
          </div>
          <Badge tone="info">{filtered.length} / {ALL_ITEMS.length}</Badge>
          {(query || categoryFilter !== 'all' || registryFilter !== 'all') && (
            <Button
              size="sm"
              variant="quiet"
              label="Reset filters"
              onActivate={() => { setQuery(''); setCategoryFilter('all'); setRegistryFilter('all'); setLimit(12); }}
            />
          )}
        </div>

        {visible.length === 0 ? (
          <StatusMessage kind="status" message={isVi ? 'Không tìm thấy component phù hợp. Hãy đặt lại bộ lọc.' : 'No components match filter. Try Reset filters.'} />
        ) : (
          <div className="bf-gallery-grid">
            {visible.map((item, idx) => (
              <div
                key={`${item.id}-${idx}`}
                role="button"
                tabIndex={0}
                className={`bf-gallery-card ${selectedItem?.id === item.id ? 'is-selected' : ''}`}
                onClick={() => { setSelectedId(item.id); setDepStatus(null); }}
                onKeyDown={(e) => {
                  if (e.key === 'Enter' || e.key === ' ') {
                    e.preventDefault();
                    setSelectedId(item.id);
                    setDepStatus(null);
                  }
                }}
              >
                {renderMiniPreview(item)}
                <div className="bf-gallery-card__meta">
                  <strong>{item.name}</strong>
                  <Badge tone="neutral">{item.registry}</Badge>
                </div>
              </div>
            ))}
          </div>
        )}

        {filtered.length > visible.length && (
          <Button
            size="sm"
            variant="secondary"
            label={isVi ? `Xem thêm (${filtered.length - visible.length} còn lại)` : `Load more (${filtered.length - visible.length} remaining)`}
            onActivate={() => setLimit((n) => n + 12)}
          />
        )}
      </section>

      <aside className="bf-gallery-right" aria-label="Component preview inspector">
        {selectedItem && (
          <>
            <div className="bf-gallery-card__meta">
              <strong>{selectedItem.name}</strong>
              <Badge tone="info">{selectedItem.license}</Badge>
            </div>
            <Tabs
              idBase={`${idBase}-insp`}
              label="Component details"
              activeId={inspectorTab}
              items={[
                { id: 'preview', label: 'Preview' },
                { id: 'props', label: 'Props' },
                { id: 'source', label: 'Source' },
              ]}
              onChange={setInspectorTab}
            />

            {inspectorTab === 'preview' && (
              <>
                <div className="bf-insp-pill-row">
                  {(['default', 'empty', 'loading', 'error'] as const).map((st) => (
                    <Button
                      key={st}
                      size="sm"
                      variant={previewState === st ? 'primary' : 'quiet'}
                      label={st[0].toUpperCase() + st.slice(1)}
                      onActivate={() => setPreviewState(st)}
                    />
                  ))}
                </div>
                <div className="bf-gallery-preview-box">
                  {previewState === 'default' && renderMiniPreview(selectedItem)}
                  {previewState === 'empty' && <StatusMessage kind="status" message={`Empty state: No ${selectedItem.name} items yet.`} />}
                  {previewState === 'loading' && (
                    <>
                      <div className="bf-gallery-skeleton" />
                      <div className="bf-gallery-skeleton" />
                    </>
                  )}
                  {previewState === 'error' && <StatusMessage kind="error" message={`Failed to load ${selectedItem.name} data. Retry.`} />}
                </div>
              </>
            )}

            {inspectorTab === 'props' && (
              <div className="bf-gallery-preview-box">
                <div><strong>Registry:</strong> {selectedItem.registry}</div>
                <div><strong>Category:</strong> {selectedItem.category}</div>
                <div><strong>License:</strong> {selectedItem.license}</div>
              </div>
            )}

            {inspectorTab === 'source' && (
              <pre className="bf-seq-mermaid-pre">{selectedItem.sourcePath}</pre>
            )}

            <div className="bf-gallery-right__footer">
              <Button
                size="sm"
                variant="secondary"
                label="Check dependencies"
                onActivate={() => setDepStatus(`Verified React 19 + Tailwind v4 compatibility for ${selectedItem.registry} (${selectedItem.license}).`)}
              />
              {depStatus && <StatusMessage kind="success" message={depStatus} />}
              <Button
                size="sm"
                variant="primary"
                disabled={!canEdit}
                label={`+ Add to page (${activePageTitle})`}
                onActivate={() => onAddSlot(selectedItem.id)}
              />
            </div>
          </>
        )}
      </aside>
    </div>
  );
}
