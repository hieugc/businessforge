const assert = require('node:assert/strict');
const { execFileSync, spawn } = require('node:child_process');
const crypto = require('node:crypto');
const fs = require('node:fs');
const fsp = require('node:fs/promises');
const os = require('node:os');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const {
  freePort, waitForHttp, waitForPostgres, sha256Hex,
  signJwtRs256, writeJson, stopChild, startOidcAuthority, buildCustomerManifest,
} = require('./p0-e2e-helpers.cjs');

const REPO_ROOT = path.resolve(__dirname, '..', '..');
const EVIDENCE_DIR = process.env.BF_SMOKE_EVIDENCE_DIR
  ? path.resolve(process.env.BF_SMOKE_EVIDENCE_DIR)
  : path.join(REPO_ROOT, 'docs/specs/BF-APPLICATION-FACTORY-01/evidence/p0-end-to-end');
const SCREENSHOTS_DIR = path.join(EVIDENCE_DIR, 'screenshots');
const LOGS_DIR = path.join(EVIDENCE_DIR, 'logs');
const STUDIO_ROOT = path.join(REPO_ROOT, 'src/BusinessForge.Studio');
const STUDIO_MODULES = path.join(STUDIO_ROOT, 'node_modules');
const CHROME_PATH = process.env.BF_CHROME_PATH || path.join(
  os.homedir(),
  'Library/Caches/ms-playwright/chromium-1255/chrome-mac-arm64/Google Chrome for Testing.app/Contents/MacOS/Google Chrome for Testing',
);
const PLAYWRIGHT_PKG = process.env.BF_SMOKE_PLAYWRIGHT_MODULE || '/tmp/pw-runner/node_modules/playwright-core';

