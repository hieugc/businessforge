import test from 'node:test';
import assert from 'node:assert/strict';
import {
  createProjectCatalogController,
  describeRepositoryBinding,
  loadRepositoryBinding,
  saveRepositoryBinding,
} from '../../src/features/projects/project-catalog.ts';
import {ApiError} from '../../src/shared/api/session-api.ts';

function deferred() {
  let resolve, reject;
  const promise = new Promise((res, rej) => { resolve = res; reject = rej; });
  return {promise, resolve, reject};
}

const sessionA = {token: 'token-a', userId: 'u1', workspaceId: 'ws-a', role: 'Editor'};
const sessionB = {token: 'token-b', userId: 'u2', workspaceId: 'ws-b', role: 'Editor'};

test('ST-01: delayed response from workspace A never appears after switching to workspace B', async () => {
  const snapshots = [];
  const reqA = deferred();
  const reqB = deferred();
  const signals = [];

  const controller = createProjectCatalogController({
    listProjects: async (token, signal) => {
      signals.push({token, signal});
      return token === 'token-a' ? reqA.promise : reqB.promise;
    },
    onChange: snapshot => snapshots.push(snapshot),
  });

  const loadA = controller.setSession(sessionA);
  assert.equal(controller.loading, true);

  // Switch to workspace B before workspace A resolves.
  const loadB = controller.setSession(sessionB);
  assert.equal(signals[0].signal.aborted, true);
  assert.equal(signals[1].signal.aborted, false);
  assert.deepEqual(controller.projects, []);

  // Even if workspace A resolves late (ignoring abort signal), its rows are discarded.
  reqA.resolve([{id: 'proj-from-a', name: 'Workspace A Project', description: '', entityCount: 1, file: 'a.json'}]);
  await loadA;
  assert.deepEqual(controller.projects, []);

  reqB.resolve([{id: 'proj-from-b', name: 'Workspace B Project', description: '', entityCount: 2, file: 'b.json'}]);
  await loadB;
  assert.equal(controller.loading, false);
  assert.equal(controller.error, null);
  assert.deepEqual(controller.projects.map(p => p.id), ['proj-from-b']);
  assert.equal(snapshots.some(s => s.workspaceId === 'ws-b' && s.projects.some(p => p.id === 'proj-from-a')), false);
});

test('ST-01: duplicate slug create receives 409 conflict without losing draft or altering catalog', async () => {
  const existing = [{id: 'crm', name: 'CRM', description: 'Ref', entityCount: 2, file: 'crm.json'}];
  const controller = createProjectCatalogController({
    listProjects: async () => existing,
    createProject: async () => {
      throw new ApiError(409, 'Project already exists');
    },
  });

  await controller.setSession(sessionA);
  const draft = {slug: 'crm', name: 'CRM Copy', description: 'Keep my draft'};
  const result = await controller.create(draft);

  assert.equal(result.ok, false);
  assert.equal(result.diagnostics[0].code, 'PROJECT_CONFLICT');
  assert.equal(result.diagnostics[0].path, 'slug');
  assert.equal(result.diagnostics[0].message, 'Project already exists');
  assert.equal(draft.slug, 'crm');
  assert.equal(draft.description, 'Keep my draft');
  assert.deepEqual(controller.projects, existing);
});

test('ST-01: denied catalog rows stay cleared during a delayed retry', async () => {
  for (const status of [403, 404]) {
    const refresh = deferred();
    let attempt = 0;
    const catalog = createProjectCatalogController({
      listProjects: async () => {
        attempt++;
        if (attempt === 1) return [{ id: 'old', name: 'Previously visible' }];
        if (attempt === 2) throw new ApiError(status, 'Scope lost');
        return refresh.promise;
      },
    });
    await catalog.setSession(sessionA);
    assert.deepEqual(catalog.projects.map(project => project.id), ['old']);
    await catalog.reload();
    assert.deepEqual(catalog.projects, []);
    const retry = catalog.reload();
    assert.equal(catalog.loading, true);
    assert.deepEqual(catalog.projects, []);
    refresh.resolve([{ id: 'new', name: 'Current scope' }]);
    await retry;
    assert.deepEqual(catalog.projects.map(project => project.id), ['new']);
  }
});

test('ST-01: refresh retry recovers from error and 401 signs out cleanly', async () => {
  let attempt = 0;
  let signedOut = 0;
  const controller = createProjectCatalogController({
    listProjects: async token => {
      attempt++;
      if (attempt === 1) throw new Error('Temporary network failure');
      if (token === 'expired') throw new ApiError(401, 'Unauthorized');
      return [{id: 'inventory', name: 'Inventory', description: '', entityCount: 2, file: 'inventory.json'}];
    },
    onSignOut: () => { signedOut++; },
  });

  await controller.setSession(sessionA);
  assert.equal(controller.loading, false);
  assert.equal(controller.error.code, 'CATALOG_LOAD_FAILED');
  assert.match(controller.error.message, /Temporary network failure/);

  // Explicit retry/reload recovers.
  await controller.reload();
  assert.equal(controller.error, null);
  assert.deepEqual(controller.projects.map(p => p.id), ['inventory']);

  // 401 clears projects and calls signOut.
  await controller.setSession({...sessionA, token: 'expired'});
  assert.equal(signedOut, 1);
  assert.deepEqual(controller.projects, []);
  assert.equal(controller.error, null);
});

test('ST-01: unconfigured repository binding reports explicit state without exposing secrets', async () => {
  const unconfigured = describeRepositoryBinding(null);
  assert.equal(unconfigured.configured, false);
  assert.match(unconfigured.message, /Chưa cấu hình repository binding/);

  const bound = describeRepositoryBinding({
    version: '1',
    value: {remoteUrl: 'https://github.com/org/crm.git', branch: 'main', projectRoot: 'generated-apps/crm'},
  });
  assert.equal(bound.configured, true);
  assert.equal(bound.binding.value.branch, 'main');
  assert.equal('token' in bound.binding.value, false);

  // 404 returns null (unconfigured), 200 maps versioned binding, 409 rejects with status preserved.
  const loadedMissing = await loadRepositoryBinding(
    sessionA,
    'crm',
    new AbortController().signal,
    async () => new Response(null, {status: 404}),
  );
  assert.equal(loadedMissing, null);

  const saved = await saveRepositoryBinding(
    sessionA,
    'crm',
    {remoteUrl: 'https://github.com/org/crm.git', branch: 'refs/heads/main', projectRoot: 'generated-apps/crm'},
    '1',
    new AbortController().signal,
    async (_url, init) => {
      assert.equal(JSON.parse(init.body).expectedVersion, 1);
      return Response.json({origin: 'https://github.com/org/crm.git', mainRef: 'refs/heads/main', version: 2});
    },
  );
  assert.equal(saved.version, '2');

  await assert.rejects(
    () => saveRepositoryBinding(
      sessionA,
      'crm',
      {remoteUrl: 'https://github.com/org/crm.git', branch: 'refs/heads/main', projectRoot: 'generated-apps/crm'},
      '1',
      new AbortController().signal,
      async () => Response.json({error: 'Binding version conflict'}, {status: 409}),
    ),
    err => err.status === 409 && err.message === 'Binding version conflict',
  );
});
