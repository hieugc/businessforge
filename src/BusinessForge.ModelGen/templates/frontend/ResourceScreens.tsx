import {useMemo, useState} from 'react';
import type {
  FieldMetadata,
  RecordScreenMode,
  ResourceDescriptor,
  StructuredValue,
} from '../../../BusinessForge.Studio/src/shared/contracts/generated-frontend';
import {
  buildFieldView,
  encodeWritablePayload,
  mapMutationOutcome,
  type FormDraftState,
  type MutationOutcome,
} from './resource-screen-model';

export interface ResourceFormProps {
  readonly resource: ResourceDescriptor;
  readonly fields: readonly FieldMetadata[];
  readonly mode: Extract<RecordScreenMode, 'create' | 'edit'>;
  readonly id?: string;
  readonly initialValues?: Readonly<Record<string, StructuredValue>>;
  readonly expectedVersion?: string | null;
  readonly onSubmit: (
    payload: Readonly<Record<string, StructuredValue>>,
    expectedVersion: string | null,
    signal: AbortSignal,
  ) => Promise<Response>;
  readonly onSaved?: (outcome: MutationOutcome<Record<string, unknown>>) => void;
}

export function ResourceForm({
  resource,
  fields,
  mode,
  initialValues = {},
  expectedVersion = null,
  onSubmit,
  onSaved,
}: ResourceFormProps) {
  const [values, setValues] = useState<Record<string, StructuredValue>>(() => ({...initialValues}));
  const [busy, setBusy] = useState(false);
  const [outcome, setOutcome] = useState<MutationOutcome<Record<string, unknown>> | null>(null);
  const [localErrors, setLocalErrors] = useState<Record<string, string>>({});

  const views = useMemo(
    () => fields.map((field) => ({field, result: buildFieldView(field, mode)})),
    [fields, mode],
  );

  async function handleSubmit(event: React.FormEvent) {
    event.preventDefault();
    const {payload, fieldErrors} = encodeWritablePayload(values, fields);
    if (Object.keys(fieldErrors).length > 0) {
      setLocalErrors(fieldErrors);
      return;
    }
    setLocalErrors({});
    setBusy(true);
    const draft: FormDraftState = {values, expectedVersion};
    const controller = new AbortController();
    try {
      const response = await onSubmit(payload, expectedVersion, controller.signal);
      const body = await response.json().catch(() => null);
      const mapped = mapMutationOutcome<Record<string, unknown>>(
        response.status,
        body,
        draft,
        response.headers.get('etag'),
      );
      setOutcome(mapped);
      if (mapped.status === 'saved') {
        onSaved?.(mapped);
      }
    } finally {
      setBusy(false);
    }
  }

  return (
    <form className="bf-resource-form" onSubmit={(e) => void handleSubmit(e)}>
      <h2>{mode === 'create' ? `Create ${resource.name}` : `Edit ${resource.name}`}</h2>
      {outcome?.message && (
        <p role="alert" className={outcome.status === 'conflict' ? 'warning' : 'error'}>
          {outcome.message}
        </p>
      )}
      <div className="designer-grid">
        {views.map(({field, result}) => {
          if (!result.ok || result.value.kind !== 'input') return null;
          const err = localErrors[field.wireName] ?? outcome?.fieldErrors[field.wireName];
          const val = values[field.wireName] ?? '';
          return (
            <label key={field.id}>
              <span>
                {field.label}
                {field.required ? ' *' : ''}
              </span>
              <input
                name={field.wireName}
                type={result.value.control === 'number' ? 'number' : result.value.control === 'date' ? 'date' : 'text'}
                readOnly={field.readOnly}
                value={typeof val === 'boolean' ? String(val) : (val ?? '')}
                onChange={(e) => setValues((prev) => ({...prev, [field.wireName]: e.target.value}))}
              />
              {err && <small className="error">{err}</small>}
            </label>
          );
        })}
      </div>
      <button type="submit" disabled={busy}>
        {busy ? 'Saving…' : 'Save'}
      </button>
    </form>
  );
}

export function ResourceListToolbar({
  title,
  loading,
  error,
  total,
}: {
  readonly title: string;
  readonly loading: boolean;
  readonly error?: string;
  readonly total: number;
}) {
  return (
    <div className="workbench-heading">
      <div>
        <h2>{title}</h2>
        <p className="muted">
          {loading ? 'Loading records…' : total === 0 ? 'No matching records.' : `${total} record(s)`}
        </p>
      </div>
      {error && <p role="alert" className="error">{error}</p>}
    </div>
  );
}
