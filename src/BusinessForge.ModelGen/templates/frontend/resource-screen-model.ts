import type {
  ContractDiagnostic,
  ContractResult,
  FieldMetadata,
  FieldView,
  RecordScreenMode,
  ResourceListOptions,
  StructuredValue,
} from '../../../BusinessForge.Studio/src/shared/contracts/generated-frontend';

export interface FormDraftState {
  readonly values: Readonly<Record<string, StructuredValue>>;
  readonly expectedVersion: string | null;
}

export interface MutationOutcome<Row> {
  readonly status: 'saved' | 'validation_error' | 'conflict' | 'forbidden';
  readonly row?: Row;
  readonly nextVersion?: string;
  readonly preservedDraft: FormDraftState;
  readonly fieldErrors: Readonly<Record<string, string>>;
  readonly message?: string;
}

type InputControl = 'text' | 'number' | 'date' | 'boolean' | 'enum' | 'lookup';

export function resolveFieldControl(typeRef: string): InputControl | null {
  const normalized = typeRef.trim().toLowerCase();
  if (!normalized) return null;
  if (normalized === 'string' || normalized === 'uuid' || normalized === 'text') return 'text';
  if (['byte', 'short', 'int', 'long', 'float', 'double', 'decimal', 'number'].includes(normalized)) return 'number';
  if (normalized === 'date' || normalized === 'datetime' || normalized === 'time') return 'date';
  if (normalized === 'bool' || normalized === 'boolean') return 'boolean';
  if (normalized.startsWith('enum:') || normalized.endsWith('status')) return 'enum';
  if (normalized.startsWith('lookup:') || normalized.endsWith('code') || normalized.endsWith('id')) return 'lookup';
  return 'text';
}

export function buildFieldView(field: FieldMetadata, mode: RecordScreenMode): ContractResult<FieldView> {
  const diagnostics: ContractDiagnostic[] = [];
  if (!field.wireName.trim()) {
    diagnostics.push({code: 'MISSING_WIRE_NAME', path: `fields.${field.id}.wireName`, message: `Field '${field.id}' has empty wireName.`});
  }
  const control = resolveFieldControl(field.typeRef);
  if (!control) {
    diagnostics.push({code: 'UNRESOLVED_TYPE_REF', path: `fields.${field.id}.typeRef`, message: `Field '${field.id}' has empty typeRef.`});
  }
  if (diagnostics.length > 0 || !control) return {ok: false, diagnostics};

  if (mode === 'list' || mode === 'detail') {
    return {ok: true, value: {kind: 'column', field}};
  }
  return {ok: true, value: {kind: 'input', field, control}};
}

export function encodeWritablePayload(
  draft: Readonly<Record<string, StructuredValue>>,
  fields: readonly FieldMetadata[],
): {readonly payload: Record<string, StructuredValue>; readonly fieldErrors: Record<string, string>} {
  const payload: Record<string, StructuredValue> = {};
  const fieldErrors: Record<string, string> = {};

  for (const field of fields) {
    if (field.readOnly) continue;
    const raw = draft[field.wireName];
    const control = resolveFieldControl(field.typeRef);
    const isEmpty = raw === undefined || raw === null || (typeof raw === 'string' && raw.trim() === '');

    if (isEmpty) {
      if (field.required) {
        fieldErrors[field.wireName] = `${field.label} is required.`;
      } else if (control === 'lookup' || raw === null || typeof raw === 'string') {
        payload[field.wireName] = null;
      }
      continue;
    }

    if (control === 'number') {
      const numeric = typeof raw === 'number' ? raw : Number(raw);
      if (!Number.isFinite(numeric)) {
        fieldErrors[field.wireName] = `${field.label} must be a valid number.`;
        continue;
      }
      payload[field.wireName] = numeric;
      continue;
    }

    if (control === 'boolean') {
      payload[field.wireName] = typeof raw === 'string' ? raw.trim().toLowerCase() === 'true' : Boolean(raw);
      continue;
    }

    payload[field.wireName] = typeof raw === 'string' ? raw.trim() : raw;
  }

  return {payload, fieldErrors};
}

export function mapMutationOutcome<Row>(
  status: number,
  body: unknown,
  draft: FormDraftState,
  etagHeader?: string | null,
): MutationOutcome<Row> {
  if (status === 409 || status === 412) {
    return {
      status: 'conflict',
      preservedDraft: draft,
      fieldErrors: {},
      message: 'This record was modified elsewhere. Review your preserved edits before reloading.',
    };
  }
  if (status === 403 || status === 428) {
    return {
      status: 'forbidden',
      preservedDraft: draft,
      fieldErrors: {},
      message: status === 428 ? 'Missing required concurrency version (If-Match).' : 'You do not have permission for this action.',
    };
  }
  const record = body && typeof body === 'object' && !Array.isArray(body) ? (body as Record<string, unknown>) : null;
  if (status >= 400) {
    const fieldErrors: Record<string, string> = {};
    const errorsObj = record?.errors;
    if (errorsObj && typeof errorsObj === 'object' && !Array.isArray(errorsObj)) {
      for (const [key, value] of Object.entries(errorsObj as Record<string, unknown>)) {
        fieldErrors[key] = Array.isArray(value) ? String(value[0] ?? 'Invalid value') : String(value);
      }
    }
    return {
      status: 'validation_error',
      preservedDraft: draft,
      fieldErrors,
      message: typeof record?.detail === 'string' ? record.detail : typeof record?.title === 'string' ? record.title : `Request failed (HTTP ${status}).`,
    };
  }
  return {
    status: 'saved',
    row: body as Row,
    nextVersion: etagHeader ?? draft.expectedVersion ?? undefined,
    preservedDraft: draft,
    fieldErrors: {},
  };
}

