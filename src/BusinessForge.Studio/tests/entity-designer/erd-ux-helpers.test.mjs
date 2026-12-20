import test from 'node:test';
import assert from 'node:assert/strict';
import { formatModelIdentifier } from '../../src/features/entity-designer/erd-layout.ts';
import { applyErdSuggestion, getErdCodeSuggestions } from '../../src/features/entity-designer/erd-autocomplete.ts';

test('EU-01: formatModelIdentifier normalizes spaces, underscores, and lowercase to PascalCase', () => {
  assert.equal(formatModelIdentifier('order_item'), 'OrderItem');
  assert.equal(formatModelIdentifier('invoice line 2'), 'InvoiceLine2');
  assert.equal(formatModelIdentifier('  customer '), 'Customer');
  assert.equal(formatModelIdentifier('123bad_name'), 'BadName');
  assert.equal(formatModelIdentifier('   '), '');
});

test('EU-02: getErdCodeSuggestions suggests Mermaid field types and constraints inside entity blocks', () => {
  const code = 'erDiagram\n  Order {\n    str';
  const result = getErdCodeSuggestions('mermaid', code, code.length, ['Order', 'Customer']);
  assert.equal(result.prefix, 'str');
  assert.ok(result.items.some((i) => i.label === 'string'));

  const relCode = 'erDiagram\n  Order ||';
  const relResult = getErdCodeSuggestions('mermaid', relCode, relCode.length, ['Order', 'Customer']);
  assert.ok(relResult.items.some((i) => i.label === '||--o{'));
});

test('EU-03: getErdCodeSuggestions suggests IR JSON keys and applies replacement at cursor', () => {
  const json = '{\n  "ent';
  const result = getErdCodeSuggestions('json', json, json.length, ['Order']);
  assert.equal(result.prefix, '"ent');
  const entitiesItem = result.items.find((i) => i.label === '"entities"');
  assert.ok(entitiesItem);

  const applied = applyErdSuggestion(json, json.length, result.prefix, entitiesItem);
  assert.equal(applied.nextText, '{\n  "entities": []');
});
