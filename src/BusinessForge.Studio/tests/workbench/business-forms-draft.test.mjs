import test from 'node:test';
import assert from 'node:assert/strict';
import {
  suggestFeatureDefaults,
  suggestFeatureFromName,
  suggestRuleDefaults,
} from '../../src/features/business-definition/business-forms-draft.ts';

test('suggestFeatureDefaults and suggestFeatureFromName derive stable IDs and operationIds', () => {
  const def = suggestFeatureDefaults('CadAssembly', 'query');
  assert.equal(def.id, 'CADASSEMBLY.CADASSEMBLYS.LIST');
  assert.equal(def.name, 'ListCadAssemblys');
  assert.equal(def.path, '/api/cadassemblys');
  assert.equal(def.operationId, 'cadassembly_list');

  const custom = suggestFeatureFromName('CadAssembly', 'query', 'Search Active Assemblies');
  assert.equal(custom.id, 'CADASSEMBLY.SEARCH_ACTIVE_ASSEMBLIES');
  assert.equal(custom.operationId, 'cadassembly_search_active_assemblies');
});

test('suggestRuleDefaults generates ruleId, errorCode, and message from entity, field, and kind', () => {
  const req = suggestRuleDefaults('CadAssembly', 'PartNumber', 'required');
  assert.deepEqual(req, {
    id: 'CADASSEMBLY_PARTNUMBER_REQUIRED',
    errorCode: 'PARTNUMBER_REQUIRED',
    message: 'PartNumber is required.',
  });

  const min = suggestRuleDefaults('CadAssembly', 'Revision', 'minimum', 1);
  assert.deepEqual(min, {
    id: 'CADASSEMBLY_REVISION_MINIMUM',
    errorCode: 'REVISION_MINIMUM',
    message: 'Revision must be at least 1.',
  });
});
