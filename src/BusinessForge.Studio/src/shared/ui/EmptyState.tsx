import type { ReactNode } from 'react';

export type EmptyIllustration = 'projects' | 'search' | 'generation';

const illustrationPaths: Record<EmptyIllustration, string> = {
  projects: '/illustrations/empty-projects.svg',
  search: '/illustrations/empty-search.svg',
  generation: '/illustrations/empty-generation.svg',
};

export interface EmptyStateProps {
  illustration?: EmptyIllustration;
  title: string;
  description: string;
  action?: ReactNode;
  compact?: boolean;
}

export function EmptyState({
  illustration = 'projects',
  title,
  description,
  action,
  compact = false,
}: EmptyStateProps) {
  return (
    <div className={compact ? 'bf-empty-state bf-empty-state--compact' : 'bf-empty-state'}>
      <img src={illustrationPaths[illustration]} alt="" aria-hidden="true" />
      <div className="bf-empty-state__copy">
        <h2>{title}</h2>
        <p>{description}</p>
        {action && <div className="bf-empty-state__action">{action}</div>}
      </div>
    </div>
  );
}
