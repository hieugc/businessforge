import { useState } from 'react';
import {
  type ComponentDescriptor,
  filterCatalogByCategory,
  STUDIO_COMPONENT_CATALOG,
} from '../../shared/ui/component-catalog';

const CATEGORIES: Array<{ id: 'all' | ComponentDescriptor['category']; label: string }> = [
  { id: 'all', label: 'Tất cả' },
  { id: 'action', label: 'Action' },
  { id: 'form', label: 'Form' },
  { id: 'data', label: 'Data' },
  { id: 'layout', label: 'Layout' },
  { id: 'feedback', label: 'Feedback' },
  { id: 'visualization', label: 'Visualization' },
];

export function ComponentCatalogPanel() {
  const [category, setCategory] = useState<'all' | ComponentDescriptor['category']>('all');
  const items = filterCatalogByCategory(
    STUDIO_COMPONENT_CATALOG,
    category === 'all' ? undefined : category
  );

  return (
    <section aria-label="Component Catalog" style={{ display: 'grid', gap: '12px' }}>
      <div style={{ display: 'flex', gap: '6px', flexWrap: 'wrap' }}>
        {CATEGORIES.map((item) => (
          <button
            key={item.id}
            type="button"
            className={category === item.id ? 'bf-button bf-button--primary bf-button--sm' : 'bf-button bf-button--secondary bf-button--sm'}
            onClick={() => setCategory(item.id)}
          >
            {item.label}
          </button>
        ))}
      </div>
      <div style={{ display: 'grid', gap: '8px', gridTemplateColumns: 'repeat(auto-fill, minmax(220px, 1fr))' }}>
        {items.map((comp) => (
          <article key={comp.id} style={{ border: '1px solid var(--bf-color-border, #dfe5ee)', borderRadius: '8px', padding: '10px' }}>
            <strong>{comp.id}</strong> <small>v{comp.version} · {comp.license}</small>
            <p style={{ margin: '4px 0 0', fontSize: '12px' }}>
              Scope: {comp.runtimeScope} · Variants: {comp.variants.join(', ') || '—'}
            </p>
          </article>
        ))}
      </div>
    </section>
  );
}
