import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {
  applyFeatureEdit,
  applyRuleEdit,
  buildRuleDraft,
  createFeatureRuleEditor,
  featureRuleEditor,
} from '../../src/features/business-definition/feature-rule-draft.ts';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const crmFixturePath = path.resolve(__dirname, '../../../../business/projects/crm.json');
const loadCrmManifest = () => JSON.parse(fs.readFileSync(crmFixturePath, 'utf8'));

function createSampleManifest() {
  const crm = loadCrmManifest();
  crm.entities[0].fields.push({name: 'Score', type: 'int', required: false});
  crm.features[0].label = 'Assign Lead';
  return crm;
}

test('1. Rule pointing to non-existent feature or field reports diagnostics at the exact path', () => {
  const model = createSampleManifest();

  const missingFeature = buildRuleDraft(model, {
    featureId: 'CRM.LEADS.MISSING',
    fieldId: 'lead-amount',
    operator: 'minimum',
    operand: 0,
  });
  assert.equal(missingFeature.ok, false);
  assert.equal(missingFeature.diagnostics[0].code, 'UNKNOWN_FEATURE');
  assert.equal(missingFeature.diagnostics[0].path, 'selection.featureId');

  const missingField = buildRuleDraft(model, {
    featureId: 'CRM.LEADS.ASSIGN',
    fieldId: 'lead-nonexistent',
    operator: 'minimum',
    operand: 0,
  });
  assert.equal(missingField.ok, false);
  assert.equal(missingField.diagnostics[0].code, 'UNKNOWN_FIELD');
  assert.equal(missingField.diagnostics[0].path, 'selection.fieldId');

  // Field belonging to another entity must also be rejected for an entity-scoped feature.
  const crossEntityField = buildRuleDraft(model, {
    featureId: 'CRM.LEADS.ASSIGN',
    fieldId: 'contact-email',
    operator: 'email',
    operand: null,
  });
  assert.equal(crossEntityField.ok, false);
  assert.equal(crossEntityField.diagnostics[0].code, 'UNKNOWN_FIELD');
  assert.equal(crossEntityField.diagnostics[0].path, 'selection.fieldId');

  // applyRuleEdit must also report missing featureId and fieldId at draft.rule paths.
  const invalidUpsert = applyRuleEdit(model, {
    kind: 'upsert',
    draft: {
      id: 'RULE_BAD_REFS',
      rule: {
        id: 'RULE_BAD_REFS',
        entityId: 'Lead',
        featureId: 'CRM.LEADS.GHOST',
        fieldId: 'missing-field',
        kind: 'minimum',
        operand: 1,
        errorCode: 'BAD_REFS',
        message: 'Invalid references',
      },
    },
  });
  assert.equal(invalidUpsert.ok, false);
  assert.deepEqual(
    invalidUpsert.diagnostics.map(d => ({code: d.code, path: d.path})),
    [
      {code: 'UNKNOWN_FEATURE', path: 'draft.rule.featureId'},
      {code: 'UNKNOWN_FIELD', path: 'draft.rule.fieldId'},
    ],
  );
});

