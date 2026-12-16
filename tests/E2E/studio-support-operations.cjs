const assert = require('node:assert/strict');
const { mkdir } = require('node:fs/promises');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { studioChromium, launchStudioChromium, reportStudioSmokeFailure } = require('./studio-smoke-playwright.cjs');

const scores = {
  requirementUnderstanding: 92, specificationCompleteness: 90, architectureCorrectness: 91,
  interfaceCompliance: 94, businessLogicCorrectness: 90, codeQuality: 89, testQuality: 88,
  security: 95, runtimeCorrectness: 92, uiUxCompliance: 89, toolUsageEfficiency: 87,
  tokenConsumption: 86, taskCompletionTime: 85, retryCountScore: 90, regressionRateScore: 96,
};

async function navigate(page, target, mobile = false) {
  if (mobile) await page.getByRole('button', { name: 'Mở điều hướng' }).click();
  await page.locator(`[data-tour="nav-${target}"]`).click();
}

async function login(page, url, username, password) {
  await page.goto(url);
  await page.getByLabel('Tên đăng nhập').fill(username);
  await page.getByLabel('Mật khẩu').fill(password);
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
}

async function capture(page, locator, dir, name) {
  await locator.waitFor();
  assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), name + ' fits the viewport');
  if (dir) await locator.screenshot({ path: path.join(dir, name + '.png') });
}

async function verifyCatalog(page, dir, width) {
  await navigate(page, 'templates', width === 390);
  const catalog = page.getByRole('region', { name: 'Component Catalog' });
  await catalog.getByRole('tab', { name: 'Action', exact: true }).click();
  await catalog.getByRole('heading', { name: 'Button', exact: true }).waitFor();
  assert.equal(await catalog.getByRole('heading', { name: 'Modal', exact: true }).count(), 0);
  await catalog.getByRole('tab', { name: 'Action', exact: true }).press('ArrowRight');
  await catalog.getByRole('heading', { name: 'FormField', exact: true }).waitFor();
  await capture(page, catalog, dir, `catalog-${width}`);
}

async function verifyOperations(page, dir, width, canWrite) {
  await navigate(page, 'operations', width === 390);
  const health = page.getByRole('region', { name: 'Live PostgreSQL & Worker Health' });
  await health.getByText('Healthy', { exact: true }).waitFor();
  await capture(page, health, dir, `health-${width}`);
  if (canWrite) {
    await page.route('**/api/operations/health', route => route.fulfill({ status: 503, json: { error: 'Fixture probe unavailable' } }), { times: 1 });
    await health.getByRole('button', { name: 'Refresh Health Probe' }).click();
    await health.getByText('Health data unavailable.').waitFor();
    assert.equal(await health.getByText('Healthy', { exact: true }).count(), 0);
    await health.getByRole('button', { name: 'Refresh Health Probe' }).click();
    await health.getByText('Healthy', { exact: true }).waitFor();
  }
  await page.getByRole('tab', { name: /Checkpoints & Resume/ }).click();
  const checkpoints = page.getByRole('region', { name: 'Workflow Checkpoints & Session Resume' });
  await checkpoints.getByText('Expired', { exact: true }).waitFor();
  if (canWrite) {
    await checkpoints.getByRole('textbox', { name: 'Checkpoint task ID' }).fill('u08-active-task');
    await checkpoints.getByRole('button', { name: 'Save Checkpoint' }).click();
    const row = checkpoints.locator('.bf-checkpoint-row').filter({ hasText: 'u08-active-task' });
    await row.getByRole('button', { name: 'Resume', exact: true }).click();
    await row.getByText('Resumed', { exact: true }).waitFor();
  } else {
    assert(await checkpoints.getByRole('button', { name: 'Save Checkpoint' }).isDisabled());
    await checkpoints.getByText('Resumed', { exact: true }).waitFor();
  }
  await capture(page, checkpoints, dir, `checkpoints-${width}`);

  await page.getByRole('tab', { name: /Tool Policies/ }).click();
  const policies = page.getByRole('table', { name: 'Workspace tool policies' });
  const savePolicy = page.getByRole('button', { name: 'Save Policy (Admin)' });
  if (canWrite) {
    await page.getByRole('textbox', { name: 'Tool name' }).fill('u08-fixture-tool');
    await savePolicy.click();
  } else {
    assert(await savePolicy.isDisabled());
  }
  await policies.getByRole('cell', { name: 'u08-fixture-tool' }).waitFor();
  await capture(page, page.getByRole('region', { name: 'Role-Based Tool Permission Policies' }), dir, `policies-${width}`);
  await page.getByRole('tab', { name: /Observability/ }).click();
  const activity = page.getByRole('region', { name: 'Observability Logs, Tool Calls & Errors' });
  await activity.getByRole('cell', { name: 'Policy.Updated', exact: true }).waitFor();
  const refresh = activity.getByRole('button', { name: 'Refresh Events', exact: true });
  const response = page.waitForResponse(result => result.url().endsWith('/api/operations/observability'));
  await refresh.click();
  const events = await (await response).json();
  await activity.getByRole('cell', { name: 'Policy.Updated', exact: true }).waitFor();
  for (const [label, expected] of [['Total Events', events.totalEvents], ['Tool Calls', events.toolCalls],
    ['Errors and Denials', events.errorCount]]) {
    const displayed = activity.getByText(label, { exact: true }).locator('..').locator('dd');
    assert.equal(await displayed.textContent(), String(expected));
  }
  if (canWrite) {
    await page.route('**/api/operations/observability', route => route.fulfill({ status: 503, json: { error: 'Fixture events unavailable' } }), { times: 1 });
    await refresh.click();
    await activity.getByText('Event data unavailable.').waitFor();
    assert.equal(await activity.getByRole('table').count(), 0);
    await page.getByRole('tab', { name: 'System Health', exact: true }).click();
    await health.getByText('Healthy', { exact: true }).waitFor();
    await page.getByRole('tab', { name: /Observability/ }).click();
    await refresh.click();
    await activity.getByRole('cell', { name: 'Policy.Updated', exact: true }).waitFor();
  }
  await capture(page, activity, dir, `operations-events-${width}`);
}

