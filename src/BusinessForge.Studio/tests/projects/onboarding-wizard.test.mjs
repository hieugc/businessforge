import test from 'node:test';
import assert from 'node:assert/strict';
import {
  validateWizardStep,
  buildInitialManifestFromWizard,
  buildCanonicalManifestFromWizard,
  submitOnboardingWizard,
  suggestSlugFromName,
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

test('ONB-T03: submitOnboardingWizard saves canonical revision and enqueues once across retries', async () => {
  const draft = {
    mode: 'quick-start',
    sourceKind: 'blank',
    slug: 'orders_app',
    name: 'Orders App',
    description: 'Order tracking',
    architectureProfile: 'modular-monolith-clean-ddd-vslice@1.0.0',
    currentStep: 5,
    primaryEntityName: 'Order',
    enableList: true,
    enableCreate: true,
    enqueueOnCreate: true,
  };
  const canonical = JSON.parse(buildCanonicalManifestFromWizard(draft));
  assert.equal(canonical.project, 'orders_app');
  assert.equal(canonical.schemaVersion, '1.0');
  assert.equal(canonical.features.length, 2);
  assert.equal(canonical.grants.length, 2);

  let projectCalls = 0;
  let revisionCalls = 0;
  let enqueueCalls = 0;
  let failEnqueueOnce = true;
  const keys = [];
  const gateway = {
    async createProject() { projectCalls++; },
    async commitRevision(_p, _b, _s, digest) {
      revisionCalls++;
      return { id: 'rev-1', digest };
    },
    async enqueueGeneration(_p, _v, _s, key) {
      enqueueCalls++;
      keys.push(key);
      if (failEnqueueOnce) {
        failEnqueueOnce = false;
        throw new Error('Transient network error');
      }
      return { id: 'job-1' };
    },
    async sha256(t) { return 'a'.repeat(64 - String(t.length).length) + String(t.length); },
    newIdempotencyKey() { return `idem-${keys.length + 1}`; },
  };

  let state = { projectCreated: false };
  await assert.rejects(() => submitOnboardingWizard(draft, state, gateway), /Transient network error/);
  // Simulate preserving state across retry
  state = { projectCreated: true, savedRevision: { id: 'rev-1', digest: await gateway.sha256(buildCanonicalManifestFromWizard(draft)) }, idempotencyKey: keys[0] };
  const finalState = await submitOnboardingWizard(draft, state, gateway);
  assert.equal(projectCalls, 1);
  assert.equal(revisionCalls, 1);
  assert.equal(enqueueCalls, 2);
  assert.equal(keys[0], keys[1], 'Retry must reuse the exact same idempotency key');
  assert.equal(finalState.enqueuedJobId, 'job-1');
});

test('ONB-T04: validateWizardStep blocks invalid entity name and unsupported import source without Item fallback', () => {
  const invalidEntity = validateWizardStep({
    mode: 'quick-start',
    sourceKind: 'blank',
    slug: 'customer-app',
    name: 'Customer Management',
    description: '',
    architectureProfile: 'modular-monolith-clean-ddd-vslice@1.0.0',
    currentStep: 2,
    primaryEntityName: '123Invalid',
  });
  assert.equal(invalidEntity.valid, false);
  assert.ok(invalidEntity.errors.primaryEntityName);

  const unsupportedImport = validateWizardStep({
    mode: 'quick-start',
    sourceKind: 'import',
    slug: 'customer-app',
    name: 'Customer Management',
    description: '',
    architectureProfile: 'modular-monolith-clean-ddd-vslice@1.0.0',
    currentStep: 1,
    primaryEntityName: 'Customer',
  });
  assert.equal(unsupportedImport.valid, false);
  assert.ok(unsupportedImport.errors.sourceKind);

  assert.throws(() => buildCanonicalManifestFromWizard({
    mode: 'quick-start',
    sourceKind: 'blank',
    slug: 'customer-app',
    name: 'Customer Management',
    description: '',
    architectureProfile: 'modular-monolith-clean-ddd-vslice@1.0.0',
    currentStep: 5,
    primaryEntityName: '123Invalid',
  }));
});

test('ONB-T04: suggestSlugFromName normalizes Vietnamese diacritics and spaces into valid slug', () => {
  assert.equal(suggestSlugFromName('Quản lý Đơn hàng 2026!'), 'quan-ly-don-hang-2026');
  assert.equal(suggestSlugFromName('Orders App'), 'orders-app');
});
