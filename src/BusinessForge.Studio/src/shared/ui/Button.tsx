import { isButtonInteractive } from './ui-primitives';
import type { ActionProps } from './ui-primitives';
import { Icon } from './Icon';
import type { IconName } from './Icon';

export interface StudioButtonProps extends ActionProps {
  icon?: IconName;
  ariaLabel?: string;
  className?: string;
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
  ariaLabel,
  className,
}: StudioButtonProps) {
  const interactive = isButtonInteractive({ disabled, busy });
  const visualVariant = variant === 'quiet' ? 'ghost' : variant;
  const classes = [
    'bf-button',
    'bf-button--' + visualVariant,
    'bf-button--' + size,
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
      onClick={() => {
        if (interactive && onActivate) onActivate();
      }}
    >
      {busy ? <span className="bf-spinner" aria-hidden="true" /> : icon ? <Icon name={icon} size={17} /> : null}
      <span>{label}</span>
    </button>
  );
}
