export type Tone = 'neutral' | 'success' | 'warning' | 'error';
export type ControlSize = 'sm' | 'md' | 'lg';

export interface ActionProps {
  label: string;
  variant?: 'primary' | 'secondary' | 'quiet';
  size?: ControlSize;
  disabled?: boolean;
  busy?: boolean;
  type?: 'button' | 'submit' | 'reset';
  onActivate?: () => void;
}

export interface FieldState {
  readonly id: string;
  readonly label: string;
  readonly hint?: string;
  readonly error?: string;
  readonly required?: boolean;
}

export interface TextFieldProps extends FieldState {
  value: string;
  type?: 'text' | 'password' | 'email' | 'search' | 'color' | 'number';
  autoComplete?: string;
  readOnly?: boolean;
  disabled?: boolean;
  onValueChange: (next: string) => void;
}

export interface TabItem<Id extends string> {
  id: Id;
  label: string;
  disabled?: boolean;
}

export interface TabsProps<Id extends string> {
  idBase: string;
  label: string;
  activeId: Id;
  items: readonly TabItem<Id>[];
  onChange: (id: Id) => void;
}

export function isButtonInteractive(opts: { disabled?: boolean; busy?: boolean }): boolean {
  return !opts.disabled && !opts.busy;
}

export function buildDescribedBy(id: string, hint?: string, error?: string): string | undefined {
  const ids: string[] = [];
  if (hint) ids.push(`${id}-hint`);
  if (error) ids.push(`${id}-error`);
  return ids.length > 0 ? ids.join(' ') : undefined;
}

export function nextTabIndex<Id extends string>(
  items: readonly TabItem<Id>[],
  currentIndex: number,
  key: string
): number {
  const enabled = items
    .map((item, idx) => ({ idx, disabled: Boolean(item.disabled) }))
    .filter((x) => !x.disabled)
    .map((x) => x.idx);

  if (enabled.length === 0) return currentIndex;
  if (key === 'Home') return enabled[0];
  if (key === 'End') return enabled[enabled.length - 1];

  const pos = enabled.indexOf(currentIndex);
  if (key === 'ArrowRight') return enabled[(pos + 1) % enabled.length];
  if (key === 'ArrowLeft') return enabled[(pos - 1 + enabled.length) % enabled.length];
  return currentIndex;
}
