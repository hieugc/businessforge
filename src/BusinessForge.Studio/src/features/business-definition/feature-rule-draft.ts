import type {commitProjectRevision} from '../../shared/api/session-api';
import type {ContractDiagnostic, ContractResult} from '../../shared/contracts/generated-frontend';
import type {FeatureRuleEditor, RuleDraft, RuleEdit, RuleSelection} from '../../shared/contracts/studio-authoring';
import type {Entity, Field, ManifestDraft} from '../entity-designer/model-draft';

export type RuleOperator = 'minimum' | 'maximum' | 'email' | 'custom';
export type RuleKind = RuleOperator | 'required' | 'unique';

export interface RuleExample {
  readonly given: unknown;
  readonly expectedValid: boolean;
}

export interface ManifestRule {
  readonly id: string;
  readonly entityId: string;
  readonly featureId?: string;
  readonly fieldId?: string;
  readonly kind: RuleKind;
  readonly operand?: number;
  readonly isAsync?: boolean;
  readonly fixtureId?: string;
  readonly errorCode: string;
  readonly message: string;
  readonly examples?: readonly RuleExample[];
}

export interface ManifestFeature {
  readonly id: string;
  readonly name: string;
  readonly label?: string;
  readonly description?: string;
  readonly implementation: string;
  readonly steps: readonly string[];
  readonly entityId?: string;
  readonly kind?: string;
  readonly input?: readonly unknown[];
  readonly output?: unknown;
  readonly api?: unknown;
  readonly version?: string;
  readonly isAsync?: boolean;
  readonly sideEffect?: 'pure' | 'read' | 'write' | 'external' | 'background';
  readonly scope?: 'global' | 'workspace' | 'owner' | 'unspecified';
  readonly handlerKey?: string;
  readonly sourcePath?: string;
  readonly [key: string]: unknown;
}

export interface FeatureEdit {
  readonly featureId: string;
  readonly value: ManifestFeature;
}

export type FeatureRuleDraftEditor = Omit<FeatureRuleEditor<ManifestDraft, ManifestRule, ManifestFeature>, 'saveRevision'>;

const NUMERIC_TYPES = new Set(['byte', 'short', 'int', 'long', 'float', 'double', 'decimal']);
const INTEGER_RANGES: Record<string, readonly [number, number]> = {
  byte: [0, 255],
  short: [-32768, 32767],
  int: [-2147483648, 2147483647],
  long: [Number.MIN_SAFE_INTEGER, Number.MAX_SAFE_INTEGER],
};
const AUTHORABLE_OPERATORS = new Set<RuleOperator>(['minimum', 'maximum', 'email', 'custom']);
const IDENTIFIER_PATTERN = /^[A-Za-z_][A-Za-z0-9_]*$/;
const ERROR_CODE_PATTERN = /^[A-Z][A-Z0-9_]*$/;
const FIXTURE_ID_PATTERN = /^[A-Za-z0-9][A-Za-z0-9._-]*$/;

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function nonEmptyString(value: unknown): value is string {
  return typeof value === 'string' && value.trim().length > 0;
}

function addDiag(diagnostics: ContractDiagnostic[], code: string, path: string, message: string): void {
  diagnostics.push({code, path, message});
}

function requireText(
  diagnostics: ContractDiagnostic[], value: unknown, code: string, path: string, message: string, pattern?: RegExp,
): boolean {
  if (!nonEmptyString(value) || (pattern && !pattern.test(value))) {
    addDiag(diagnostics, code, path, message);
    return false;
  }
  return true;
}

function fieldStableId(entity: Entity, field: Field): string {
  return field.id ?? `${entity.id ?? entity.name}.${field.name}`;
}

function matchesFieldId(entity: Entity, field: Field, fieldId: string): boolean {
  if (field.id !== undefined) return field.id === fieldId;
  return `${entity.id ?? entity.name}.${field.name}` === fieldId || `${entity.name}.${field.name}` === fieldId;
}

