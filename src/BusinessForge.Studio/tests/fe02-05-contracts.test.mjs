import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import test from 'node:test';
import {
  createApiTransport,
  createOpenApiClientGenerator,
  isAbortError,
} from '../../BusinessForge.ModelGen/templates/frontend/openapi-client-gen.ts';
import {
  buildFieldView,
  encodeWritablePayload,
  mapMutationOutcome,
} from '../../BusinessForge.ModelGen/templates/frontend/resource-screen-model.ts';
import {
  createPermissionActions,
  PermissionActionError,
} from '../../BusinessForge.ModelGen/templates/frontend/permission-actions-model.ts';
import {createFrontendExtensionPolicy} from '../../BusinessForge.ModelGen/templates/frontend/extensionRegistry.ts';

function sha256(text) {
  return createHash('sha256').update(text, 'utf8').digest('hex');
}

test('FE-02 generator updates TypeScript DTO when optional server property is added and 401 opens session flow once while AbortError is quiet', async () => {
  const openApi = JSON.stringify({
    openapi: '3.1.0',
    paths: {
      '/api/leads': {
        get: {operationId: 'crm_leads_list'},
      },
    },
    components: {
      schemas: {
        LeadDto: {
          type: 'object',
          required: ['id'],
          properties: {
            id: {type: 'string'},
            notes: {type: 'string'},
          },
        },
      },
    },
  });

  const written = new Map();
  const generator = createOpenApiClientGenerator(async (rel, content) => {
    written.set(rel, content);
  });
  const result = await generator.generate(
    {
      openApiJson: openApi,
      sourceSha256: sha256(openApi),
      nswagVersion: '14.2.0',
      configPath: 'src/BusinessForge.ModelGen/templates/frontend/nswag.json',
      outputDirectory: 'src/generated',
    },
    new AbortController().signal,
  );
  assert.equal(result.ok, true);
  const generatedCode = written.get('src/generated/api-client.generated.ts');
  assert.match(generatedCode, /readonly id: string;/);
  assert.match(generatedCode, /readonly notes\?: string;/);

  let expiredCalls = 0;
  const transport = createApiTransport({
    baseUrl: 'https://app.local',
    getAccessToken: () => 'tok-1',
    onSessionExpired: () => {
      expiredCalls += 1;
    },
    fetchImpl: async () => new Response('', {status: 401}),
  });
  await Promise.all([transport.fetch('/api/leads'), transport.fetch('/api/leads/1')]);
  assert.equal(expiredCalls, 1);

  const abortErr = new DOMException('Aborted', 'AbortError');
  assert.equal(isAbortError(abortErr), true);
});

test('FE-03 nullable FK maps empty value to null and 409 conflict preserves unsaved form draft', () => {
  const lookupField = {
    id: 'contact-lead-id',
    wireName: 'leadId',
    typeRef: 'lookup:Lead',
    label: 'Lead',
    required: false,
    readOnly: false,
  };
  const view = buildFieldView(lookupField, 'edit');
  assert.equal(view.ok, true);
  assert.equal(view.value.control, 'lookup');

  const {payload, fieldErrors} = encodeWritablePayload({leadId: '', email: 'a@b.com'}, [
    lookupField,
    {id: 'contact-email', wireName: 'email', typeRef: 'string', label: 'Email', required: true, readOnly: false},
  ]);
  assert.deepEqual(fieldErrors, {});
  assert.equal(payload.leadId, null);

  const draft = {values: {email: 'edited@b.com', leadId: null}, expectedVersion: '"abc"'};
  const outcome = mapMutationOutcome(409, {title: 'Conflict'}, draft);
  assert.equal(outcome.status, 'conflict');
  assert.deepEqual(outcome.preservedDraft, draft);
});

test('FE-04 visibleResources filters by capabilities, revoked permission stops mutation, and concurrent double-clicks share single request', async () => {
  let networkCalls = 0;
  let revokedCallbacks = 0;
  const actions = createPermissionActions({
    baseUrl: 'https://app.local',
    getAccessToken: () => 'tok-editor',
    onCapabilitiesRevoked: () => {
      revokedCallbacks += 1;
    },
    fetchImpl: async (url) => {
      networkCalls += 1;
      if (String(url).includes('INVENTORY')) {
        return new Response(JSON.stringify({stateId: 'Approved', version: 'v2', transitions: []}), {status: 200});
      }
      return new Response('', {status: 403});
    },
  });

  const filtered = actions.visibleResources(
    [
      {
        featureId: 'CRM.LEADS.LIST',
        name: 'Leads',
        entity: 'Lead',
        listOperationId: 'crm_leads_list',
        createOperationId: 'crm_leads_create',
      },
      {
        featureId: 'CRM.CONTACTS.LIST',
        name: 'Contacts',
        entity: 'Contact',
        listOperationId: 'crm_contacts_list',
        createOperationId: 'crm_contacts_create',
      },
    ],
    {
      workspaceId: 'ws-1',
      revision: 'a'.repeat(64),
      entries: [{featureId: 'CRM.LEADS.LIST', action: 'List', allowed: true}],
    },
  );
  assert.equal(filtered.length, 1);
  assert.equal(filtered[0].featureId, 'CRM.LEADS.LIST');
  assert.equal(filtered[0].createOperationId, undefined);

  const cmd = {
    record: {featureId: 'INVENTORY.PO', recordId: 'po-1'},
    transitionId: 'APPROVE',
    expectedVersion: 'v1',
    idempotencyKey: 'idem-1',
  };
  await Promise.all([
    actions.invokeTransition(cmd, new AbortController().signal),
    actions.invokeTransition(cmd, new AbortController().signal),
  ]);
  assert.equal(networkCalls, 1);

  await assert.rejects(
    () =>
      actions.invokeTransition(
        {
          record: {featureId: 'CRM.LEADS', recordId: 'l-1'},
          transitionId: 'QUALIFY',
          expectedVersion: 'v1',
          idempotencyKey: 'idem-2',
        },
        new AbortController().signal,
      ),
    (err) => err instanceof PermissionActionError && err.status === 403,
  );
  assert.equal(revokedCallbacks, 1);
});

test('FE-05 deleting a bound extension slot reports pre-deploy breaking diagnostic while additive slot passes', () => {
  const policy = createFrontendExtensionPolicy();
  const prevSlots = [
    {key: 'CRM.LEADS.LIST.list', propsVersion: '1.0.0'},
    {key: 'CRM.LEADS.DETAIL.detail', propsVersion: '1.0.0'},
  ];
  const additive = policy.validate(
    prevSlots,
    [...prevSlots, {key: 'CRM.CONTACTS.LIST.list', propsVersion: '1.0.0'}],
    {'CRM.LEADS.LIST.list': () => null},
  );
  assert.deepEqual(additive.diagnostics, []);
  assert.deepEqual(additive.added, ['CRM.CONTACTS.LIST.list']);

  const broken = policy.validate(
    prevSlots,
    [{key: 'CRM.LEADS.DETAIL.detail', propsVersion: '1.0.0'}],
    {'CRM.LEADS.LIST.list': () => null},
  );
  assert.deepEqual(broken.incompatible, ['CRM.LEADS.LIST.list']);
  assert.equal(broken.diagnostics[0].code, 'EXTENSION_SLOT_REMOVED');
});
