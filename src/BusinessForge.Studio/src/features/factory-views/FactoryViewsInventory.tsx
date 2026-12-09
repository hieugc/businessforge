import React from 'react';
import { factoryViews } from './factory-views.generated';

export function FactoryViewsInventory({defaultOpen = false}: {defaultOpen?: boolean}) {
  const [open, setOpen] = React.useState(defaultOpen);
  return <details className="panel" open={open} onToggle={event => setOpen(event.currentTarget.open)}>
    <summary>Factory model/view inventory ({factoryViews.length})</summary>
    <p>Read-only view definitions. The listed routes belong to the standalone
      prototype, not this Control API. They do not indicate runtime support.</p>
    <div className="grid">
      {factoryViews.map(view => <article key={view.id}>
        <h2>{view.entity}</h2>
        <code>GET {view.route}</code>
        <ul>{view.fields.map(field => <li key={field.name}>
          {field.name}: {field.type}{field.required ? '' : ' (optional)'}
        </li>)}</ul>
      </article>)}
    </div>
  </details>;
}
