const assert = require('node:assert/strict');
const { execFileSync, spawn } = require('node:child_process');
const crypto = require('node:crypto');
const fs = require('node:fs');
const fsp = require('node:fs/promises');
const os = require('node:os');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { freePort, waitForHttp, waitForPostgres, stopChild } = require('./p0-e2e-helpers.cjs');

const REPO_ROOT = path.resolve(__dirname, '..', '..');
const SCREENSHOTS_DIR = path.join(REPO_ROOT, 'docs/audits/PRODUCTION-READINESS/screenshots');
const STUDIO_ROOT = path.join(REPO_ROOT, 'src/BusinessForge.Studio');
const CHROME_PATH = process.env.BF_CHROME_PATH || path.join(
  os.homedir(),
  'Library/Caches/ms-playwright/chromium-1255/chrome-mac-arm64/Google Chrome for Testing.app/Contents/MacOS/Google Chrome for Testing',
);
const PLAYWRIGHT_PKG = process.env.BF_SMOKE_PLAYWRIGHT_MODULE || '/tmp/pw-runner/node_modules/playwright-core';

(async () => {
  await fsp.mkdir(SCREENSHOTS_DIR, { recursive: true });
  const pgContainer = `bf-impl-e2e-${Date.now()}`;
  const tempRoot = await fsp.realpath(await fsp.mkdtemp(path.join(os.tmpdir(), 'bf-impl-e2e-')));
  const bfWorkspaceRoot = path.join(tempRoot, 'bf-workspace');
  await fsp.mkdir(bfWorkspaceRoot, { recursive: true });
  const workspaceId = crypto.randomUUID();
  let controlApiProc, studioVite, browser;

  try {
    execFileSync('docker', [
      'run', '-d', '--name', pgContainer, '-e', 'POSTGRES_PASSWORD=postgres',
      '-e', 'POSTGRES_DB=bf_metadata', '-p', '127.0.0.1:0:5432', 'postgres:17-alpine',
    ], { stdio: 'ignore' });
    await waitForPostgres(pgContainer, 'bf_metadata');
    const pgPort = Number(execFileSync('docker', ['port', pgContainer, '5432/tcp'], { encoding: 'utf8' }).trim().split(':').pop());
    const metadataConn = `Host=127.0.0.1;Port=${pgPort};Database=bf_metadata;Username=postgres;Password=postgres`;

    const controlApiDll = path.join(REPO_ROOT, 'src/BusinessForge.ControlApi/bin/Release/net10.0/BusinessForge.ControlApi.dll');
    const controlApiEnv = {
      ...process.env,
      ASPNETCORE_ENVIRONMENT: 'Development',
      JWT_SECRET: 'impl-detail-e2e-secret-key-at-least-32-bytes-long',
      BUSINESSFORGE_ROOT: bfWorkspaceRoot,
      ConnectionStrings__Metadata: metadataConn,
      BootstrapAdmin__Username: 'impladmin',
      BootstrapAdmin__Password: 'ImplPass123!',
      BootstrapAdmin__WorkspaceId: workspaceId,
      BootstrapAdmin__WorkspaceName: 'Impl Detail E2E',
    };
    execFileSync('dotnet', [controlApiDll, '--migrate-metadata'], { env: controlApiEnv, stdio: 'ignore' });

    const controlApiPort = await freePort();
    const controlApiUrl = `http://127.0.0.1:${controlApiPort}`;
    controlApiProc = spawn('dotnet', [controlApiDll, '--urls', controlApiUrl], { env: controlApiEnv });
    await waitForHttp(`${controlApiUrl}/health`);

    const { createServer } = await import(pathToFileURL(path.join(STUDIO_ROOT, 'node_modules/vite/dist/node/index.js')));
    const { chromium } = require(PLAYWRIGHT_PKG);
    process.env.BF_STUDIO_API_PORT = String(controlApiPort);
    studioVite = await createServer({
      root: STUDIO_ROOT,
      configFile: path.join(STUDIO_ROOT, 'vite.config.ts'),
      logLevel: 'silent',
      server: { host: '127.0.0.1', port: 0 },
    });
    await studioVite.listen();
    const studioUrl = studioVite.resolvedUrls.local[0];

    browser = await chromium.launch({ headless: true, executablePath: fs.existsSync(CHROME_PATH) ? CHROME_PATH : undefined });
    const page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
    page.setDefaultTimeout(12000);

    await page.goto(studioUrl);
    await page.getByLabel('Tên đăng nhập').fill('impladmin');
    await page.getByLabel('Mật khẩu').fill('ImplPass123!');
    await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
    await page.getByRole('button', { name: 'Đăng xuất', exact: true }).waitFor();

    // 1. Real API empty-no-task state
    await page.getByRole('button', { name: 'Agent Workbench', exact: true }).click();
    await page.getByRole('tab', { name: /Implementation Factory/ }).click();
    const emptyTask = page.getByTestId('empty-no-task');
    await emptyTask.waitFor();
    assert.ok(await emptyTask.locator('img').evaluate(el => el.complete && el.naturalWidth > 0), 'empty-no-task.png failed to load');
    await page.screenshot({ path: path.join(SCREENSHOTS_DIR, 'impl-empty-1440-light.png'), fullPage: true });

    // 2. Create & approve Spec, register Blocked agent, create Impl task via UI -> real API
    await page.getByRole('tab', { name: /Specification Factory/ }).click();
    await page.getByPlaceholder('e.g. Customer CSV Export').fill('Invoice Export');
    await page.getByRole('button', { name: 'Create Specification Task', exact: true }).click();
    await page.getByText('Created specification task "Invoice Export".').waitFor();
    await page.getByRole('tab', { name: '2. Analysis' }).click();
    await page.getByRole('button', { name: 'Approve', exact: true }).click();
    await page.getByText('Transition "approve" -> Approved').waitFor();

    await page.getByRole('tab', { name: /Agent Management/ }).click();
    await page.getByPlaceholder('Agent Key (e.g. coder-2)').fill('coder-1');
    await page.getByRole('button', { name: 'Register / Update Agent', exact: true }).click();
    await page.getByText('Registered agent "coder-1".').waitFor();

    // Update coder-1 with real blocker in PostgreSQL via API
    await page.evaluate(async () => {
      const loginRes = await fetch('/api/auth/login', {
        method: 'POST',
        headers: { 'content-type': 'application/json' },
        body: JSON.stringify({ username: 'impladmin', password: 'ImplPass123!' }),
      });
      const { token } = await loginRes.json();
      await fetch('/api/agent/agents', {
        method: 'POST',
        headers: { 'content-type': 'application/json', authorization: 'Bearer ' + token },
        body: JSON.stringify({
          agentKey: 'coder-1', role: 'Coder', modelId: 'gemini-2.5-flash',
          currentWorkflow: 'ImplementationFactory', status: 'Blocked',
          currentBlocker: 'Waiting for schema lock', lastCompletedAction: 'Run unit tests', nextAction: 'Release lock'
        }),
      });
    });

    await page.getByRole('tab', { name: /Implementation Factory/ }).click();
    await page.getByPlaceholder('e.g. Implement API + tests').fill('Build Invoice API');
    await page.getByRole('button', { name: 'Generate Plan Task', exact: true }).click();
    await page.getByText('Planned implementation task "Build Invoice API".').waitFor();

    const emptyEvidence = page.getByTestId('empty-no-evidence');
    await emptyEvidence.waitFor();
    assert.ok(await emptyEvidence.locator('img').evaluate(el => el.complete && el.naturalWidth > 0), 'empty-no-evidence.png failed to load');

    const blockedCard = page.getByTestId('state-task-blocked');
    await blockedCard.waitFor();
    assert.ok(await blockedCard.locator('img').evaluate(el => el.complete && el.naturalWidth > 0), 'state-task-blocked.png failed to load');
    await page.getByText('Waiting for schema lock').waitFor();
    await page.screenshot({ path: path.join(SCREENSHOTS_DIR, 'impl-detail-1440-light.png'), fullPage: true });

    // Dark mode + Mobile 390x844
    await page.getByLabel(/Giao diện/i).selectOption('dark').catch(() => {});
    await page.setViewportSize({ width: 390, height: 844 });
    await page.waitForTimeout(300);
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth);
    assert.equal(overflow, false, 'Mobile 390px has horizontal overflow');
    await page.screenshot({ path: path.join(SCREENSHOTS_DIR, 'impl-detail-390-dark.png'), fullPage: true });

    // 3. Simulated API error check (fixture route only for this check)
    await page.route('**/api/agent/implementations', r => r.fulfill({ status: 500, json: { error: 'Simulated 500' } }));
    await page.setViewportSize({ width: 1440, height: 900 });
    await page.reload();
    await page.getByRole('button', { name: 'Agent Workbench', exact: true }).click().catch(() => {});
    if (await page.getByLabel('Tên đăng nhập').isVisible().catch(() => false)) {
      await page.getByLabel('Tên đăng nhập').fill('impladmin');
      await page.getByLabel('Mật khẩu').fill('ImplPass123!');
      await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
      await page.getByRole('button', { name: 'Đăng xuất', exact: true }).waitFor();
      await page.getByRole('button', { name: 'Agent Workbench', exact: true }).click();
    }
    await page.getByRole('tab', { name: /Implementation Factory/ }).click();
    await page.getByText(/Không thể tải Implementation Tasks/).waitFor();
    assert.equal(await page.getByTestId('empty-no-task').count(), 0, 'Must not show empty-no-task on API error');

    console.log('PASS: impl-task-detail-e2e');
  } finally {
    if (browser) await browser.close().catch(() => {});
    if (studioVite) await studioVite.close().catch(() => {});
    await stopChild(controlApiProc);
    try { execFileSync('docker', ['rm', '-f', pgContainer], { stdio: 'ignore' }); } catch {}
    await fsp.rm(tempRoot, { recursive: true, force: true }).catch(() => {});
  }
})();
