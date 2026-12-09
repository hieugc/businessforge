import type { HTMLAttributes, ReactNode } from 'react';

export type BadgeTone = 'neutral' | 'success' | 'warning' | 'danger' | 'info';

export interface BadgeProps extends HTMLAttributes<HTMLSpanElement> {
  tone?: BadgeTone;
  children: ReactNode;
}

export function Badge({ tone = 'neutral', className, children, ...props }: BadgeProps) {
  return (
    <span className={['bf-badge', 'bf-badge--' + tone, className].filter(Boolean).join(' ')} {...props}>
      <span className="bf-badge__dot" aria-hidden="true" />
      {children}
    </span>
  );
}
