import type { ReactNode } from 'react';

export interface PanelProps {
  heading?: string;
  variant?: 'surface' | 'muted';
  children: ReactNode;
}

export function Panel({ heading, variant = 'surface', children }: PanelProps) {
  return (
    <section
      className="panel rounded-xl p-5 shadow-xs transition-colors"
      style={variant === 'muted' ? { background: 'var(--bf-color-bg)' } : undefined}
      aria-label={heading}
    >
      {heading && <h2>{heading}</h2>}
      {children}
    </section>
  );
}
