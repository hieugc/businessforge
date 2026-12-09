import { buildDescribedBy } from './ui-primitives';
import type { TextFieldProps } from './ui-primitives';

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
}: TextFieldProps) {
  const describedBy = buildDescribedBy(id, hint, error);

  return (
    <label htmlFor={id}>
      <span>{label}</span>
      <input
        id={id}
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
