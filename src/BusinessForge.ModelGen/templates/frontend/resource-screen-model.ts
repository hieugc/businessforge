import type {
  ContractDiagnostic,
  ContractResult,
  FieldMetadata,
  FieldView,
  RecordScreenMode,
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
      payload[field.wireName] = Boolean(raw);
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
