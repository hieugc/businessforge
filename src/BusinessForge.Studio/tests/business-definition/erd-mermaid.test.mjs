import test from 'node:test';
import assert from 'node:assert/strict';
import { applyMermaidErdToManifest, manifestToMermaidErd } from '../../src/features/entity-designer/erd-mermaid.ts';

test('FE-SUP-07: manifestToMermaidErd and applyMermaidErdToManifest round-trip entities and relationships', () => {
  const base = {
    schemaVersion: '1.0',
    project: 'crm',
    entities: [
      {
        name: 'Customer',
        primaryKey: 'Id',
        fields: [
          { name: 'Id', type: 'uuid', required: true },
          { name: 'Email', type: 'string', required: true, unique: true },
        ],
      },
      {
        name: 'Order',
        primaryKey: 'Id',
        fields: [
          { name: 'Id', type: 'uuid', required: true },
          { name: 'CustomerId', type: 'uuid', required: true },
        ],
      },
    ],
    relationships: [
      { name: 'CustomerOrders', from: 'Customer', to: 'Order', cardinality: 'oneToMany', foreignKey: 'CustomerId' },
    ],
  };

  const mermaid = manifestToMermaidErd(base.entities, base.relationships);
  assert.match(mermaid, /erDiagram/);
  assert.match(mermaid, /Customer \|\|--o\{ Order : "CustomerOrders"/);
  assert.match(mermaid, /string Email UK,REQ/);

  const parsed = applyMermaidErdToManifest(base, mermaid);
  assert.equal(parsed.ok, true);
  if (parsed.ok) {
    assert.equal(parsed.value.entities.length, 2);
    assert.equal(parsed.value.relationships?.length, 1);
    assert.equal(parsed.value.entities[0].fields[1].unique, true);
  }

  const invalid = applyMermaidErdToManifest(base, 'flowchart TD\n  A --> B');
  assert.equal(invalid.ok, false);
});
