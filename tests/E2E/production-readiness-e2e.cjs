const assert = require('node:assert/strict');
const { execFileSync, spawn } = require('node:child_process');
const crypto = require('node:crypto');
const fs = require('node:fs');
const fsp = require('node:fs/promises');
const os = require('node:os');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { freePort, waitForHttp, waitForPostgres, writeJson, stopChild } = require('./p0-e2e-helpers.cjs');

const REPO_ROOT = path.resolve(__dirname, '..', '..');
const AUDIT_DIR = path.join(REPO_ROOT, 'docs/audits/PRODUCTION-READINESS');
const SCREENSHOTS_DIR = path.join(AUDIT_DIR, 'screenshots');
const TRACES_DIR = path.join(AUDIT_DIR, 'traces');
const STUDIO_ROOT = path.join(REPO_ROOT, 'src/BusinessForge.Studio');
const CHROME_PATH = process.env.BF_CHROME_PATH || path.join(
  os.homedir(),
  'Library/Caches/ms-playwright/chromium-1255/chrome-mac-arm64/Google Chrome for Testing.app/Contents/MacOS/Google Chrome for Testing',
);
const PLAYWRIGHT_PKG = process.env.BF_SMOKE_PLAYWRIGHT_MODULE || '/tmp/pw-runner/node_modules/playwright-core';