function toUpperToken(value: string): string {
  const token = value.replace(/[^A-Za-z0-9]+/g, '_').replace(/^_+|_+$/g, '').toUpperCase();
  if (!token) return 'RULE';
  return /^[A-Z]/.test(token) ? token : `R_${token}`;
}

function findFeature(features: readonly unknown[], featureId: string): {index: number; feature: ManifestFeature} | null {
  for (let index = 0; index < features.length; index++) {
    const item = features[index];
    if (isRecord(item) && item.id === featureId) return {index, feature: item as ManifestFeature};
  }
  return null;
}

function findEntity(entities: readonly Entity[], entityId: string): Entity | null {
  return entities.find(entity => entity.name === entityId || (entity.id !== undefined && entity.id === entityId)) ?? null;
}

function resolveFeature(
  features: readonly unknown[], featureId: unknown, path: string, diagnostics: ContractDiagnostic[],
): {index: number; feature: ManifestFeature} | null {
  if (!nonEmptyString(featureId)) {
    addDiag(diagnostics, 'INVALID_FEATURE_ID', path, 'featureId không được để trống.');
    return null;
  }
  const found = findFeature(features, featureId);
  if (!found) addDiag(diagnostics, 'UNKNOWN_FEATURE', path, `Không tìm thấy feature '${featureId}' trong manifest.`);
  return found;
}

function resolveEntityField(
  entities: readonly Entity[], scopedEntity: Entity | null, fieldId: unknown,
  path: string, requireResolved: boolean, diagnostics: ContractDiagnostic[],
): {entity: Entity; field: Field} | null {
  if (!nonEmptyString(fieldId)) {
    addDiag(diagnostics, requireResolved ? 'MISSING_FIELD_ID' : 'INVALID_FIELD_ID', path, 'fieldId không được để trống.');
    return null;
  }
  const matches: Array<{entity: Entity; field: Field}> = [];
  for (const entity of scopedEntity ? [scopedEntity] : entities) {
    for (const field of entity.fields) {
      if (matchesFieldId(entity, field, fieldId)) matches.push({entity, field});
    }
  }
  if (matches.length === 0) {
    if (scopedEntity || requireResolved) {
      const scope = scopedEntity ? ` trên entity '${scopedEntity.name}'` : ' trong manifest';
      addDiag(diagnostics, 'UNKNOWN_FIELD', path, `Không tìm thấy field '${fieldId}'${scope}.`);
    }
    return null;
  }
  if (matches.length > 1) {
    if (scopedEntity || requireResolved) addDiag(diagnostics, 'AMBIGUOUS_FIELD', path, `fieldId '${fieldId}' khớp nhiều field.`);
    return null;
  }
  return matches[0];
}

function validateModelStructure(model: unknown, diagnostics: ContractDiagnostic[]): model is ManifestDraft {
  if (!isRecord(model) || !Array.isArray(model.entities)) {
    addDiag(diagnostics, 'INVALID_MANIFEST', 'entities', 'Manifest draft thiếu danh sách entities hợp lệ.');
    return false;
  }
  if (model.features !== undefined && !Array.isArray(model.features)) {
    addDiag(diagnostics, 'INVALID_FEATURES_ARRAY', 'features', 'Features phải là mảng.');
    return false;
  }
  if (model.rules !== undefined && !Array.isArray(model.rules)) {
    addDiag(diagnostics, 'INVALID_RULES_ARRAY', 'rules', 'Rules phải là mảng.');
    return false;
  }
  return true;
}

