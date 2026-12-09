import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {readFileSync} from 'node:fs';
import {createRequire} from 'node:module';
import test from 'node:test';
import {createElement} from 'react';
import {renderToStaticMarkup} from 'react-dom/server';
import ts from 'typescript';
import {
  createApiTransport,
  createOpenApiClientGenerator,
  isAbortError,
  parseProblemResponse,
} from '../../../BusinessForge.ModelGen/templates/frontend/openapi-client-gen.ts';
import * as resourceScreenModel from '../../../BusinessForge.ModelGen/templates/frontend/resource-screen-model.ts';
import {createPermissionActions, PermissionActionError} from '../../../BusinessForge.ModelGen/templates/frontend/permission-actions-model.ts';
import {createFrontendExtensionPolicy} from '../../../BusinessForge.ModelGen/templates/frontend/extensionRegistry.ts';

const {
  buildFieldView,
  buildResourceListState,
  encodeWritablePayload,
  filterListOptions,
  formatFieldValue,
  mapMutationOutcome,
  paginateListOptions,
  toggleListSort,
} = resourceScreenModel;

const studioRequire = createRequire(import.meta.url);

function loadResourceScreens() {
  const source = readFileSync(new URL('../../../BusinessForge.ModelGen/templates/frontend/ResourceScreens.tsx', import.meta.url), 'utf8');
  const compiled = ts.transpileModule(source, {
    compilerOptions: {module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022, jsx: ts.JsxEmit.ReactJSX, esModuleInterop: true},
  });
  const mod = {exports: {}};
  const fn = new Function('require', 'module', 'exports', compiled.outputText);
  fn((id) => (id === './resource-screen-model' ? resourceScreenModel : studioRequire(id)), mod, mod.exports);
  return mod.exports;
}

function typecheckGeneratedClient(code) {
  const fileName = 'api-client.generated.ts';
  const options = {
    target: ts.ScriptTarget.ES2022,
    module: ts.ModuleKind.ESNext,
    moduleResolution: ts.ModuleResolutionKind.Bundler,
    strict: true,
    noEmit: true,
    skipLibCheck: true,
    lib: ['lib.es2022.d.ts', 'lib.dom.d.ts'],
  };
  const defaultHost = ts.createCompilerHost(options);
  const host = {
    ...defaultHost,
    fileExists: (f) => f === fileName || defaultHost.fileExists(f),
    readFile: (f) => (f === fileName ? code : defaultHost.readFile(f)),
    getSourceFile: (f, lang) => (f === fileName ? ts.createSourceFile(f, code, lang) : defaultHost.getSourceFile(f, lang)),
  };
  const diagnostics = ts.getPreEmitDiagnostics(ts.createProgram([fileName], options, host));
  assert.deepEqual(diagnostics.map((d) => ts.flattenDiagnosticMessageText(d.messageText, '\n')), []);
}

async function importGeneratedClientModule(code) {
  const compiled = ts.transpileModule(code, {
    compilerOptions: {module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022},
  });
  return import(`data:text/javascript;base64,${Buffer.from(compiled.outputText, 'utf8').toString('base64')}`);
}

const sha256 = (text) => createHash('sha256').update(text, 'utf8').digest('hex');