(async () => {
  await fsp.mkdir(SCREENSHOTS_DIR, { recursive: true });
  await fsp.mkdir(TRACES_DIR, { recursive: true });

  const pgContainer = `bf-audit-pg-${Date.now()}`;
  const tempRoot = await fsp.realpath(await fsp.mkdtemp(path.join(os.tmpdir(), 'bf-audit-e2e-')));
  const bfWorkspaceRoot = path.join(tempRoot, 'bf-workspace');
  await fsp.mkdir(bfWorkspaceRoot, { recursive: true });

  const workspaceId = crypto.randomUUID();
  const apiLog = fs.createWriteStream(path.join(AUDIT_DIR, 'control-api.log'));
  let controlApiProc, studioVite, browser, context;

  try {
    console.log('[1/6] Starting PostgreSQL 17 container...');
    execFileSync('docker', [
      'run', '-d', '--name', pgContainer, '-e', 'POSTGRES_PASSWORD=postgres',
      '-e', 'POSTGRES_DB=bf_metadata', '-p', '127.0.0.1:0:5432', 'postgres:17-alpine',
    ], { stdio: 'inherit' });
    await waitForPostgres(pgContainer, 'bf_metadata');
    const pgPort = Number(execFileSync('docker', ['port', pgContainer, '5432/tcp'], { encoding: 'utf8' }).trim().split(':').pop());
    const metadataConn = `Host=127.0.0.1;Port=${pgPort};Database=bf_metadata;Username=postgres;Password=postgres`;

    const controlApiDll = path.join(REPO_ROOT, 'src/BusinessForge.ControlApi/bin/Release/net10.0/BusinessForge.ControlApi.dll');
    const controlApiEnv = {
      ...process.env,
      ASPNETCORE_ENVIRONMENT: 'Development',
      JWT_SECRET: 'audit-readiness-jwt-secret-key-at-least-32-bytes',
      BUSINESSFORGE_ROOT: bfWorkspaceRoot,
      ConnectionStrings__Metadata: metadataConn,
      BootstrapAdmin__Username: 'auditadmin',
      BootstrapAdmin__Password: 'AuditPass123!',
      BootstrapAdmin__WorkspaceId: workspaceId,
      BootstrapAdmin__WorkspaceName: 'Production Readiness Audit',
    };

    console.log('[2/6] Migrating MetadataDbContext...');
    execFileSync('dotnet', [controlApiDll, '--migrate-metadata'], { env: controlApiEnv, stdio: 'inherit' });

    console.log('[3/6] Starting real ControlApi & Studio Vite...');
    const controlApiPort = await freePort();
    const controlApiUrl = `http://127.0.0.1:${controlApiPort}`;
    controlApiProc = spawn('dotnet', [controlApiDll, '--urls', controlApiUrl], { env: controlApiEnv });
    controlApiProc.stdout.pipe(apiLog);
    controlApiProc.stderr.pipe(apiLog);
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

    console.log('[4/6] Launching Chromium (real APIs, zero mocks)...');
    browser = await chromium.launch({ headless: true, executablePath: fs.existsSync(CHROME_PATH) ? CHROME_PATH : undefined });
    context = await browser.newContext({ viewport: { width: 1440, height: 900 } });
    await context.tracing.start({ screenshots: true, snapshots: true });
    const page = await context.newPage();
    page.setDefaultTimeout(12000);

    const consoleErrors = [];
    page.on('console', msg => { if (msg.type() === 'error') consoleErrors.push(msg.text()); });

    await page.goto(studioUrl);
    await page.getByLabel('Tên đăng nhập').fill('auditadmin');
    await page.getByLabel('Mật khẩu').fill('AuditPass123!');
    await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
    await page.getByRole('button', { name: 'Đăng xuất', exact: true }).waitFor();

    // Agent Workbench: verify empty state first, then create & transition real Spec + Impl + Agent
    await page.getByRole('button', { name: 'Agent Workbench', exact: true }).click();
    await page.getByText('No specification tasks yet.').waitFor();
    await page.getByPlaceholder('e.g. Customer CSV Export').fill('Live Audit Spec');
    await page.getByRole('button', { name: 'Create Specification Task', exact: true }).click();
    await page.getByText('Created specification task "Live Audit Spec".').waitFor();

    // Keyboard tab navigation check
    const secondStageTab = page.getByRole('tab', { name: '2. Analysis' });
    await page.getByRole('tab', { name: '1. Inbox' }).focus();
    await page.keyboard.press('ArrowRight');
    assert.equal(await secondStageTab.getAttribute('aria-selected'), 'true');
    await page.getByRole('button', { name: 'Analyze', exact: true }).click();
    await page.getByText('Transition "analyze" -> Analyzing').waitFor();
    await page.getByRole('button', { name: 'Validate', exact: true }).click();
    await page.getByText('Transition "validate" -> Validated').waitFor();
    await page.getByRole('button', { name: 'Approve', exact: true }).click();
    await page.getByText('Transition "approve" -> Approved').waitFor();
    await page.screenshot({ path: path.join(SCREENSHOTS_DIR, 'workbench-1440-light.png'), fullPage: true });

    // Agent Management: register real agent & verify persisted
    await page.getByRole('tab', { name: /Agent Management/ }).click();
    await page.getByPlaceholder('Agent Key (e.g. coder-2)').fill('audit-coder-1');
    await page.getByRole('button', { name: 'Register / Update Agent', exact: true }).click();
    await page.getByText('Registered agent "audit-coder-1".').waitFor();

    // Agent Evaluation: real PostgreSQL models, scenarios, runs, comparison
    await page.getByRole('button', { name: 'Agent Evaluation', exact: true }).click();
    await page.getByText('No persisted evaluation runs yet.').waitFor();
    await page.getByRole('tab', { name: /Model Registry/ }).click();
    await page.getByPlaceholder('Model ID (e.g. gemini-flash)').fill('gemini-2.5-flash');
    await page.getByRole('button', { name: 'Register Model', exact: true }).click();
    await page.getByText('Registered model in Evaluation Registry.').waitFor();
    await page.getByRole('tab', { name: /Benchmarks/ }).click();
    await page.getByPlaceholder('Scenario Code (e.g. BM-01)').fill('AUDIT-01');
    await page.getByPlaceholder('Title').fill('Customer Export Audit');
    await page.getByRole('button', { name: 'Add Benchmark', exact: true }).click();
    await page.getByRole('tab', { name: /Runs & Scorecards/ }).click();
    await page.getByRole('button', { name: 'Record Evaluation Run', exact: true }).click();
    await page.getByText(/Recorded evaluation run/).waitFor();
    await page.getByRole('tab', { name: /Comparison/ }).click();
    await page.screenshot({ path: path.join(SCREENSHOTS_DIR, 'evaluation-1440-light.png'), fullPage: true });

    // Operations: real PostgreSQL health, checkpoints, observability, tool policies
    await page.getByRole('button', { name: 'Operations', exact: true }).click();
    await page.getByText('Healthy').waitFor();
    await page.getByRole('tab', { name: /Checkpoints & Resume/ }).click();
    await page.getByPlaceholder('Task ID').fill('audit-cp-01');
    await page.getByRole('button', { name: 'Save Checkpoint', exact: true }).click();
    await page.getByRole('button', { name: 'Resume', exact: true }).click();
    await page.getByText('Resumed', { exact: true }).waitFor();
    await page.getByRole('tab', { name: /Tool Policies/ }).click();
    await page.getByRole('button', { name: 'Save Policy (Admin)', exact: true }).click();
    await page.getByText('Updated policy for tool "run_command".').waitFor();
    await page.screenshot({ path: path.join(SCREENSHOTS_DIR, 'operations-1440-light.png'), fullPage: true });

    // Responsive viewports + Dark mode toggle
    await page.getByRole('button', { name: /Tối|Dark/i }).click().catch(() => {});
    for (const width of [1024, 390, 320]) {
      await page.setViewportSize({ width, height: 900 });
      await page.screenshot({ path: path.join(SCREENSHOTS_DIR, `operations-${width}.png`), fullPage: true });
    }

    // Reload page and verify real PostgreSQL persistence survives reload
    await page.setViewportSize({ width: 1440, height: 900 });
    await page.reload();
    await page.getByLabel('Tên đăng nhập').waitFor().catch(() => {});
    // If session uses sessionStorage, check if still signed in or sign in again and verify persisted state
    if (await page.getByLabel('Tên đăng nhập').isVisible().catch(() => false)) {
      await page.getByLabel('Tên đăng nhập').fill('auditadmin');
      await page.getByLabel('Mật khẩu').fill('AuditPass123!');
      await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
      await page.getByRole('button', { name: 'Đăng xuất', exact: true }).waitFor();
    }
    await page.getByRole('button', { name: 'Agent Workbench', exact: true }).click();
    await page.getByText('Live Audit Spec').waitFor();

    console.log('[5/6] Verifying PostgreSQL row counts...');
    const specRows = execFileSync('docker', ['exec', pgContainer, 'psql', '-U', 'postgres', '-d', 'bf_metadata', '-tAc', 'SELECT count(*) FROM specification_tasks;'], { encoding: 'utf8' }).trim();
    const evalRows = execFileSync('docker', ['exec', pgContainer, 'psql', '-U', 'postgres', '-d', 'bf_metadata', '-tAc', 'SELECT count(*) FROM evaluation_runs;'], { encoding: 'utf8' }).trim();
    const cpRows = execFileSync('docker', ['exec', pgContainer, 'psql', '-U', 'postgres', '-d', 'bf_metadata', '-tAc', 'SELECT count(*) FROM workflow_checkpoints WHERE resumed = true;'], { encoding: 'utf8' }).trim();
    assert.equal(specRows, '1');
    assert.equal(evalRows, '1');
    assert.equal(cpRows, '1');

    await context.tracing.stop({ path: path.join(TRACES_DIR, 'production-readiness-trace.zip') });
    writeJson(path.join(AUDIT_DIR, 'browser-e2e-receipt.json'), {
      status: 'VERIFIED',
      postgresContainer: pgContainer,
      specRows: Number(specRows),
      evalRows: Number(evalRows),
      resumedCheckpointRows: Number(cpRows),
      consoleErrors,
      viewportsTested: [1440, 1024, 390, 320],
      verifiedAtUtc: new Date().toISOString(),
    });
    console.log('[6/6] PASS: production-readiness-e2e');
  } finally {
    if (context) await context.close().catch(() => {});
    if (browser) await browser.close().catch(() => {});
    if (studioVite) await studioVite.close().catch(() => {});
    await stopChild(controlApiProc);
    apiLog.end();
    try { execFileSync('docker', ['rm', '-f', pgContainer], { stdio: 'ignore' }); } catch {}
    await fsp.rm(tempRoot, { recursive: true, force: true }).catch(() => {});
  }
})();