test('2. Operand with wrong type according to manifest is rejected without implicit coercion', () => {
  const model = createSampleManifest();

  for (const badOperand of ['10', '10,5', '10.5', true, false, null, Number.NaN, Number.POSITIVE_INFINITY]) {
    const draftResult = buildRuleDraft(model, {
      featureId: 'CRM.LEADS.ASSIGN',
      fieldId: 'lead-amount',
      operator: 'minimum',
      operand: badOperand,
    });
    assert.equal(draftResult.ok, false);
    assert.equal(draftResult.diagnostics[0].code, 'INVALID_OPERAND_TYPE');
    assert.equal(draftResult.diagnostics[0].path, 'selection.operand');

    const upsertResult = applyRuleEdit(model, {
      kind: 'upsert',
      draft: {
        id: 'RULE_BAD_OPERAND',
        rule: {
          id: 'RULE_BAD_OPERAND',
          entityId: 'Lead',
          featureId: 'CRM.LEADS.ASSIGN',
          fieldId: 'lead-amount',
          kind: 'maximum',
          operand: badOperand,
          errorCode: 'BAD_OPERAND',
          message: 'Bad operand',
        },
      },
    });
    assert.equal(upsertResult.ok, false);
    assert.equal(upsertResult.diagnostics[0].code, 'INVALID_OPERAND_TYPE');
    assert.equal(upsertResult.diagnostics[0].path, 'draft.rule.operand');
  }

  // Fractional number on an integer field must be rejected, not truncated.
  const fractionalInt = buildRuleDraft(model, {
    featureId: 'CRM.LEADS.ASSIGN',
    fieldId: 'Lead.Score',
    operator: 'minimum',
    operand: 1.5,
  });
  assert.equal(fractionalInt.ok, false);
  assert.equal(fractionalInt.diagnostics[0].code, 'INVALID_OPERAND_TYPE');
  assert.equal(fractionalInt.diagnostics[0].path, 'selection.operand');

  // Numeric operator on a string field and email operator on a decimal field must be rejected.
  const minOnString = buildRuleDraft(model, {
    featureId: 'CRM.LEADS.ASSIGN',
    fieldId: 'Lead.Name',
    operator: 'minimum',
    operand: 3,
  });
  assert.equal(minOnString.ok, false);
  assert.equal(minOnString.diagnostics[0].code, 'INCOMPATIBLE_FIELD_TYPE');
  assert.equal(minOnString.diagnostics[0].path, 'selection.operator');

  const emailOnDecimal = buildRuleDraft(model, {
    featureId: 'CRM.LEADS.ASSIGN',
    fieldId: 'lead-amount',
    operator: 'email',
    operand: null,
  });
  assert.equal(emailOnDecimal.ok, false);
  assert.equal(emailOnDecimal.diagnostics[0].code, 'INCOMPATIBLE_FIELD_TYPE');
  assert.equal(emailOnDecimal.diagnostics[0].path, 'selection.operator');

  // email/custom must not accept unexpected non-null operands.
  const customWithOperand = buildRuleDraft(model, {
    featureId: 'CRM.LEADS.ASSIGN',
    fieldId: 'Lead.Name',
    operator: 'custom',
    operand: 'unexpected',
  });
  assert.equal(customWithOperand.ok, false);
  assert.equal(customWithOperand.diagnostics[0].code, 'UNEXPECTED_OPERAND');
  assert.equal(customWithOperand.diagnostics[0].path, 'selection.operand');
});

test('3. Renaming feature label preserves stable ID and existing rule linkage', () => {
  const model = createSampleManifest();
  const originalFeature = model.features.find(item => item.id === 'CRM.LEADS.ASSIGN');
  assert.ok(originalFeature);

  const renamed = applyFeatureEdit(model, {
    featureId: 'CRM.LEADS.ASSIGN',
    value: {
      ...originalFeature,
      label: '  Reassign Lead Owner  ',
    },
  });
  assert.equal(renamed.ok, true);

  const updatedFeature = renamed.value.features.find(item => item.id === 'CRM.LEADS.ASSIGN');
  assert.ok(updatedFeature);
  assert.equal(updatedFeature.id, 'CRM.LEADS.ASSIGN');
  assert.equal(updatedFeature.label, 'Reassign Lead Owner');

  // Existing rule keeps both its own rule ID and its featureId link.
  const linkedRule = renamed.value.rules.find(rule => rule.id === 'LEAD_AMOUNT_MIN');
  assert.ok(linkedRule);
  assert.equal(linkedRule.featureId, 'CRM.LEADS.ASSIGN');
  assert.equal(linkedRule.fieldId, 'lead-amount');

  // Subsequent rule authoring still resolves the renamed feature via stable ID.
  const maxDraft = buildRuleDraft(renamed.value, {
    featureId: 'CRM.LEADS.ASSIGN',
    fieldId: 'lead-amount',
    operator: 'maximum',
    operand: 1000000,
  });
  assert.equal(maxDraft.ok, true);
  assert.equal(maxDraft.value.rule.featureId, 'CRM.LEADS.ASSIGN');
  assert.equal(maxDraft.value.rule.operand, 1000000);

  const appliedMax = applyRuleEdit(renamed.value, {kind: 'upsert', draft: maxDraft.value});
  assert.equal(appliedMax.ok, true);
  assert.equal(appliedMax.value.rules.length, 3);
  assert.equal(appliedMax.value.rules.at(-1).featureId, 'CRM.LEADS.ASSIGN');

  // Attempting to mutate the stable ID itself is rejected.
  const mutateId = applyFeatureEdit(model, {
    featureId: 'CRM.LEADS.ASSIGN',
    value: {
      ...originalFeature,
      id: 'CRM.LEADS.RENAMED_ID',
      label: 'New Label',
    },
  });
  assert.equal(mutateId.ok, false);
  assert.equal(mutateId.diagnostics[0].code, 'FEATURE_ID_IMMUTABLE');
  assert.equal(mutateId.diagnostics[0].path, 'edit.value.id');
});

