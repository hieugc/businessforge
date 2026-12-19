const assert = require('node:assert/strict');
const { execFileSync, spawn } = require('node:child_process');
const crypto = require('node:crypto');
const fs = require('node:fs');
const fsp = require('node:fs/promises');
const os = require('node:os');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { studioChromium } = require('./studio-smoke-playwright.cjs');
const {
  freePort, waitForHttp, waitForPostgres, sha256Hex,
  signJwtRs256, writeJson, stopChild, startOidcAuthority,
} = require('./p0-e2e-helpers.cjs');

const REPO_ROOT = path.resolve(__dirname, '..', '..');
const EVIDENCE_DIR = process.env.BF_SMOKE_EVIDENCE_DIR
  ? path.resolve(process.env.BF_SMOKE_EVIDENCE_DIR)
  : path.join(REPO_ROOT, '.businessforge/pipeline-runs/BF-STUDIO-PRODUCT-FLOW-01/evidence');
const SCREENSHOTS_DIR = path.join(EVIDENCE_DIR, 'screenshots');
const LOGS_DIR = path.join(EVIDENCE_DIR, 'logs');
const STUDIO_ROOT = path.join(REPO_ROOT, 'src/BusinessForge.Studio');
const STUDIO_MODULES = path.join(STUDIO_ROOT, 'node_modules');