export function formatFieldValue(value: unknown, emptyDisplay = '—'): string {
  if (value === null || value === undefined) return emptyDisplay;
  if (typeof value === 'boolean') return value ? 'true' : 'false';
  if (typeof value === 'number') return Number.isFinite(value) ? String(value) : emptyDisplay;
  if (typeof value === 'string') return value.length > 0 ? value : emptyDisplay;
  try {
    return JSON.stringify(value);
  } catch {
    return String(value);
  }
}

export type ResourceListPhase = 'loading' | 'empty' | 'ready' | 'error' | 'forbidden';

export interface ResourceListStateInput<Row> {
  readonly options: ResourceListOptions;
  readonly loading: boolean;
  readonly rows?: readonly Row[];
  readonly total?: number;
  readonly error?: string | null;
  readonly errorStatus?: number | null;
  readonly forbidden?: boolean;
}

export interface ResourceListState<Row> {
  readonly phase: ResourceListPhase;
  readonly page: number;
  readonly pageSize: number;
  readonly total: number;
  readonly totalPages: number;
  readonly hasPreviousPage: boolean;
  readonly hasNextPage: boolean;
  readonly rows: readonly Row[];
  readonly sort: readonly {readonly fieldId: string; readonly direction: 'asc' | 'desc'}[];
  readonly filters: readonly {readonly fieldId: string; readonly operator: string; readonly value: StructuredValue}[];
  readonly message: string;
}

export function buildResourceListState<Row>(input: ResourceListStateInput<Row>): ResourceListState<Row> {
  const rawPageSize = Number.isFinite(input.options.pageSize) ? Math.trunc(input.options.pageSize) : 25;
  const pageSize = Math.max(1, rawPageSize || 25);
  const rows = input.rows ?? [];
  const total = Math.max(0, input.total ?? rows.length);
  const totalPages = total === 0 ? 1 : Math.ceil(total / pageSize);
  const rawPage = Number.isFinite(input.options.page) ? Math.trunc(input.options.page) : 1;
  const page = Math.min(totalPages, Math.max(1, rawPage));
  const hasPreviousPage = page > 1;
  const hasNextPage = page * pageSize < total;
  const sort = input.options.sort ?? [];
  const filters = input.options.filters ?? [];

  if (input.forbidden || input.errorStatus === 403) {
    return {
      phase: 'forbidden',
      page,
      pageSize,
      total,
      totalPages,
      hasPreviousPage,
      hasNextPage,
      rows,
      sort,
      filters,
      message: input.error?.trim() || 'You do not have permission to view these records.',
    };
  }

  if (input.error?.trim() || (input.errorStatus !== undefined && input.errorStatus !== null && input.errorStatus >= 400)) {
    return {
      phase: 'error',
      page,
      pageSize,
      total,
      totalPages,
      hasPreviousPage,
      hasNextPage,
      rows,
      sort,
      filters,
      message: input.error?.trim() || `Unable to load records (HTTP ${input.errorStatus ?? 500}).`,
    };
  }

  if (input.loading) {
    return {
      phase: 'loading',
      page,
      pageSize,
      total,
      totalPages,
      hasPreviousPage,
      hasNextPage,
      rows,
      sort,
      filters,
      message: 'Loading records…',
    };
  }

  if (total === 0 || rows.length === 0) {
    return {
      phase: 'empty',
      page,
      pageSize,
      total,
      totalPages,
      hasPreviousPage,
      hasNextPage,
      rows,
      sort,
      filters,
      message: 'No matching records.',
    };
  }

  return {
    phase: 'ready',
    page,
    pageSize,
    total,
    totalPages,
    hasPreviousPage,
    hasNextPage,
    rows,
    sort,
    filters,
    message: `${total} record(s)`,
  };
}

export function toggleListSort(options: ResourceListOptions, fieldId: string): ResourceListOptions {
  const existing = (options.sort ?? []).find((entry) => entry.fieldId === fieldId);
  const nextSort = !existing
    ? [{fieldId, direction: 'asc' as const}]
    : existing.direction === 'asc'
      ? [{fieldId, direction: 'desc' as const}]
      : [];
  return {...options, page: 1, sort: nextSort};
}

export function paginateListOptions(
  options: ResourceListOptions,
  nextPage: number,
  total?: number,
): ResourceListOptions {
  const pageSize = Math.max(1, Math.trunc(options.pageSize || 25));
  const maxPage = total !== undefined ? Math.max(1, Math.ceil(Math.max(0, total) / pageSize)) : Number.MAX_SAFE_INTEGER;
  const page = Math.min(maxPage, Math.max(1, Math.trunc(nextPage || 1)));
  return {...options, page};
}

export function filterListOptions(
  options: ResourceListOptions,
  filters: ResourceListOptions['filters'],
): ResourceListOptions {
  return {...options, page: 1, filters: filters ?? []};
}
