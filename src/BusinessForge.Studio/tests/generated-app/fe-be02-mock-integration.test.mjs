import assert from 'node:assert/strict';
import {createHash, randomUUID} from 'node:crypto';
import http from 'node:http';
import test from 'node:test';
import {
  createApiTransport,
  createOpenApiClientGenerator,
  parseProblemResponse,
} from '../../../BusinessForge.ModelGen/templates/frontend/openapi-client-gen.ts';
import {
  encodeWritablePayload,
  mapMutationOutcome,
} from '../../../BusinessForge.ModelGen/templates/frontend/resource-screen-model.ts';
import {createPermissionActions} from '../../../BusinessForge.ModelGen/templates/frontend/permission-actions-model.ts';
import {createFrontendExtensionPolicy} from '../../../BusinessForge.ModelGen/templates/frontend/extensionRegistry.ts';

function sha256(text) {
  return createHash('sha256').update(text, 'utf8').digest('hex');
}

function recordTag(row) {
  return `"${sha256(`${row.id}|${row.name}|${row.email}|${row.notes ?? ''}`)}"`;
}

function startMockBe02Server() {
  const leads = new Map();
  const openapi = {
    openapi: '3.1.0',
    info: {title: 'Crm API', version: '1.0.0'},
    paths: {
      '/api/_businessforge/resource-capabilities': {get: {operationId: 'businessforge_resource_capabilities'}},
      '/api/leads': {
        get: {operationId: 'crm_leads_list'},
        post: {
          operationId: 'crm_leads_create',
          requestBody: {required: true, content: {'application/json': {schema: {$ref: '#/components/schemas/CreateCrmLeadRequest'}}}},
        },
      },
      '/api/leads/{leadId}': {
        get: {operationId: 'crm_leads_detail', parameters: [{name: 'leadId', in: 'path', required: true, schema: {type: 'string'}}]},
        put: {
          operationId: 'crm_leads_update',
          parameters: [
            {name: 'leadId', in: 'path', required: true, schema: {type: 'string'}},
            {name: 'If-Match', in: 'header', required: true, schema: {type: 'string'}},
          ],
          requestBody: {required: true, content: {'application/json': {schema: {$ref: '#/components/schemas/CreateCrmLeadRequest'}}}},
        },
      },
    },
    components: {
      schemas: {
        CrmLead: {
          type: 'object',
          required: ['id', 'name', 'email'],
          properties: {id: {type: 'string'}, name: {type: 'string'}, email: {type: 'string'}, notes: {type: 'string'}},
        },
        CreateCrmLeadRequest: {
          type: 'object',
          required: ['name', 'email'],
          properties: {name: {type: 'string'}, email: {type: 'string'}, notes: {type: 'string'}},
        },
      },
    },
  };

  const server = http.createServer((req, res) => {
    const url = new URL(req.url ?? '/', 'http://127.0.0.1');
    if (req.method === 'GET' && url.pathname === '/openapi.json') {
      res.writeHead(200, {'content-type': 'application/json'});
      res.end(JSON.stringify(openapi));
      return;
    }

    const auth = req.headers.authorization ?? '';
    if (!auth.startsWith('Bearer ')) {
      res.writeHead(401, {'content-type': 'application/problem+json'});
      res.end(JSON.stringify({status: 401, title: 'Unauthorized'}));
      return;
    }
    const role = auth.slice('Bearer '.length).trim();

    if (req.method === 'GET' && url.pathname === '/api/_businessforge/resource-capabilities') {
      res.writeHead(200, {'content-type': 'application/json'});
      res.end(JSON.stringify({
        workspaceId: '11111111-1111-1111-1111-111111111111',
        revision: 'a'.repeat(64),
        entries: [
          {featureId: 'CRM.LEADS.LIST', action: 'List', allowed: true},
          ...(role === 'editor' ? [{featureId: 'CRM.LEADS.CREATE', action: 'Create', allowed: true}] : []),
        ],
      }));
      return;
    }

    if (req.method === 'GET' && url.pathname === '/api/leads') {
      res.writeHead(200, {'content-type': 'application/json'});
      res.end(JSON.stringify({items: [...leads.values()], total: leads.size, page: 1, pageSize: 25}));
      return;
    }

    const detailMatch = url.pathname.match(/^\/api\/leads\/([^/]+)$/);
    if (req.method === 'GET' && detailMatch) {
      const row = leads.get(detailMatch[1]);
      if (!row) {
        res.writeHead(404).end();
        return;
      }
      res.writeHead(200, {'content-type': 'application/json', etag: recordTag(row)});
      res.end(JSON.stringify(row));
      return;
    }

    const chunks = [];
    req.on('data', (c) => chunks.push(c));
    req.on('end', () => {
      const body = chunks.length ? JSON.parse(Buffer.concat(chunks).toString('utf8')) : {};
      if (role !== 'editor') {
        res.writeHead(403, {'content-type': 'application/problem+json'});
        res.end(JSON.stringify({status: 403, title: 'Forbidden'}));
        return;
      }
      if (!body.name || !String(body.email ?? '').includes('@')) {
        res.writeHead(400, {'content-type': 'application/problem+json'});
        res.end(JSON.stringify({status: 400, title: 'Validation failed', errors: {email: ['Valid email is required.']}}));
        return;
      }
      if (req.method === 'POST' && url.pathname === '/api/leads') {
        for (const existing of leads.values()) {
          if (existing.email === body.email) {
            res.writeHead(409, {'content-type': 'application/problem+json'});
            res.end(JSON.stringify({status: 409, title: 'Conflict', detail: 'Duplicate email.'}));
            return;
          }
        }
        const id = randomUUID();
        const row = {id, name: body.name, email: body.email, notes: body.notes ?? null};
        leads.set(id, row);
        res.writeHead(201, {'content-type': 'application/json', etag: recordTag(row), location: `/api/leads/${id}`});
        res.end(JSON.stringify(row));
        return;
      }
      if (req.method === 'PUT' && detailMatch) {
        const current = leads.get(detailMatch[1]);
        if (!current) {
          res.writeHead(404).end();
          return;
        }
        const ifMatch = req.headers['if-match'];
        if (!ifMatch) {
          res.writeHead(428).end();
          return;
        }
        if (ifMatch !== recordTag(current)) {
          res.writeHead(412, {'content-type': 'application/problem+json'});
          res.end(JSON.stringify({status: 412, title: 'Precondition Failed'}));
          return;
        }
        const updated = {id: current.id, name: body.name, email: body.email, notes: body.notes ?? null};
        leads.set(current.id, updated);
        res.writeHead(200, {'content-type': 'application/json', etag: recordTag(updated)});
        res.end(JSON.stringify(updated));
        return;
      }
      res.writeHead(404).end();
    });
  });

  return new Promise((resolve) => {
    server.listen(0, '127.0.0.1', () => {
      const addr = server.address();
      resolve({server, baseUrl: `http://127.0.0.1:${addr.port}`});
    });
  });
}

