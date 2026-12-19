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
  signJwtRs256, writeJson, stopChild,
} = require('./p0-e2e-helpers.cjs');
const { buildRetailManifest, SEED_RETAIL_PRODUCTS } = require('./retail-storefront-fixture.cjs');

const REPO_ROOT = path.resolve(__dirname, '..', '..');
const EVIDENCE_DIR = path.join(REPO_ROOT, '.businessforge/pipeline-runs/BF-STUDIO-PRODUCT-FLOW-01/evidence');
const SCREENSHOTS_DIR = path.join(EVIDENCE_DIR, 'screenshots');
const LOGS_DIR = path.join(EVIDENCE_DIR, 'logs');
const STUDIO_ROOT = path.join(REPO_ROOT, 'src/BusinessForge.Studio');
const STUDIO_MODULES = path.join(STUDIO_ROOT, 'node_modules');

(async () => {
  await fsp.mkdir(SCREENSHOTS_DIR, { recursive: true });
  await fsp.mkdir(LOGS_DIR, { recursive: true });

  const runId = `retail-storefront-${Date.now()}`;
  const pgContainer = `bf-retail-pg-${Date.now()}`;
  const tempRoot = await fsp.realpath(await fsp.mkdtemp(path.join(os.tmpdir(), 'bf-retail-e2e-')));
  const bfWorkspaceRoot = path.join(tempRoot, 'bf-workspace');
  const standaloneExtractDir = path.join(tempRoot, 'standalone-app');
  const certsDir = path.join(tempRoot, 'certs');
  await fsp.mkdir(bfWorkspaceRoot, { recursive: true });
  await fsp.mkdir(certsDir, { recursive: true });

  const workspaceId = crypto.randomUUID();
  const gitSha = execFileSync('git', ['rev-parse', 'HEAD'], { cwd: REPO_ROOT, encoding: 'utf8' }).trim();
  const controlApiLog = fs.createWriteStream(path.join(LOGS_DIR, 'retail-control-api.log'));
  const standaloneApiLog = fs.createWriteStream(path.join(LOGS_DIR, 'retail-standalone-api.log'));

  let controlApiProc, studioVite, browser, oidcServer, standaloneApiProc, standaloneVite;

  try {
    console.log('[1/8] Starting PostgreSQL 17...');
    execFileSync('docker', [
      'run', '-d', '--name', pgContainer, '-e', 'POSTGRES_PASSWORD=postgres',
      '-e', 'POSTGRES_DB=bf_metadata', '-p', '127.0.0.1:0:5432', 'postgres:17-alpine',
    ], { stdio: 'inherit' });
    await waitForPostgres(pgContainer, 'bf_metadata');
    execFileSync('docker', ['exec', pgContainer, 'psql', '-U', 'postgres', '-d', 'bf_metadata', '-c', 'CREATE DATABASE bf_retail_app;'], { stdio: 'inherit' });
    const pgPort = Number(execFileSync('docker', ['port', pgContainer, '5432/tcp'], { encoding: 'utf8' }).trim().split(':').pop());
    const metadataConn = `Host=127.0.0.1;Port=${pgPort};Database=bf_metadata;Username=postgres;Password=postgres`;
    const appConn = `Host=127.0.0.1;Port=${pgPort};Database=bf_retail_app;Username=postgres;Password=postgres`;

    const controlApiDll = path.join(REPO_ROOT, 'src/BusinessForge.ControlApi/bin/Release/net10.0/BusinessForge.ControlApi.dll');
    const controlApiEnv = {
      ...process.env,
      ASPNETCORE_ENVIRONMENT: 'Development',
      JWT_SECRET: 'retail-storefront-jwt-secret-key-at-least-32-bytes',
      BUSINESSFORGE_ROOT: bfWorkspaceRoot,
      ConnectionStrings__Metadata: metadataConn,
      Generation__EnableStarterExecutor: 'true',
      Generation__RequireDatabaseRevision: 'true',
      Generation__TrustedRepositoryRoot: REPO_ROOT,
      BootstrapAdmin__Username: 'p0admin',
      BootstrapAdmin__Password: 'P0AdminPass123!',
      BootstrapAdmin__WorkspaceId: workspaceId,
      BootstrapAdmin__WorkspaceName: 'Retail Storefront Acceptance',
    };
    execFileSync('dotnet', [controlApiDll, '--migrate-metadata'], { env: controlApiEnv, stdio: 'inherit' });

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

    console.log('[2/8] Signing in to Studio and creating retailstore revision...');
    const loginRes = await fetch(`${controlApiUrl}/api/auth/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ username: 'p0admin', password: 'P0AdminPass123!' }),
    });
    assert.equal(loginRes.status, 200);
    const { token: studioToken } = await loginRes.json();

    const createProjRes = await fetch(`${controlApiUrl}/api/projects`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${studioToken}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({ slug: 'retailstore', name: 'CellphoneS Style Storefront', description: 'Generated Storefront' }),
    });
    assert.equal(createProjRes.status, 201);

    const snapshot = JSON.stringify(buildRetailManifest());
    const digest = sha256Hex(Buffer.from(snapshot, 'utf8'));
    const revRes = await fetch(`${controlApiUrl}/api/projects/retailstore/revisions`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${studioToken}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({ canonicalSnapshot: snapshot, digest }),
    });
    if (revRes.status !== 201) {
      throw new Error(`Revision failed (${revRes.status}): ${await revRes.text()}`);
    }
    const savedRev = await revRes.json();

    console.log('[3/8] Generating ZIP via Studio UI & capturing Studio Overview screenshot...');
    browser = await chromium.launch({ headless: true });
    const ctx = await browser.newContext({ viewport: { width: 1440, height: 900 }, acceptDownloads: true });
    const page = await ctx.newPage();
    page.setDefaultTimeout(20000);
    await page.goto(studioUrl);
    await page.getByLabel('Tên đăng nhập').fill('p0admin');
    await page.getByLabel('Mật khẩu').fill('P0AdminPass123!');
    await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
    await page.getByRole('button', { name: 'Đăng xuất', exact: true }).waitFor();
    await page.screenshot({ path: path.join(SCREENSHOTS_DIR, '00-studio-overview-support-style-1440.png'), fullPage: true, animations: 'disabled' });

    await page.locator('[data-tour="nav-projects"]').click();
    await page.getByRole('button', { name: 'Open Studio', exact: true }).first().click();
    await page.getByRole('tab', { name: /Sinh & tải/i }).click();
    let lastStatus = '';
    page.on('response', async (r) => {
      if (r.url().includes('/api/generation-jobs/') && r.request().method() === 'GET' && r.status() === 200) {
        try {
          const j = await r.json();
          if (j.status !== lastStatus) {
            lastStatus = j.status;
            console.log('RETAIL JOB STATUS:', JSON.stringify({ id: j.id, status: j.status, failureCode: j.failureCode, artifactCount: j.artifactRefs?.length ?? 0 }));
          }
        } catch {}
      }
    });
    const enqueuePromise = page.waitForResponse((r) => r.request().method() === 'POST' && r.url().includes('/generation-jobs'));
    await page.getByRole('button', { name: 'Generate application', exact: true }).click();
    const enqueueJson = await (await enqueuePromise).json();
    const jobId = enqueueJson.id ?? enqueueJson.jobId;
    const primaryZipBtn = page.getByRole('button', { name: 'Tải mã nguồn ứng dụng (.ZIP)', exact: true });
    await primaryZipBtn.waitFor({ timeout: 60000 });
    const dlPromise = page.waitForEvent('download');
    await primaryZipBtn.click();
    const download = await dlPromise;
    const downloadedZip = path.join(tempRoot, download.suggestedFilename() || 'retailstore.zip');
    await download.saveAs(downloadedZip);
    const zipBytes = await fsp.readFile(downloadedZip);
    const zipSha256 = sha256Hex(zipBytes);
    await ctx.close();

    await studioVite.close();
    studioVite = null;
    await stopChild(controlApiProc);
    controlApiProc = null;

    console.log('[4/8] Running cleanroom-accept.sh...');
    execFileSync('bash', [
      path.join(REPO_ROOT, 'scripts/quality/cleanroom-accept.sh'),
      downloadedZip,
      zipSha256,
      String(zipBytes.length),
      path.join(EVIDENCE_DIR, 'retail-cleanroom-receipt.json'),
    ], { stdio: 'inherit' });

    console.log('[5/8] Building standalone App.Web + frontend & migrating PostgreSQL...');
    execFileSync('unzip', ['-q', '-o', downloadedZip, '-d', standaloneExtractDir], { stdio: 'inherit' });
    const appFrontendDir = path.join(standaloneExtractDir, 'frontend');
    execFileSync('dotnet', ['build', 'App.slnx', '--configuration', 'Release', '-m:1', '-nodeReuse:false'], { cwd: standaloneExtractDir, stdio: 'inherit' });
    execFileSync('pnpm', ['install', '--offline', '--frozen-lockfile', '--ignore-scripts'], { cwd: appFrontendDir, stdio: 'inherit' });

    const appDll = path.join(standaloneExtractDir, 'src/App.Web/bin/Release/net10.0/App.Web.dll');
    const { publicKey, privateKey } = crypto.generateKeyPairSync('rsa', { modulusLength: 2048 });
    const publicKeyPath = path.join(certsDir, 'oidc-public.pem');
    fs.writeFileSync(publicKeyPath, publicKey.export({ type: 'spki', format: 'pem' }));
    const oidcIssuer = 'https://issuer.retail-storefront.local';
    const appPort = await freePort();
    const appUrl = `http://127.0.0.1:${appPort}`;
    const appEnv = {
      ...process.env,
      ASPNETCORE_ENVIRONMENT: 'Development',
      ConnectionStrings__Application: appConn,
      Auth__Authority: oidcIssuer,
      Auth__Audience: 'businessforge-retail-ui',
      Auth__WorkspaceId: workspaceId,
      Auth__SigningKeyPemPath: publicKeyPath,
    };
    execFileSync('dotnet', [appDll, '--migrate'], { cwd: standaloneExtractDir, env: appEnv, stdio: 'inherit' });

    standaloneApiProc = spawn('dotnet', [appDll, '--urls', appUrl], { cwd: standaloneExtractDir, env: appEnv });
    standaloneApiProc.stdout.pipe(standaloneApiLog);
    standaloneApiProc.stderr.pipe(standaloneApiLog);
    await waitForHttp(`${appUrl}/health`);

    const standaloneVitePort = await freePort();
    standaloneVite = await createServer({
      root: appFrontendDir,
      configFile: false,
      cacheDir: path.join(tempRoot, 'standalone-vite-cache'),
      logLevel: 'error',
      server: { host: '127.0.0.1', port: standaloneVitePort, strictPort: true, proxy: { '/api': appUrl, '/health': appUrl } },
    });
    await standaloneVite.listen();
    const standaloneUrl = `http://127.0.0.1:${standaloneVitePort}/#/resources/RETAIL.PRODUCTS.LIST`;

    const editorToken = signJwtRs256(privateKey, 'p0-kid-1', {
      iss: oidcIssuer, aud: 'businessforge-retail-ui', sub: crypto.randomUUID(),
      workspace_id: workspaceId, role: 'Editor',
      iat: Math.floor(Date.now() / 1000), exp: Math.floor(Date.now() / 1000) + 3600,
    });
    const viewerToken = signJwtRs256(privateKey, 'p0-kid-1', {
      iss: oidcIssuer, aud: 'businessforge-retail-ui', sub: crypto.randomUUID(),
      workspace_id: workspaceId, role: 'Viewer',
      iat: Math.floor(Date.now() / 1000), exp: Math.floor(Date.now() / 1000) + 3600,
    });

    console.log('[6/8] Seeding real products into PostgreSQL via Editor API...');
    const seedProducts = SEED_RETAIL_PRODUCTS;
    for (const p of seedProducts) {
      const r = await fetch(`${appUrl}/api/products`, {
        method: 'POST',
        headers: { Authorization: `Bearer ${editorToken}`, 'Content-Type': 'application/json' },
        body: JSON.stringify(p),
      });
      assert.equal(r.status, 201, `Expected 201 seeding ${p.name}`);
    }

    console.log('[7/8] Verifying Storefront UI, filter, cart & PostgreSQL order checkout in Chromium...');
    const edCtx = await browser.newContext({ viewport: { width: 1440, height: 900 } });
    const edPage = await edCtx.newPage();
    edPage.on('pageerror', (e) => console.error('ED PAGEERROR:', e));
    edPage.on('console', (m) => { if (m.type() === 'error') console.error('ED CONSOLE ERROR:', m.text()); });
    edPage.on('response', (r) => { if (r.url().includes('/api/')) console.log('ED API:', r.status(), r.url()); });
    edPage.setDefaultTimeout(15000);
    await edPage.goto(standaloneUrl);
    await edPage.waitForLoadState('networkidle');
    const tokenInput = edPage.getByLabel('Access token from configured identity provider');
    await tokenInput.fill(editorToken);
    await edPage.getByRole('button', { name: 'Connect', exact: true }).click();
    try {
      await edPage.getByText('iPhone 16 Pro Max 256GB VN/A').waitFor();
    } catch (e) {
      console.error('ED BODY TEXT:\n' + await edPage.locator('body').innerText());
      throw e;
    }
    await edPage.getByText('CellphoneS Style Store').first().waitFor();
    await edPage.screenshot({ path: path.join(SCREENSHOTS_DIR, '05-retail-storefront-1440.png'), fullPage: true, animations: 'disabled' });

    // Category filter & search
    await edPage.getByRole('button', { name: 'Laptop', exact: true }).click();
    await edPage.getByText('MacBook Air M4 13 inch 16GB/256GB').waitFor();
    assert.equal(await edPage.getByText('iPhone 16 Pro Max 256GB VN/A').count(), 0);
    await edPage.getByRole('button', { name: /^Tất cả \(/ }).click();
    await edPage.getByText('iPhone 16 Pro Max 256GB VN/A').waitFor();

    // Add to cart & submit real PostgreSQL Order
    await edPage.getByRole('button', { name: 'Thêm giỏ', exact: true }).first().click();
    await edPage.getByPlaceholder('Họ tên người nhận').fill('Minh Hiếu');
    await edPage.getByPlaceholder('Số điện thoại').fill('0901234567');
    const orderPostPromise = edPage.waitForResponse((r) => r.request().method() === 'POST' && r.url().includes('/api/orders'));
    await edPage.getByRole('button', { name: 'Đặt hàng ngay', exact: true }).click();
    assert.equal((await orderPostPromise).status(), 201);
    await edPage.getByText(/Đặt hàng thành công/).waitFor();
    await edPage.screenshot({ path: path.join(SCREENSHOTS_DIR, '06-retail-cart-1440.png'), fullPage: true, animations: 'disabled' });

    // Mobile responsive 390x844
    const closeCartBtn = edPage.getByRole('button', { name: 'Đóng', exact: true });
    if (await closeCartBtn.count()) await closeCartBtn.click();
    await edPage.getByText('iPhone 16 Pro Max 256GB VN/A').waitFor();
    await edPage.setViewportSize({ width: 390, height: 844 });
    await edPage.screenshot({ path: path.join(SCREENSHOTS_DIR, '05-retail-storefront-390.png'), fullPage: true, animations: 'disabled' });
    await edCtx.close();

    // Verify order persisted in PostgreSQL
    const ordersRes = await fetch(`${appUrl}/api/orders`, { headers: { Authorization: `Bearer ${editorToken}` } });
    assert.equal(ordersRes.status, 200);
    const ordersBody = await ordersRes.json();
    const orderItems = Array.isArray(ordersBody) ? ordersBody : (ordersBody.items ?? []);
    assert.equal(orderItems.length, 1);

    console.log('[8/8] Verifying Viewer read-only RBAC...');
    const vwCtx = await browser.newContext({ viewport: { width: 1440, height: 900 } });
    const vwPage = await vwCtx.newPage();
    await vwPage.goto(standaloneUrl);
    await vwPage.waitForLoadState('networkidle');
    await vwPage.getByLabel('Access token from configured identity provider').fill(viewerToken);
    await vwPage.getByRole('button', { name: 'Connect', exact: true }).click();
    await vwPage.getByText('iPhone 16 Pro Max 256GB VN/A').waitFor();
    assert.equal(await vwPage.getByRole('button', { name: '+ Thêm mới', exact: true }).count(), 0);
    const viewerPost = await fetch(`${appUrl}/api/products`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${viewerToken}`, 'Content-Type': 'application/json' },
      body: JSON.stringify(seedProducts[0]),
    });
    assert.equal(viewerPost.status, 403);
    await vwCtx.close();

    const receipt = {
      runId, gitCommit: gitSha, workspaceId,
      revisionId: savedRev.id ?? savedRev.revisionId,
      manifestDigest: savedRev.digest,
      jobId, zipSha256, standaloneUrl,
      seededProducts: seedProducts.length,
      persistedOrders: orderItems.length,
      completedAtUtc: new Date().toISOString(),
    };
    writeJson(path.join(EVIDENCE_DIR, 'retail-storefront-receipt.json'), receipt);
    console.log('PASS: Generic Storefront (CellphoneS-style retail) E2E verified!', receipt);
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