function validateOperatorAndOperand(
  operator: unknown, operand: unknown, field: Field | null, operatorPath: string, operandPath: string,
  requireAbsentOperandWhenUnbound: boolean, diagnostics: ContractDiagnostic[],
): operator is RuleOperator {
  if (typeof operator !== 'string' || !AUTHORABLE_OPERATORS.has(operator as RuleOperator)) {
    const message = operator === 'required' || operator === 'unique'
      ? 'Rule required/unique được suy ra từ thuộc tính field, không khai báo trực tiếp trong rules.'
      : 'Toán tử rule không được hỗ trợ trong manifest.';
    addDiag(diagnostics, 'UNSUPPORTED_OPERATOR', operatorPath, message);
    return false;
  }
  if (operator === 'minimum' || operator === 'maximum') {
    if (field && !NUMERIC_TYPES.has(field.type)) {
      addDiag(diagnostics, 'INCOMPATIBLE_FIELD_TYPE', operatorPath, `Toán tử ${operator} yêu cầu field kiểu số, nhưng nhận được ${field.type}.`);
    }
    // Never coerce strings (including locale decimals like "10,5") or booleans into numbers.
    if (typeof operand !== 'number' || !Number.isFinite(operand)) {
      addDiag(diagnostics, 'INVALID_OPERAND_TYPE', operandPath, `Toán tử ${operator} yêu cầu operand kiểu số đúng chuẩn JSON, không ép kiểu.`);
    } else if (field && field.type in INTEGER_RANGES) {
      const [min, max] = INTEGER_RANGES[field.type];
      if (!Number.isInteger(operand) || operand < min || operand > max) {
        addDiag(diagnostics, 'INVALID_OPERAND_TYPE', operandPath, `Operand phải là số nguyên hợp lệ trong phạm vi kiểu ${field.type}.`);
      }
    }
    return true;
  }
  if (operator === 'email' && field && field.type !== 'string') {
    addDiag(diagnostics, 'INCOMPATIBLE_FIELD_TYPE', operatorPath, `Toán tử email yêu cầu field kiểu string, nhưng nhận được ${field.type}.`);
  }
  const hasOperand = requireAbsentOperandWhenUnbound ? operand !== undefined : operand !== null && operand !== undefined;
  if (hasOperand) addDiag(diagnostics, 'UNEXPECTED_OPERAND', operandPath, `Toán tử ${operator} không nhận operand.`);
  return true;
}

function defaultMessage(fieldName: string, operator: RuleOperator, operand: unknown): string {
  switch (operator) {
    case 'minimum': return `${fieldName} must be at least ${String(operand)}`;
    case 'maximum': return `${fieldName} must be at most ${String(operand)}`;
    case 'email': return `${fieldName} must be a valid email address`;
    case 'custom': return `${fieldName} failed custom validation`;
  }
}

export function buildRuleDraft(model: ManifestDraft, selection: RuleSelection): ContractResult<RuleDraft<ManifestRule>> {
  const diagnostics: ContractDiagnostic[] = [];
  if (!validateModelStructure(model, diagnostics)) return {ok: false, diagnostics};
  if (!isRecord(selection)) {
    return {ok: false, diagnostics: [{code: 'INVALID_SELECTION', path: 'selection', message: 'Rule selection không hợp lệ.'}]};
  }

  const featureMatch = resolveFeature(model.features ?? [], selection.featureId, 'selection.featureId', diagnostics);
  let scopedEntity: Entity | null = null;
  if (featureMatch && featureMatch.feature.entityId !== undefined) {
    scopedEntity = findEntity(model.entities, String(featureMatch.feature.entityId));
    if (!scopedEntity) {
      addDiag(diagnostics, 'UNKNOWN_ENTITY', 'selection.featureId', `Feature '${featureMatch.feature.id}' trỏ tới entity không tồn tại '${String(featureMatch.feature.entityId)}'.`);
    }
  }

  const fieldTarget = resolveEntityField(
    model.entities, scopedEntity, selection.fieldId, 'selection.fieldId',
    !!(scopedEntity || !featureMatch || featureMatch.feature.entityId === undefined), diagnostics,
  );
  validateOperatorAndOperand(selection.operator, selection.operand, fieldTarget?.field ?? null, 'selection.operator', 'selection.operand', false, diagnostics);

  if (diagnostics.length > 0 || !featureMatch || !fieldTarget) return {ok: false, diagnostics};

  const operator = selection.operator as RuleOperator;
  const id = `${toUpperToken(featureMatch.feature.id)}_${toUpperToken(fieldTarget.field.name)}_${operator.toUpperCase()}`;
  const errorSuffix = operator === 'minimum' ? 'MIN' : operator === 'maximum' ? 'MAX' : 'INVALID';
  const errorCode = `${toUpperToken(fieldTarget.entity.name)}_${toUpperToken(fieldTarget.field.name)}_${errorSuffix}`;
  const rule: ManifestRule = {
    id,
    entityId: fieldTarget.entity.name,
    featureId: featureMatch.feature.id,
    fieldId: fieldStableId(fieldTarget.entity, fieldTarget.field),
    kind: operator,
    ...(operator === 'minimum' || operator === 'maximum' ? {operand: selection.operand as number} : {}),
    errorCode,
    message: defaultMessage(fieldTarget.field.name, operator, selection.operand),
  };
  return {ok: true, value: {id, rule}};
}

