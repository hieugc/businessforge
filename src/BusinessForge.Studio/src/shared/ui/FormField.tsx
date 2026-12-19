import type { KeyboardEventHandler, Ref } from 'react';
import { buildDescribedBy } from './ui-primitives';
import type { TextFieldProps } from './ui-primitives';

export interface FormFieldProps extends TextFieldProps {
  placeholder?: string;
  className?: string;
  inputRef?: Ref<HTMLInputElement>;
  combobox?: { listId: string; expanded: boolean; activeId?: string };
  onKeyDown?: KeyboardEventHandler<HTMLInputElement>;
}

export function FormField({
  id,
  label,
  hint,
  error,
  required,
  value,
  type = 'text',
  autoComplete,
  readOnly,
  disabled,
  onValueChange,
  placeholder,
  className,
  inputRef,
  combobox,
  onKeyDown,
}: FormFieldProps) {
  const describedBy = buildDescribedBy(id, hint, error);

  return (
    <label htmlFor={id} className={className ? `flex flex-col gap-1.5 ${className}` : 'flex flex-col gap-1.5'}>
      <span className="text-sm font-medium">{label}</span>
      <input
        id={id}
        ref={inputRef}
        placeholder={placeholder}
        type={type}
        value={value}
        autoComplete={autoComplete}
        required={required}
        readOnly={readOnly}
        disabled={disabled}
        className="w-full rounded-lg border px-3 py-2 text-sm transition-colors focus-visible:outline-2 focus-visible:outline-offset-1"
        aria-invalid={Boolean(error) || undefined}
        aria-describedby={describedBy}
        role={combobox ? 'combobox' : undefined}
        aria-autocomplete={combobox ? 'list' : undefined}
        aria-controls={combobox?.listId}
        aria-expanded={combobox?.expanded}
        aria-activedescendant={combobox?.activeId}
        onKeyDown={onKeyDown}
        onChange={(e) => onValueChange(e.target.value)}
      />
      {hint && (
        <small id={`${id}-hint`} className="muted">
          {hint}
        </small>
      )}
      {error && (
        <small id={`${id}-error`} className="error" role="alert">
          {error}
        </small>
      )}
    </label>
  );
}