test('FE-02 generator handles BE-02 operations, optional property regen, 401 session single-fire, and AbortError', async () => {
  const baseSpec = {
    openapi: '3.1.0',
    paths: {
      '/api/ping': {get: {operationId: 'crm_ping'}},
      '/api/leads-alt': {get: {operationId: 'leads-list'}},
      '/api/leads': {
        get: {
          operationId: 'crm_leads_list',
          parameters: [
            {name: 'page', in: 'query', required: false, schema: {type: 'integer'}},
            {name: 'pageSize', in: 'query', required: false, schema: {type: 'integer'}},
          ],
        },
        post: {
          operationId: 'crm_leads_create',
          requestBody: {required: true, content: {'application/json': {schema: {$ref: '#/components/schemas/LeadCreateDto'}}}},
        },
      },
      '/api/leads/{leadId}': {
        parameters: [{name: 'leadId', in: 'path', required: true, schema: {type: 'string'}}],
        get: {operationId: 'crm_leads_detail'},
        put: {
          operationId: 'crm_leads_update',
          parameters: [{name: 'If-Match', in: 'header', required: true, schema: {type: 'string'}}],
          requestBody: {required: true, content: {'application/json': {schema: {$ref: '#/components/schemas/LeadUpdateDto'}}}},
        },
      },
    },
    components: {
      schemas: {
        LeadDto: {
          type: 'object',
          required: ['id', 'email'],
          properties: {id: {type: 'string'}, email: {type: 'string'}, ownerId: {type: ['string', 'null']}},
        },
        LeadCreateDto: {
          type: 'object',
          required: ['email'],
          properties: {email: {type: 'string'}, ownerId: {type: ['string', 'null']}},
        },
        LeadUpdateDto: {type: 'object', required: ['email'], properties: {email: {type: 'string'}}},
      },
    },
  };

  const written = new Map();
  const generator = createOpenApiClientGenerator(async (rel, content) => { written.set(rel, content); });
  const cfg = {nswagVersion: '14.2.0', configPath: 'src/BusinessForge.ModelGen/templates/frontend/nswag.json', outputDirectory: 'src/generated'};
  const initialJson = JSON.stringify(baseSpec);
  assert.equal((await generator.generate({...cfg, openApiJson: initialJson, sourceSha256: sha256(initialJson)}, new AbortController().signal)).ok, true);

  baseSpec.components.schemas.LeadDto.properties.notes = {type: 'string'};
  baseSpec.components.schemas.LeadUpdateDto.properties.notes = {type: 'string'};
  const updatedJson = JSON.stringify(baseSpec);
  const result = await generator.generate({...cfg, openApiJson: updatedJson, sourceSha256: sha256(updatedJson)}, new AbortController().signal);
  assert.equal(result.ok, true);

  const generatedCode = written.get('src/generated/api-client.generated.ts');
  assert.match(generatedCode, /readonly id: string;/);
  assert.match(generatedCode, /readonly notes\?: string;/);
  assert.match(generatedCode, /readonly ownerId\?: string \| null;/);
  typecheckGeneratedClient(generatedCode);

  const clientModule = await importGeneratedClientModule(generatedCode);
  const requests = [];
  const authedTransport = createApiTransport({
    baseUrl: 'https://app.local',
    getAccessToken: () => 'tok-1',
    fetchImpl: async (input, init) => {
      requests.push({url: String(input), init});
      return new Response(JSON.stringify({id: 'lead-1', email: 'a@b.com'}), {status: 200});
    },
  });
  const clients = clientModule.createApiClients(authedTransport);

  await clients.crm_leads_list({query: {page: 2, pageSize: 10}});
  await clients.crm_leads_detail({pathParams: {leadId: 'lead/42'}});
  await clients.crm_leads_create({body: {email: 'new@b.com', ownerId: null}});
  await clients.crm_leads_update({pathParams: {leadId: 'lead-42'}, headers: {'If-Match': '"v1"'}, body: {email: 'upd@b.com', notes: 'vip'}});
  await clients.crm_ping({headers: {'x-ping': 'ok'}});
  await clients['leads-list']();

  assert.equal(requests[0].url, 'https://app.local/api/leads?page=2&pageSize=10');
  assert.equal(requests[0].init.method, 'GET');
  assert.equal(requests[1].url, 'https://app.local/api/leads/lead%2F42');
  assert.equal(requests[2].url, 'https://app.local/api/leads');
  assert.equal(requests[2].init.method, 'POST');
  assert.equal(new Headers(requests[2].init.headers).get('content-type'), 'application/json');
  assert.equal(requests[2].init.body, JSON.stringify({email: 'new@b.com', ownerId: null}));
  assert.equal(requests[3].url, 'https://app.local/api/leads/lead-42');
  assert.equal(requests[3].init.method, 'PUT');
  assert.equal(new Headers(requests[3].init.headers).get('if-match'), '"v1"');
  assert.equal(new Headers(requests[3].init.headers).get('content-type'), 'application/json');
  assert.equal(requests[3].init.body, JSON.stringify({email: 'upd@b.com', notes: 'vip'}));
  assert.equal(requests[4].url, 'https://app.local/api/ping');
  assert.equal(new Headers(requests[4].init.headers).get('x-ping'), 'ok');
  assert.equal(requests[5].url, 'https://app.local/api/leads-alt');

  let expiredCalls = 0;
  let activeToken = 'tok-1';
  let nextStatus = 401;
  const transport = createApiTransport({
    baseUrl: 'https://app.local',
    getAccessToken: () => activeToken,
    onSessionExpired: () => { expiredCalls += 1; },
    fetchImpl: async () => new Response('', {status: nextStatus}),
  });
  await Promise.all([transport.fetch('/api/leads'), transport.fetch('/api/leads/1')]);
  await transport.fetch('/api/leads/2'); // sequential 401 with same expired token stays single-fire
  assert.equal(expiredCalls, 1);
  activeToken = 'tok-2';
  nextStatus = 200;
  await transport.fetch('/api/leads'); // fresh token + 200 resets expiration gate
  nextStatus = 401;
  await transport.fetch('/api/leads');
  assert.equal(expiredCalls, 2);

  const problem = await parseProblemResponse(
    new Response(JSON.stringify({status: 400, title: 'Validation failed', errors: {email: ['Required']}}), {
      status: 400,
      headers: {'x-trace-id': 'trace-9'},
    }),
  );
  assert.equal(problem.status, 400);
  assert.equal(problem.traceId, 'trace-9');
  assert.deepEqual(problem.errors, {email: ['Required']});

  assert.equal(isAbortError(new DOMException('Aborted', 'AbortError')), true);
  assert.equal(isAbortError(new DOMException('Timed out', 'TimeoutError')), true);
  assert.equal(isAbortError(new Error('Network error')), false);
});

