import type { AriaAttributes } from 'react';
import { isButtonInteractive } from './ui-primitives';
import type { ActionProps } from './ui-primitives';
import { Icon } from './Icon';
import type { IconName } from './Icon';

export interface StudioButtonProps extends ActionProps {
  icon?: IconName;
  iconSize?: number;
  ariaLabel?: string;
  className?: string;
  unstyled?: boolean;
  'aria-current'?: AriaAttributes['aria-current'];
  'aria-pressed'?: AriaAttributes['aria-pressed'];
  'data-tour'?: string;
}

export function Button({
  label,
  variant = 'primary',
  size = 'md',
  disabled = false,
  busy = false,
  type = 'button',
  onActivate,
  icon,
  iconSize = 17,
  ariaLabel,
  className,
  unstyled = false,
  'aria-current': ariaCurrent,
  'aria-pressed': ariaPressed,
  'data-tour': tourTarget,
}: StudioButtonProps) {
  const interactive = isButtonInteractive({ disabled, busy });
  const visualVariant = variant === 'quiet' ? 'ghost' : variant;
  const classes = unstyled ? className : [
    'bf-button',
    'bf-button--' + visualVariant,
    'bf-button--' + size,
    'inline-flex items-center justify-center gap-2 transition-colors focus-visible:outline-2 focus-visible:outline-offset-2',
    variant === 'secondary' ? 'button-secondary' : variant === 'quiet' ? 'tab' : '',
    'btn-' + size,
    className,
  ].filter(Boolean).join(' ');

  return (
    <button
      type={type}
      className={classes}
      disabled={!interactive}
      aria-label={ariaLabel}
      aria-busy={busy || undefined}
      aria-current={ariaCurrent}
      aria-pressed={ariaPressed}
      data-tour={tourTarget}
      onClick={() => {
        if (interactive && onActivate) onActivate();
      }}
    >
      {busy ? <span className="bf-spinner" aria-hidden="true" /> : icon ? <Icon name={icon} size={iconSize} /> : null}
      <span>{label}</span>
    </button>
  );
}
