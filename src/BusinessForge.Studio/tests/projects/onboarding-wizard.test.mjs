import test from 'node:test';
import assert from 'node:assert/strict';
import {
  validateWizardStep,
  buildInitialManifestFromWizard,
} from '../../src/features/onboarding/onboarding-wizard.ts';

test('ONB-T01: validateWizardStep rejects invalid slug and short project name', () => {
  const result = validateWizardStep({
    mode: 'quick-start',
    sourceKind: 'blank',
    slug: 'CRM!',
    name: 'A',
    description: '',
    architectureProfile: 'modular-monolith-clean-ddd-vslice@1.0.0',
    currentStep: 1,
  });
  assert.equal(result.valid, false);
  assert.ok(result.errors.slug);
  assert.ok(result.errors.name);
});

test('ONB-T02: buildInitialManifestFromWizard emits explicit features and roles without inferring unrequested CRUD', () => {
  const manifest = buildInitialManifestFromWizard({
    mode: 'quick-start',
    sourceKind: 'template',
    slug: 'library-demo',
    name: 'Library Demo',
    description: 'Book catalog',
    templateId: 'starter-crm',
    architectureProfile: 'modular-monolith-clean-ddd-vslice@1.0.0',
    currentStep: 5,
    primaryEntityName: 'Book',
    enableCreate: false,
  });
  assert.equal(manifest.projectId, 'library-demo');
  assert.equal(manifest.architectureProfile, 'modular-monolith-clean-ddd-vslice@1.0.0');
  assert.ok(Array.isArray(manifest.entities));
  assert.equal(manifest.entities[0].name, 'Book');
  assert.ok(Array.isArray(manifest.features));
  assert.equal(manifest.features.some((f) => f.operation === 'create'), false);
});