test('FE-03 nullable FK maps empty to null, formats detail/list states, and 409/412 preserve unsaved draft', () => {
  const lookupField = {id: 'contact-lead-id', wireName: 'leadId', typeRef: 'lookup:Lead', label: 'Lead', required: false, readOnly: false};
  const emailField = {id: 'contact-email', wireName: 'email', typeRef: 'string', label: 'Email', required: true, readOnly: false};
  const activeField = {id: 'contact-active', wireName: 'active', typeRef: 'boolean', label: 'Active', required: false, readOnly: false};

  const view = buildFieldView(lookupField, 'edit');
  assert.equal(view.ok, true);
  assert.equal(view.value.control, 'lookup');

  const {payload, fieldErrors} = encodeWritablePayload({leadId: '', email: 'a@b.com', active: 'false'}, [lookupField, emailField, activeField]);
  assert.deepEqual(fieldErrors, {});
  assert.equal(payload.leadId, null);
  assert.equal(payload.active, false);
  assert.equal(encodeWritablePayload({email: 'a@b.com', active: '0'}, [emailField, activeField]).payload.active, false);
  assert.equal(encodeWritablePayload({email: 'a@b.com', active: 'true'}, [emailField, activeField]).payload.active, true);

  assert.equal(formatFieldValue(null), '—');
  assert.equal(formatFieldValue(undefined, ''), '');
  assert.equal(formatFieldValue(true), 'true');
  assert.equal(formatFieldValue(42), '42');
  assert.equal(formatFieldValue('a@b.com'), 'a@b.com');

  const draft = {values: {email: 'edited@b.com', leadId: null}, expectedVersion: '"abc"'};
  assert.equal(mapMutationOutcome(409, {title: 'Conflict'}, draft).status, 'conflict');
  assert.deepEqual(mapMutationOutcome(409, {title: 'Conflict'}, draft).preservedDraft, draft);
  assert.equal(mapMutationOutcome(412, {title: 'Precondition Failed'}, draft).status, 'conflict');
  assert.deepEqual(mapMutationOutcome(412, {title: 'Precondition Failed'}, draft).preservedDraft, draft);

  const baseOpts = {page: 1, pageSize: 2};
  assert.equal(buildResourceListState({options: baseOpts, loading: true}).phase, 'loading');
  assert.equal(buildResourceListState({options: baseOpts, loading: false, rows: [], total: 0}).phase, 'empty');
  assert.equal(buildResourceListState({options: baseOpts, loading: false, errorStatus: 500}).phase, 'error');
  assert.equal(buildResourceListState({options: baseOpts, loading: false, errorStatus: 403}).phase, 'forbidden');
  const readyState = buildResourceListState({
    options: baseOpts,
    loading: false,
    rows: [{id: 'c1', email: 'a@b.com', leadId: null}, {id: 'c2', email: 'b@b.com', leadId: 'l1'}],
    total: 5,
  });
  assert.equal(readyState.phase, 'ready');
  assert.equal(readyState.totalPages, 3);
  assert.equal(readyState.hasPreviousPage, false);
  assert.equal(readyState.hasNextPage, true);
  assert.equal(buildResourceListState({options: {page: 999, pageSize: 2}, loading: false, rows: [{id: 'c5'}], total: 5}).page, 3);
  assert.equal(buildResourceListState({options: {page: Infinity, pageSize: 2}, loading: false, rows: [{id: 'c1'}], total: 5}).page, 1);

  const ascOpts = toggleListSort({...baseOpts, page: 2}, 'contact-email');
  assert.equal(ascOpts.page, 1);
  assert.deepEqual(ascOpts.sort, [{fieldId: 'contact-email', direction: 'asc'}]);
  const descOpts = toggleListSort(ascOpts, 'contact-email');
  assert.deepEqual(descOpts.sort, [{fieldId: 'contact-email', direction: 'desc'}]);
  assert.deepEqual(toggleListSort(descOpts, 'contact-email').sort, []);
  assert.equal(paginateListOptions(baseOpts, 10, 5).page, 3);
  assert.equal(filterListOptions({...baseOpts, page: 3}, [{fieldId: 'contact-email', operator: 'eq', value: 'a'}]).page, 1);

  const {ResourceListTable, ResourceDetailView} = loadResourceScreens();
  const resource = {featureId: 'CRM.CONTACTS.LIST', name: 'Contact', entity: 'Contact', listOperationId: 'crm_contacts_list'};
  const fields = [emailField, lookupField, activeField];

  const listHtml = renderToStaticMarkup(
    createElement(ResourceListTable, {
      resource,
      fields,
      rows: [{id: 'c1', email: 'a@b.com', leadId: null, active: true}],
      total: 1,
      options: baseOpts,
      onSelectRow: () => {},
    }),
  );
  assert.match(listHtml, /a@b\.com/);
  assert.match(listHtml, /<td>—<\/td>/);
  assert.match(listHtml, /<td>true<\/td>/);

  assert.match(
    renderToStaticMarkup(createElement(ResourceListTable, {resource, fields, rows: [], total: 0, options: baseOpts, forbidden: true})),
    /permission/i,
  );

  const editableDetailHtml = renderToStaticMarkup(
    createElement(ResourceDetailView, {
      resource,
      fields,
      snapshot: {row: {id: 'c1', email: payload.email, leadId: payload.leadId, active: true}, etag: '"v1"', canUpdate: true},
    }),
  );
  assert.match(editableDetailHtml, /a@b\.com/);
  assert.match(editableDetailHtml, /<dd>—<\/dd>/);
  assert.match(editableDetailHtml, />Edit<\/button>/);

  const readOnlyDetailHtml = renderToStaticMarkup(
    createElement(ResourceDetailView, {
      resource,
      fields,
      snapshot: {row: {id: 'c1', email: payload.email, leadId: null, active: false}, etag: '"v1"', canUpdate: false},
    }),
  );
  assert.doesNotMatch(readOnlyDetailHtml, />Edit<\/button>/);

  assert.match(
    renderToStaticMarkup(createElement(ResourceDetailView, {resource, fields, snapshot: null, notFound: true})),
    /Contact not found\./,
  );
});

