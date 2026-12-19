import { useState } from 'react';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { Panel } from '../../shared/ui/Panel';
import type { GeneratedAppUiDesign } from './generated-app-designer';

interface AppDesignerVisualPreviewProps {
  design: GeneratedAppUiDesign;
  activeSection: string;
  isVi: boolean;
  canEdit?: boolean;
  onReorderFields?: (fromId: string, toId: string) => void;
}

type PreviewViewport = 'desktop' | 'tablet' | 'mobile';

/**
 * Live interactive wireframe preview of the Business IR uiDesign across AP-01..AP-08.
 */
export function AppDesignerVisualPreview({
  design,
  activeSection,
  isVi,
  canEdit = false,
  onReorderFields,
}: AppDesignerVisualPreviewProps) {
  const [viewport, setViewport] = useState<PreviewViewport>('desktop');
  const [selectedPageId, setSelectedPageId] = useState(design.pages[0]?.id ?? '');

  const activePage = design.pages.find(p => p.id === selectedPageId) ?? design.pages[0];
  const resource = activePage?.resourceId ?? '';
  const pageFields = design.formFields.filter(f => !resource || f.resourceId === resource);
  const pageColumns = design.tableColumns.filter(c => !resource || c.resourceId === resource);
  const previewWidth = viewport === 'desktop' ? '100%' : viewport === 'tablet' ? 680 : 340;
  const densityPadding = design.theme.density === 'compact' ? 8 : 14;

  return (
    <Panel heading={isVi ? 'Xem trước trực quan ứng dụng sinh ra (Live Preview)' : 'Live Generated App Preview'}>
      <div className="bf-form-stack">
        <div className="bf-row-actions" style={{ justifyContent: 'space-between', flexWrap: 'wrap', gap: 8 }}>
          <div className="bf-row-actions">
            <Badge tone="info">Theme: {design.theme.preset}</Badge>
            <Badge tone="neutral">Density: {design.theme.density}</Badge>
            <Badge tone="neutral">Focus: {activeSection}</Badge>
          </div>
          <div className="bf-row-actions" role="group" aria-label={isVi ? 'Khung nhìn xem trước' : 'Preview viewport'}>
            <Button size="sm" variant={viewport === 'desktop' ? 'primary' : 'secondary'} label="1440px" onActivate={() => setViewport('desktop')} />
            <Button size="sm" variant={viewport === 'tablet' ? 'primary' : 'secondary'} label="768px" onActivate={() => setViewport('tablet')} />
            <Button size="sm" variant={viewport === 'mobile' ? 'primary' : 'secondary'} label="390px" onActivate={() => setViewport('mobile')} />
          </div>
        </div>

        <div
          style={{
            width: previewWidth,
            maxWidth: '100%',
            margin: '0 auto',
            border: '2px solid var(--bf-color-primary)',
            borderRadius: 12,
            overflow: 'hidden',
            background: 'var(--bf-color-surface)',
          }}
          aria-label="Generated App Visual Preview"
        >
          <div
            style={{
              background: 'var(--bf-color-primary)',
              color: 'var(--bf-color-on-primary)',
              padding: `${densityPadding}px 16px`,
              display: 'flex',
              justifyContent: 'space-between',
              alignItems: 'center',
              gap: 8,
            }}
          >
            <strong>{activePage?.title ?? (isVi ? 'Ứng dụng sinh ra' : 'Generated App')}</strong>
            <span style={{ fontSize: 12, opacity: 0.9 }}>{activePage?.route ?? '/'}</span>
          </div>

          <div
            style={{
              display: 'grid',
              gridTemplateColumns: viewport === 'mobile' ? '1fr' : '190px 1fr',
              minHeight: 220,
            }}
          >
            <div style={{ borderRight: viewport === 'mobile' ? 'none' : '1px solid var(--bf-color-border)', borderBottom: viewport === 'mobile' ? '1px solid var(--bf-color-border)' : 'none', padding: densityPadding }}>
              <small className="muted" style={{ display: 'block', marginBottom: 6 }}>
                {isVi ? 'Trang (AP-01)' : 'Pages (AP-01)'}
              </small>
              <div className="bf-form-stack" style={{ gap: 6 }}>
                {design.pages.map(p => (
                  <Button
                    key={p.id}
                    size="sm"
                    variant={p.id === activePage?.id ? 'primary' : 'quiet'}
                    label={p.title}
                    onActivate={() => setSelectedPageId(p.id)}
                  />
                ))}
              </div>
            </div>

            <div style={{ padding: densityPadding, display: 'grid', gap: densityPadding }}>
              {design.dashboardWidgets.length > 0 && (
                <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(120px, 1fr))', gap: 8 }}>
                  {design.dashboardWidgets.slice(0, 4).map(w => (
                    <div key={w.id} style={{ border: '1px solid var(--bf-color-border)', borderRadius: 8, padding: 8 }}>
                      <small className="muted">{w.resourceId}</small>
                      <div style={{ fontWeight: 600 }}>{w.title}</div>
                    </div>
                  ))}
                </div>
              )}

              {pageColumns.length > 0 && (
                <div style={{ border: '1px solid var(--bf-color-border)', borderRadius: 8, padding: 8 }}>
                  <small className="muted" style={{ display: 'block', marginBottom: 4 }}>
                    {isVi ? 'Cột bảng (AP-04)' : 'Table columns (AP-04)'}
                  </small>
                  <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }}>
                    {pageColumns.map(c => (
                      <Badge key={c.id} tone="neutral">{c.header}</Badge>
                    ))}
                  </div>
                </div>
              )}

              {pageFields.length > 0 && (
                <div style={{ border: '1px solid var(--bf-color-border)', borderRadius: 8, padding: 8 }}>
                  <small className="muted" style={{ display: 'block', marginBottom: 4 }}>
                    {isVi ? 'Trường biểu mẫu (AP-03 · kéo thả để sắp xếp)' : 'Form fields (AP-03 · drag to reorder)'}
                  </small>
                  <div
                    role="list"
                    aria-label={isVi ? 'Danh sách trường xem trước' : 'Preview form fields'}
                    style={{ display: 'grid', gridTemplateColumns: viewport === 'mobile' ? '1fr' : '1fr 1fr', gap: 6 }}
                  >
                    {pageFields.slice(0, 8).map(f => (
                      <div
                        key={f.id}
                        role="listitem"
                        aria-label={f.label}
                        draggable={canEdit && Boolean(onReorderFields)}
                        onDragStart={e => {
                          e.dataTransfer.setData('application/bf-ap-field', f.id);
                          e.dataTransfer.effectAllowed = 'move';
                        }}
                        onDragOver={e => {
                          if (canEdit && onReorderFields) {
                            e.preventDefault();
                            e.dataTransfer.dropEffect = 'move';
                          }
                        }}
                        onDrop={e => {
                          const fromId = e.dataTransfer.getData('application/bf-ap-field');
                          if (fromId && fromId !== f.id && onReorderFields) {
                            e.preventDefault();
                            onReorderFields(fromId, f.id);
                          }
                        }}
                        style={{
                          padding: '6px 8px',
                          borderRadius: 6,
                          background: 'var(--bf-color-surface-subtle)',
                          fontSize: 12,
                          cursor: canEdit && onReorderFields ? 'grab' : 'default',
                          border: '1px dashed var(--bf-color-border)',
                        }}
                      >
                        <strong>{f.label}</strong> <span className="muted">({f.fieldKey})</span>
                      </div>
                    ))}
                  </div>
                </div>
              )}
            </div>
          </div>
        </div>
      </div>
    </Panel>
  );
}
