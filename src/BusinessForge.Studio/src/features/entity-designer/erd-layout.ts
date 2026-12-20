import type { Edge, Node } from '@xyflow/react';
import type { Entity, Relationship } from './model-draft';

export interface ErdTemplateField {
  name: string;
  type: string;
  required: boolean;
  unique?: boolean;
}

export interface ErdEntityTemplate {
  id: string;
  label: string;
  description: string;
  defaultName: string;
  fields: readonly ErdTemplateField[];
}

export const ENTITY_TEMPLATES: readonly ErdEntityTemplate[] = [
  {
    id: 'blank',
    label: 'Thực thể trống',
    description: 'Khóa chính UUID + trường Name',
    defaultName: 'Record',
    fields: [{ name: 'Name', type: 'string', required: true }],
  },
  {
    id: 'catalog-item',
    label: 'Mục danh mục',
    description: 'Code duy nhất, Name, Price, Stock',
    defaultName: 'CatalogItem',
    fields: [
      { name: 'Code', type: 'string', required: true, unique: true },
      { name: 'Name', type: 'string', required: true },
      { name: 'Price', type: 'decimal', required: true },
      { name: 'Stock', type: 'int', required: true },
    ],
  },
  {
    id: 'account',
    label: 'Tài khoản / Khách hàng',
    description: 'Name, Email duy nhất, CreatedAt',
    defaultName: 'Account',
    fields: [
      { name: 'Name', type: 'string', required: true },
      { name: 'Email', type: 'string', required: true, unique: true },
      { name: 'CreatedAt', type: 'datetime', required: true },
    ],
  },
  {
    id: 'order-line',
    label: 'Đơn / Giao dịch',
    description: 'ReferenceCode, Quantity, TotalAmount',
    defaultName: 'Transaction',
    fields: [
      { name: 'ReferenceCode', type: 'string', required: true, unique: true },
      { name: 'Quantity', type: 'int', required: true },
      { name: 'TotalAmount', type: 'decimal', required: true },
    ],
  },
];

export const FIELD_PRESETS: readonly ErdTemplateField[] = [
  { name: 'Title', type: 'string', required: true },
  { name: 'Email', type: 'string', required: true, unique: true },
  { name: 'Amount', type: 'decimal', required: true },
  { name: 'CreatedAt', type: 'datetime', required: true },
];

export type ErdPositionMap = Record<string, { x: number; y: number }>;

export function ensureUniqueEntityName(base: string, existing: readonly Entity[]): string {
  const clean = base.replace(/[^A-Za-z0-9]/g, '') || 'Entity';
  const normalized = clean[0].toUpperCase() + clean.slice(1);
  const taken = new Set(existing.map((e) => e.name.toLowerCase()));
  if (!taken.has(normalized.toLowerCase())) return normalized;
  let index = 2;
  while (taken.has(`${normalized}${index}`.toLowerCase())) index += 1;
  return `${normalized}${index}`;
}

export function computeErdAutoLayout(
  entities: readonly Entity[],
  existingPositions: ErdPositionMap = {},
): ErdPositionMap {
  const next: ErdPositionMap = {};
  const cols = Math.max(1, Math.min(3, Math.ceil(Math.sqrt(entities.length || 1))));
  entities.forEach((entity, idx) => {
    if (existingPositions[entity.name]) {
      next[entity.name] = existingPositions[entity.name];
    } else {
      const col = idx % cols;
      const row = Math.floor(idx / cols);
      next[entity.name] = { x: 48 + col * 310, y: 40 + row * 240 };
    }
  });
  return next;
}

export interface ErdNodeData extends Record<string, unknown> {
  entity: Entity;
  selected: boolean;
  canEdit?: boolean;
  onRenameField?: (entityName: string, fieldName: string, nextName: string) => void;
  onQuickAddField?: (entityName: string) => void;
}

export function toErdNodesAndEdges(
  entities: readonly Entity[],
  relationships: readonly Relationship[],
  positions: ErdPositionMap,
  selectedEntityName: string,
): { nodes: Node<ErdNodeData>[]; edges: Edge[] } {
  const layout = computeErdAutoLayout(entities, positions);
  const nodes: Node<ErdNodeData>[] = entities.map((entity) => ({
    id: entity.name,
    type: 'erdEntity',
    position: layout[entity.name] ?? { x: 48, y: 40 },
    selected: entity.name === selectedEntityName,
    data: { entity, selected: entity.name === selectedEntityName },
  }));

  const edges: Edge[] = relationships.map((rel) => ({
    id: rel.name,
    source: rel.from,
    target: rel.to,
    label: `${rel.name} (${rel.cardinality})`,
    animated: rel.cardinality === 'manyToMany',
    style: { stroke: '#60a5fa', strokeWidth: 2 },
    labelStyle: { fontSize: 11, fontWeight: 600, fill: '#f8fafc' },
    labelBgStyle: { fill: '#0f172a', fillOpacity: 0.92, stroke: '#334155', strokeWidth: 1 },
    labelBgPadding: [6, 3] as [number, number],
    labelBgBorderRadius: 6,
  }));

  return { nodes, edges };
}

export function suggestRelationshipDraft(
  from: string,
  to: string,
  targetEntity?: Entity,
): { name: string; foreignKey: string; inverseName: string } {
  const cleanFrom = from.trim() || 'Source';
  const cleanTo = to.trim() || 'Target';
  const fkCandidate =
    targetEntity?.fields.find((f) => f.name.toLowerCase() === `${cleanFrom.toLowerCase()}id`)?.name ??
    `${cleanFrom}Id`;
  return {
    name: `${cleanFrom}${cleanTo}s`,
    foreignKey: fkCandidate,
    inverseName: cleanFrom,
  };
}

/**
 * Normalizes user-entered entity or field names into PascalCase (`^[A-Z][A-Za-z0-9]*$`).
 */
export function formatModelIdentifier(raw: string): string {
  const tokens = raw
    .trim()
    .replace(/[^A-Za-z0-9]+/g, ' ')
    .split(/\s+/)
    .filter(Boolean);
  if (tokens.length === 0) return '';
  const joined = tokens
    .map((part) => part.charAt(0).toUpperCase() + part.slice(1))
    .join('')
    .replace(/^[^A-Za-z]+/, '');
  if (!joined) return '';
  return joined.charAt(0).toUpperCase() + joined.slice(1);
}
