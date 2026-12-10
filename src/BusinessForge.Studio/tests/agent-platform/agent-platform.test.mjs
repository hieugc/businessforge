import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs/promises';
import path from 'node:path';
import {
  agentWorkbenchApi,
  agentEvaluationApi,
  operationsApi,
} from '../../src/shared/api/agent-platform-api.ts';

test('agentWorkbenchApi sends bearer auth and expected endpoints', async () => {
  const calls = [];
  const origFetch = globalThis.fetch;
  globalThis.fetch = async (url, init) => {
    calls.push({ url, method: init.method ?? 'GET', auth: init.headers.get('authorization'), body: init.body });
    return new Response(JSON.stringify([{ id: '1' }]), { status: 200, headers: { 'content-type': 'application/json' } });
  };
  try {
    await agentWorkbenchApi.listSpecs('tok-1');
    await agentWorkbenchApi.createSpec('tok-1', { projectId: 'p1', title: 'Spec A', requirementSummary: 'Req' });
    await agentWorkbenchApi.transitionSpec('tok-1', '1', { action: 'approve' });
    await agentWorkbenchApi.listImpls('tok-1');
    await agentWorkbenchApi.listAgents('tok-1');
    assert.equal(calls.length, 5);
    assert.equal(calls[0].url, '/api/agent/specifications');
    assert.equal(calls[0].auth, 'Bearer tok-1');
    assert.equal(calls[1].method, 'POST');
    assert.equal(calls[2].url, '/api/agent/specifications/1/transition');
  } finally {
    globalThis.fetch = origFetch;
  }
});

test('agentEvaluationApi and operationsApi target real backend routes', async () => {
  const calls = [];
  const origFetch = globalThis.fetch;
  globalThis.fetch = async (url, init) => {
    calls.push({ url, method: init.method ?? 'GET' });
    return new Response(JSON.stringify({ status: 'Healthy' }), { status: 200, headers: { 'content-type': 'application/json' } });
  };
  try {
    await agentEvaluationApi.listModels('tok-2');
    await agentEvaluationApi.getComparison('tok-2');
    await agentEvaluationApi.getSkillEffectiveness('tok-2');
    await operationsApi.getHealth('tok-2');
    await operationsApi.listCheckpoints('tok-2');
    await operationsApi.resumeCheckpoint('tok-2', 'cp-1');
    await operationsApi.upsertPolicy('tok-2', { toolName: 'run_command', allowedRoles: ['Admin'], requiresWorktreeIsolation: true, rateLimitPerMinute: 30, enabled: true });
    assert.deepEqual(
      calls.map(c => `${c.method} ${c.url}`),
      [
        'GET /api/evaluation/models',
        'GET /api/evaluation/comparison',
        'GET /api/evaluation/skills',
        'GET /api/operations/health',
        'GET /api/operations/checkpoints',
        'POST /api/operations/checkpoints/cp-1/resume',
        'PUT /api/operations/policies',
      ],
    );
  } finally {
    globalThis.fetch = origFetch;
  }
});

test('AppShell and WorkspaceDashboard wire all three platform sections', async () => {
  const root = path.resolve(import.meta.dirname, '../../src');
  const shellSrc = await fs.readFile(path.join(root, 'shared/ui/AppShell.tsx'), 'utf8');
  const dashSrc = await fs.readFile(path.join(root, 'app/shell/WorkspaceDashboard.tsx'), 'utf8');
  for (const id of ['agent-workbench', 'agent-evaluation', 'operations']) {
    assert.match(shellSrc, new RegExp(id));
    assert.match(dashSrc, new RegExp(id));
  }
});