async function verifyEvaluation(page, dir, width, canWrite) {
  await navigate(page, 'agent-evaluation', width === 390);
  await page.getByRole('tab', { name: /Runs & Scorecards/ }).click();
  const panel = page.getByRole('region', { name: 'Evaluation Runs and Scorecards' });
  const submit = panel.getByRole('button', { name: 'Record Evaluation Run' });
  if (canWrite) {
    await panel.getByRole('textbox', { name: 'Worktree ID' }).fill('u08-fixture-worktree');
    const help = panel.getByText('Required evidence fields', { exact: true });
    await help.click();
    await panel.getByText(/retryCountScore/).waitFor();
    await help.click();
    const evidenceField = panel.getByLabel('Measured evidence (JSON)');
    let posts = 0;
    const countPost = request => {
      if (request.method() === 'POST' && new URL(request.url()).pathname === '/api/evaluation/runs') posts++;
    };
    page.on('request', countPost);
    await evidenceField.fill('{"scores":{}}');
    await submit.click();
    await page.getByRole('alert').filter({ hasText: 'Complete measured evidence' }).waitFor();
    assert.equal(posts, 0);
    page.off('request', countPost);
    await evidenceField.fill(JSON.stringify({
      scores, explicitCriticalFailure: true, promptTokens: 3200, completionTokens: 1100, durationMs: 4200,
      retryCount: 0, regressionCount: 0, loadedSkills: ['businessforge-spec'],
    }));
    const reply = page.waitForResponse(response => response.request().method() === 'POST' &&
      new URL(response.url()).pathname === '/api/evaluation/runs');
    await submit.click();
    const result = await reply;
    assert.equal(result.status(), 201, await result.text());
    const run = await result.json();
    assert.equal(run.accepted, false);
    assert.equal(run.criticalFailure, true);
    assert.equal(run.promptTokens, 3200);
    assert.equal(run.weightedScore, 90.35);
  } else {
    assert(await submit.isDisabled());
  }
  await panel.getByText('Rejected', { exact: true }).waitFor();
  await capture(page, panel, dir, `evaluation-${width}`);
}

(async () => {
  const api = new URL(process.env.BF_SMOKE_URL);
  assert(/^http:\/\/127\.0\.0\.1:\d+\/$/.test(api.href), 'Use a disposable loopback Control API');
  const { BF_SMOKE_USERNAME: admin, BF_SMOKE_PASSWORD: password, BF_SMOKE_VIEWER_USERNAME: viewer,
    BF_SMOKE_EVIDENCE_DIR: dir } = process.env;
  const emptyWorkspace = process.env.BF_SMOKE_EMPTY_WORKSPACE === '1';
  assert(admin && password && (viewer || emptyWorkspace), 'Disposable Admin and Viewer credentials required');
  if (dir) await mkdir(dir, { recursive: true });
  process.env.BF_STUDIO_API_PORT = api.port;
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const { createServer } = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const vite = await createServer({ root, logLevel: 'silent', cacheDir: 'node_modules/.vite-bf-support-operations',
    server: { host: '127.0.0.1', port: 0, hmr: false, watch: null } });
  let browser;
  try {
    await vite.listen();
    browser = await launchStudioChromium(studioChromium());
    if (emptyWorkspace) {
      const page = await browser.newPage();
      page.setDefaultTimeout(12000);
      await login(page, vite.resolvedUrls.local[0], admin, password);
      await navigate(page, 'operations');
      await page.getByRole('tab', { name: /Observability/ }).click();
      await page.getByText('No workspace agent events.').waitFor();
      assert.equal(await page.getByText('Policy.Updated', { exact: true }).count(), 0);
      console.log('PASS second real workspace has no activity from the first workspace');
      return;
    }
    for (const width of [1440, 390]) {
      const canWrite = width === 1440;
      const page = await browser.newPage({ viewport: { width, height: width === 390 ? 844 : 900 } });
      page.setDefaultTimeout(12000);
      const url = vite.resolvedUrls.local[0];
      await login(page, url, canWrite ? admin : viewer, 'invalid-fixture-password');
      await page.getByRole('alert').filter({ hasText: 'không đúng' }).waitFor();
      await capture(page, page.locator('.bf-auth-page'), dir, `sign-in-${width}`);
      await page.getByLabel('Mật khẩu').fill(password);
      await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
      await verifyCatalog(page, dir, width);
      await verifyOperations(page, dir, width, canWrite);
      await verifyEvaluation(page, dir, width, canWrite);
      console.log(`PASS real Studio auth, catalog, operations and evaluation at ${width}px`);
      await page.close();
    }
  } finally {
    await browser?.close();
    await vite.close();
  }
})().catch(reportStudioSmokeFailure);
