import {createHash} from 'node:crypto';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import test from 'node:test';
import {
  buildDraftValidationInput,
  buildOperationPreview,
  createApiValidationDesigner,
  validateSamplePayload,
} from '../../src/features/business-definition/api-validation-designer.ts';

const crmModel = JSON.parse(readFileSync(new URL('../../../../business/projects/crm.json', import.meta.url), 'utf8'));

test('ST-04 buildOperationPreview projects path and body inputs plus validation error schemas', () => {
  const result = buildOperationPreview(crmModel, 'CRM.LEADS.ASSIGN');
  assert.equal(result.ok, true);
  assert.equal(result.value.method, 'POST');
  assert.equal(result.value.path, '/api/leads/{leadId}/assign');
  assert.deepEqual(
    result.value.parameters.map((p) => [p.wireName, p.in]),
    [
      ['leadId', 'path'],
      ['ownerId', 'body'],
    ],
  );
  assert.ok(result.value.responses.some((r) => r.status === 200 && r.typeRef === 'Lead'));
});

test('ST-04 duplicate POST routes report diagnostic targeting api.path and validateDraft refuses to commit', async () => {
  const duplicateModel = structuredClone(crmModel);
  duplicateModel.features.push({
    id: 'CRM.LEADS.ASSIGN_DUP',
    name: 'AssignLeadDuplicate',
    entityId: 'Lead',
    kind: 'action',
    implementation: 'custom',
    input: [{id: 'lead-id', name: 'leadId', typeRef: 'uuid', required: true}],
    api: {method: 'POST', path: '/api/leads/{leadId}/assign', operationId: 'crm_leads_assign'},
    steps: ['authorize', 'save'],
  });

  const preview = buildOperationPreview(duplicateModel, 'CRM.LEADS.ASSIGN_DUP');
  assert.equal(preview.ok, false);
  const routeDiag = preview.diagnostics.find((d) => d.code === 'DUPLICATE_HTTP_ROUTE');
  assert.ok(routeDiag, 'Expected duplicate route diagnostic');
  assert.match(routeDiag.path, /\.api\.path$/);

  let saveCalled = false;
  let fetchCalled = false;
  const designer = createApiValidationDesigner({
    fetcher: async () => {
      fetchCalled = true;
      return new Response('{}', {status: 200});
    },
    saveRevision: async () => {
      saveCalled = true;
      throw new Error('Must not commit duplicate route');
    },
  });

  const validation = await designer.validateDraft(
    {token: 'tok', workspaceId: 'ws', userId: 'u1', email: 'e@x', role: 'Editor'},
    {
      projectId: 'crm',
      baseRevisionId: '00000000-0000-0000-0000-000000000001',
      canonicalSnapshot: JSON.stringify(duplicateModel),
      digest: 'a'.repeat(64),
    },
    new AbortController().signal,
  );
  assert.equal(validation.status, 'rejected');
  assert.ok(validation.diagnostics.some((d) => d.code === 'DUPLICATE_HTTP_ROUTE' && d.path.endsWith('.api.path')));
  assert.equal(fetchCalled, false);
  assert.equal(saveCalled, false);
});

test('ST-04 missing required parameter in sample payload reports corresponding rule diagnostic', () => {
  const issues = validateSamplePayload(crmModel, 'CRM.LEADS.ASSIGN', {leadId: '11111111-1111-1111-1111-111111111111'});
  assert.equal(issues.length, 1);
  assert.equal(issues[0].parameterPath, 'sample.ownerId');
  assert.equal(issues[0].errorCode, 'REQUIRED_PARAMETER');
});

test('ST-04 numeric minimum and maximum rules evaluate against sample payload fields and return ruleId + errorCode', () => {
  const minIssues = validateSamplePayload(crmModel, 'CRM.LEADS.ASSIGN', {
    leadId: '11111111-1111-1111-1111-111111111111',
    ownerId: '22222222-2222-2222-2222-222222222222',
    amount: -1,
  });
  assert.equal(minIssues.length, 1);
  assert.equal(minIssues[0].parameterPath, 'sample.amount');
  assert.equal(minIssues[0].ruleId, 'LEAD_AMOUNT_MIN');
  assert.equal(minIssues[0].errorCode, 'AMOUNT_MIN');

  const validIssues = validateSamplePayload(crmModel, 'CRM.LEADS.ASSIGN', {
    leadId: '11111111-1111-1111-1111-111111111111',
    ownerId: '22222222-2222-2222-2222-222222222222',
    amount: 0,
  });
  assert.equal(validIssues.length, 0);

  const maxModel = structuredClone(crmModel);
  maxModel.rules.push({
    id: 'LEAD_AMOUNT_MAX',
    entityId: 'Lead',
    featureId: 'CRM.LEADS.ASSIGN',
    fieldId: 'lead-amount',
    kind: 'maximum',
    operand: 100,
    errorCode: 'AMOUNT_MAX',
    message: 'Amount must not exceed 100',
  });
  const maxIssues = validateSamplePayload(maxModel, 'CRM.LEADS.ASSIGN', {
    leadId: '11111111-1111-1111-1111-111111111111',
    ownerId: '22222222-2222-2222-2222-222222222222',
    amount: 150,
  });
  assert.equal(maxIssues.length, 1);
  assert.equal(maxIssues[0].parameterPath, 'sample.amount');
  assert.equal(maxIssues[0].ruleId, 'LEAD_AMOUNT_MAX');
  assert.equal(maxIssues[0].errorCode, 'AMOUNT_MAX');
});