function validateUpsertRule(
  model: ManifestDraft, draft: RuleDraft<ManifestRule>, diagnostics: ContractDiagnostic[],
): {existingIndex: number; normalizedRule: ManifestRule} | null {
  if (!isRecord(draft) || !nonEmptyString(draft.id) || !isRecord(draft.rule)) {
    addDiag(diagnostics, 'INVALID_RULE_DRAFT', 'edit.draft', 'RuleDraft không hợp lệ.');
    return null;
  }

  const seenRuleIds = new Set<string>();
  let existingIndex = -1;
  for (const [index, item] of (model.rules ?? []).entries()) {
    if (!isRecord(item) || !nonEmptyString(item.id)) {
      addDiag(diagnostics, 'INVALID_EXISTING_RULE', `rules[${index}]`, 'Rule hiện có thiếu id hợp lệ.');
      continue;
    }
    if (seenRuleIds.has(item.id)) addDiag(diagnostics, 'DUPLICATE_RULE_ID', `rules[${index}].id`, `Trùng rule id '${item.id}'.`);
    else seenRuleIds.add(item.id);
    if (item.id === draft.id && existingIndex === -1) existingIndex = index;
  }

  const raw = draft.rule;
  if (requireText(diagnostics, raw.id, 'INVALID_RULE_ID', 'draft.rule.id', 'rule.id không được để trống.') && raw.id !== draft.id) {
    addDiag(diagnostics, 'RULE_ID_MISMATCH', 'draft.rule.id', 'draft.rule.id phải khớp draft.id.');
  }

  let entity: Entity | null = null;
  if (requireText(diagnostics, raw.entityId, 'INVALID_ENTITY_ID', 'draft.rule.entityId', 'entityId không hợp lệ.', IDENTIFIER_PATTERN)) {
    entity = findEntity(model.entities, raw.entityId);
    if (!entity) addDiag(diagnostics, 'UNKNOWN_ENTITY', 'draft.rule.entityId', `Không tìm thấy entity '${raw.entityId}'.`);
  }

  if (raw.featureId !== undefined) {
    const featureMatch = resolveFeature(model.features ?? [], raw.featureId, 'draft.rule.featureId', diagnostics);
    if (featureMatch && featureMatch.feature.entityId !== undefined && entity && featureMatch.feature.entityId !== entity.name) {
      addDiag(diagnostics, 'FEATURE_ENTITY_MISMATCH', 'draft.rule.featureId', `Feature '${raw.featureId}' thuộc entity '${String(featureMatch.feature.entityId)}', không phải '${entity.name}'.`);
    }
  }

  const fieldTarget = resolveEntityField(
    model.entities, entity, raw.fieldId, 'draft.rule.fieldId', entity !== null || !nonEmptyString(raw.fieldId), diagnostics,
  );
  validateOperatorAndOperand(raw.kind, raw.operand, fieldTarget?.field ?? null, 'draft.rule.kind', 'draft.rule.operand', true, diagnostics);

  if (raw.isAsync !== undefined && typeof raw.isAsync !== 'boolean') {
    addDiag(diagnostics, 'INVALID_IS_ASYNC', 'draft.rule.isAsync', 'isAsync phải là boolean.');
  } else if (raw.isAsync === true && raw.kind !== 'custom') {
    addDiag(diagnostics, 'INVALID_ASYNC_RULE', 'draft.rule.isAsync', 'Chỉ rule custom mới hỗ trợ isAsync.');
  }
  if (raw.isAsync === true && !nonEmptyString(raw.fixtureId)) {
    addDiag(diagnostics, 'MISSING_FIXTURE_ID', 'draft.rule.fixtureId', 'Async custom rule yêu cầu fixtureId.');
  }
  if (raw.fixtureId !== undefined) {
    requireText(diagnostics, raw.fixtureId, 'INVALID_FIXTURE_ID', 'draft.rule.fixtureId', 'fixtureId không hợp lệ.', FIXTURE_ID_PATTERN);
  }
  requireText(diagnostics, raw.errorCode, 'INVALID_ERROR_CODE', 'draft.rule.errorCode', 'errorCode phải theo dạng SCREAMING_SNAKE_CASE.', ERROR_CODE_PATTERN);
  requireText(diagnostics, raw.message, 'INVALID_MESSAGE', 'draft.rule.message', 'message không được để trống.');
  if (raw.examples !== undefined) {
    if (!Array.isArray(raw.examples)) {
      addDiag(diagnostics, 'INVALID_EXAMPLES', 'draft.rule.examples', 'examples phải là mảng.');
    } else {
      for (const [i, example] of raw.examples.entries()) {
        if (!isRecord(example) || !('given' in example) || typeof example.expectedValid !== 'boolean') {
          addDiag(diagnostics, 'INVALID_EXAMPLE', `draft.rule.examples[${i}]`, 'Mỗi example phải có given và boolean expectedValid.');
        }
      }
    }
  }

  if (diagnostics.length > 0 || !entity || !fieldTarget) return null;

  const normalizedRule: ManifestRule = {
    id: draft.id,
    entityId: entity.name,
    ...(raw.featureId !== undefined ? {featureId: raw.featureId} : {}),
    fieldId: fieldStableId(entity, fieldTarget.field),
    kind: raw.kind as RuleOperator,
    ...(raw.kind === 'minimum' || raw.kind === 'maximum' ? {operand: raw.operand as number} : {}),
    ...(raw.isAsync !== undefined ? {isAsync: raw.isAsync} : {}),
    ...(raw.fixtureId !== undefined ? {fixtureId: raw.fixtureId} : {}),
    errorCode: raw.errorCode,
    message: raw.message,
    ...(raw.examples !== undefined ? {examples: structuredClone(raw.examples)} : {}),
  };
  return {existingIndex, normalizedRule};
}

