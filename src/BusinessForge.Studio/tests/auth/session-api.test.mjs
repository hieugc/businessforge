import test from 'node:test';
import assert from 'node:assert/strict';
import { login, listProjects, createProject, getProjectManifest, commitProjectRevision, enqueueGeneration, ApiError } from '../../src/shared/api/session-api.ts';

test('login verifies the authenticated workspace using the issued bearer', async () => {
  const calls = [];
  const fetcher = async (url, options) => {
    calls.push([url, options]);
    return Response.json(url.endsWith('/login') ? { token: 'test-token' } :
      { userId: 'u1', workspaceId: 'w1', role: 'Editor' });
  };
  const session = await login('editor', 'password', undefined, fetcher);
  assert.equal(session.workspaceId, 'w1');
  assert.equal(session.role, 'Editor');
  assert.equal(new Headers(calls[1][1].headers).get('authorization'), 'Bearer test-token');
  assert.equal(calls[0][0], '/api/auth/login');
});

test('project catalog sends bearer and abort signal', async () => {
  const controller = new AbortController();
  const rows = await listProjects('test-token', controller.signal, async (url, options) => {
    assert.equal(url, '/api/projects');
    assert.equal(options.signal, controller.signal);
    assert.equal(new Headers(options.headers).get('authorization'), 'Bearer test-token');
    return Response.json([{id: 'crm'}]);
  });
  assert.equal(rows[0].id, 'crm');
});

test('401 is distinguishable from a network failure and conflicts preserve API message', async () => {
  await assert.rejects(() => listProjects('expired', undefined, async () =>
    new Response(null, {status: 401})), e => e instanceof ApiError && e.status === 401);
  await assert.rejects(() => createProject('token', {slug:'crm',name:'CRM'}, undefined, async () =>
    Response.json({error:'Project already exists'}, {status:409})),
    e => e instanceof ApiError && e.status === 409 && e.message === 'Project already exists');
});

test('manifest editor loads immutable revision and commits with base revision CAS', async () => {
  const calls = [];
  const manifest = {projectId:'crm',schemaVersion:'1.0',revisionId:null,digest:'a'.repeat(64),canonicalSnapshot:'{"project":"crm"}'};
  const fetcher = async (url, options) => {
    calls.push([url,options]);
    return url.endsWith('/manifest')
      ? Response.json(manifest)
      : Response.json({id:'revision-1',projectId:'crm',digest:'b'.repeat(64),canonicalSnapshot:'{"project":"crm","v":2}'});
  };
  const loaded = await getProjectManifest('token','crm',undefined,fetcher);
  assert.equal(loaded.revisionId,null);
  const saved = await commitProjectRevision('token','crm',null,'{"project":"crm","v":2}','b'.repeat(64),undefined,fetcher);
  assert.equal(saved.id,'revision-1');
  assert.equal(calls[0][0],'/api/projects/crm/manifest');
  assert.equal(calls[1][0],'/api/projects/crm/revisions');
  assert.equal(JSON.parse(calls[1][1].body).baseRevisionId,null);
  assert.equal(new Headers(calls[1][1].headers).get('authorization'),'Bearer token');
});

test('generation enqueue uses an idempotency key and the saved revision digest', async () => {
  let captured;
  const job = await enqueueGeneration('token','crm','1.0','b'.repeat(64),'job-key',undefined,async(url,options)=>{
    captured={url,options};
    return Response.json({id:'job-1',status:'Queued',projectId:'crm',manifestSha256:'b'.repeat(64),artifactRefs:[]},{status:202});
  });
  assert.equal(job.id,'job-1');
  assert.equal(captured.url,'/api/projects/crm/generation-jobs');
  assert.equal(new Headers(captured.options.headers).get('idempotency-key'),'job-key');
  assert.equal(JSON.parse(captured.options.body).manifestSha256,'b'.repeat(64));
});

test('manifest and revision APIs reject unsafe project identifiers before fetch', async () => {
  let called=false;
  const fetcher=async()=>{called=true;return Response.json({})};
  await assert.rejects(()=>getProjectManifest('token','../crm',undefined,fetcher), /Invalid project identifier/);
  await assert.rejects(()=>commitProjectRevision('token','../crm',null,'{}','a'.repeat(64),undefined,fetcher), /Invalid project identifier/);
  await assert.rejects(()=>enqueueGeneration('token','../crm','1.0','a'.repeat(64),'job-key',undefined,fetcher), /Invalid project identifier/);
  assert.equal(called,false);
});

test('login distinguishes an upstream outage from invalid credentials and ignores body status', async () => {
  await assert.rejects(() => login('fixture', 'fixture', undefined, async () =>
    new Response(JSON.stringify({status:401, code:'SERVICE_UNAVAILABLE',traceId:'request-01'}),
      {status:503,headers:{'Content-Type':'application/problem+json'}})),
  error => error instanceof ApiError && error.status === 503 && error.code === 'SERVICE_UNAVAILABLE' &&
    error.stage === 'login' && error.traceId === 'request-01');
});

test('a rejected session is not reported as an invalid password', async () => {
  await assert.rejects(() => login('fixture','fixture',undefined, async (url) =>
    url.endsWith('/login') ? Response.json({token:'fixture'}) : new Response(null,{status:401})),
  error => error instanceof ApiError && error.code === 'UNAUTHENTICATED' && error.stage === 'session');
});

test('successful HTML is not interpreted as an authenticated response', async () => {
  await assert.rejects(() => login('fixture','fixture',undefined, async () =>
    new Response('<html>wrong origin</html>',{headers:{'content-type':'text/html'}})),
  error => error instanceof ApiError && error.code === 'INVALID_API_RESPONSE');
});
