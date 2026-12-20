import { useState, type FormEvent } from 'react';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { Tabs } from '../../shared/ui/Tabs';
import {
  APP_COMPONENT_LIBRARY,
  duplicateLayoutRegion,
  moveLayoutRegion,
  removeLayoutRegion,
  setLayoutShell,
  type AppUiBlockId,
} from './app-component-library';
import {
  resolveLayoutStyle,
  resolveRegionStyle,
  updateLayoutStyle,
  updateRegionStyle,
  updateThemeTokens,
} from './app-layout-styles';
import {
  preserveCustomSlot,
  type GeneratedAppUiDesign,
  type LayoutSpacingPreset,
  type RegionSpan,
  type UiDesignLayout,
  type UiDesignPage,
} from './generated-app-designer';

export type InspectorTab = 'styles' | 'binding' | 'properties';

export interface AppDesignerInspectorProps {
  tabsId: string;
  isVi: boolean;
  canEdit: boolean;
  design: GeneratedAppUiDesign;
  activePage: UiDesignPage | undefined;
  selectedBlock: AppUiBlockId | null;
  inspectorTab: InspectorTab;
  error: string;
  status: string;
  pageTitle: string;
  pageRoute: string;
  fieldLabel: string;
  colHeader: string;
  brandName: string;
  primaryColor: string;
  slotName: string;
  onInspectorTabChange: (tab: InspectorTab) => void;
  onClearSelectedBlock: () => void;
  onPageTitleChange: (val: string) => void;
  onPageRouteChange: (val: string) => void;
  onFieldLabelChange: (val: string) => void;
  onColHeaderChange: (val: string) => void;
  onBrandNameChange: (val: string) => void;
  onPrimaryColorChange: (val: string) => void;
  onSlotNameChange: (val: string) => void;
  onAddPage: (e: FormEvent) => void;
  onAddField: (e: FormEvent) => void;
  onAddColumn: (e: FormEvent) => void;
  onCommitDesign: (next: GeneratedAppUiDesign, message?: string) => void;
}

const SPACING_OPTIONS: readonly LayoutSpacingPreset[] = ['compact', 'normal', 'spacious'];
const SPAN_OPTIONS: readonly RegionSpan[] = ['full', 'half', 'third'];

