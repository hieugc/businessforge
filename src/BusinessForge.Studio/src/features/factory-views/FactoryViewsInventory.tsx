import React from 'react';
import { Button } from '../../shared/ui/Button';
import { Panel } from '../../shared/ui/Panel';
import { factoryViews } from './factory-views.generated';

export function FactoryViewsInventory({ defaultOpen = false }: { defaultOpen?: boolean }) {
  const [open, setOpen] = React.useState(defaultOpen);
  return (
    <Panel>
      <div className="flex items-center justify-between gap-2">
        <Button
          size="sm"
          variant="quiet"
          aria-expanded={open}
          label={`${open ? '▾' : '▸'} Factory model/view inventory (${factoryViews.length})`}
          onActivate={() => setOpen((v) => !v)}
        />
      </div>
      {open && (
        <div className="mt-3 space-y-3">
          <p className="text-sm text-[var(--bf-color-text-muted)]">
            Read-only view definitions. The listed routes belong to the standalone prototype, not this Control API. They do not indicate runtime support.
          </p>
          <div className="grid">
            {factoryViews.map((view) => (
              <article key={view.id}>
                <h2>{view.entity}</h2>
                <code>GET {view.route}</code>
                <ul>
                  {view.fields.map((field) => (
                    <li key={field.name}>
                      {field.name}: {field.type}
                      {field.required ? '' : ' (optional)'}
                    </li>
                  ))}
                </ul>
              </article>
            ))}
          </div>
        </div>
      )}
    </Panel>
  );
}
