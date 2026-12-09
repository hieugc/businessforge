import {useMemo, useState} from 'react';
import type {
  FieldMetadata,
  RecordScreenMode,
  RecordSnapshot,
  ResourceDescriptor,
  ResourceListOptions,
  StructuredValue,
} from '../../../BusinessForge.Studio/src/shared/contracts/generated-frontend';
import {
  buildFieldView,
  buildResourceListState,
  encodeWritablePayload,
  formatFieldValue,
  mapMutationOutcome,
  paginateListOptions,
  toggleListSort,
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

export interface ResourceListTableProps<Row extends Record<string, unknown>> {
  readonly resource: ResourceDescriptor;
  readonly fields: readonly FieldMetadata[];
  readonly rows: readonly Row[];
  readonly total: number;
  readonly options: ResourceListOptions;
  readonly loading?: boolean;
  readonly error?: string | null;
  readonly errorStatus?: number | null;
  readonly forbidden?: boolean;
  readonly emptyMessage?: string;
  readonly getRowId?: (row: Row, index: number) => string;
  readonly onOptionsChange?: (next: ResourceListOptions) => void;
  readonly onSelectRow?: (row: Row) => void;
}

export function ResourceListTable<Row extends Record<string, unknown>>({
  resource,
  fields,
  rows,
  total,
  options,
  loading = false,
  error = null,
  errorStatus = null,
  forbidden = false,
  emptyMessage,
  getRowId,
  onOptionsChange,
  onSelectRow,
}: ResourceListTableProps<Row>) {
  const columns = useMemo(
    () => fields.filter((field) => buildFieldView(field, 'list').ok),
    [fields],
  );
  const state = buildResourceListState({
    options,
    loading,
    rows,
    total,
    error,
    errorStatus,
    forbidden,
  });

  return (
    <section className="bf-resource-list" aria-label={`${resource.name} list`}>
      <ResourceListToolbar
        title={resource.name}
        loading={state.phase === 'loading'}
        error={state.phase === 'error' || state.phase === 'forbidden' ? state.message : undefined}
        total={state.total}
      />
      {state.phase === 'loading' && <p role="status">{state.message}</p>}
      {(state.phase === 'forbidden' || state.phase === 'error') && (
        <p role="alert" className="error">{state.message}</p>
      )}
      {state.phase === 'empty' && <p role="status">{emptyMessage ?? state.message}</p>}
      {state.phase === 'ready' && (
        <>
          <table>
            <thead>
              <tr>
                {columns.map((col) => {
                  const activeSort = state.sort.find((entry) => entry.fieldId === col.id);
                  const ariaSort = activeSort
                    ? activeSort.direction === 'asc'
                      ? 'ascending'
                      : 'descending'
                    : 'none';
                  return (
                    <th key={col.id} scope="col" aria-sort={ariaSort}>
                      <button
                        type="button"
                        onClick={() => onOptionsChange?.(toggleListSort(options, col.id))}
                      >
                        {col.label}
                        {activeSort ? (activeSort.direction === 'asc' ? ' ▲' : ' ▼') : ''}
                      </button>
                    </th>
                  );
                })}
                {onSelectRow && <th scope="col">Actions</th>}
              </tr>
            </thead>
            <tbody>
              {state.rows.map((row, index) => {
                const key = getRowId ? getRowId(row, index) : String(row.id ?? index);
                return (
                  <tr key={key}>
                    {columns.map((col) => (
                      <td key={col.id}>{formatFieldValue(row[col.wireName])}</td>
                    ))}
                    {onSelectRow && (
                      <td>
                        <button type="button" onClick={() => onSelectRow(row)}>
                          Open
                        </button>
                      </td>
                    )}
                  </tr>
                );
              })}
            </tbody>
          </table>
          <div className="bf-pagination">
            <button
              type="button"
              disabled={!state.hasPreviousPage}
              onClick={() => onOptionsChange?.(paginateListOptions(options, state.page - 1, state.total))}
            >
              Previous
            </button>
            <span>
              Page {state.page} of {state.totalPages}
            </span>
            <button
              type="button"
              disabled={!state.hasNextPage}
              onClick={() => onOptionsChange?.(paginateListOptions(options, state.page + 1, state.total))}
            >
              Next
            </button>
          </div>
        </>
      )}
    </section>
  );
}

export interface ResourceDetailViewProps<Row extends Record<string, unknown>> {
  readonly resource: ResourceDescriptor;
  readonly fields: readonly FieldMetadata[];
  readonly snapshot: RecordSnapshot<Row> | null;
  readonly loading?: boolean;
  readonly error?: string | null;
  readonly notFound?: boolean;
  readonly onEdit?: () => void;
  readonly onBack?: () => void;
}

export function ResourceDetailView<Row extends Record<string, unknown>>({
  resource,
  fields,
  snapshot,
  loading = false,
  error = null,
  notFound = false,
  onEdit,
  onBack,
}: ResourceDetailViewProps<Row>) {
  const detailFields = useMemo(
    () => fields.filter((field) => buildFieldView(field, 'detail').ok),
    [fields],
  );

  return (
    <section className="bf-resource-detail" aria-label={`${resource.name} detail`}>
      <div className="workbench-heading">
        <h2>{resource.name}</h2>
        <div>
          {onBack && (
            <button type="button" onClick={onBack}>
              Back
            </button>
          )}
          {!loading && !error && !notFound && snapshot?.canUpdate && (
            <button type="button" onClick={onEdit}>
              Edit
            </button>
          )}
        </div>
      </div>
      {loading && <p role="status">Loading {resource.name}…</p>}
      {!loading && error && (
        <p role="alert" className="error">{error}</p>
      )}
      {!loading && !error && (notFound || !snapshot) && (
        <p role="status">{resource.name} not found.</p>
      )}
      {!loading && !error && !notFound && snapshot && (
        <dl>
          {detailFields.map((field) => (
            <div key={field.id}>
              <dt>{field.label}</dt>
              <dd>{formatFieldValue(snapshot.row[field.wireName])}</dd>
            </div>
          ))}
        </dl>
      )}
    </section>
  );
}
