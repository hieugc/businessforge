import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import {
  APP_COMPONENT_LIBRARY,
  COMPONENT_REGISTRIES,
  type AppComponentGroup,
  type AppUiBlockId,
  type ComponentRegistrySource,
} from './app-component-library';
import { resolveRegionStyle } from './app-layout-styles';
import { UiLibraryBrowserPanel } from './UiLibraryBrowserPanel';
import type {
  GeneratedAppUiDesign,
  UiDesignLayout,
  UiDesignPage,
} from './generated-app-designer';

export type LeftRailTab = 'pages' | 'components' | 'layers' | 'flows';

const COMPONENT_GROUPS: readonly AppComponentGroup[] = ['Layout & Shell', 'Data Display', 'Forms & Filters', 'Feedback', 'Storefront'];

export interface AppDesignerLeftRailProps {
  isVi: boolean;
  canEdit: boolean;
  busy: boolean;
  open: boolean;
  railTab: LeftRailTab;
  design: GeneratedAppUiDesign;
  activePage: UiDesignPage | undefined;
  activeLayout: UiDesignLayout | undefined;
  activeRegions: readonly AppUiBlockId[];
  selectedBlock: AppUiBlockId | null;
  registryFilter: 'all' | ComponentRegistrySource;
  onSelectRailTab: (tab: LeftRailTab) => void;
  onToggleOpen: () => void;
  onSelectPage: (pageId: string) => void;
  onEnterFocus: (pageId: string) => void;
  onSelectBlock: (blockId: AppUiBlockId) => void;
  onAddComponent: (blockId: AppUiBlockId) => void;
  onAddCustomSlot: (slotId: string) => void;
  onToggleRegionHidden: (blockId: AppUiBlockId) => void;
  onRegistryFilterChange: (filter: 'all' | ComponentRegistrySource) => void;
  onRemoveScreenflow: (edgeId: string) => void;
}

