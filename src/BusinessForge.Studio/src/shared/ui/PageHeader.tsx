import type { ReactNode } from 'react';

export interface PageHeaderProps {
  eyebrow?: string;
  title: string;
  description?: string;
  action?: ReactNode;
}

export function PageHeader({ eyebrow, title, description, action }: PageHeaderProps) {
  return (
    <div className="bf-page-header flex flex-wrap items-start justify-between gap-4">
      <div className="bf-page-header__copy space-y-1">
        {eyebrow && <p className="bf-eyebrow text-xs font-semibold uppercase tracking-wider">{eyebrow}</p>}
        <h2 className="text-xl font-bold tracking-tight">{title}</h2>
        {description && <p className="bf-page-header__description text-sm">{description}</p>}
      </div>
      {action && <div className="bf-page-header__action flex items-center gap-2">{action}</div>}
    </div>
  );
}
