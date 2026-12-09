import type { ReactNode } from 'react';

export interface PageHeaderProps {
  eyebrow?: string;
  title: string;
  description?: string;
  action?: ReactNode;
}

export function PageHeader({ eyebrow, title, description, action }: PageHeaderProps) {
  return (
    <div className="bf-page-header">
      <div className="bf-page-header__copy">
        {eyebrow && <p className="bf-eyebrow">{eyebrow}</p>}
        <h2>{title}</h2>
        {description && <p className="bf-page-header__description">{description}</p>}
      </div>
      {action && <div className="bf-page-header__action">{action}</div>}
    </div>
  );
}