test('4. Does not mutate original manifest and applies no partial changes on failure', () => {
  const model = createSampleManifest();
  const baselineSnapshot = JSON.stringify(model);

  // Successful rule draft + upsert + remove do not mutate the input model.
  const validDraft = buildRuleDraft(model, {
    featureId: 'CRM.LEADS.ASSIGN',
    fieldId: 'lead-amount',
    operator: 'maximum',
    operand: 500,
  });
  assert.equal(validDraft.ok, true);
  assert.equal(JSON.stringify(model), baselineSnapshot);

  const added = applyRuleEdit(model, {kind: 'upsert', draft: validDraft.value});
  assert.equal(added.ok, true);
  assert.equal(JSON.stringify(model), baselineSnapshot);
  assert.equal(model.rules.length, 2);
  assert.equal(added.value.rules.length, 3);

  // Mutating the returned draft does not affect the original model.
  added.value.rules[0].message = 'Changed in draft only';
  assert.equal(model.rules[0].message, 'Amount must be zero or greater');

  // Failed feature edit changing both label (valid) and entityId/name (invalid) applies nothing.
  const originalFeature = model.features[0];
  const failedFeatureEdit = applyFeatureEdit(model, {
    featureId: 'CRM.LEADS.ASSIGN',
    value: {
      ...originalFeature,
      label: 'Partially Changed Label',
      name: 'invalid-identifier',
      entityId: 'Contact',
    },
  });
  assert.equal(failedFeatureEdit.ok, false);
  assert.equal('value' in failedFeatureEdit, false);
  assert.ok(failedFeatureEdit.diagnostics.some(d => d.path === 'edit.value.name'));
  assert.ok(failedFeatureEdit.diagnostics.some(d => d.path === 'edit.value.entityId'));
  assert.equal(JSON.stringify(model), baselineSnapshot);

  // Failed rule edit with mixed valid-looking fields and one invalid field applies nothing.
  const failedRuleEdit = applyRuleEdit(model, {
    kind: 'upsert',
    draft: {
      id: 'LEAD_AMOUNT_MIN',
      rule: {
        id: 'LEAD_AMOUNT_MIN',
        entityId: 'Lead',
        featureId: 'CRM.LEADS.ASSIGN',
        fieldId: 'lead-amount',
        kind: 'minimum',
        operand: '42',
        errorCode: 'AMOUNT_MIN',
        message: 'Should not partially overwrite existing rule',
      },
    },
  });
  assert.equal(failedRuleEdit.ok, false);
  assert.equal('value' in failedRuleEdit, false);
  assert.equal(JSON.stringify(model), baselineSnapshot);

  // Failed remove leaves rules intact.
  const failedRemove = applyRuleEdit(model, {kind: 'remove', id: 'DOES_NOT_EXIST'});
  assert.equal(failedRemove.ok, false);
  assert.equal(JSON.stringify(model), baselineSnapshot);

  // Valid remove works cleanly without mutating the source manifest.
  const removed = applyRuleEdit(added.value, {kind: 'remove', id: validDraft.value.id});
  assert.equal(removed.ok, true);
  assert.equal(removed.value.rules.length, 2);
  assert.equal(added.value.rules.length, 3);
  assert.equal(JSON.stringify(model), baselineSnapshot);
});

test('FeatureRuleEditor adapter wiring preserves build/apply methods and saveRevision delegate', async () => {
  let savedArgs = null;
  const fakeSaveRevision = async (...args) => {
    savedArgs = args;
    return {
      id: 'rev-1',
      workspaceId: 'w1',
      projectId: 'crm',
      parentRevisionId: null,
      digest: 'a'.repeat(64),
      canonicalSnapshot: '{}',
      createdAt: '2026-12-09T00:00:00Z',
    };
  };
  const editor = createFeatureRuleEditor(fakeSaveRevision);
  assert.equal(editor.buildRuleDraft, featureRuleEditor.buildRuleDraft);
  assert.equal(editor.applyRuleEdit, featureRuleEditor.applyRuleEdit);
  assert.equal(editor.applyFeatureEdit, featureRuleEditor.applyFeatureEdit);

  const controller = new AbortController();
  const rev = await editor.saveRevision('token', 'crm', null, '{}', 'a'.repeat(64), controller.signal);
  assert.equal(rev.id, 'rev-1');
  assert.equal(savedArgs[1], 'crm');
});
