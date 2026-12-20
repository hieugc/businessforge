export interface CodeSuggestion {
  label: string;
  insertText: string;
  hint: string;
}

const MERMAID_TYPES: readonly CodeSuggestion[] = [
  { label: 'uuid', insertText: 'uuid ', hint: 'Primary / foreign key UUID' },
  { label: 'string', insertText: 'string ', hint: 'Text (short)' },
  { label: 'int', insertText: 'int ', hint: 'Integer number' },
  { label: 'decimal', insertText: 'decimal ', hint: 'Currency / decimal' },
  { label: 'bool', insertText: 'bool ', hint: 'Boolean flag' },
  { label: 'date', insertText: 'date ', hint: 'Calendar date' },
  { label: 'datetime', insertText: 'datetime ', hint: 'Timestamp' },
  { label: 'text', insertText: 'text ', hint: 'Long text' },
];

const MERMAID_CONSTRAINTS: readonly CodeSuggestion[] = [
  { label: 'PK', insertText: 'PK', hint: 'Primary key' },
  { label: 'REQ', insertText: 'REQ', hint: 'Required field' },
  { label: 'UQ', insertText: 'UQ', hint: 'Unique constraint' },
  { label: 'FK', insertText: 'FK', hint: 'Foreign key' },
];

const MERMAID_RELATIONS: readonly CodeSuggestion[] = [
  { label: '||--o{', insertText: '||--o{ Target : "rel"', hint: 'One-to-many' },
  { label: '||--||', insertText: '||--|| Target : "rel"', hint: 'One-to-one' },
  { label: '}o--o{', insertText: '}o--o{ Target : "rel"', hint: 'Many-to-many' },
];

const JSON_KEYS: readonly CodeSuggestion[] = [
  { label: '"entities"', insertText: '"entities": []', hint: 'Entity list' },
  { label: '"relationships"', insertText: '"relationships": []', hint: 'Relationship list' },
  { label: '"types"', insertText: '"types": []', hint: 'Enum & lookup types' },
  { label: '"fields"', insertText: '"fields": []', hint: 'Entity fields' },
  { label: '"name"', insertText: '"name": ""', hint: 'Identifier' },
  { label: '"type"', insertText: '"type": "string"', hint: 'Field data type' },
  { label: '"required"', insertText: '"required": true', hint: 'Required flag' },
  { label: '"unique"', insertText: '"unique": false', hint: 'Unique flag' },
  { label: '"cardinality"', insertText: '"cardinality": "oneToMany"', hint: 'oneToOne | oneToMany | manyToMany' },
  { label: '"foreignKey"', insertText: '"foreignKey": ""', hint: 'Foreign key field' },
];

export interface SuggestionQueryResult {
  prefix: string;
  items: readonly CodeSuggestion[];
}

export function getErdCodeSuggestions(
  lang: 'mermaid' | 'json',
  text: string,
  cursorOffset: number,
  entityNames: readonly string[],
  forceOpen = false,
): SuggestionQueryResult {
  const safeCursor = Math.max(0, Math.min(cursorOffset, text.length));
  const before = text.slice(0, safeCursor);
  const currentLine = before.split('\n').pop() ?? '';
  const tokenMatch = currentLine.match(/([A-Za-z0-9_"{}|\-]+)$/);
  const prefix = tokenMatch ? tokenMatch[1] : '';

  if (!forceOpen && prefix.length < 1) {
    return { prefix: '', items: [] };
  }

  let pool: CodeSuggestion[];
  if (lang === 'json') {
    pool = [
      ...JSON_KEYS,
      ...MERMAID_TYPES.map((t) => ({ label: `"${t.label}"`, insertText: `"${t.label}"`, hint: t.hint })),
      ...entityNames.map((n) => ({ label: `"${n}"`, insertText: `"${n}"`, hint: 'Entity' })),
    ];
  } else {
    const insideBlock = (before.match(/\{/g)?.length ?? 0) > (before.match(/\}/g)?.length ?? 0);
    const entityItems: CodeSuggestion[] = entityNames.map((name) => ({
      label: name,
      insertText: name,
      hint: 'Entity',
    }));
    pool = insideBlock
      ? [...MERMAID_TYPES, ...MERMAID_CONSTRAINTS, ...entityItems]
      : [...entityItems, ...MERMAID_RELATIONS, ...MERMAID_TYPES];
  }

  const lower = prefix.toLowerCase();
  const filtered = prefix
    ? pool.filter((item) => item.label.toLowerCase().includes(lower) && item.label !== prefix)
    : pool;
  return { prefix, items: filtered.slice(0, 7) };
}

export function applyErdSuggestion(
  text: string,
  cursorOffset: number,
  prefix: string,
  suggestion: CodeSuggestion,
): { nextText: string; nextCursor: number } {
  const safeCursor = Math.max(0, Math.min(cursorOffset, text.length));
  const start = Math.max(0, safeCursor - prefix.length);
  const nextText = text.slice(0, start) + suggestion.insertText + text.slice(safeCursor);
  return {
    nextText,
    nextCursor: start + suggestion.insertText.length,
  };
}
