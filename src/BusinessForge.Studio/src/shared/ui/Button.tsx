import { isButtonInteractive } from './ui-primitives';
import type { ActionProps } from './ui-primitives';

export function Button({
  label,
  variant = 'primary',
  size = 'md',
  disabled = false,
  busy = false,
  type = 'button',
  onActivate,
}: ActionProps) {
  const interactive = isButtonInteractive({ disabled, busy });
  const className = [
    variant === 'secondary' ? 'button-secondary' : variant === 'quiet' ? 'tab' : '',
    `btn-${size}`,
  ]
    .filter(Boolean)
    .join(' ');

  return (
    <button
      type={type}
      className={className || undefined}
      disabled={!interactive}
      aria-busy={busy || undefined}
      onClick={() => {
        if (interactive && onActivate) onActivate();
      }}
    >
      {label}
    </button>
  );
}
