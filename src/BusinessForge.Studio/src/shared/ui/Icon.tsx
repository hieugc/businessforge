import type { SVGProps } from 'react';

export type IconName =
  | 'home' | 'folder' | 'layers' | 'database' | 'network' | 'code' | 'play'
  | 'check-circle' | 'alert-triangle' | 'info' | 'settings' | 'user' | 'users'
  | 'plus' | 'search' | 'bell' | 'chevron-right' | 'refresh' | 'arrow-left'
  | 'book-open' | 'package' | 'sun' | 'moon' | 'monitor' | 'log-out'
  | 'briefcase' | 'chart' | 'workflow' | 'grid' | 'file-code' | 'shield'
  | 'x' | 'sparkles';

export interface IconProps extends Omit<SVGProps<SVGSVGElement>, 'name'> {
  name: IconName;
  size?: number;
  title?: string;
}

export function Icon({ name, size = 20, title, className, ...props }: IconProps) {
  return (
    <svg
      className={className ? 'bf-icon ' + className : 'bf-icon'}
      width={size}
      height={size}
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.8"
      strokeLinecap="round"
      strokeLinejoin="round"
      role={title ? 'img' : undefined}
      aria-label={title}
      aria-hidden={title ? undefined : true}
      focusable="false"
      {...props}
    >
      <use href={'/assets/icons.svg#' + name} />
    </svg>
  );
}
