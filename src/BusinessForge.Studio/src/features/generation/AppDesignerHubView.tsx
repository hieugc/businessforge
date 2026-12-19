import { useId, useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { DataTable } from '../../shared/ui/DataTable';
import { FormField } from '../../shared/ui/FormField';
import { FullscreenWorkspaceOverlay } from '../../shared/ui/studio-shell/FullscreenWorkspaceOverlay';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { Tabs } from '../../shared/ui/Tabs';
import { buildAppDesignerColumns } from './app-designer-columns';
import { AppDesignerVisualPreview } from './AppDesignerVisualPreview';
import {
  deriveDefaultUiDesign,
  preserveCustomSlot,
  updateUiDesignTheme,
  upsertUiDesignDashboardWidget,
  upsertUiDesignFormField,
  upsertUiDesignPage,
  upsertUiDesignTableColumn,
  withUpdatedUiDesign,
} from './generated-app-designer';
import type { GeneratedAppUiDesign } from './generated-app-designer';

type AppDesignerSection =
  | 'pages'
  | 'layouts'
  | 'forms'
  | 'tables'
  | 'dashboard'
  | 'theme'
  | 'bindings'
  | 'slots';

export function AppDesignerHubView({
  model,
  canEdit,
  busy,
  onApplyDraft,
}: {
  model: Record<string, unknown> | null;
  canEdit: boolean;
  busy: boolean;
  onApplyDraft: (nextJson: string) => void;
}) {
  const { locale } = usePreferences();
  const isVi = locale === 'vi';
  const tabsId = useId();
  const [section, setSection] = useState<AppDesignerSection>('pages');
  const [fullscreen, setFullscreen] = useState(false);
  const [status, setStatus] = useState<string>('');
  const [error, setError] = useState<string>('');

  const [pageId, setPageId] = useState('');
  const [pageTitle, setPageTitle] = useState('');
  const [pageRoute, setPageRoute] = useState('');
  const [pageResource, setPageResource] = useState('');

  const [fieldId, setFieldId] = useState('');
  const [fieldResource, setFieldResource] = useState('');
  const [fieldKey, setFieldKey] = useState('');
  const [fieldLabel, setFieldLabel] = useState('');

  const [colId, setColId] = useState('');
  const [colResource, setColResource] = useState('');
  const [colKey, setColKey] = useState('');
  const [colHeader, setColHeader] = useState('');

  const [widgetId, setWidgetId] = useState('');
  const [widgetTitle, setWidgetTitle] = useState('');
  const [widgetResource, setWidgetResource] = useState('');

  const [slotName, setSlotName] = useState('');

  const design = useMemo(() => deriveDefaultUiDesign(model), [model]);

  function commitDesign(next: GeneratedAppUiDesign, message: string) {
    if (!model) return;
    onApplyDraft(JSON.stringify(withUpdatedUiDesign(model, next), null, 2));
    setError('');
    setStatus(message);
  }

  function handleAddPage(e: FormEvent) {
    e.preventDefault();
    const res = upsertUiDesignPage(design, {
      id: pageId,
      title: pageTitle,
      route: pageRoute,
      resourceId: pageResource || 'custom',
      layoutId: design.layouts[0]?.id ?? 'default-shell',
      actions: ['QueryShell'],
    });
    if (!res.ok) {
      setError(res.error);
      return;
    }
    commitDesign(res.design, isVi ? 'Đã cập nhật trang vào bản nháp Business IR.' : 'Updated page in Business IR draft.');
    setPageId('');
    setPageTitle('');
    setPageRoute('');
  }

  function handleAddField(e: FormEvent) {
    e.preventDefault();
    const res = upsertUiDesignFormField(design, {
      id: fieldId,
      resourceId: fieldResource || 'custom',
      fieldKey,
      label: fieldLabel,
      control: 'Text',
      required: false,
    });
    if (!res.ok) {
      setError(res.error);
      return;
    }
    commitDesign(res.design, isVi ? 'Đã cập nhật trường biểu mẫu.' : 'Updated form field.');
    setFieldId('');
    setFieldKey('');
    setFieldLabel('');
  }

  function handleAddColumn(e: FormEvent) {
    e.preventDefault();
    const res = upsertUiDesignTableColumn(design, {
      id: colId,
      resourceId: colResource || 'custom',
      fieldKey: colKey,
      header: colHeader,
      sortable: true,
      filterable: true,
    });
    if (!res.ok) {
      setError(res.error);
      return;
    }
    commitDesign(res.design, isVi ? 'Đã cập nhật cột bảng.' : 'Updated table column.');
    setColId('');
    setColKey('');
    setColHeader('');
  }

  function handleAddWidget(e: FormEvent) {
    e.preventDefault();
    const res = upsertUiDesignDashboardWidget(design, {
      id: widgetId,
      title: widgetTitle,
      kind: 'Kpi',
      resourceId: widgetResource || 'custom',
      span: 4,
    });
    if (!res.ok) {
      setError(res.error);
      return;
    }
    commitDesign(res.design, isVi ? 'Đã cập nhật widget dashboard.' : 'Updated dashboard widget.');
    setWidgetId('');
    setWidgetTitle('');
  }

  function handleAddSlot(e: FormEvent) {
    e.preventDefault();
    if (!slotName.trim()) {
      setError(isVi ? 'Tên custom slot là bắt buộc.' : 'Custom slot name is required.');
      return;
    }
    commitDesign(
      preserveCustomSlot(design, slotName),
      isVi ? 'Đã lưu custom extension slot.' : 'Preserved custom extension slot.',
    );
    setSlotName('');
  }

  const { pageColumns, layoutColumns, fieldColumns, tableColumnsMeta, widgetColumns, bindingColumns } =
    buildAppDesignerColumns(isVi);

  if (!model) {
    return (
      <Panel heading={isVi ? 'Thiết kế ứng dụng sinh ra' : 'Generated App Designer'}>
        <StatusMessage
          kind="error"
          message={isVi ? 'Chưa tải được manifest Business IR.' : 'Business IR manifest is not loaded.'}
        />
      </Panel>
    );
  }

  function handleReorderFields(fromId: string, toId: string) {
    if (!canEdit || busy) return;
    const fromIdx = design.formFields.findIndex(f => f.id === fromId);
    const toIdx = design.formFields.findIndex(f => f.id === toId);
    if (fromIdx < 0 || toIdx < 0 || fromIdx === toIdx) return;
    const nextFields = [...design.formFields];
    const [moved] = nextFields.splice(fromIdx, 1);
    nextFields.splice(toIdx, 0, moved);
    commitDesign({ ...design, formFields: nextFields }, isVi ? 'Đã sắp xếp lại thứ tự trường.' : 'Reordered form fields.');
  }

  const appDesignerContent = (
    <div className="stack-md">
      <Panel heading={isVi ? 'Thiết kế giao diện ứng dụng' : 'Generated App Designer'}>
        <div className="bf-row-actions" style={{ justifyContent: 'space-between', alignItems: 'center', marginBottom: 8 }}>
          <p className="muted" style={{ margin: 0 }}>
            {isVi
              ? 'Lưu trực tiếp vào trường uiDesign trong Business IR (không tạo compiler hay schema thứ hai).'
              : 'Stored directly under uiDesign in the canonical Business IR (no second compiler or schema).'}{' '}
            <Badge tone="info">
              {design.pages.length} {isVi ? 'trang' : 'pages'} · {design.preservedSlots.length} slots
            </Badge>
          </p>
          <Button
            size="sm"
            variant="secondary"
            label={fullscreen ? (isVi ? 'Thu gọn' : 'Restore') : (isVi ? 'Mở toàn màn hình' : 'Fullscreen')}
            onActivate={() => setFullscreen(v => !v)}
          />
        </div>

        <StatusMessage kind="error" message={error} />
        <StatusMessage kind="success" message={status} />

        <div className="bf-split-pane">
          <div className="bf-form-stack">
            <Tabs
          label={isVi ? 'Phân hệ App Designer' : 'App Designer sections'}
          idBase={tabsId}
          activeId={section}
          onChange={id => setSection(id as AppDesignerSection)}
          items={[
            { id: 'pages', label: isVi ? 'Trang' : 'Pages' },
            { id: 'layouts', label: isVi ? 'Bố cục' : 'Layouts' },
            { id: 'forms', label: isVi ? 'Biểu mẫu' : 'Forms' },
            { id: 'tables', label: isVi ? 'Bảng dữ liệu' : 'Tables' },
            { id: 'dashboard', label: isVi ? 'Tổng quan' : 'Dashboard' },
            { id: 'theme', label: isVi ? 'Giao diện' : 'Theme' },
            { id: 'bindings', label: isVi ? 'Kết nối API' : 'API Binding' },
            { id: 'slots', label: isVi ? 'Quyền & Điểm mở rộng' : 'Permissions & Slots' },
          ]}
        />

        {section === 'pages' && (
          <div className="stack-sm">
            <DataTable caption="Generated pages" hideCaption columns={pageColumns} rows={design.pages} rowKey={r => r.id} />
            {canEdit && (
              <form className="grid-form" onSubmit={handleAddPage}>
                <FormField id="ap-page-id" label="Page ID" value={pageId} onValueChange={setPageId} placeholder="leads-board" required />
                <FormField id="ap-page-title" label="Title" value={pageTitle} onValueChange={setPageTitle} placeholder="Leads Board" required />
                <FormField id="ap-page-route" label="Route" value={pageRoute} onValueChange={setPageRoute} placeholder="/leads/board" required />
                <FormField id="ap-page-res" label="Resource" value={pageResource} onValueChange={setPageResource} placeholder="leads" />
                <Button type="submit" disabled={busy} label={isVi ? 'Lưu trang' : 'Save page'} />
              </form>
            )}
          </div>
        )}

        {section === 'layouts' && (
          <DataTable caption="Layouts" hideCaption columns={layoutColumns} rows={design.layouts} rowKey={r => r.id} />
        )}

        {section === 'forms' && (
          <div className="stack-sm">
            <DataTable caption="Form fields" hideCaption columns={fieldColumns} rows={design.formFields} rowKey={r => r.id} />
            {canEdit && (
              <form className="grid-form" onSubmit={handleAddField}>
                <FormField id="ap-field-id" label="Field ID" value={fieldId} onValueChange={setFieldId} placeholder="leads-source" required />
                <FormField id="ap-field-res" label="Resource" value={fieldResource} onValueChange={setFieldResource} placeholder="leads" />
                <FormField id="ap-field-key" label="Field Key" value={fieldKey} onValueChange={setFieldKey} placeholder="sourceChannel" required />
                <FormField id="ap-field-lbl" label="Label" value={fieldLabel} onValueChange={setFieldLabel} placeholder="Source Channel" required />
                <Button type="submit" disabled={busy} label={isVi ? 'Lưu trường' : 'Save field'} />
              </form>
            )}
          </div>
        )}

        {section === 'tables' && (
          <div className="stack-sm">
            <DataTable caption="Table columns" hideCaption columns={tableColumnsMeta} rows={design.tableColumns} rowKey={r => r.id} />
            {canEdit && (
              <form className="grid-form" onSubmit={handleAddColumn}>
                <FormField id="ap-col-id" label="Column ID" value={colId} onValueChange={setColId} placeholder="leads-source-col" required />
                <FormField id="ap-col-res" label="Resource" value={colResource} onValueChange={setColResource} placeholder="leads" />
                <FormField id="ap-col-key" label="Field Key" value={colKey} onValueChange={setColKey} placeholder="sourceChannel" required />
                <FormField id="ap-col-hdr" label="Header" value={colHeader} onValueChange={setColHeader} placeholder="Source" required />
                <Button type="submit" disabled={busy} label={isVi ? 'Lưu cột' : 'Save column'} />
              </form>
            )}
          </div>
        )}

        {section === 'dashboard' && (
          <div className="stack-sm">
            <DataTable caption="Dashboard widgets" hideCaption columns={widgetColumns} rows={design.dashboardWidgets} rowKey={r => r.id} />
            {canEdit && (
              <form className="grid-form" onSubmit={handleAddWidget}>
                <FormField id="ap-w-id" label="Widget ID" value={widgetId} onValueChange={setWidgetId} placeholder="leads-kpi" required />
                <FormField id="ap-w-title" label="Title" value={widgetTitle} onValueChange={setWidgetTitle} placeholder="Active Leads" required />
                <FormField id="ap-w-res" label="Resource" value={widgetResource} onValueChange={setWidgetResource} placeholder="leads" />
                <Button type="submit" disabled={busy} label={isVi ? 'Thêm widget' : 'Add widget'} />
              </form>
            )}
          </div>
        )}

        {section === 'theme' && (
          <div className="stack-sm">
            <p>
              Preset: <Badge tone="info">{design.theme.preset}</Badge> · Density: <Badge tone="neutral">{design.theme.density}</Badge> · Primary: <code>{design.theme.primaryColor}</code>
            </p>
            {canEdit && (
              <div className="row-actions">
                <Button
                  disabled={busy}
                  label="Enterprise"
                  onActivate={() =>
                    commitDesign(
                      updateUiDesignTheme(design, { preset: 'Enterprise', density: 'comfortable' }),
                      'Applied Enterprise theme preset.',
                    )
                  }
                />
                <Button
                  disabled={busy}
                  label="Compact"
                  onActivate={() =>
                    commitDesign(
                      updateUiDesignTheme(design, { preset: 'Compact', density: 'compact' }),
                      'Applied Compact theme preset.',
                    )
                  }
                />
                <Button
                  disabled={busy}
                  label="High Contrast"
                  onActivate={() =>
                    commitDesign(
                      updateUiDesignTheme(design, { preset: 'HighContrast', primaryColor: '#111827' }),
                      'Applied HighContrast theme preset.',
                    )
                  }
                />
              </div>
            )}
          </div>
        )}

        {section === 'bindings' && (
          <DataTable caption="API bindings" hideCaption columns={bindingColumns} rows={design.apiBindings} rowKey={r => r.id} />
        )}

        {section === 'slots' && (
          <div className="stack-sm">
            <p>
              {isVi ? 'Custom extension slots được bảo toàn qua tái sinh:' : 'Preserved custom extension slots:'}{' '}
              {design.preservedSlots.length === 0 ? (
                <Badge tone="neutral">None</Badge>
              ) : (
                design.preservedSlots.map(s => (
                  <Badge key={s} tone="success">
                    {s}
                  </Badge>
                ))
              )}
            </p>
            {canEdit && (
              <form className="grid-form" onSubmit={handleAddSlot}>
                <FormField id="ap-slot" label="Extension slot" value={slotName} onValueChange={setSlotName} placeholder="crm.leads.summary" required />
                <Button type="submit" disabled={busy} label={isVi ? 'Bảo toàn slot' : 'Preserve slot'} />
              </form>
            )}
          </div>
        )}
          </div>
          <AppDesignerVisualPreview
            design={design}
            activeSection={section}
            isVi={isVi}
            canEdit={canEdit}
            onReorderFields={handleReorderFields}
          />
        </div>
      </Panel>
    </div>
  );

  if (fullscreen) {
    return (
      <FullscreenWorkspaceOverlay
        open
        title={isVi ? 'App Designer — Không gian toàn màn hình' : 'App Designer — Fullscreen'}
        onClose={() => setFullscreen(false)}
        closeLabel={isVi ? 'Thu gọn' : 'Restore'}
      >
        {appDesignerContent}
      </FullscreenWorkspaceOverlay>
    );
  }
  return appDesignerContent;
}