(async () => {
  await fsp.mkdir(SCREENSHOTS_DIR, { recursive: true });
  await fsp.mkdir(LOGS_DIR, { recursive: true });

  const runId = `studio-customer-flow-${Date.now()}`;
  const pgContainer = `bf-cust-ui-pg-${Date.now()}`;
  const tempRoot = await fsp.realpath(await fsp.mkdtemp(path.join(os.tmpdir(), 'bf-cust-ui-e2e-')));
  const bfWorkspaceRoot = path.join(tempRoot, 'bf-workspace');
  const standaloneExtractDir = path.join(tempRoot, 'standalone-app');
  const certsDir = path.join(tempRoot, 'certs');
  await fsp.mkdir(bfWorkspaceRoot, { recursive: true });
  await fsp.mkdir(certsDir, { recursive: true });

  const workspaceId = crypto.randomUUID();
  const gitSha = execFileSync('git', ['rev-parse', 'HEAD'], { cwd: REPO_ROOT, encoding: 'utf8' }).trim();
  const controlApiLog = fs.createWriteStream(path.join(LOGS_DIR, 'control-api.log'));
  const standaloneApiLog = fs.createWriteStream(path.join(LOGS_DIR, 'standalone-api.log'));

  let controlApiProc, studioVite, browser, oidcServer, standaloneApiProc, standaloneVite;

  try {
    console.log('[1/9] Starting disposable PostgreSQL 17 container...');
    execFileSync('docker', [
      'run', '-d', '--name', pgContainer, '-e', 'POSTGRES_PASSWORD=postgres',
      '-e', 'POSTGRES_DB=bf_metadata', '-p', '127.0.0.1:0:5432', 'postgres:17-alpine',
    ], { stdio: 'inherit' });
    await waitForPostgres(pgContainer, 'bf_metadata');
    execFileSync('docker', ['exec', pgContainer, 'psql', '-U', 'postgres', '-d', 'bf_metadata', '-c', 'CREATE DATABASE bf_customerapp;'], { stdio: 'inherit' });
    const pgPort = Number(execFileSync('docker', ['port', pgContainer, '5432/tcp'], { encoding: 'utf8' }).trim().split(':').pop());
    const metadataConn = `Host=127.0.0.1;Port=${pgPort};Database=bf_metadata;Username=postgres;Password=postgres`;
    const appConn = `Host=127.0.0.1;Port=${pgPort};Database=bf_customerapp;Username=postgres;Password=postgres`;

    console.log('[2/9] Migrating Control API MetadataDbContext...');
    const controlApiDll = path.join(REPO_ROOT, 'src/BusinessForge.ControlApi/bin/Release/net10.0/BusinessForge.ControlApi.dll');
    const controlApiEnv = {
      ...process.env,
      ASPNETCORE_ENVIRONMENT: 'Development',
      JWT_SECRET: 'customer-ui-flow-jwt-secret-key-at-least-32-bytes',
      BUSINESSFORGE_ROOT: bfWorkspaceRoot,
      ConnectionStrings__Metadata: metadataConn,
      Generation__EnableStarterExecutor: 'true',
      Generation__RequireDatabaseRevision: 'true',
      Generation__TrustedRepositoryRoot: REPO_ROOT,
      BootstrapAdmin__Username: 'p0admin',
      BootstrapAdmin__Password: 'P0AdminPass123!',
      BootstrapAdmin__WorkspaceId: workspaceId,
      BootstrapAdmin__WorkspaceName: 'Customer UI Acceptance',
    };
    execFileSync('dotnet', [controlApiDll, '--migrate-metadata'], { env: controlApiEnv, stdio: 'inherit' });

    console.log('[3/9] Starting Control API and Studio...');
    const controlApiPort = await freePort();
    const controlApiUrl = `http://127.0.0.1:${controlApiPort}`;
    controlApiProc = spawn('dotnet', [controlApiDll, '--urls', controlApiUrl], { env: controlApiEnv });
    controlApiProc.stdout.pipe(controlApiLog);
    controlApiProc.stderr.pipe(controlApiLog);
    await waitForHttp(`${controlApiUrl}/health`);

    const { createServer } = await import(pathToFileURL(path.join(STUDIO_MODULES, 'vite/dist/node/index.js')));
    const chromium = studioChromium();
    const studioPort = await freePort();
    process.env.BF_STUDIO_API_PORT = String(controlApiPort);
    studioVite = await createServer({
      root: STUDIO_ROOT,
      configFile: path.join(STUDIO_ROOT, 'vite.config.ts'),
      cacheDir: path.join(tempRoot, 'studio-vite-cache'),
      logLevel: 'error',
      server: { host: '127.0.0.1', port: studioPort, strictPort: true },
    });
    await studioVite.listen();
    const studioUrl = studioVite.resolvedUrls.local[0];

    console.log('[4/9] Launching Chromium and signing in as Editor...');
    browser = await chromium.launch({ headless: true });
    const context = await browser.newContext({ viewport: { width: 1440, height: 900 }, acceptDownloads: true });
    const page = await context.newPage();
    page.setDefaultTimeout(20000);

    await page.goto(studioUrl);
    await page.getByLabel('Tên đăng nhập').fill('p0admin');
    await page.getByLabel('Mật khẩu').fill('P0AdminPass123!');
    await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
    await page.getByRole('button', { name: 'Đăng xuất', exact: true }).waitFor();

    await page.screenshot({ path: path.join(SCREENSHOTS_DIR, '01-studio-overview-1440.png'), fullPage: true, animations: 'disabled' });
    await page.setViewportSize({ width: 390, height: 844 });
    await page.screenshot({ path: path.join(SCREENSHOTS_DIR, '01-studio-overview-390.png'), fullPage: true, animations: 'disabled' });
    await page.setViewportSize({ width: 1440, height: 900 });

    console.log('[5/9] Creating Customer project via OnboardingWizard (0 manual JSON)...');
    await page.getByRole('button', { name: 'Tạo project', exact: true }).first().click();
    const dialog = page.locator('dialog[open]');
    await dialog.waitFor();

    await dialog.locator('#wiz-slug').fill('customerapp');
    await dialog.locator('#wiz-name').fill('Customer Management');
    await dialog.getByRole('button', { name: 'Tiếp tục', exact: true }).click();

    await dialog.locator('#wiz-entity').fill('Customer');
    await dialog.getByRole('button', { name: 'Tiếp tục', exact: true }).click();

    await dialog.getByLabel(/Bật Create Command/i).check();
    await dialog.getByRole('button', { name: 'Tiếp tục', exact: true }).click();

    await dialog.getByRole('button', { name: 'Tiếp tục', exact: true }).click();

    const createProjectPromise = page.waitForResponse((r) => r.request().method() === 'POST' && r.url().endsWith('/api/projects'));
    const initRevPromise = page.waitForResponse((r) => r.request().method() === 'POST' && r.url().endsWith('/api/projects/customerapp/revisions'));
    await dialog.getByRole('button', { name: 'Khởi tạo Project', exact: true }).click();
    assert.equal((await createProjectPromise).status(), 201);
    assert.equal((await initRevPromise).status(), 201);
    await dialog.waitFor({ state: 'detached' });

    await page.getByRole('heading', { name: /Customer Management/i }).waitFor();

    console.log('[6/9] Authoring Email (required+unique) and CreatedAt (datetime+required) in Entity Designer...');
    const addFieldForm = page.locator('form', { has: page.getByRole('button', { name: 'Add field', exact: true }) });
    await addFieldForm.getByLabel('Field', { exact: true }).fill('Email');
    await addFieldForm.getByLabel('Type').selectOption('string');
    await addFieldForm.getByLabel('Required').check();
    await addFieldForm.getByLabel('Unique').check();
    await addFieldForm.getByRole('button', { name: 'Add field', exact: true }).click();
    await page.locator('[aria-label="Customer.Email"]').waitFor();

    await addFieldForm.getByLabel('Field', { exact: true }).fill('CreatedAt');
    await addFieldForm.getByLabel('Type').selectOption('datetime');
    await addFieldForm.getByLabel('Required').check();
    await addFieldForm.getByLabel('Unique').uncheck();
    await addFieldForm.getByRole('button', { name: 'Add field', exact: true }).click();
    await page.locator('[aria-label="Customer.CreatedAt"]').waitFor();

    await page.screenshot({ path: path.join(SCREENSHOTS_DIR, '02-entity-designer-1440.png'), fullPage: true, animations: 'disabled' });

    console.log('[7/9] Syncing CreateCustomer POST inputs & saving immutable revision...');
    await page.getByRole('tab', { name: /Features & Rules/i }).click();
    await page.getByRole('button', { name: 'Đồng bộ input POST theo Entity', exact: true }).click();

    const saveRevPromise = page.waitForResponse((r) => r.request().method() === 'POST' && r.url().endsWith('/api/projects/customerapp/revisions'));
    await page.getByRole('button', { name: 'Save revision', exact: true }).click();
    const saveRevRes = await saveRevPromise;
    assert.equal(saveRevRes.status(), 201);
    const savedRevJson = await saveRevRes.json();

    console.log('[8/9] Generating and downloading standalone ZIP in Generation Explorer...');
    let lastLoggedStatus = '';
    page.on('response', async (r) => {
      if (r.url().includes('/api/generation-jobs/') && r.request().method() === 'GET' && r.status() === 200) {
        try {
          const j = await r.json();
          if (j.status !== lastLoggedStatus) {
            lastLoggedStatus = j.status;
            console.log('GENERATION JOB STATUS:', JSON.stringify({ id: j.id, status: j.status, failureCode: j.failureCode, artifactRefs: j.artifactRefs?.map((a) => ({ kind: a.kind, path: a.relativePath })) }));
          }
        } catch {}
      }
    });
    await page.getByRole('tab', { name: /Sinh & tải/i }).click();
    const enqueuePromise = page.waitForResponse((r) => r.request().method() === 'POST' && r.url().includes('/generation-jobs'));
    await page.getByRole('button', { name: 'Generate application', exact: true }).click();
    const enqueueRes = await enqueuePromise;
    assert.equal(enqueueRes.status(), 202);
    const enqueueJson = await enqueueRes.json();
    const jobId = enqueueJson.id ?? enqueueJson.jobId;
    assert.ok(jobId, 'Expected generation jobId');

    const primaryZipBtn = page.getByRole('button', { name: 'Tải mã nguồn ứng dụng (.ZIP)', exact: true });
    await primaryZipBtn.waitFor({ timeout: 180000 });
    await page.screenshot({ path: path.join(SCREENSHOTS_DIR, '03-generation-explorer-1440.png'), fullPage: true, animations: 'disabled' });

    const downloadPromise = page.waitForEvent('download');
    await primaryZipBtn.click();
    const download = await downloadPromise;
    const downloadedZip = path.join(tempRoot, download.suggestedFilename() || 'starter-source.zip');
    await download.saveAs(downloadedZip);
    const zipBytes = await fsp.readFile(downloadedZip);
    const zipSha256 = sha256Hex(zipBytes);

    await page.setViewportSize({ width: 390, height: 844 });
    await page.screenshot({ path: path.join(SCREENSHOTS_DIR, '03-generation-explorer-390.png'), fullPage: true, animations: 'disabled' });
    await context.close();

    // Stop Studio & ControlApi before clean-room build to keep RAM bounded on 16GB M3
    await studioVite.close();
    studioVite = null;
    await stopChild(controlApiProc);
    controlApiProc = null;

    console.log('[9/9] Running cleanroom-accept.sh + standalone PostgreSQL/API/React CRUD & RBAC verification...');
    execFileSync('bash', [
      path.join(REPO_ROOT, 'scripts/quality/cleanroom-accept.sh'),
      downloadedZip,
      zipSha256,
      String(zipBytes.length),
      path.join(EVIDENCE_DIR, 'cleanroom-receipt.json'),
    ], { stdio: 'inherit' });

    execFileSync('unzip', ['-q', '-o', downloadedZip, '-d', standaloneExtractDir], { stdio: 'inherit' });
    const appBackendDir = standaloneExtractDir;
    const appFrontendDir = path.join(standaloneExtractDir, 'frontend');
    execFileSync('dotnet', ['build', 'App.slnx', '--configuration', 'Release', '-m:1', '-nodeReuse:false'], { cwd: appBackendDir, stdio: 'inherit' });
    execFileSync('pnpm', ['install', '--offline', '--frozen-lockfile', '--ignore-scripts'], { cwd: appFrontendDir, stdio: 'inherit' });

    const appDll = path.join(appBackendDir, 'src/App.Web/bin/Release/net10.0/App.Web.dll');
    const oidc = await startOidcAuthority(certsDir);
    oidcServer = oidc.server;
    const appPort = await freePort();
    const appUrl = `http://127.0.0.1:${appPort}`;

    const appEnv = {
      ...process.env,
      ASPNETCORE_ENVIRONMENT: 'Development',
      ConnectionStrings__Application: appConn,
      Auth__Authority: oidc.oidcIssuer,
      Auth__Audience: 'businessforge-customer-ui',
      Auth__WorkspaceId: workspaceId,
    };
    execFileSync('dotnet', [appDll, '--migrate'], { cwd: appBackendDir, env: appEnv, stdio: 'inherit' });

    standaloneApiProc = spawn('dotnet', [appDll, '--urls', appUrl], { cwd: appBackendDir, env: appEnv });
    standaloneApiProc.stdout.pipe(standaloneApiLog);
    standaloneApiProc.stderr.pipe(standaloneApiLog);
    await waitForHttp(`${appUrl}/health`);

    const standaloneVitePort = await freePort();
    standaloneVite = await createServer({
      root: appFrontendDir,
      configFile: false,
      cacheDir: path.join(tempRoot, 'standalone-vite-cache'),
      logLevel: 'error',
      server: {
        host: '127.0.0.1',
        port: standaloneVitePort,
        strictPort: true,
        proxy: { '/api': appUrl, '/health': appUrl },
      },
    });
    await standaloneVite.listen();
    const standaloneUrl = `http://127.0.0.1:${standaloneVitePort}/#/resources/CUSTOMER.CUSTOMERS.LIST`;

    const editorToken = signJwtRs256(oidc.privateKey, 'p0-kid-1', {
      iss: oidc.oidcIssuer, aud: 'businessforge-customer-ui', sub: crypto.randomUUID(),
      workspace_id: workspaceId, role: 'Editor',
      iat: Math.floor(Date.now() / 1000), exp: Math.floor(Date.now() / 1000) + 3600,
    });
    const viewerToken = signJwtRs256(oidc.privateKey, 'p0-kid-1', {
      iss: oidc.oidcIssuer, aud: 'businessforge-customer-ui', sub: crypto.randomUUID(),
      workspace_id: workspaceId, role: 'Viewer',
      iat: Math.floor(Date.now() / 1000), exp: Math.floor(Date.now() / 1000) + 3600,
    });

    // Editor browser CRUD + reload persistence + duplicate Email rejection
    const edCtx = await browser.newContext({ viewport: { width: 1440, height: 900 } });
    const edPage = await edCtx.newPage();
    edPage.setDefaultTimeout(15000);
    await edPage.goto(standaloneUrl);
    await edPage.getByLabel('Access token from configured identity provider').fill(editorToken);
    await edPage.getByRole('button', { name: 'Connect', exact: true }).click();
    await edPage.getByRole('link', { name: 'New record', exact: true }).click();

    await edPage.getByLabel('Name', { exact: true }).fill('Alice Nguyen');
    await edPage.getByLabel('Email', { exact: true }).fill('alice@example.com');
    const createdAtInput = edPage.getByLabel('CreatedAt', { exact: true });
    if (await createdAtInput.count()) await createdAtInput.fill('2026-12-18T10:00:00Z');
    const createCustomerRes = edPage.waitForResponse((r) => r.request().method() === 'POST' && r.url().includes('/api/customers'));
    await edPage.getByRole('button', { name: 'Create', exact: true }).click();
    assert.equal((await createCustomerRes).status(), 201);
    await edPage.getByText('alice@example.com').waitFor();
    await edPage.reload();
    await edPage.getByLabel('Access token from configured identity provider').fill(editorToken);
    await edPage.getByRole('button', { name: 'Connect', exact: true }).click();
    await edPage.getByText('alice@example.com').waitFor();
    await edPage.screenshot({ path: path.join(SCREENSHOTS_DIR, '04-standalone-editor-1440.png'), fullPage: true, animations: 'disabled' });

    // Duplicate Email rejected without DB row increase
    const dupRes = await fetch(`${appUrl}/api/customers`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${editorToken}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({ name: 'Alice Clone', email: 'alice@example.com', createdAt: '2026-12-18T10:05:00Z' }),
    });
    assert.ok(dupRes.status === 409 || dupRes.status === 400, `Expected 409/400 for duplicate email, got ${dupRes.status}`);
    const listRes = await fetch(`${appUrl}/api/customers`, { headers: { Authorization: `Bearer ${editorToken}` } });
    assert.equal(listRes.status, 200);
    const listBody = await listRes.json();
    const rows = Array.isArray(listBody) ? listBody : (listBody.items ?? []);
    assert.equal(rows.length, 1, 'Duplicate email must not insert a second DB row');
    await edCtx.close();

    // Viewer read-only: Create hidden & POST returns 403
    const vwCtx = await browser.newContext({ viewport: { width: 1440, height: 900 } });
    const vwPage = await vwCtx.newPage();
    vwPage.setDefaultTimeout(15000);
    await vwPage.goto(standaloneUrl);
    await vwPage.getByLabel('Access token from configured identity provider').fill(viewerToken);
    await vwPage.getByRole('button', { name: 'Connect', exact: true }).click();
    await vwPage.getByText('alice@example.com').waitFor();
    assert.equal(await vwPage.getByRole('link', { name: 'New record', exact: true }).count(), 0);
    const viewerPost = await fetch(`${appUrl}/api/customers`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${viewerToken}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({ name: 'Bob', email: 'bob@example.com', createdAt: '2026-12-18T10:10:00Z' }),
    });
    assert.equal(viewerPost.status, 403);
    await vwCtx.close();

    const summary = {
      runId, gitCommit: gitSha, workspaceId,
      revisionId: savedRevJson.id ?? savedRevJson.revisionId,
      manifestDigest: savedRevJson.digest,
      jobId, zipSha256, standaloneUrl,
      completedAtUtc: new Date().toISOString(),
    };
    writeJson(path.join(EVIDENCE_DIR, 'customer-ui-flow-receipt.json'), summary);
    console.log('PASS: BF-STUDIO-PRODUCT-FLOW-01 Customer UI -> ZIP -> Clean-room -> Standalone App E2E verified.', summary);
  } finally {
    await browser?.close().catch(() => {});
    if (standaloneVite) await standaloneVite.close().catch(() => {});
    if (studioVite) await studioVite.close().catch(() => {});
    await stopChild(standaloneApiProc);
    await stopChild(controlApiProc);
    if (oidcServer) await new Promise((r) => oidcServer.close(r));
    controlApiLog.end();
    standaloneApiLog.end();
    try { execFileSync('docker', ['rm', '-f', pgContainer], { stdio: 'ignore' }); } catch {}
    await fsp.rm(tempRoot, { recursive: true, force: true }).catch(() => {});
  }
})().catch((err) => {
  console.error(err);
  process.exitCode = 1;
});