(async () => {
  await fsp.mkdir(SCREENSHOTS_DIR, { recursive: true });
  await fsp.mkdir(LOGS_DIR, { recursive: true });

  const runId = `p0-e2e-${Date.now()}`;
  const pgContainer = `bf-p0-pg-${Date.now()}`;
  const tempRoot = await fsp.realpath(await fsp.mkdtemp(path.join(os.tmpdir(), 'bf-p0-e2e-')));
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
    console.log('[1/10] Starting disposable PostgreSQL 17 container...');
    execFileSync('docker', [
      'run', '-d', '--name', pgContainer, '-e', 'POSTGRES_PASSWORD=postgres',
      '-e', 'POSTGRES_DB=bf_metadata', '-p', '127.0.0.1:0:5432', 'postgres:17-alpine',
    ], { stdio: 'inherit' });
    await waitForPostgres(pgContainer, 'bf_metadata');
    execFileSync('docker', ['exec', pgContainer, 'psql', '-U', 'postgres', '-d', 'bf_metadata', '-c', 'CREATE DATABASE bf_customer_app;'], { stdio: 'inherit' });
    const pgPort = Number(execFileSync('docker', ['port', pgContainer, '5432/tcp'], { encoding: 'utf8' }).trim().split(':').pop());
    const metadataConn = `Host=127.0.0.1;Port=${pgPort};Database=bf_metadata;Username=postgres;Password=postgres`;
    const appConn = `Host=127.0.0.1;Port=${pgPort};Database=bf_customer_app;Username=postgres;Password=postgres`;

    writeJson(path.join(EVIDENCE_DIR, 'baseline.json'), {
      runId, gitCommit: gitSha, postgresContainer: pgContainer, postgresImage: 'postgres:17-alpine',
      postgresPort: pgPort, metadataDatabase: 'bf_metadata', applicationDatabase: 'bf_customer_app',
      workspaceId, startedAtUtc: new Date().toISOString(),
    });

    console.log('[2/10] Migrating Control API MetadataDbContext...');
    const controlApiDll = path.join(REPO_ROOT, 'src/BusinessForge.ControlApi/bin/Release/net10.0/BusinessForge.ControlApi.dll');
    const controlApiEnv = {
      ...process.env,
      ASPNETCORE_ENVIRONMENT: 'Development',
      JWT_SECRET: 'p0-acceptance-jwt-secret-key-at-least-32-bytes-long',
      BUSINESSFORGE_ROOT: bfWorkspaceRoot,
      ConnectionStrings__Metadata: metadataConn,
      Generation__EnableStarterExecutor: 'true',
      Generation__RequireDatabaseRevision: 'true',
      Generation__TrustedRepositoryRoot: REPO_ROOT,
      BootstrapAdmin__Username: 'p0admin',
      BootstrapAdmin__Password: 'P0AdminPass123!',
      BootstrapAdmin__WorkspaceId: workspaceId,
      BootstrapAdmin__WorkspaceName: 'P0 Customer Acceptance',
    };
    execFileSync('dotnet', [controlApiDll, '--migrate-metadata'], { env: controlApiEnv, stdio: 'inherit' });

    console.log('[3/10] Starting Control API and Studio...');
    const controlApiPort = await freePort();
    const controlApiUrl = `http://127.0.0.1:${controlApiPort}`;
    controlApiProc = spawn('dotnet', [controlApiDll, '--urls', controlApiUrl], { env: controlApiEnv });
    controlApiProc.stdout.pipe(controlApiLog);
    controlApiProc.stderr.pipe(controlApiLog);
    await waitForHttp(`${controlApiUrl}/health`);

    const { createServer } = await import(pathToFileURL(path.join(STUDIO_MODULES, 'vite/dist/node/index.js')));
    const { chromium } = require(PLAYWRIGHT_PKG);
    const studioPort = await freePort();
    process.env.BF_STUDIO_API_PORT = String(controlApiPort);
    studioVite = await createServer({
      root: STUDIO_ROOT,
      configFile: path.join(STUDIO_ROOT, 'vite.config.ts'),
      cacheDir: path.join(tempRoot, 'studio-vite-cache'),
      logLevel: 'error',
      server: { host: '127.0.0.1', port: studioPort, strictPort: true, hmr: false, proxy: { '/api': controlApiUrl, '/health': controlApiUrl } },
    });
    await studioVite.listen();

    console.log('[4/10] Opening Studio in Chromium, creating Customer Management project, saving revision, and running Generation Worker...');
    browser = await chromium.launch({ headless: true, executablePath: CHROME_PATH });
    const studioContext = await browser.newContext({ acceptDownloads: true, viewport: { width: 1440, height: 900 } });
    studioContext.setDefaultTimeout(20000);
    const page = await studioContext.newPage();

    await page.goto(`http://127.0.0.1:${studioPort}`);
    await page.getByLabel('Tên đăng nhập').fill('p0admin');
    await page.getByLabel('Mật khẩu').fill('P0AdminPass123!');
    await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
    await page.locator('[data-tour="nav-projects"]').click();
    await page.getByRole('button', { name: 'Tạo project', exact: true }).first().click();

    const dialog = page.locator('dialog[open]');
    await dialog.waitFor();
    await dialog.locator('#wiz-slug').fill('customermgmt');
    await dialog.locator('#wiz-name').fill('Customer Management');
    await dialog.getByRole('button', { name: 'Tiếp tục', exact: true }).click();
    await dialog.locator('#wiz-entity').fill('Customer');
    await dialog.getByRole('button', { name: 'Tiếp tục', exact: true }).click();
    await dialog.getByRole('button', { name: 'Tiếp tục', exact: true }).click();
    await dialog.getByRole('button', { name: 'Tiếp tục', exact: true }).click();
    const projectCreateRes = page.waitForResponse((r) => r.request().method() === 'POST' && r.url().endsWith('/api/projects'));
    await dialog.getByRole('button', { name: 'Khởi tạo Project', exact: true }).click();
    assert.equal((await projectCreateRes).status(), 201);
    await dialog.waitFor({ state: 'detached' });

    await page.locator('article').filter({ has: page.locator('code').filter({ hasText: /^customermgmt$/ }) }).getByRole('button', { name: 'Open Studio' }).click();
    await page.getByRole('tab', { name: 'JSON source' }).click();
    await page.getByLabel('Canonical Business Definition').fill(JSON.stringify(buildCustomerManifest(), null, 2));

    const revisionSavePromise = page.waitForResponse((r) => r.request().method() === 'POST' && r.url().endsWith('/api/projects/customermgmt/revisions'));
    await page.getByRole('button', { name: 'Save revision' }).click();
    const revisionSaveRes = await revisionSavePromise;
    assert.ok(revisionSaveRes.status() === 200 || revisionSaveRes.status() === 201);
    await page.getByText(/Revision đã được lưu:/).waitFor();
    const savedRevision = await revisionSaveRes.json();
    writeJson(path.join(EVIDENCE_DIR, 'revision.json'), {
      projectId: 'customermgmt', revisionId: savedRevision.id, digestSha256: savedRevision.digest,
      parentRevisionId: savedRevision.parentRevisionId ?? null, createdAt: savedRevision.createdAt,
    });

    let createdJob = null;
    page.on('response', async (r) => {
      if (r.url().includes('/api/projects/customermgmt/generation-jobs')) {
        assert.equal(r.status(), 202);
        createdJob = await r.json();
      }
    });
    await page.getByRole('tab', { name: /Sinh & tải/ }).click();
    const genBtn = page.getByRole('button', { name: 'Generate application' });
    await genBtn.waitFor();
    await page.waitForFunction(() => {
      const btn = [...document.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Generate application');
      return btn && !btn.disabled;
    });
    await genBtn.click();
    for (let i = 0; i < 40 && !createdJob; i++) await page.waitForTimeout(500);
    assert.ok(createdJob, 'Generation job was not created');
    assert.equal(createdJob.revisionId, savedRevision.id);
    assert.equal(createdJob.manifestSha256, savedRevision.digest);

    let finalJob = createdJob;
    page.on('response', async (r) => {
      if (r.url().endsWith(`/api/generation-jobs/${createdJob.id}`) && r.status() === 200) {
        try {
          const data = await r.json();
          if (data && data.id === createdJob.id) finalJob = data;
        } catch {}
      }
    });
    const completeHeading = page.getByRole('heading', { name: /customermgmt · Completed/ });
    for (let i = 0; i < 60 && !(await completeHeading.isVisible()); i++) {
      assert.notEqual(finalJob.status, 'Failed');
      if (finalJob.status === 'Completed') break;
      const loadBtn = page.getByRole('button', { name: 'Tải job', exact: true });
      if (await loadBtn.isVisible().catch(() => false) && await loadBtn.isEnabled().catch(() => false)) {
        await loadBtn.click().catch(() => {});
      }
      await page.waitForTimeout(2000);
    }
    await completeHeading.waitFor({ timeout: 10000 });
    await page.screenshot({ path: path.join(SCREENSHOTS_DIR, '01-studio-generation-completed.png'), fullPage: true });

    writeJson(path.join(EVIDENCE_DIR, 'generation-job.json'), {
      jobId: finalJob.id, status: finalJob.status, projectId: finalJob.projectId, revisionId: finalJob.revisionId,
      manifestVersion: finalJob.manifestVersion, manifestSha256: finalJob.manifestSha256,
      architectureProfileId: finalJob.architectureProfileId, architectureProfileVersion: finalJob.architectureProfileVersion,
      architectureProfileSha256: finalJob.architectureProfileSha256, toolchainSha256: finalJob.toolchainSha256,
      attemptCount: finalJob.attemptCount, createdAt: finalJob.createdAt, claimedAt: finalJob.claimedAt, completedAt: finalJob.completedAt,
    });
    writeJson(path.join(EVIDENCE_DIR, 'worker-execution.json'), { jobId: finalJob.id, executionHistory: finalJob.executionHistory });

    const zipArtifact = finalJob.artifactRefs.find((a) => a.kind === 'starter-source' && a.relativePath.endsWith('generated-source.zip'));
    assert.ok(zipArtifact, 'generated-source.zip artifact missing');
    writeJson(path.join(EVIDENCE_DIR, 'artifact-manifest.json'), {
      jobId: finalJob.id, revisionId: finalJob.revisionId, artifactCount: finalJob.artifactRefs.length,
      starterZipArtifact: zipArtifact, artifacts: finalJob.artifactRefs,
    });

    console.log('[5/10] Downloading generated-source.zip from Studio and verifying SHA-256...');
    const downloadPromise = page.waitForEvent('download');
    await page.locator('li').filter({ hasText: 'generated-source.zip' }).getByRole('button', { name: 'Tải ứng dụng ZIP' }).click();
    const downloadedZipPath = path.join(tempRoot, 'downloaded-generated-source.zip');
    await (await downloadPromise).saveAs(downloadedZipPath);
    const zipBytes = await fsp.readFile(downloadedZipPath);
    assert.equal(sha256Hex(zipBytes), zipArtifact.sha256);
    assert.equal(zipBytes.length, zipArtifact.sizeBytes);

    console.log('[6/10] Stopping Studio and Control API to prove standalone execution...');
    await studioContext.close();
    await studioVite.close();
    studioVite = null;
    await stopChild(controlApiProc);
    controlApiProc = null;

    console.log('[7/10] Running Clean-Room Runner (scripts/quality/cleanroom-accept.sh)...');
    const archiveVerificationPath = path.join(EVIDENCE_DIR, 'archive-verification.json');
    const cleanroomOut = execFileSync('bash', [
      path.join(REPO_ROOT, 'scripts/quality/cleanroom-accept.sh'),
      downloadedZipPath, zipArtifact.sha256, String(zipArtifact.sizeBytes), archiveVerificationPath, zipArtifact.id,
    ], { cwd: REPO_ROOT, encoding: 'utf8' });
    fs.writeFileSync(path.join(LOGS_DIR, 'cleanroom-accept.log'), cleanroomOut, 'utf8');
    const archiveVerification = JSON.parse(fs.readFileSync(archiveVerificationPath, 'utf8'));
    writeJson(path.join(EVIDENCE_DIR, 'build-results.json'), {
      cleanroomStatus: archiveVerification.status, backendBuild: archiveVerification.backendBuild,
      backendTests: archiveVerification.backendTests, frontendBuild: archiveVerification.frontendBuild,
      verifiedAtUtc: archiveVerification.verifiedAtUtc,
    });

    console.log('[8/10] Extracting verified ZIP with CleanRoomArchive and migrating standalone PostgreSQL DB...');
    execFileSync('dotnet', [
      'run', '--project', path.join(REPO_ROOT, 'src/BusinessForge.Engine/BusinessForge.Engine.csproj'),
      '-c', 'Release', '--no-restore', '--',
      'cleanroom-extract', downloadedZipPath, zipArtifact.sha256, String(zipArtifact.sizeBytes), standaloneExtractDir,
    ], { cwd: REPO_ROOT, stdio: 'inherit' });

    const planArtifact = finalJob.artifactRefs.find((a) => a.kind === 'generation-plan');
    const extractedPlanBytes = fs.readFileSync(path.join(standaloneExtractDir, 'generation-plan.json'));
    assert.equal(sha256Hex(extractedPlanBytes), planArtifact.sha256);
    execFileSync('dotnet', ['restore', 'App.slnx', '--disable-parallel'], { cwd: standaloneExtractDir, stdio: 'inherit' });
    execFileSync('dotnet', ['build', 'App.slnx', '--configuration', 'Release', '--no-restore', '-nodeReuse:false'], { cwd: standaloneExtractDir, stdio: 'inherit' });
    execFileSync('pnpm', ['--dir', path.join(standaloneExtractDir, 'frontend'), 'install', '--frozen-lockfile', '--ignore-scripts'], { stdio: 'inherit' });

    const migrateOut = execFileSync('dotnet', [
      'run', '--project', path.join(standaloneExtractDir, 'src/App.Web/App.Web.csproj'), '-c', 'Release', '--no-build', '--', '--migrate',
    ], { cwd: standaloneExtractDir, env: { ...process.env, ConnectionStrings__Application: appConn }, encoding: 'utf8' });
    writeJson(path.join(EVIDENCE_DIR, 'database-migration.json'), {
      database: 'bf_customer_app', command: 'dotnet run --project src/App.Web/App.Web.csproj -c Release --no-build -- --migrate',
      output: migrateOut.trim(), migratedAtUtc: new Date().toISOString(),
    });

    console.log('[9/10] Starting local HTTPS OIDC authority, standalone .NET API, and standalone React frontend...');
    const oidc = await startOidcAuthority(certsDir);
    oidcServer = oidc.server;
    const editorJwt = signJwtRs256(oidc.privateKey, 'p0-kid-1', {
      iss: oidc.oidcIssuer, aud: 'businessforge-p0-customer', sub: crypto.randomUUID(),
      workspace_id: workspaceId, role: 'Editor',
      iat: Math.floor(Date.now() / 1000), exp: Math.floor(Date.now() / 1000) + 3600,
    });

    const standaloneApiPort = await freePort();
    const standaloneApiUrl = `http://127.0.0.1:${standaloneApiPort}`;
    standaloneApiProc = spawn('dotnet', [path.join(standaloneExtractDir, 'src/App.Web/bin/Release/net10.0/App.Web.dll'), '--urls', standaloneApiUrl], {
      cwd: standaloneExtractDir,
      env: {
        ...process.env, ASPNETCORE_ENVIRONMENT: 'Development', ConnectionStrings__Application: appConn,
        Auth__Authority: oidc.oidcIssuer, Auth__Audience: 'businessforge-p0-customer', Auth__WorkspaceId: workspaceId,
      },
    });
    standaloneApiProc.stdout.pipe(standaloneApiLog);
    standaloneApiProc.stderr.pipe(standaloneApiLog);
    await waitForHttp(`${standaloneApiUrl}/health`);

    const standaloneVitePort = await freePort();
    standaloneVite = await createServer({
      root: path.join(standaloneExtractDir, 'frontend'), cacheDir: path.join(tempRoot, 'standalone-vite-cache'),
      configFile: false, logLevel: 'error',
      server: { host: '127.0.0.1', port: standaloneVitePort, strictPort: true, proxy: { '/api': standaloneApiUrl, '/health': standaloneApiUrl } },
    });
    await standaloneVite.listen();

    console.log('[10/10] Testing standalone React -> API -> PostgreSQL -> Reload in Chromium...');
    const appContext = await browser.newContext({ viewport: { width: 1440, height: 900 } });
    appContext.setDefaultTimeout(15000);
    const appPage = await appContext.newPage();

    await appPage.goto(`http://127.0.0.1:${standaloneVitePort}/#/resources/CUST.CUSTOMERS.LIST`);
    await appPage.getByLabel('Access token from configured identity provider').fill(editorJwt);
    await appPage.getByRole('button', { name: 'Connect', exact: true }).click();
    await appPage.getByRole('link', { name: 'New record', exact: true }).click();

    const createForm = appPage.getByRole('group', { name: 'Create Customer' });
    const testCreatedAt = '2026-12-10T11:15:00Z';
    await createForm.getByLabel('Name', { exact: true }).fill('Alice Nguyen');
    await createForm.getByLabel('Email', { exact: true }).fill('alice@example.com');
    await createForm.getByLabel('CreatedAt', { exact: true }).fill(testCreatedAt);

    const postPromise = appPage.waitForResponse((r) => r.request().method() === 'POST' && new URL(r.url()).pathname === '/api/customers');
    await createForm.getByRole('button', { name: 'Create', exact: true }).click();
    const postRes = await postPromise;
    assert.equal(postRes.status(), 201);
    const createdCustomer = await postRes.json();
    await appPage.getByRole('cell', { name: 'Alice Nguyen', exact: true }).waitFor();
    await appPage.screenshot({ path: path.join(SCREENSHOTS_DIR, '02-standalone-customer-created.png'), fullPage: true });

    const pgRows = JSON.parse(execFileSync('docker', [
      'exec', pgContainer, 'psql', '-U', 'postgres', '-d', 'bf_customer_app', '-t', '-A', '-c',
      'SELECT json_agg(t) FROM (SELECT "Id", "Name", "Email", "CreatedAt" FROM "Customer") t;',
    ], { encoding: 'utf8' }).trim());
    assert.equal(pgRows.length, 1);
    assert.equal(pgRows[0].Id, createdCustomer.id);
    writeJson(path.join(EVIDENCE_DIR, 'database-verification.json'), {
      database: 'bf_customer_app', table: 'Customer', rowCount: pgRows.length, record: pgRows[0], verifiedAtUtc: new Date().toISOString(),
    });

    await appPage.reload();
    await appPage.getByLabel('Access token from configured identity provider').fill(editorJwt);
    await appPage.getByRole('button', { name: 'Connect', exact: true }).click();
    await appPage.getByRole('cell', { name: 'Alice Nguyen', exact: true }).waitFor();
    await appPage.screenshot({ path: path.join(SCREENSHOTS_DIR, '03-standalone-customer-after-reload.png'), fullPage: true });

    writeJson(path.join(EVIDENCE_DIR, 'browser-test-results.json'), {
      status: 'PASS', standaloneWithoutStudio: true, createHttpStatus: postRes.status(), createdCustomer, reloadPersisted: true,
      screenshots: ['screenshots/01-studio-generation-completed.png', 'screenshots/02-standalone-customer-created.png', 'screenshots/03-standalone-customer-after-reload.png'],
      verifiedAtUtc: new Date().toISOString(),
    });

    const latestExecution = [...finalJob.executionHistory].sort((a, b) => b.attemptNumber - a.attemptNumber)[0];
    writeJson(path.join(EVIDENCE_DIR, 'acceptance-receipt.json'), {
      status: 'PASS', projectId: 'customermgmt', revisionId: savedRevision.id, contentSha256: savedRevision.digest,
      generationJobId: finalJob.id, workerExecutionId: latestExecution.id, artifactId: zipArtifact.id, zipSha256: zipArtifact.sha256,
      cleanRoomRunId: runId, databaseInstance: `${pgContainer}:bf_customer_app`, createdRecordId: createdCustomer.id,
      standaloneVerifiedWithoutStudio: true, verifiedAtUtc: new Date().toISOString(),
    });
    console.log('P0 END-TO-END ACCEPTANCE PASS!');
  } finally {
    await browser?.close().catch(() => {});
    await studioVite?.close().catch(() => {});
    await standaloneVite?.close().catch(() => {});
    if (oidcServer) await new Promise((r) => oidcServer.close(r));
    await stopChild(controlApiProc);
    await stopChild(standaloneApiProc);
    controlApiLog.end();
    standaloneApiLog.end();
    try { execFileSync('docker', ['rm', '-f', pgContainer], { stdio: 'ignore' }); } catch {}
    await fsp.rm(tempRoot, { recursive: true, force: true }).catch(() => {});
  }
})().catch((err) => { console.error(err); process.exitCode = 1; });