export function applyRuleEdit(model: ManifestDraft, edit: RuleEdit<ManifestRule>): ContractResult<ManifestDraft> {
  const diagnostics: ContractDiagnostic[] = [];
  if (!validateModelStructure(model, diagnostics)) return {ok: false, diagnostics};
  if (!isRecord(edit) || (edit.kind !== 'upsert' && edit.kind !== 'remove')) {
    return {ok: false, diagnostics: [{code: 'INVALID_RULE_EDIT', path: 'edit', message: 'Lệnh sửa rule không hợp lệ.'}]};
  }

  if (edit.kind === 'remove') {
    if (!nonEmptyString(edit.id)) {
      return {ok: false, diagnostics: [{code: 'INVALID_RULE_ID', path: 'edit.id', message: 'edit.id không được để trống.'}]};
    }
    if (!(model.rules ?? []).some(item => isRecord(item) && item.id === edit.id)) {
      return {ok: false, diagnostics: [{code: 'UNKNOWN_RULE', path: 'edit.id', message: `Không tìm thấy rule '${edit.id}'.`}]};
    }
    const next = structuredClone(model);
    next.rules = (next.rules ?? []).filter(item => !isRecord(item) || item.id !== edit.id);
    return {ok: true, value: next};
  }

  const validated = validateUpsertRule(model, edit.draft, diagnostics);
  if (!validated || diagnostics.length > 0) return {ok: false, diagnostics};

  const next = structuredClone(model);
  const nextRules = [...(next.rules ?? [])];
  if (validated.existingIndex >= 0) nextRules[validated.existingIndex] = validated.normalizedRule;
  else nextRules.push(validated.normalizedRule);
  next.rules = nextRules;
  return {ok: true, value: next};
}