test('FE-04 visibleResources filters by capabilities, revoked permission stops mutation, and concurrent double-clicks share single request', async () => {
  let networkCalls = 0;
  let revokedCallbacks = 0;
  const actions = createPermissionActions({
    baseUrl: 'https://app.local',
    getAccessToken: () => 'tok-editor',
    onCapabilitiesRevoked: () => { revokedCallbacks += 1; },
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
      {featureId: 'CRM.LEADS.LIST', name: 'Leads', entity: 'Lead', listOperationId: 'crm_leads_list', createOperationId: 'crm_leads_create'},
      {featureId: 'CRM.CONTACTS.LIST', name: 'Contacts', entity: 'Contact', listOperationId: 'crm_contacts_list', createOperationId: 'crm_contacts_create'},
    ],
    {workspaceId: 'ws-1', revision: 'a'.repeat(64), entries: [{featureId: 'CRM.LEADS.LIST', action: 'List', allowed: true}]},
  );
  assert.equal(filtered.length, 1);
  assert.equal(filtered[0].featureId, 'CRM.LEADS.LIST');
  assert.equal(filtered[0].createOperationId, undefined);

  const cmd = {record: {featureId: 'INVENTORY.PO', recordId: 'po-1'}, transitionId: 'APPROVE', expectedVersion: 'v1', idempotencyKey: 'idem-1'};
  await Promise.all([actions.invokeTransition(cmd, new AbortController().signal), actions.invokeTransition(cmd, new AbortController().signal)]);
  assert.equal(networkCalls, 1);

  await assert.rejects(
    () => actions.invokeTransition({record: {featureId: 'CRM.LEADS', recordId: 'l-1'}, transitionId: 'QUALIFY', expectedVersion: 'v1', idempotencyKey: 'idem-2'}, new AbortController().signal),
    (err) => err instanceof PermissionActionError && err.status === 403,
  );
  assert.equal(revokedCallbacks, 1);
});

