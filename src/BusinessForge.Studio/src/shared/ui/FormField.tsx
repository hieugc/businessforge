import type { Ref } from 'react';
import { buildDescribedBy } from './ui-primitives';
import type { TextFieldProps } from './ui-primitives';

export interface FormFieldProps extends TextFieldProps {
  placeholder?: string;
  inputRef?: Ref<HTMLInputElement>;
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
  inputRef,
}: FormFieldProps) {
  const describedBy = buildDescribedBy(id, hint, error);

  return (
    <label htmlFor={id}>
      <span>{label}</span>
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
        aria-invalid={Boolean(error) || undefined}
        aria-describedby={describedBy}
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