export function applyFeatureEdit(model: ManifestDraft, edit: FeatureEdit): ContractResult<ManifestDraft> {
  const diagnostics: ContractDiagnostic[] = [];
  if (!validateModelStructure(model, diagnostics)) return {ok: false, diagnostics};
  if (!isRecord(edit)) {
    return {ok: false, diagnostics: [{code: 'INVALID_FEATURE_EDIT', path: 'edit', message: 'Lệnh sửa feature không hợp lệ.'}]};
  }

  const features = model.features ?? [];
  const featureMatch = resolveFeature(features, edit.featureId, 'edit.featureId', diagnostics);
  if (!isRecord(edit.value)) {
    addDiag(diagnostics, 'INVALID_FEATURE_VALUE', 'edit.value', 'Giá trị feature phải là object.');
    return {ok: false, diagnostics};
  }

  const value = edit.value;
  if (nonEmptyString(edit.featureId) && value.id !== edit.featureId) {
    addDiag(diagnostics, 'FEATURE_ID_IMMUTABLE', 'edit.value.id', 'Không được thay đổi stable ID của feature.');
  }
  requireText(diagnostics, value.name, 'INVALID_FEATURE_NAME', 'edit.value.name', 'Tên feature phải là identifier hợp lệ.', IDENTIFIER_PATTERN);
  if (value.label !== undefined) requireText(diagnostics, value.label, 'INVALID_FEATURE_LABEL', 'edit.value.label', 'Label feature không được để trống.');
  requireText(diagnostics, value.implementation, 'INVALID_FEATURE_IMPLEMENTATION', 'edit.value.implementation', 'implementation không được để trống.');
  if (!Array.isArray(value.steps) || !value.steps.every(step => nonEmptyString(step))) {
    addDiag(diagnostics, 'INVALID_FEATURE_STEPS', 'edit.value.steps', 'steps phải là mảng chuỗi không rỗng.');
  }
  if (value.entityId !== undefined) {
    if (!nonEmptyString(value.entityId) || !findEntity(model.entities, value.entityId)) {
      addDiag(diagnostics, 'UNKNOWN_ENTITY', 'edit.value.entityId', `Không tìm thấy entity '${String(value.entityId)}'.`);
    } else if (featureMatch) {
      const conflictingRule = (model.rules ?? []).find(rule => isRecord(rule) && rule.featureId === edit.featureId && rule.entityId !== value.entityId);
      if (isRecord(conflictingRule)) {
        addDiag(diagnostics, 'FEATURE_ENTITY_MISMATCH', 'edit.value.entityId', `Rule '${String(conflictingRule.id)}' đang gắn với entity '${String(conflictingRule.entityId)}'.`);
      }
    }
  }

  const operationId = isRecord(value.api) && nonEmptyString(value.api.operationId) ? value.api.operationId : null;
  if (operationId !== null && features.some(item =>
    isRecord(item) && item.id !== edit.featureId && isRecord(item.api) && item.api.operationId === operationId,
  )) {
    addDiag(diagnostics, 'DUPLICATE_OPERATION_ID', 'edit.value.api.operationId', `operationId '${operationId}' đã được feature khác sử dụng.`);
  }

  if (diagnostics.length > 0 || !featureMatch) return {ok: false, diagnostics};

  const next = structuredClone(model);
  const nextFeatures = [...(next.features ?? [])];
  const updatedFeature = structuredClone(value);
  if (typeof updatedFeature.label === 'string') {
    (updatedFeature as Record<string, unknown>).label = updatedFeature.label.trim();
  }
  nextFeatures[featureMatch.index] = updatedFeature;
  next.features = nextFeatures;
  return {ok: true, value: next};
}

export const featureRuleEditor: FeatureRuleDraftEditor = {
  buildRuleDraft,
  applyRuleEdit,
  applyFeatureEdit,
};

export function createFeatureRuleEditor(
  saveRevision: typeof commitProjectRevision,
): FeatureRuleEditor<ManifestDraft, ManifestRule, ManifestFeature> {
  return {buildRuleDraft, applyRuleEdit, applyFeatureEdit, saveRevision};
}