test('FE-05 extension policy resolves own slots, rejects duplicates/major bumps/removed bound slots, and allows additive/minor slots', () => {
  const policy = createFrontendExtensionPolicy();
  const LeadListExt = () => null;
  const registry = {'CRM.LEADS.LIST.list': LeadListExt};
  assert.equal(policy.resolve(registry, 'CRM.LEADS.LIST.list'), LeadListExt);
  assert.equal(policy.resolve(registry, 'CRM.CONTACTS.LIST.list'), undefined);
  assert.equal(policy.resolve(registry, 'toString'), undefined);

  const prevSlots = [
    {key: 'CRM.LEADS.LIST.list', propsVersion: '1.0.0'},
    {key: 'CRM.LEADS.DETAIL.detail', propsVersion: '1.0.0'},
  ];
  const additive = policy.validate(
    prevSlots,
    [
      {key: 'CRM.LEADS.LIST.list', propsVersion: '1.2.0'},
      {key: 'CRM.LEADS.DETAIL.detail', propsVersion: '1.0.0'},
      {key: 'CRM.CONTACTS.LIST.list', propsVersion: '1.0.0'},
    ],
    registry,
  );
  assert.deepEqual(additive.diagnostics, []);
  assert.deepEqual(additive.added, ['CRM.CONTACTS.LIST.list']);

  const duplicate = policy.validate(prevSlots, [...prevSlots, {key: 'CRM.LEADS.LIST.list', propsVersion: '1.0.0'}], registry);
  assert.ok(duplicate.diagnostics.some((d) => d.code === 'DUPLICATE_EXTENSION_SLOT'));

  const majorIncompatible = policy.validate(
    prevSlots,
    [{key: 'CRM.LEADS.LIST.list', propsVersion: '2.0.0'}, {key: 'CRM.LEADS.DETAIL.detail', propsVersion: '1.0.0'}],
    registry,
  );
  assert.deepEqual(majorIncompatible.incompatible, ['CRM.LEADS.LIST.list']);
  assert.equal(majorIncompatible.diagnostics[0].code, 'EXTENSION_PROPS_INCOMPATIBLE');

  const broken = policy.validate(prevSlots, [{key: 'CRM.LEADS.DETAIL.detail', propsVersion: '1.0.0'}], registry);
  assert.deepEqual(broken.incompatible, ['CRM.LEADS.LIST.list']);
  assert.equal(broken.diagnostics[0].code, 'EXTENSION_SLOT_REMOVED');
});
