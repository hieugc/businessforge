import type { HTMLAttributes } from 'react';

export interface BrandLogoProps extends HTMLAttributes<HTMLDivElement> {
  variant?: 'default' | 'inverse';
  size?: 'sm' | 'md' | 'lg';
  markOnly?: boolean;
}

export function BrandLogo({
  variant = 'default',
  size = 'md',
  markOnly = false,
  className,
  ...props
}: BrandLogoProps) {
  const classes = ['bf-brand', 'bf-brand--' + variant, 'bf-brand--' + size, className]
    .filter(Boolean)
    .join(' ');

  return (
    <div className={classes} {...props}>
      <img src="/brand/businessforge-mark.svg" alt="" />
      {!markOnly && (
        <span className="bf-brand__wordmark">
          <strong>BusinessForge</strong>
          <small>Studio</small>
        </span>
      )}
    </div>
  );
}
