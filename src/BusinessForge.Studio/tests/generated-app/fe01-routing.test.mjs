import test from 'node:test';
import assert from 'node:assert/strict';
import {
  buildRoutes,
  consumePendingReturnRoute,
  formatResourceHref,
  parseInternalFragment,
  sanitizeReturnRoute,
  savePendingReturnRoute,
} from '../../../BusinessForge.ModelGen/templates/frontend/resource-routing.ts';

const resources = [
  {
    featureId: 'CRM.LEADS.LIST',
    name: 'ListLeads',
    entity: 'Lead',
    listOperationId: 'crm_leads_list',
    detailOperationId: 'crm_leads_detail',
    createOperationId: 'crm_leads_create',
    updateOperationId: 'crm_leads_update',
  },
  {
    featureId: 'CRM.AUDIT.LIST',
    name: 'ListAudits',
    entity: 'Audit',
    listOperationId: 'crm_audits_list',
  },
];

const capabilities = {
  workspaceId: '11111111-1111-4111-8111-111111111111',
  revision: 'a'.repeat(64),
  entries: [{featureId: 'CRM.LEADS.LIST', action: 'List', allowed: true}],
};

test('FE-01: buildRoutes filters by List capability and blocks duplicate route/operation collisions', () => {
  const built = buildRoutes(resources, capabilities);
  assert.equal(built.ok, true);
  assert.deepEqual(built.value.entries.map(e => e.kind), ['list', 'create', 'detail', 'edit']);

  // Denied resource is omitted from route table.
  assert.equal(built.value.match('#/resources/CRM.AUDIT.LIST'), null);

  // Valid deep link resolves; invalid UUID or malformed route returns null.
  const id = '00000000-0000-4000-8000-000000000042';
  assert.deepEqual(built.value.match(`#/resources/CRM.LEADS.LIST/${id}`), {
    kind: 'detail',
    featureId: 'CRM.LEADS.LIST',
    id,
  });
  assert.equal(built.value.match('#/resources/CRM.LEADS.LIST/not-a-uuid'), null);

  // Duplicate featureId is rejected at route generation time.
  const dup = buildRoutes([resources[0], resources[0]], capabilities);
  assert.equal(dup.ok, false);
  assert.equal(dup.diagnostics[0].code, 'DUPLICATE_ROUTE_FEATURE');
});

test('FE-01: OIDC return route accepts only normalized internal routes and rejects external redirects', () => {
  const id = '00000000-0000-4000-8000-000000000042';
  assert.equal(sanitizeReturnRoute('https://evil.example/steal'), null);
  assert.equal(sanitizeReturnRoute('//evil.example/steal'), null);
  assert.equal(sanitizeReturnRoute('javascript:alert(1)'), null);
  assert.equal(parseInternalFragment('#/resources/CRM.LEADS.LIST/not-a-uuid'), null);

  const store = new Map();
  const storage = {
    setItem: (k, v) => store.set(k, v),
    getItem: k => store.get(k) ?? null,
    removeItem: k => store.delete(k),
  };

  const saved = savePendingReturnRoute({kind: 'detail', featureId: 'CRM.LEADS.LIST', id}, storage);
  assert.equal(saved, `#/resources/CRM.LEADS.LIST/${id}`);
  assert.equal(formatResourceHref({kind: 'edit', featureId: 'CRM.LEADS.LIST', id}), `#/resources/CRM.LEADS.LIST/${id}/edit`);

  // Tampered storage value cannot redirect externally.
  store.set('businessforge.returnRoute', 'https://attacker.invalid');
  assert.equal(consumePendingReturnRoute(storage), null);

  savePendingReturnRoute({kind: 'detail', featureId: 'CRM.LEADS.LIST', id}, storage);
  assert.deepEqual(consumePendingReturnRoute(storage), {kind: 'detail', featureId: 'CRM.LEADS.LIST', id});
  assert.equal(consumePendingReturnRoute(storage), null);
});