test('FE-02/03/04/05 integration against BE-02 OpenAPI 3.1 CRM Lead mock HTTP server', async () => {
  const {server, baseUrl} = await startMockBe02Server();
  try {
    // 1. FE-02: Fetch live OpenAPI 3.1 document & generate typed client
    const specRes = await fetch(`${baseUrl}/openapi.json`);
    const openApiJson = await specRes.text();
    const written = new Map();
    const gen = createOpenApiClientGenerator(async (rel, content) => written.set(rel, content));
    const genOut = await gen.generate(
      {
        openApiJson,
        sourceSha256: sha256(openApiJson),
        nswagVersion: '14.2.0',
        configPath: 'src/BusinessForge.ModelGen/templates/frontend/nswag.json',
        outputDirectory: 'src/generated',
      },
      new AbortController().signal,
    );
    assert.equal(genOut.ok, true);
    assert.match(written.get('src/generated/api-client.generated.ts'), /crm_leads_create/);
    assert.match(written.get('src/generated/api-client.generated.ts'), /crm_leads_update/);

    // 2. FE-04: Capability snapshot check over real HTTP
    let token = 'editor';
    const perms = createPermissionActions({baseUrl, getAccessToken: () => token});
    const caps = await perms.loadCapabilities(new AbortController().signal);
    assert.equal(caps.entries.length, 2);

    // 3. FE-02/FE-03: Create Lead -> Detail -> 412 stale ETag conflict preserves draft -> fresh PUT succeeds
    let expiredCount = 0;
    const transport = createApiTransport({
      baseUrl,
      getAccessToken: () => token,
      onSessionExpired: () => {
        expiredCount += 1;
      },
    });
    const fields = [
      {id: 'lead-name', wireName: 'name', typeRef: 'string', label: 'Name', required: true, readOnly: false},
      {id: 'lead-email', wireName: 'email', typeRef: 'string', label: 'Email', required: true, readOnly: false},
      {id: 'lead-notes', wireName: 'notes', typeRef: 'lookup:Note', label: 'Notes', required: false, readOnly: false},
    ];
    const {payload} = encodeWritablePayload({name: 'Acme', email: 'acme@example.com', notes: ''}, fields);
    assert.equal(payload.notes, null);

    const createRes = await transport.fetch('/api/leads', {
      method: 'POST',
      headers: {'content-type': 'application/json'},
      body: JSON.stringify(payload),
    });
    assert.equal(createRes.status, 201);
    const created = await createRes.json();
    const etag1 = createRes.headers.get('etag');
    assert.ok(etag1);

    // 412 stale ETag must preserve draft
    const staleDraft = {values: {name: 'Acme Edited', email: 'acme@example.com', notes: null}, expectedVersion: '"stale"'};
    const staleRes = await transport.fetch(`/api/leads/${created.id}`, {
      method: 'PUT',
      headers: {'content-type': 'application/json', 'if-match': '"stale"'},
      body: JSON.stringify(staleDraft.values),
    });
    const outcome412 = mapMutationOutcome(staleRes.status, await staleRes.json(), staleDraft);
    assert.equal(outcome412.status, 'conflict');
    assert.deepEqual(outcome412.preservedDraft, staleDraft);

    // Valid If-Match succeeds
    const okPut = await transport.fetch(`/api/leads/${created.id}`, {
      method: 'PUT',
      headers: {'content-type': 'application/json', 'if-match': etag1},
      body: JSON.stringify(staleDraft.values),
    });
    assert.equal(okPut.status, 200);

    // Validation ProblemDetails 400
    const badRes = await transport.fetch('/api/leads', {
      method: 'POST',
      headers: {'content-type': 'application/json'},
      body: JSON.stringify({name: 'Bad', email: 'invalid-email'}),
    });
    const problem = await parseProblemResponse(badRes);
    assert.equal(problem.status, 400);
    assert.ok(problem.errors?.email?.length);

    // 401 triggers session expired once
    token = '';
    const unauth = await transport.fetch('/api/leads');
    assert.equal(unauth.status, 401);
    assert.equal(expiredCount, 1);

    // 4. FE-05: Extension slot validation
    const policy = createFrontendExtensionPolicy();
    const extRes = policy.validate(
      [{key: 'CRM.LEADS.LIST.list', propsVersion: '1.0.0'}],
      [{key: 'CRM.LEADS.LIST.list', propsVersion: '1.0.0'}],
      {'CRM.LEADS.LIST.list': () => null},
    );
    assert.deepEqual(extRes.diagnostics, []);
  } finally {
    await new Promise((resolve) => server.close(resolve));
  }
});