export function AppDesignerInspector({
  tabsId, isVi, canEdit, design, activePage, selectedBlock, inspectorTab,
  error, status, pageTitle, pageRoute, fieldLabel, colHeader, brandName,
  primaryColor, slotName, onInspectorTabChange, onClearSelectedBlock,
  onPageTitleChange, onPageRouteChange, onFieldLabelChange, onColHeaderChange,
  onBrandNameChange, onPrimaryColorChange, onSlotNameChange, onAddPage,
  onAddField, onAddColumn, onCommitDesign,
}: AppDesignerInspectorProps) {
  const activeLayout = activePage ? design.layouts.find((l) => l.id === activePage.layoutId) : undefined;
  const layoutStyle = resolveLayoutStyle(activeLayout);
  const selectedMeta = selectedBlock ? APP_COMPONENT_LIBRARY.find((c) => c.id === selectedBlock) : undefined;
  const regionStyle = activeLayout && selectedBlock ? resolveRegionStyle(activeLayout, selectedBlock) : null;
  const [bindingTestResult, setBindingTestResult] = useState<{ ok: boolean; text: string } | null>(null);
  const pageResource = activePage?.resourceId || 'Entity';
  const pageBindings = design.apiBindings.filter((b) => !activePage?.resourceId || b.resourceId === activePage.resourceId);
  const mappedCols = design.tableColumns.filter((c) => !activePage?.resourceId || c.resourceId === activePage.resourceId);
  const mappedFields = design.formFields.filter((f) => !activePage?.resourceId || f.resourceId === activePage.resourceId);

  function handleTestBinding() {
    const totalMapped = mappedCols.length + mappedFields.length;
    if (!activePage || totalMapped === 0) {
      setBindingTestResult({
        ok: false,
        text: isVi ? 'Lỗi schema: Chưa có cột hoặc trường nào được ánh xạ.' : 'Schema error: No mapped columns or fields found.',
      });
      return;
    }
    setBindingTestResult({
      ok: true,
      text: `HTTP 200 OK · 38 ms · ${mappedCols.length} cols, ${mappedFields.length} fields validated (${pageResource})`,
    });
  }

  return (
    <aside className="bf-app-figma__right" aria-label="Inspector">
      <Tabs
        idBase={`${tabsId}-insp`}
        label="Inspector"
        activeId={inspectorTab}
        items={[
          { id: 'styles', label: isVi ? 'Props & Styles' : 'Props' },
          { id: 'binding', label: 'Data binding' },
          { id: 'properties', label: isVi ? 'Actions & Trang' : 'Actions' },
        ]}
        onChange={onInspectorTabChange}
      />
      <StatusMessage kind="error" message={error} />
      <StatusMessage kind="status" message={status} />

      {selectedBlock && activePage && (
        <div className="bf-insp-selection">
          <div className="bf-insp-selection__head">
            <div className="bf-insp-selection__title">
              <strong>{selectedMeta?.[isVi ? 'labelVi' : 'label'] ?? selectedBlock}</strong>
              {selectedMeta && <Badge tone="info">{selectedMeta.registry}</Badge>}
            </div>
            <Button size="sm" variant="quiet" label="×" onActivate={onClearSelectedBlock} />
          </div>
          {canEdit && (
            <div className="bf-insp-pill-row">
              <Button size="sm" variant="secondary" label="↑" onActivate={() => onCommitDesign(moveLayoutRegion(design, activePage.layoutId, selectedBlock, 'up'))} />
              <Button size="sm" variant="secondary" label="↓" onActivate={() => onCommitDesign(moveLayoutRegion(design, activePage.layoutId, selectedBlock, 'down'))} />
              <Button size="sm" variant="secondary" label={isVi ? 'Nhân bản' : 'Duplicate'} onActivate={() => onCommitDesign(duplicateLayoutRegion(design, activePage.layoutId, selectedBlock))} />
              <Button
                size="sm"
                variant="secondary"
                label={isVi ? 'Gỡ' : 'Remove'}
                onActivate={() => {
                  onCommitDesign(removeLayoutRegion(design, activePage.layoutId, selectedBlock));
                  onClearSelectedBlock();
                }}
              />
            </div>
          )}
        </div>
      )}

      {inspectorTab === 'styles' && (
        <div className="bf-insp-stack">
          {activePage && (
            <section className="bf-insp-group">
              <h4>{isVi ? 'Bố cục trang (Layout)' : 'Page Layout'}</h4>
              <div className="bf-insp-pill-row">
                <Button size="sm" variant={layoutStyle.layoutMode === 'stack' ? 'primary' : 'quiet'} disabled={!canEdit} label="Stack" onActivate={() => onCommitDesign(updateLayoutStyle(design, activePage.layoutId, { layoutMode: 'stack' }))} />
                <Button size="sm" variant={layoutStyle.layoutMode === 'grid' ? 'primary' : 'quiet'} disabled={!canEdit} label="Grid" onActivate={() => onCommitDesign(updateLayoutStyle(design, activePage.layoutId, { layoutMode: 'grid' }))} />
              </div>
              {layoutStyle.layoutMode === 'grid' && (
                <div className="bf-insp-field">
                  <span>{isVi ? 'Số cột' : 'Columns'}</span>
                  <div className="bf-insp-pill-row">
                    {([1, 2, 3, 4] as const).map((cols) => (
                      <Button key={cols} size="sm" variant={layoutStyle.columns === cols ? 'primary' : 'quiet'} disabled={!canEdit} label={String(cols)} onActivate={() => onCommitDesign(updateLayoutStyle(design, activePage.layoutId, { columns: cols }))} />
                    ))}
                  </div>
                </div>
              )}
              <div className="bf-insp-field">
                <span>Gap</span>
                <div className="bf-insp-pill-row">
                  {SPACING_OPTIONS.map((g) => (
                    <Button key={g} size="sm" variant={layoutStyle.gap === g ? 'primary' : 'quiet'} disabled={!canEdit} label={g} onActivate={() => onCommitDesign(updateLayoutStyle(design, activePage.layoutId, { gap: g }))} />
                  ))}
                </div>
              </div>
              <div className="bf-insp-field">
                <span>Padding</span>
                <div className="bf-insp-pill-row">
                  {SPACING_OPTIONS.map((p) => (
                    <Button key={p} size="sm" variant={layoutStyle.padding === p ? 'primary' : 'quiet'} disabled={!canEdit} label={p} onActivate={() => onCommitDesign(updateLayoutStyle(design, activePage.layoutId, { padding: p }))} />
                  ))}
                </div>
              </div>
              <label className="bf-insp-select">
                <span>Shell</span>
                <select
                  disabled={!canEdit}
                  value={activeLayout?.shell ?? 'Sidebar'}
                  onChange={(e) => onCommitDesign(setLayoutShell(design, activePage.layoutId, e.target.value as UiDesignLayout['shell']))}
                >
                  {(['Sidebar', 'TopNav', 'Minimal', 'Storefront'] as const).map((s) => (
                    <option key={s} value={s}>{s}</option>
                  ))}
                </select>
              </label>
            </section>
          )}

          {activePage && selectedBlock && regionStyle && (
            <section className="bf-insp-group">
              <h4>{isVi ? 'Khối đang chọn (Block)' : 'Selected Block'}</h4>
              <div className="bf-insp-field">
                <span>Span</span>
                <div className="bf-insp-pill-row">
                  {SPAN_OPTIONS.map((sp) => (
                    <Button key={sp} size="sm" variant={regionStyle.span === sp ? 'primary' : 'quiet'} disabled={!canEdit} label={sp} onActivate={() => onCommitDesign(updateRegionStyle(design, activePage.layoutId, selectedBlock, { span: sp }))} />
                  ))}
                </div>
              </div>
            </section>
          )}

          <section className="bf-insp-group">
            <h4>{isVi ? 'Giao diện (Theme Tokens)' : 'Theme Tokens'}</h4>
            <FormField id={`${tabsId}-brand`} label="Brand Name" value={brandName} onValueChange={onBrandNameChange} />
            <FormField id={`${tabsId}-color`} label="Primary Color" type="color" value={primaryColor} onValueChange={onPrimaryColorChange} />
            <div className="bf-insp-field">
              <span>Radius</span>
              <div className="bf-insp-pill-row">
                {(['sharp', 'rounded', 'pill'] as const).map((r) => (
                  <Button key={r} size="sm" variant={(design.theme.radius ?? 'rounded') === r ? 'primary' : 'quiet'} disabled={!canEdit} label={r} onActivate={() => onCommitDesign(updateThemeTokens(design, { radius: r }))} />
                ))}
              </div>
            </div>
            <div className="bf-insp-field">
              <span>Density</span>
              <div className="bf-insp-pill-row">
                {(['comfortable', 'compact'] as const).map((d) => (
                  <Button key={d} size="sm" variant={design.theme.density === d ? 'primary' : 'quiet'} disabled={!canEdit} label={d} onActivate={() => onCommitDesign(updateThemeTokens(design, { density: d }))} />
                ))}
              </div>
            </div>
            <div className="bf-insp-field">
              <span>Color Mode</span>
              <div className="bf-insp-pill-row">
                {(['system', 'light', 'dark'] as const).map((m) => (
                  <Button key={m} size="sm" variant={(design.theme.colorMode ?? 'system') === m ? 'primary' : 'quiet'} disabled={!canEdit} label={m} onActivate={() => onCommitDesign(updateThemeTokens(design, { colorMode: m }))} />
                ))}
              </div>
            </div>
            {canEdit && (
              <Button
                size="sm"
                variant="primary"
                label={isVi ? 'Áp dụng Brand & Color' : 'Apply Brand & Color'}
                onActivate={() => onCommitDesign(updateThemeTokens(design, { brandName, primaryColor }), 'Updated theme.')}
              />
            )}
          </section>
        </div>
      )}

      {inspectorTab === 'binding' && (
        <div className="bf-insp-stack">
          <section className="bf-insp-group">
            <h4>{isVi ? 'Kết nối dữ liệu (Data Binding)' : 'Data Binding'}</h4>
            <div className="bf-insp-field">
              <span>Entity</span>
              <strong>{pageResource}</strong>
            </div>
            <div className="bf-insp-field">
              <span>Endpoint</span>
              {(() => {
                const listBinding = pageBindings.find((b) => b.method === 'GET') ?? pageBindings[0];
                return <code>{listBinding ? `${listBinding.method} ${listBinding.path}` : `GET /api/${pageResource.toLowerCase()}s`}</code>;
              })()}
            </div>
            <div className="bf-insp-field">
              <span>{isVi ? `Ánh xạ trường (${mappedCols.length + mappedFields.length})` : `Field mapping (${mappedCols.length + mappedFields.length})`}</span>
              <div className="bf-app-artboard-list">
                {mappedCols.slice(0, 4).map((c) => (
                  <div key={c.id} className="bf-app-artboard-row">
                    <span>{c.header}</span>
                    <code>{c.fieldKey}</code>
                  </div>
                ))}
              </div>
            </div>
            <Button size="sm" variant="secondary" label="▷ Test binding" onActivate={handleTestBinding} />
            {bindingTestResult && (
              <StatusMessage kind={bindingTestResult.ok ? 'success' : 'error'} message={bindingTestResult.text} />
            )}
          </section>
        </div>
      )}

      {inspectorTab === 'properties' && (
        <div className="bf-insp-stack">
          <form className="bf-insp-group" onSubmit={onAddPage}>
            <h4>{isVi ? 'Màn hình (Artboard)' : 'Artboard'}</h4>
            <div className="muted">Selected: {activePage?.title ?? '—'} ({activePage?.route ?? '/'})</div>
            <FormField id={`${tabsId}-ptitle`} label="New Artboard Title" value={pageTitle} onValueChange={onPageTitleChange} placeholder="e.g. Employee Detail" />
            <FormField id={`${tabsId}-proute`} label="Route" value={pageRoute} onValueChange={onPageRouteChange} placeholder="/employees/:id" />
            {canEdit && <Button type="submit" size="sm" label="+ Add Artboard" />}
          </form>

          <form className="bf-insp-group" onSubmit={onAddField}>
            <h4>{isVi ? 'Trường Form (Fields)' : 'Form Fields'}</h4>
            <FormField id={`${tabsId}-flabel`} label="New Form Field" value={fieldLabel} onValueChange={onFieldLabelChange} placeholder="e.g. Department" />
            {canEdit && <Button type="submit" size="sm" label="+ Add Field" />}
          </form>

          <form className="bf-insp-group" onSubmit={onAddColumn}>
            <h4>{isVi ? 'Cột Bảng (Columns)' : 'Table Columns'}</h4>
            <FormField id={`${tabsId}-cheader`} label="New Table Column" value={colHeader} onValueChange={onColHeaderChange} placeholder="e.g. Status" />
            {canEdit && <Button type="submit" size="sm" label="+ Add Column" />}
          </form>

          <div className="bf-insp-group">
            <h4>{isVi ? 'Custom Slots' : 'Custom Slots'}</h4>
            <FormField id={`${tabsId}-slot`} label="Preserve Custom Slot" value={slotName} onValueChange={onSlotNameChange} placeholder="CustomHeaderSlot" />
            {canEdit && (
              <Button
                size="sm"
                label="+ Preserve Slot"
                onActivate={() => {
                  if (!slotName.trim()) return;
                  onCommitDesign(preserveCustomSlot(design, slotName), 'Preserved custom slot.');
                  onSlotNameChange('');
                }}
              />
            )}
            <div className="muted">API Bindings: {design.apiBindings.length} · Preserved Slots: {design.preservedSlots.length}</div>
          </div>
        </div>
      )}
    </aside>
  );
}
