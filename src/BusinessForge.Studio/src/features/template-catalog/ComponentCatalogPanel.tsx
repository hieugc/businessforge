import { useId, useState } from 'react';
import { Badge } from '../../shared/ui/Badge';
import { Tabs } from '../../shared/ui/Tabs';
import { DesignSystemShowcase } from './DesignSystemShowcase';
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
  { id: 'navigation', label: 'Navigation' },
  { id: 'visualization', label: 'Visualization' },
];

export function ComponentCatalogPanel() {
  const [category, setCategory] = useState<'all' | ComponentDescriptor['category']>('all');
  const tabsId = useId();
  const items = filterCatalogByCategory(
    STUDIO_COMPONENT_CATALOG,
    category === 'all' ? undefined : category
  );

  return (
    <section aria-label="Component Catalog" className="panel">
      <h2>Component Catalog</h2>
      <DesignSystemShowcase />
      <Tabs idBase={tabsId} label="Component categories" activeId={category} items={CATEGORIES} onChange={setCategory} />
      {CATEGORIES.map(item => <div key={item.id} id={`${tabsId}-panel-${item.id}`} role="tabpanel"
        aria-labelledby={`${tabsId}-tab-${item.id}`} hidden={item.id !== category}>
        {item.id === category && <div className="bf-component-catalog">
          {items.map(comp => <article key={comp.id}>
            <div><h3>{comp.name}</h3><Badge>{comp.runtimeScope}</Badge></div>
            <small>{comp.id} · v{comp.version} · {comp.license}</small>
            <p>{comp.variants.join(', ') || 'Default'}</p>
          </article>)}
        </div>}
      </div>)}
    </section>
  );
}
