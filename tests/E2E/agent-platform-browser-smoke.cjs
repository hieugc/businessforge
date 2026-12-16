const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { pathToFileURL } = require('node:url');

(async () => {
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const evidenceDir = process.env.BF_SMOKE_EVIDENCE_DIR || path.resolve(__dirname, '../../docs/specs/BF-APPLICATION-FACTORY-01/evidence/agent-platform');
  fs.mkdirSync(evidenceDir, { recursive: true });

  const { createServer } = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const pwModule = process.env.BF_SMOKE_PLAYWRIGHT_MODULE || '/tmp/pw-runner/node_modules/playwright-core';
  const { chromium } = require(pwModule);

  process.env.BF_STUDIO_API_PORT = '1';
  const vite = await createServer({
    root,
    configFile: path.join(root, 'vite.config.ts'),
    logLevel: 'silent',
    server: { host: '127.0.0.1', port: 0, hmr: false, watch: null },
  });

  const specs = [];
  const impls = [];
  const agents = [];
  const models = [];
  const scenarios = [];
  const runs = [];
  const checkpoints = [];
  const policies = [];
  const events = [];

  let browser;
  try {
    await vite.listen();
    const url = vite.resolvedUrls.local[0];
    browser = await chromium.launch({ headless: true });
    const page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
    page.setDefaultTimeout(10000);

    await page.route('**/api/auth/login', r => r.fulfill({ json: { token: 'admin-token' } }));
    await page.route('**/api/auth/me', r => r.fulfill({ json: { userId: 'admin-1', workspaceId: 'ws-1', role: 'Admin' } }));
    await page.route('**/api/projects', r => r.fulfill({ json: [{ id: 'customer-app', name: 'Customer App', description: '', entityCount: 1, file: '' }] }));
    await page.route('**/api/workspace/repository', r => r.fulfill({ status: 404, json: { error: 'Not configured' } }));
    await page.route('**/api/templates', r => r.fulfill({ json: [] }));

    await page.route('**/api/agent/specifications**', r => {
      const m = r.request().method();
      const u = r.request().url();
      if (m === 'GET') return r.fulfill({ json: specs });
      const body = r.request().postDataJSON();
      if (u.endsWith('/transition')) {
        const s = specs[0];
        s.status = body.action === 'approve' ? 'Approved' : body.action === 'validate' ? 'Validated' : 'Analyzing';
        if (body.action === 'validate') s.validationStatus = 'Passed';
        return r.fulfill({ json: s });
      }
      const created = {
        id: '11111111-1111-1111-1111-111111111111',
        workspaceId: 'ws-1',
        projectId: body.projectId,
        title: body.title,
        requirementSummary: body.requirementSummary || '',
        status: 'Inbox',
        assignedAgentId: null,
        modelId: body.modelId || 'gemini-hydrogen-medium',
        loadedSkillsJson: JSON.stringify(body.skills || []),
        researchNotes: '',
        architectureCandidatesJson: '[]',
        prototypeSummaryJson: '{}',
        specContent: '',
        validationStatus: 'Pending',
        version: 1,
        reviewDecision: null,
        reviewerId: null,
        reviewNotes: '',
        executionPlanJson: '{}',
        createdAt: new Date().toISOString(),
        updatedAt: new Date().toISOString(),
        approvedAt: null,
      };
      specs.push(created);
      events.push({ id: 'ev-1', agentKey: 'system', taskId: created.id, workflowKind: 'SpecificationFactory', eventType: 'Created', toolName: null, summary: created.title, createdAt: new Date().toISOString() });
      return r.fulfill({ status: 201, json: created });
    });

    await page.route('**/api/agent/implementations**', r => r.fulfill({ json: impls }));
    await page.route('**/api/agent/agents**', r => r.fulfill({ json: agents }));

    await page.route('**/api/evaluation/models', r => {
      if (r.request().method() === 'GET') return r.fulfill({ json: models });
      const b = r.request().postDataJSON();
      const created = { id: 'm-' + (models.length + 1), ...b, enabled: true, createdAt: new Date().toISOString() };
      models.push(created);
      return r.fulfill({ status: 201, json: created });
    });
    await page.route('**/api/evaluation/scenarios', r => {
      if (r.request().method() === 'GET') return r.fulfill({ json: scenarios });
      const b = r.request().postDataJSON();
      const created = { id: '22222222-2222-2222-2222-222222222222', ...b, expectedChecksJson: '[]', createdAt: new Date().toISOString() };
      scenarios.push(created);
      return r.fulfill({ status: 201, json: created });
    });
    await page.route('**/api/evaluation/runs', r => {
      if (r.request().method() === 'GET') return r.fulfill({ json: runs });
      const b = r.request().postDataJSON();
      const created = { id: '33333333-3333-3333-3333-333333333333', ...b, status: 'Completed', dimensionScoresJson: '{}', weightedScore: 91.5, accepted: true, criticalFailure: false, estimatedCostUsd: 0.0065, createdAt: new Date().toISOString() };
      runs.push(created);
      return r.fulfill({ status: 201, json: created });
    });
    await page.route('**/api/evaluation/comparison', r => r.fulfill({
      json: runs.length ? [{ modelId: runs[0].modelId, totalRuns: runs.length, acceptedRuns: runs.length, passRate: 100, avgWeightedScore: 91.5, tokensPerAcceptedTask: 4300, costPerAcceptedTaskUsd: 0.0065, totalTokens: 4300, totalCostUsd: 0.0065, avgDurationMs: 4200, retryRate: 0, regressionRate: 0, criticalFailures: 0 }] : [],
    }));
    await page.route('**/api/evaluation/skills', r => r.fulfill({
      json: runs.length ? [{ skillMode: runs[0].skillMode, runCount: runs.length, passRate: 100, avgWeightedScore: 91.5, avgTokens: 4300, avgDurationMs: 4200 }] : [],
    }));

    await page.route('**/api/operations/health', r => r.fulfill({
      json: { status: 'Healthy', databaseReachable: true, pendingGenerationJobs: 0, runningGenerationJobs: 0, activeAgents: 0, resumableCheckpoints: checkpoints.filter(c => !c.resumed).length, checkedAtUtc: new Date().toISOString() },
    }));
    await page.route('**/api/operations/checkpoints**', r => {
      if (r.request().method() === 'GET') return r.fulfill({ json: checkpoints });
      if (r.request().url().endsWith('/resume')) {
        checkpoints[0].resumed = true;
        return r.fulfill({ json: checkpoints[0] });
      }
      const b = r.request().postDataJSON();
      const cp = { id: '44444444-4444-4444-4444-444444444444', ...b, decisionsJson: '[]', artifactsJson: '[]', resumed: false, createdAt: new Date().toISOString(), expiresAt: new Date(Date.now() + 86400000).toISOString() };
      checkpoints.push(cp);
      return r.fulfill({ status: 201, json: cp });
    });
    await page.route('**/api/operations/observability', r => r.fulfill({ json: { totalEvents: events.length, errorCount: 0, toolCalls: 0, events } }));
    await page.route('**/api/operations/policies', r => {
      if (r.request().method() === 'GET') return r.fulfill({ json: policies });
      const b = r.request().postDataJSON();
      const pol = { id: 'p-1', toolName: b.toolName, allowedRolesJson: JSON.stringify(b.allowedRoles), requiresWorktreeIsolation: b.requiresWorktreeIsolation, rateLimitPerMinute: b.rateLimitPerMinute, enabled: b.enabled, updatedAt: new Date().toISOString() };
      policies.push(pol);
      return r.fulfill({ json: pol });
    });

    await page.goto(url);
    await page.getByLabel('Tên đăng nhập').fill('admin');
    await page.getByLabel('Mật khẩu').fill('pass');
    await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
    await page.getByRole('button', { name: 'Đăng xuất', exact: true }).waitFor();

    await page.locator('[data-tour="nav-templates"]').click();
    const components = page.getByRole('region', { name: 'Component Catalog' });
    await components.getByRole('tab', { name: 'Action', exact: true }).click();
    await components.getByRole('heading', { name: 'Button', exact: true }).waitFor();

    // 1. Agent Workbench
    await page.locator('[data-tour="nav-agent-workbench"]').click();
    await page.getByPlaceholder('e.g. Customer CSV Export').fill('Customer CSV Export');
    await page.getByRole('button', { name: 'Create Specification Task', exact: true }).click();
    await page.getByText('Created specification task "Customer CSV Export".').waitFor();
    await page.screenshot({ path: path.join(evidenceDir, 'agent-workbench.png'), fullPage: true });

    // 2. Agent Evaluation
    await page.locator('[data-tour="nav-agent-evaluation"]').click();
    await page.getByRole('status').filter({ hasText: 'No persisted evaluation runs yet.' }).waitFor();
    await page.getByRole('tab', { name: /Model Registry/ }).click();
    await page.getByPlaceholder('Model ID (e.g. gemini-flash)').fill('gemini-flash');
    await page.getByRole('button', { name: 'Register Model', exact: true }).click();
    await page.getByText('Registered model in Evaluation Registry.').waitFor();
    await page.getByRole('tab', { name: /Benchmarks/ }).click();
    await page.getByPlaceholder('Scenario Code (e.g. BM-01)').fill('BM-01');
    await page.getByPlaceholder('Title').fill('Customer Export');
    await page.getByRole('button', { name: 'Add Benchmark', exact: true }).click();
    await page.getByRole('tab', { name: /Runs & Scorecards/ }).click();
    await page.getByLabel('Worktree ID').fill('fixture-worktree');
    await page.getByLabel('Measured evidence (JSON)').fill(JSON.stringify({
      scores: {
        requirementUnderstanding: 92, specificationCompleteness: 90, architectureCorrectness: 91,
        interfaceCompliance: 94, businessLogicCorrectness: 91, codeQuality: 89, testQuality: 88,
        security: 95, runtimeCorrectness: 92, uiUxCompliance: 89, toolUsageEfficiency: 87,
        tokenConsumption: 86, taskCompletionTime: 85, retryCountScore: 90, regressionRateScore: 96,
      },
      explicitCriticalFailure: false,
      promptTokens: 3200, completionTokens: 1100, durationMs: 4200, retryCount: 0, regressionCount: 0,
    }));
    await page.getByRole('button', { name: 'Record Evaluation Run', exact: true }).click();
    await page.getByText('Recorded evaluation run (91.5% weighted score).').waitFor();
    await page.getByRole('tab', { name: /Comparison/ }).click();
    const matrix = page.getByRole('table', { name: 'Model Comparison Matrix' });
    await matrix.getByRole('columnheader', { name: 'Pass Rate' }).waitFor();
    await matrix.getByRole('cell', { name: 'gemini-flash', exact: true }).waitFor();
    await matrix.getByRole('cell', { name: '100%', exact: true }).waitFor();
    await page.screenshot({ path: path.join(evidenceDir, 'agent-evaluation.png'), fullPage: true });

    // 3. Operations
    await page.locator('[data-tour="nav-operations"]').click();
    await page.getByText('Healthy').waitFor();
    await page.getByRole('tab', { name: /Checkpoints & Resume/ }).click();
    await page.getByPlaceholder('Task ID').fill('task-csv-01');
    await page.getByRole('button', { name: 'Save Checkpoint', exact: true }).click();
    await page.getByRole('button', { name: 'Resume', exact: true }).click();
    await page.getByText('Resumed', { exact: true }).waitFor();
    await page.screenshot({ path: path.join(evidenceDir, 'operations.png'), fullPage: true });

    fs.writeFileSync(
      path.join(evidenceDir, 'browser-smoke-receipt.json'),
      JSON.stringify({ status: 'PASS', specsCreated: specs.length, runsRecorded: runs.length, checkpointsResumed: checkpoints.filter(c => c.resumed).length, verifiedAtUtc: new Date().toISOString() }, null, 2),
    );
    console.log('PASS: agent-platform-browser-smoke');
  } finally {
    if (browser) await browser.close();
    await vite.close();
  }
})();