test('ST-04 validation endpoint returning 404 or network failure returns unavailable and never accepted', async () => {
  const offlineDesigner = createApiValidationDesigner({
    fetcher: async () => new Response('', {status: 404}),
  });
  const res404 = await offlineDesigner.validateDraft(
    {token: 'tok', workspaceId: 'ws', userId: 'u1', email: 'e@x', role: 'Editor'},
    {
      projectId: 'crm',
      baseRevisionId: null,
      canonicalSnapshot: JSON.stringify(crmModel),
      digest: 'b'.repeat(64),
    },
    new AbortController().signal,
  );
  assert.equal(res404.status, 'unavailable');

  const nonJsonDesigner = createApiValidationDesigner({
    fetcher: async () => new Response('not-json', {status: 200}),
  });
  const resNonJson = await nonJsonDesigner.validateDraft(
    {token: 'tok', workspaceId: 'ws', userId: 'u1', email: 'e@x', role: 'Editor'},
    {
      projectId: 'crm',
      baseRevisionId: null,
      canonicalSnapshot: JSON.stringify(crmModel),
      digest: 'c'.repeat(64),
    },
    new AbortController().signal,
  );
  assert.equal(resNonJson.status, 'unavailable');
  assert.equal(resNonJson.diagnostics[0].code, 'INVALID_VALIDATION_RESPONSE');
});

test('ST-04 missing required amount parameter does not misreport minimum rule LEAD_AMOUNT_MIN', () => {
  const modelWithAmountInput = structuredClone(crmModel);
  const assignFeature = modelWithAmountInput.features.find((f) => f.id === 'CRM.LEADS.ASSIGN');
  assignFeature.input.push({id: 'lead-amount', name: 'amount', typeRef: 'decimal', required: true});

  const issues = validateSamplePayload(modelWithAmountInput, 'CRM.LEADS.ASSIGN', {
    leadId: '11111111-1111-1111-1111-111111111111',
    ownerId: '22222222-2222-2222-2222-222222222222',
  });
  assert.equal(issues.length, 1);
  assert.equal(issues[0].parameterPath, 'sample.amount');
  assert.equal(issues[0].errorCode, 'REQUIRED_PARAMETER');
  assert.equal(issues[0].ruleId, undefined);
});

test('ST-04 exact UTF-8 draft digest is sent to the read-only route, never to commit',async()=>{
  const draft = JSON.stringify({...crmModel,description:'Bản nháp API'});
  const baseRevisionId = '00000000-0000-0000-0000-000000000001';
  const input = await buildDraftValidationInput('crm',baseRevisionId,draft);
  const digest = createHash('sha256').update(draft,'utf8').digest('hex');
  const signal = new AbortController().signal;
  const designer = createApiValidationDesigner({
    fetcher:async(path,init)=>{
      assert.equal(path,'/api/projects/crm/revisions/validate');
      assert.equal(init.method,'POST');
      assert.equal(init.signal,signal);
      assert.equal(init.redirect,'error');
      assert.equal(init.headers.authorization,'Bearer test-only');
      assert.deepEqual(JSON.parse(init.body),{baseRevisionId,canonicalSnapshot:draft,digest});
      return Response.json({status:'accepted',diagnostics:[]});
    },
    saveRevision:async()=>assert.fail('Validation should never commit'),
  });
  assert.deepEqual(await designer.validateDraft(
    {token:'test-only',workspaceId:'ws',userId:'editor',role:'Editor'},input,signal,
  ),{status:'accepted',diagnostics:[]});
});

test('ST-04 plain 200 fails closed and 409 preserves revision conflict code',async()=>{
  const input = await buildDraftValidationInput('crm',null,JSON.stringify(crmModel));
  const session = {token:'test-only',workspaceId:'ws',userId:'editor',role:'Editor'};
  const signal = new AbortController().signal;
  const validate = response => createApiValidationDesigner({fetcher:async()=>response}).validateDraft(session,input,signal);
  assert.equal((await validate(Response.json({}))).status,'unavailable');
  const conflict = await validate(Response.json({status:'rejected',code:'REVISION_CONFLICT'},{status:409}));
  assert.equal(conflict.status,'rejected');
  assert.equal(conflict.diagnostics[0].code,'REVISION_CONFLICT');
});
