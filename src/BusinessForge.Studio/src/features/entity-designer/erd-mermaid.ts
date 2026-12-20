import type { Entity, ManifestDraft, Relationship } from './model-draft';

export const MERMAID_ERD_SAMPLES: readonly { id: string; label: string; code: string }[] = [
  {
    id: 'crm',
    label: 'CRM (Account · Lead · Deal)',
    code: `erDiagram
  Account ||--o{ Lead : "owns"
  Lead ||--o{ Deal : "converts"
  Account {
    uuid Id PK
    string Name REQ
    string Domain UQ
  }
  Lead {
    uuid Id PK
    string Email UQ,REQ
    decimal Amount
  }
  Deal {
    uuid Id PK
    string Title REQ
    decimal Value REQ
  }`,
  },
  {
    id: 'ecommerce',
    label: 'E-Commerce (Customer · Order · Item)',
    code: `erDiagram
  Customer ||--o{ Order : "places"
  Order ||--o{ OrderItem : "contains"
  Customer {
    uuid Id PK
    string Email UQ,REQ
    string FullName REQ
  }
  Order {
    uuid Id PK
    string Code UQ,REQ
    decimal TotalAmount REQ
  }
  OrderItem {
    uuid Id PK
    int Quantity REQ
    decimal UnitPrice REQ
  }`,
  },
];

const CARDINALITY_TO_MERMAID: Record<Relationship['cardinality'], string> = {
  oneToOne: '||--||',
  oneToMany: '||--o{',
  manyToOne: '}o--||',
  manyToMany: '}o--o{',
};

const MERMAID_TO_CARDINALITY: Record<string, Relationship['cardinality']> = {
  '||--||': 'oneToOne',
  '||--o{': 'oneToMany',
  '||--|{': 'oneToMany',
  '}o--||': 'manyToOne',
  '}|--||': 'manyToOne',
  '}o--o{': 'manyToMany',
  '}|--|{': 'manyToMany',
};

/**
 * Serializes Business IR entities and relationships into Mermaid `erDiagram` syntax.
 */
export function manifestToMermaidErd(
  entities: readonly Entity[],
  relationships: readonly Relationship[],
): string {
  const lines: string[] = ['erDiagram'];
  for (const rel of relationships) {
    const arrow = CARDINALITY_TO_MERMAID[rel.cardinality] ?? '||--o{';
    lines.push(`  ${rel.from} ${arrow} ${rel.to} : "${rel.name}"`);
  }
  for (const entity of entities) {
    lines.push(`  ${entity.name} {`);
    const pk = entity.primaryKey ?? 'Id';
    for (const f of entity.fields) {
      const flags = [
        f.name === pk ? 'PK' : '',
        f.unique ? 'UK' : '',
        f.required && f.name !== pk ? 'REQ' : '',
      ]
        .filter(Boolean)
        .join(',');
      lines.push(`    ${f.type} ${f.name}${flags ? ` ${flags}` : ''}`);
    }
    lines.push('  }');
  }
  return lines.join('\n');
}

/**
 * Parses Mermaid `erDiagram` text into updated entities and relationships on a base ManifestDraft.
 */
export function applyMermaidErdToManifest(
  base: ManifestDraft,
  source: string,
): { ok: true; value: ManifestDraft } | { ok: false; error: string } {
  const lines = source.split(/\r?\n/).map((l) => l.trim()).filter((l) => l && !l.startsWith('%%'));
  if (!lines.length || !lines[0].toLowerCase().startsWith('erdiagram')) {
    return { ok: false, error: 'Mermaid ERD phải bắt đầu bằng "erDiagram".' };
  }

  const entitiesMap = new Map<string, Entity>();
  const relationships: Relationship[] = [];
  let currentEntity: Entity | null = null;

  for (let i = 1; i < lines.length; i += 1) {
    const line = lines[i];
    if (line === '}') {
      currentEntity = null;
      continue;
    }
    const blockStart = line.match(/^([A-Z][A-Za-z0-9_]*)\s*\{$/);
    if (blockStart) {
      const name = blockStart[1];
      currentEntity = entitiesMap.get(name) ?? { name, primaryKey: 'Id', fields: [] };
      entitiesMap.set(name, currentEntity);
      continue;
    }
    if (currentEntity) {
      const fieldMatch = line.match(/^([A-Za-z0-9_<>[\]]+)\s+([A-Za-z0-9_]+)(?:\s+(.*))?$/);
      if (!fieldMatch) continue;
      const [, type, name, rest = ''] = fieldMatch;
      const upper = rest.toUpperCase();
      const isPk = upper.includes('PK');
      if (isPk) currentEntity.primaryKey = name;
      currentEntity.fields.push({
        name,
        type,
        required: isPk || upper.includes('REQ') || upper.includes('NOT NULL'),
        unique: upper.includes('UK') || undefined,
      });
      continue;
    }
    const relMatch = line.match(
      /^([A-Z][A-Za-z0-9_]*)\s+(\|\|--\|\||\|\|--o\{|\|\|--\|\{|\}o--\|\||\}\|--\|\||\}o--o\{|\}\|--\|\{)\s+([A-Z][A-Za-z0-9_]*)\s*:\s*"?([^"]+)"?$/,
    );
    if (relMatch) {
      const [, from, op, to, label] = relMatch;
      const cardinality = MERMAID_TO_CARDINALITY[op] ?? 'oneToMany';
      const cleanName = label.trim().replace(/[^A-Za-z0-9_]/g, '') || `${from}${to}`;
      relationships.push({
        name: cleanName,
        from,
        to,
        cardinality,
        foreignKey: `${from}Id`,
      });
    }
  }

  for (const rel of relationships) {
    if (!entitiesMap.has(rel.from)) {
      entitiesMap.set(rel.from, { name: rel.from, primaryKey: 'Id', fields: [{ name: 'Id', type: 'uuid', required: true }] });
    }
    if (!entitiesMap.has(rel.to)) {
      entitiesMap.set(rel.to, { name: rel.to, primaryKey: 'Id', fields: [{ name: 'Id', type: 'uuid', required: true }] });
    }
  }

  if (entitiesMap.size === 0) {
    return { ok: false, error: 'Không tìm thấy entity hợp lệ trong Mermaid erDiagram.' };
  }

  const mergedEntities: Entity[] = Array.from(entitiesMap.values()).map((ent) => ({
    ...ent,
    fields: ent.fields.length > 0 ? ent.fields : [{ name: 'Id', type: 'uuid', required: true }],
  }));

  return {
    ok: true,
    value: {
      ...base,
      entities: mergedEntities,
      relationships,
    },
  };
}