export function AppDesignerLeftRail({
  isVi, canEdit, busy, open, railTab, design, activePage, activeLayout, activeRegions,
  selectedBlock, registryFilter, onSelectRailTab, onToggleOpen, onSelectPage, onEnterFocus,
  onSelectBlock, onAddComponent, onAddCustomSlot, onToggleRegionHidden, onRegistryFilterChange, onRemoveScreenflow,
}: AppDesignerLeftRailProps) {
  const screenflows = design.screenflows ?? [];
  const filteredLibrary = APP_COMPONENT_LIBRARY.filter(
    (c) => registryFilter === 'all' || c.registry === registryFilter,
  );

  function activateRail(tab: LeftRailTab) {
    if (open && railTab === tab) {
      onToggleOpen();
    } else {
      onSelectRailTab(tab);
      if (!open) onToggleOpen();
    }
  }

  return (
    <div className="bf-app-rail-shell">
      <nav className="bf-app-icon-rail" aria-label={isVi ? 'Thanh công cụ trái' : 'Designer rail'}>
        <Button size="sm" variant={open && railTab === 'pages' ? 'primary' : 'quiet'} icon="folder" ariaLabel="Pages" label="" onActivate={() => activateRail('pages')} />
        <Button size="sm" variant={open && railTab === 'components' ? 'primary' : 'quiet'} icon="plus" ariaLabel="Components" label="" onActivate={() => activateRail('components')} />
        <Button size="sm" variant={open && railTab === 'layers' ? 'primary' : 'quiet'} icon="layers" ariaLabel="Layers" label="" onActivate={() => activateRail('layers')} />
        <Button size="sm" variant={open && railTab === 'flows' ? 'primary' : 'quiet'} icon="workflow" ariaLabel="Screenflows" label="" onActivate={() => activateRail('flows')} />
      </nav>

      {open && (
        <aside className="bf-app-figma__left" aria-label={isVi ? 'Bảng thành phần' : 'Designer drawer'}>
          {railTab === 'pages' && (
            <section className="bf-app-drawer-section">
              <div className="bf-app-drawer-heading">
                <strong>{isVi ? `Màn hình (${design.pages.length})` : `Artboards (${design.pages.length})`}</strong>
                <Badge tone="info">{design.pages.length}</Badge>
              </div>
              <div className="bf-app-artboard-list">
                {design.pages.map((page) => (
                  <div key={page.id} className="bf-app-artboard-row">
                    <Button
                      size="sm"
                      variant={page.id === activePage?.id ? 'primary' : 'quiet'}
                      label={`${page.title} (${page.route})`}
                      onActivate={() => onSelectPage(page.id)}
                    />
                    <Button
                      size="sm"
                      variant="quiet"
                      icon="grid"
                      ariaLabel={isVi ? 'Sửa chi tiết' : 'Focus editor'}
                      label=""
                      onActivate={() => onEnterFocus(page.id)}
                    />
                  </div>
                ))}
              </div>
            </section>
          )}

          {railTab === 'components' && (
            <section className="bf-app-drawer-section">
              <div className="bf-app-drawer-heading">
                <strong>{isVi ? 'Component hệ thống' : 'System Components'}</strong>
              </div>
              <div className="bf-app-registry-pills">
                <Button size="sm" variant={registryFilter === 'all' ? 'primary' : 'quiet'} label="All" onActivate={() => onRegistryFilterChange('all')} />
                {COMPONENT_REGISTRIES.map((reg) => (
                  <Button key={reg} size="sm" variant={registryFilter === reg ? 'primary' : 'quiet'} label={reg} onActivate={() => onRegistryFilterChange(reg)} />
                ))}
              </div>
              {COMPONENT_GROUPS.map((group) => {
                const items = filteredLibrary.filter((c) => c.group === group);
                if (items.length === 0) return null;
                return (
                  <div key={group} className="bf-app-comp-group">
                    <span className="bf-app-comp-group__title">{isVi ? items[0].groupVi : group}</span>
                    {items.map((item) => (
                      <div
                        key={item.id}
                        role="button"
                        tabIndex={0}
                        className="bf-app-comp-card"
                        draggable={canEdit && !busy}
                        onDragStart={(e) => {
                          e.dataTransfer.setData('application/x-bf-block', item.id);
                          e.dataTransfer.setData('application/x-bf-ui-component', item.id);
                          e.dataTransfer.effectAllowed = 'copy';
                        }}
                        onKeyDown={(e) => {
                          if ((e.key === 'Enter' || e.key === ' ') && canEdit && !busy) {
                            e.preventDefault();
                            onAddComponent(item.id);
                          }
                        }}
                      >
                        <div>
                          <strong>{isVi ? item.labelVi : item.label}</strong>
                          <small>{item.registry}</small>
                        </div>
                        <Button
                          size="sm"
                          variant="quiet"
                          disabled={!canEdit || busy}
                          label="+ Add"
                          onActivate={() => onAddComponent(item.id)}
                        />
                      </div>
                    ))}
                  </div>
                );
              })}
              <UiLibraryBrowserPanel
                isVi={isVi}
                canEdit={canEdit && !busy}
                registryFilter={registryFilter}
                onAddSlot={onAddCustomSlot}
              />
            </section>
          )}

          {railTab === 'layers' && (
            <section className="bf-app-drawer-section">
              <div className="bf-app-drawer-heading">
                <strong>{isVi ? 'Cây lớp (Layers)' : 'Page Layers'}</strong>
                <Badge tone="neutral">{activeRegions.length}</Badge>
              </div>
              <div className="bf-app-artboard-list">
                {activeRegions.map((blockId, index) => {
                  const meta = APP_COMPONENT_LIBRARY.find((c) => c.id === blockId);
                  const regionStyle = resolveRegionStyle(activeLayout, blockId);
                  return (
                    <div key={`${blockId}-${index}`} className="bf-app-artboard-row">
                      <Button
                        size="sm"
                        variant={selectedBlock === blockId ? 'primary' : 'quiet'}
                        label={meta ? (isVi ? meta.labelVi : meta.label) : blockId}
                        onActivate={() => onSelectBlock(blockId)}
                      />
                      <Button
                        size="sm"
                        variant="quiet"
                        disabled={!canEdit || busy}
                        label={regionStyle.hidden ? 'Show' : 'Hide'}
                        onActivate={() => onToggleRegionHidden(blockId)}
                      />
                    </div>
                  );
                })}
              </div>
            </section>
          )}

          {railTab === 'flows' && (
            <section className="bf-app-drawer-section">
              <div className="bf-app-drawer-heading">
                <strong>{isVi ? `Luồng màn hình (${screenflows.length})` : `Screenflows (${screenflows.length})`}</strong>
              </div>
              {screenflows.length === 0 ? (
                <p className="muted">{isVi ? 'Chưa có kết nối màn hình.' : 'No screenflow edges yet.'}</p>
              ) : (
                <div className="bf-app-screenflow-list">
                  {screenflows.map((edge) => (
                    <div key={edge.id} className="bf-app-screenflow-item">
                      <span>{edge.fromPageId} → {edge.toPageId}</span>
                      {canEdit && !busy && (
                        <Button size="sm" variant="quiet" label="×" ariaLabel="Remove flow" onActivate={() => onRemoveScreenflow(edge.id)} />
                      )}
                    </div>
                  ))}
                </div>
              )}
            </section>
          )}
        </aside>
      )}
    </div>
  );
}
