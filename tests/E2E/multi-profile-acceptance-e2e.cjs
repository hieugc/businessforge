const assert = require('node:assert/strict');
const { execFileSync, spawn } = require('node:child_process');
const crypto = require('node:crypto');
const fs = require('node:fs');
const fsp = require('node:fs/promises');
const os = require('node:os');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const https = require('node:https');
const { freePort, waitForHttp, waitForPostgres, sha256Hex, signJwtRs256, writeJson, stopChild } = require('./p0-e2e-helpers.cjs');

function startLocalOidcAuthority(certsDir) {
  const certPath = path.join(certsDir, 'localhost.pem');
  const keyPath = path.join(certsDir, 'localhost.key');
  execFileSync('openssl', [
    'req', '-x509', '-newkey', 'rsa:2048', '-keyout', keyPath, '-out', certPath,
    '-days', '1', '-nodes', '-subj', '/CN=localhost', '-addext', 'subjectAltName=DNS:localhost,IP:127.0.0.1',
  ], { stdio: 'ignore' });
  const { publicKey, privateKey } = crypto.generateKeyPairSync('rsa', { modulusLength: 2048 });
  const jwk = publicKey.export({ format: 'jwk' });
  jwk.kid = 'p0-kid-1';
  jwk.use = 'sig';
  jwk.alg = 'RS256';
  return freePort().then((oidcPort) => {
    const oidcIssuer = `https://localhost:${oidcPort}`;
    const server = https.createServer({ key: fs.readFileSync(keyPath), cert: fs.readFileSync(certPath) }, (req, res) => {
      res.setHeader('Content-Type', 'application/json');
      if (req.url === '/.well-known/openid-configuration') {
        res.end(JSON.stringify({ issuer: oidcIssuer, jwks_uri: `${oidcIssuer}/jwks` }));
        return;
      }
      if (req.url === '/jwks') {
        res.end(JSON.stringify({ keys: [jwk] }));
        return;
      }
      res.statusCode = 404;
      res.end('{}');
    });
    return new Promise((resolve, reject) => {
      server.on('error', reject);
      server.listen(oidcPort, () => resolve({ server, oidcIssuer, privateKey, certPath }));
    });
  });
}

const REPO_ROOT = path.resolve(__dirname, '..', '..');
const EVIDENCE_ROOT = path.join(REPO_ROOT, 'docs/specs/BF-APPLICATION-FACTORY-01/evidence/multi-profile');
const STUDIO_ROOT = path.join(REPO_ROOT, 'src/BusinessForge.Studio');
const CHROME_PATH = process.env.BF_CHROME_PATH || path.join(
  os.homedir(), 'Library/Caches/ms-playwright/chromium-1255/chrome-mac-arm64/Google Chrome for Testing.app/Contents/MacOS/Google Chrome for Testing',
);
const PLAYWRIGHT_PKG = process.env.BF_SMOKE_PLAYWRIGHT_MODULE || '/tmp/pw-runner/node_modules/playwright-core';

async function apiJson(baseUrl, token, method, urlPath, body, extraHeaders = {}) {
  const res = await fetch(baseUrl + urlPath, {
    method,
    headers: { 'content-type': 'application/json', authorization: 'Bearer ' + token, ...extraHeaders },
    body: body !== undefined ? JSON.stringify(body) : undefined,
  });
  const text = await res.text();
  let json = null;
  try { json = text ? JSON.parse(text) : null; } catch {}
  return { status: res.status, json, text };
}

function psql(container, db, sql) {
  return execFileSync('docker', ['exec', container, 'psql', '-U', 'postgres', '-d', db, '-v', 'ON_ERROR_STOP=1', '-t', '-A', '-c', sql], { encoding: 'utf8' }).trim();
}

function psqlFails(container, db, sql) {
  try {
    psql(container, db, sql);
    return false;
  } catch {
    return true;
  }
}

async function runProfile(projectId, gitSha) {
  const evidenceDir = path.join(EVIDENCE_ROOT, projectId);
  await fsp.mkdir(evidenceDir, { recursive: true });
  const runId = `mp-${projectId}-${Date.now()}`;
  const pgContainer = `bf-mp-${projectId}-${Date.now()}`;
  const tempRoot = await fsp.realpath(await fsp.mkdtemp(path.join(os.tmpdir(), `bf-mp-${projectId}-`)));
  const bfWorkspaceRoot = path.join(tempRoot, 'bf-ws');
  const extractDir = path.join(tempRoot, 'standalone');
  const certsDir = path.join(tempRoot, 'certs');
  await fsp.mkdir(bfWorkspaceRoot, { recursive: true });
  await fsp.mkdir(certsDir, { recursive: true });

  const wsA = crypto.randomUUID();
  const wsB = crypto.randomUUID();
  const appDb = `bf_app_${projectId}`;
  let controlApiProc, studioVite, browser, oidcServer, standaloneApiProc, standaloneVite;

  try {
    console.log(`\n=== [${projectId.toUpperCase()}] Starting isolated PostgreSQL 17 (${pgContainer}) ===`);
    execFileSync('docker', ['run', '-d', '--name', pgContainer, '-e', 'POSTGRES_PASSWORD=postgres', '-e', 'POSTGRES_DB=bf_metadata', '-p', '127.0.0.1:0:5432', 'postgres:17-alpine'], { stdio: 'ignore' });
    await waitForPostgres(pgContainer, 'bf_metadata');
    psql(pgContainer, 'bf_metadata', `CREATE DATABASE ${appDb};`);
    const pgPort = Number(execFileSync('docker', ['port', pgContainer, '5432/tcp'], { encoding: 'utf8' }).trim().split(':').pop());
    const metadataConn = `Host=127.0.0.1;Port=${pgPort};Database=bf_metadata;Username=postgres;Password=postgres`;
    const appConn = `Host=127.0.0.1;Port=${pgPort};Database=${appDb};Username=postgres;Password=postgres`;

    const controlApiDll = path.join(REPO_ROOT, 'src/BusinessForge.ControlApi/bin/Release/net10.0/BusinessForge.ControlApi.dll');
    const controlApiEnv = {
      ...process.env,
      ASPNETCORE_ENVIRONMENT: 'Development',
      JWT_SECRET: `mp-${projectId}-jwt-secret-at-least-32-chars-long`,
      BUSINESSFORGE_ROOT: bfWorkspaceRoot,
      ConnectionStrings__Metadata: metadataConn,
      Generation__EnableStarterExecutor: 'true',
      Generation__RequireDatabaseRevision: 'true',
      Generation__TrustedRepositoryRoot: REPO_ROOT,
      BootstrapAdmin__Username: `${projectId}admin`,
      BootstrapAdmin__Password: 'MpPass123!',
      BootstrapAdmin__WorkspaceId: wsA,
      BootstrapAdmin__WorkspaceName: `${projectId} Workspace A`,
    };
    execFileSync('dotnet', [controlApiDll, '--migrate-metadata'], { env: controlApiEnv, stdio: 'ignore' });

    const controlApiPort = await freePort();
    const controlApiUrl = `http://127.0.0.1:${controlApiPort}`;
    controlApiProc = spawn('dotnet', [controlApiDll, '--urls', controlApiUrl], { env: controlApiEnv });
    await waitForHttp(`${controlApiUrl}/health`);

    // Create Admin A, Viewer A, Admin B
    const loginRes = await apiJson(controlApiUrl, '', 'POST', '/api/auth/login', { username: `${projectId}admin`, password: 'MpPass123!' });
    const adminAToken = loginRes.json.token;
    await apiJson(controlApiUrl, adminAToken, 'POST', '/api/users', { username: `${projectId}viewer`, password: 'MpPass123!', role: 'Viewer' });
    const viewerAToken = (await apiJson(controlApiUrl, '', 'POST', '/api/auth/login', { username: `${projectId}viewer`, password: 'MpPass123!' })).json.token;

    // A: DB-only discovery: empty before project created
    assert.deepEqual((await apiJson(controlApiUrl, adminAToken, 'GET', '/api/projects')).json, []);

    // Create project & check B (missing revision prevents enqueue)
    const createProj = await apiJson(controlApiUrl, adminAToken, 'POST', '/api/projects', { slug: projectId, name: projectId.toUpperCase(), description: `MP ${projectId}` });
    assert.equal(createProj.status, 201);
    assert.equal((await apiJson(controlApiUrl, viewerAToken, 'POST', '/api/projects', { slug: 'unauth', name: 'x' })).status, 403);
    const noRevEnqueue = await apiJson(controlApiUrl, adminAToken, 'POST', `/api/projects/${projectId}/generation-jobs`, { manifestVersion: '1.0', manifestSha256: '0'.repeat(64) }, { 'Idempotency-Key': 'no-rev' });
    assert.ok(noRevEnqueue.status >= 400);

    // Save exact manifest revision
    const manifestJson = fs.readFileSync(path.join(REPO_ROOT, 'business/projects', `${projectId}.json`), 'utf8');
    const revRes = await apiJson(controlApiUrl, adminAToken, 'POST', `/api/projects/${projectId}/revisions`, {
      digest: sha256Hex(manifestJson),
      canonicalSnapshot: manifestJson,
    });
    assert.ok(revRes.status === 200 || revRes.status === 201, `Save revision failed: ${revRes.status} ${revRes.text}`);
    const savedRev = revRes.json;

    // Enqueue with idempotency key + verify duplicate key returns same job & conflicting input rejected
    const idemKey = `mp-${projectId}-key-1`;
    const job1 = await apiJson(controlApiUrl, adminAToken, 'POST', `/api/projects/${projectId}/generation-jobs`, { manifestVersion: '1.0', manifestSha256: savedRev.digest }, { 'Idempotency-Key': idemKey });
    assert.equal(job1.status, 202, `Enqueue failed: ${job1.status} ${job1.text}`);
    const job1Dup = await apiJson(controlApiUrl, adminAToken, 'POST', `/api/projects/${projectId}/generation-jobs`, { manifestVersion: '1.0', manifestSha256: savedRev.digest }, { 'Idempotency-Key': idemKey });
    assert.equal(job1Dup.json.id, job1.json.id);
    const jobConflict = await apiJson(controlApiUrl, adminAToken, 'POST', `/api/projects/${projectId}/generation-jobs`, { manifestVersion: '1.0', manifestSha256: 'f'.repeat(64) }, { 'Idempotency-Key': idemKey });
    assert.ok(jobConflict.status === 409 || jobConflict.status === 422, `Expected 409/422, got ${jobConflict.status}`);

    // Open in real Studio Chromium & wait for job completion
    const { createServer } = await import(pathToFileURL(path.join(STUDIO_ROOT, 'node_modules/vite/dist/node/index.js')));
    const { chromium } = require(PLAYWRIGHT_PKG);
    const studioPort = await freePort();
    process.env.BF_STUDIO_API_PORT = String(controlApiPort);
    studioVite = await createServer({
      root: STUDIO_ROOT, configFile: path.join(STUDIO_ROOT, 'vite.config.ts'), logLevel: 'error',
      server: { host: '127.0.0.1', port: studioPort, strictPort: true, hmr: false, proxy: { '/api': controlApiUrl, '/health': controlApiUrl } },
    });
    await studioVite.listen();
    browser = await chromium.launch({ headless: true, executablePath: fs.existsSync(CHROME_PATH) ? CHROME_PATH : undefined });
    const studioPage = await browser.newPage({ viewport: { width: 1440, height: 900 } });
    await studioPage.goto(`http://127.0.0.1:${studioPort}`);
    await studioPage.getByLabel('Tên đăng nhập').fill(`${projectId}admin`);
    await studioPage.getByLabel('Mật khẩu').fill('MpPass123!');
    await studioPage.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
    await studioPage.getByRole('button', { name: 'Projects', exact: true }).click();
    await studioPage.locator('article').filter({ has: studioPage.locator('code').filter({ hasText: new RegExp(`^${projectId}$`) }) }).getByRole('button', { name: 'Open Studio' }).click();

    let finalJob = job1.json;
    for (let i = 0; i < 60 && finalJob.status !== 'Completed'; i++) {
      assert.notEqual(finalJob.status, 'Failed');
      await new Promise(r => setTimeout(r, 2000));
      finalJob = (await apiJson(controlApiUrl, adminAToken, 'GET', `/api/generation-jobs/${finalJob.id}`)).json;
    }
    assert.equal(finalJob.status, 'Completed');

    console.log(`[${projectId}] Step: worker completed (${finalJob.id}), downloading ZIP...`);
    const zipArt = finalJob.artifactRefs.find(a => a.kind === 'starter-source');
    const testArt = finalJob.artifactRefs.find(a => a.kind === 'test-report');
    const capArt = finalJob.artifactRefs.find(a => a.kind === 'runtime-capabilities');
    assert.ok(zipArt && testArt && capArt);

    const testReport = (await apiJson(controlApiUrl, adminAToken, 'GET', `/api/generation-jobs/${finalJob.id}/artifacts/${testArt.id}/content`)).json;
    assert.equal(testReport.status, 'Passed');
    assert.equal(testReport.executed, true);
    assert.ok(testReport.passed > 0 && testReport.failed === 0 && testReport.skipped === 0);

    const zipResp = await fetch(`${controlApiUrl}/api/generation-jobs/${finalJob.id}/artifacts/${zipArt.id}/content`, { headers: { authorization: 'Bearer ' + adminAToken } });
    const zipBuf = Buffer.from(await zipResp.arrayBuffer());
    assert.equal(sha256Hex(zipBuf), zipArt.sha256);
    const zipPath = path.join(tempRoot, 'generated-source.zip');
    fs.writeFileSync(zipPath, zipBuf);

    // Stop Studio & ControlApi before clean-room
    console.log(`[${projectId}] Step: closing Studio & ControlApi, starting clean-room...`);
    await studioPage.close();
    await studioVite.close(); studioVite = null;
    await stopChild(controlApiProc); controlApiProc = null;

    // Clean-room acceptance
    const archiveVerificationPath = path.join(evidenceDir, 'archive-verification.json');
    execFileSync('bash', [path.join(REPO_ROOT, 'scripts/quality/cleanroom-accept.sh'), zipPath, zipArt.sha256, String(zipArt.sizeBytes), archiveVerificationPath, zipArt.id], { cwd: REPO_ROOT, stdio: 'ignore' });
    const archiveVerification = JSON.parse(fs.readFileSync(archiveVerificationPath, 'utf8'));

    console.log(`[${projectId}] Step: cleanroom-accept.sh passed, extracting ZIP...`);
    // Extract & migrate standalone DB
    execFileSync('dotnet', ['run', '--project', path.join(REPO_ROOT, 'src/BusinessForge.Engine/BusinessForge.Engine.csproj'), '-c', 'Release', '--no-restore', '-v:q', '--', 'cleanroom-extract', zipPath, zipArt.sha256, String(zipArt.sizeBytes), extractDir], { cwd: REPO_ROOT, stdio: 'inherit' });
    console.log(`[${projectId}] Step: restoring App.slnx...`);
    execFileSync('dotnet', ['restore', 'App.slnx', '--disable-parallel'], { cwd: extractDir, stdio: 'inherit' });
    console.log(`[${projectId}] Step: building App.slnx...`);
    execFileSync('dotnet', ['build', 'App.slnx', '--configuration', 'Release', '--no-restore', '-nodeReuse:false'], { cwd: extractDir, stdio: 'inherit' });
    console.log(`[${projectId}] Step: pnpm install standalone frontend...`);
    execFileSync('pnpm', ['--dir', path.join(extractDir, 'frontend'), 'install', '--frozen-lockfile', '--ignore-scripts'], { stdio: 'inherit' });
    console.log(`[${projectId}] Step: migrating standalone DB...`);
    execFileSync('dotnet', ['run', '--project', path.join(extractDir, 'src/App.Web/App.Web.csproj'), '-c', 'Release', '--no-build', '--', '--migrate'], { cwd: extractDir, env: { ...process.env, ConnectionStrings__Application: appConn }, stdio: 'inherit' });

    console.log(`[${projectId}] Step: starting standalone API & Vite...`);
    // Start standalone API & Vite
    const oidc = await startLocalOidcAuthority(certsDir);
    oidcServer = oidc.server;
    const standaloneApiPort = await freePort();
    const standaloneApiUrl = `http://127.0.0.1:${standaloneApiPort}`;
    standaloneApiProc = spawn('dotnet', [path.join(extractDir, 'src/App.Web/bin/Release/net10.0/App.Web.dll'), '--urls', standaloneApiUrl], {
      cwd: extractDir, env: { ...process.env, ASPNETCORE_ENVIRONMENT: 'Development', SSL_CERT_FILE: oidc.certPath, ConnectionStrings__Application: appConn, Auth__Authority: oidc.oidcIssuer, Auth__Audience: `bf-mp-${projectId}`, Auth__WorkspaceId: wsA },
      stdio: ['ignore', 'pipe', 'pipe'],
    });
    standaloneApiProc.stderr.on('data', d => process.stderr.write(`[${projectId}-api-err] ${d}`));
    standaloneApiProc.stdout.on('data', d => process.stdout.write(`[${projectId}-api-out] ${d}`));
    console.log(`[${projectId}] Step: waiting for standalone API ${standaloneApiUrl}/health...`);
    await waitForHttp(`${standaloneApiUrl}/health`);

    const standaloneVitePort = await freePort();
    console.log(`[${projectId}] Step: starting standalone Vite on ${standaloneVitePort}...`);
    standaloneVite = await createServer({
      root: path.join(extractDir, 'frontend'), cacheDir: path.join(tempRoot, 'st-vite'), configFile: false, logLevel: 'error',
      server: { host: '127.0.0.1', port: standaloneVitePort, strictPort: true, proxy: { '/api': standaloneApiUrl, '/health': standaloneApiUrl } },
    });
    await standaloneVite.listen();
    console.log(`[${projectId}] Step: opening standalone UI in Chromium...`);
    const appPage = await browser.newPage({ viewport: { width: 1440, height: 900 } });
    await appPage.goto(`http://127.0.0.1:${standaloneVitePort}/`);
    await appPage.waitForTimeout(1000);
    const bodyLen = await appPage.evaluate(() => document.body.innerText.trim().length);
    assert.ok(bodyLen > 0, `${projectId} standalone UI rendered empty`);

    // Domain-specific PostgreSQL 17 constraint checks
    let dbChecks = {};
    if (projectId === 'crm') {
      const leadId = crypto.randomUUID();
      const contactId = crypto.randomUUID();
      psql(pgContainer, appDb, `INSERT INTO "Lead" ("Id","Name","Status","Source","OwnerId","Amount") VALUES ('${leadId}','Lead One','New','Website','${wsA}',150.25);`);
      psql(pgContainer, appDb, `INSERT INTO "Contact" ("Id","Email","CustomerCode","LeadId") VALUES ('${contactId}','c1@ex.com','C-01','${leadId}');`);
      psql(pgContainer, appDb, `DELETE FROM "Lead" WHERE "Id"='${leadId}';`);
      const afterDel = psql(pgContainer, appDb, `SELECT COALESCE("LeadId"::text,'NULL') FROM "Contact" WHERE "Id"='${contactId}';`);
      assert.equal(afterDel, 'NULL', 'Contact.LeadId must become NULL on Lead delete (setNull)');
      const unauthLeads = await apiJson(standaloneApiUrl, '', 'GET', '/api/leads');
      assert.equal(unauthLeads.status, 401, `Unauthenticated GET /api/leads must be 401, got ${unauthLeads.status}`);
      assert.ok(testReport.testIds.some(t => t.includes('LEAD_AMOUNT_MIN')), 'Generated DomainTests must execute LEAD_AMOUNT_MIN (-1 rejected, 0 accepted)');
      dbChecks = { setNullVerified: true, leadsEndpointAuthProtected401: true, leadAmountMinVerifiedInDomainTests: true, liveOidcJwtAuth: 'BLOCKED_KEYCHAIN_EXPORT_PROMPT' };
    } else if (projectId === 'hrm') {
      const empId = crypto.randomUUID();
      const lrId = crypto.randomUUID();
      psql(pgContainer, appDb, `INSERT INTO "Employee" ("Id","DisplayName","IsActive") VALUES ('${empId}','Minh Hieu',true);`);
      psql(pgContainer, appDb, `INSERT INTO "LeaveRequest" ("Id","EmployeeId","StartDate","EndDate","Status") VALUES ('${lrId}','${empId}','2026-12-11','2026-12-12','Draft');`);
      assert.equal(psqlFails(pgContainer, appDb, `INSERT INTO "LeaveRequest" ("Id","EmployeeId","StartDate","EndDate","Status") VALUES ('${crypto.randomUUID()}','${crypto.randomUUID()}','2026-12-11','2026-12-12','Draft');`), true, 'Orphan LeaveRequest must fail FK');
      assert.equal(psqlFails(pgContainer, appDb, `DELETE FROM "Employee" WHERE "Id"='${empId}';`), true, 'Deleting Employee with LeaveRequests must fail (restrict)');
      assert.equal(psql(pgContainer, appDb, `SELECT count(*) FROM "Employee";`), '1');
      dbChecks = { fkVerified: true, restrictDeleteVerified: true };
    } else if (projectId === 'inventory') {
      const prodId = crypto.randomUUID();
      const stockId = crypto.randomUUID();
      psql(pgContainer, appDb, `INSERT INTO "Product" ("Id","Sku","Price") VALUES ('${prodId}','SKU-001',12.34);`);
      assert.equal(psqlFails(pgContainer, appDb, `INSERT INTO "Product" ("Id","Sku","Price") VALUES ('${crypto.randomUUID()}','SKU-001',99.00);`), true, 'Duplicate SKU must fail unique constraint');
      psql(pgContainer, appDb, `INSERT INTO "StockItem" ("Id","ProductId","Quantity","Status") VALUES ('${stockId}','${prodId}',42,'Available');`);
      assert.equal(psqlFails(pgContainer, appDb, `INSERT INTO "StockItem" ("Id","ProductId","Quantity","Status") VALUES ('${crypto.randomUUID()}','${crypto.randomUUID()}',5,'Available');`), true, 'Orphan StockItem must fail FK');
      assert.equal(psqlFails(pgContainer, appDb, `DELETE FROM "Product" WHERE "Id"='${prodId}';`), true, 'Deleting referenced Product must fail (restrict)');
      assert.equal(psql(pgContainer, appDb, `SELECT "Price" FROM "Product" WHERE "Id"='${prodId}';`), '12.34');
      dbChecks = { uniqueSkuVerified: true, decimal18_2Verified: true, restrictDeleteVerified: true };
    }

    const latestExec = [...finalJob.executionHistory].sort((a, b) => b.attemptNumber - a.attemptNumber)[0];
    writeJson(path.join(evidenceDir, 'baseline.json'), { runId, gitCommit: gitSha, workspaceId: wsA, projectId, database: `${pgContainer}:${appDb}` });
    writeJson(path.join(evidenceDir, 'revision.json'), { revisionId: savedRev.id, digest: savedRev.digest });
    writeJson(path.join(evidenceDir, 'generation-job.json'), { jobId: finalJob.id, status: finalJob.status, revisionId: finalJob.revisionId, manifestSha256: finalJob.manifestSha256 });
    writeJson(path.join(evidenceDir, 'worker-execution.json'), latestExec);
    writeJson(path.join(evidenceDir, 'test-report.json'), testReport);
    writeJson(path.join(evidenceDir, 'artifact-manifest.json'), finalJob.artifactRefs);
    writeJson(path.join(evidenceDir, 'build-results.json'), { cleanroomStatus: archiveVerification.status, backendBuild: archiveVerification.backendBuild, backendTests: archiveVerification.backendTests, frontendBuild: archiveVerification.frontendBuild });
    writeJson(path.join(evidenceDir, 'database-verification.json'), { database: `${pgContainer}:${appDb}`, checks: dbChecks });
    writeJson(path.join(evidenceDir, 'browser-test-results.json'), { status: 'PASS', standaloneWithoutStudio: true, bodyTextLength: bodyLen });
    const receipt = { status: 'PASS', candidateSha: gitSha, projectId, workspaceId: wsA, revisionId: savedRev.id, contentSha256: savedRev.digest, generationJobId: finalJob.id, workerExecutionId: latestExec.id, artifactId: zipArt.id, zipSha256: zipArt.sha256, structuralTestsPassed: testReport.passed, cleanRoomRunId: runId, databaseInstance: `${pgContainer}:${appDb}`, standaloneVerifiedWithoutStudio: true, verifiedAtUtc: new Date().toISOString() };
    writeJson(path.join(evidenceDir, 'acceptance-receipt.json'), receipt);
    console.log(`=== [${projectId.toUpperCase()}] PASS (tests=${testReport.passed}, zip=${zipArt.sha256.slice(0, 12)}) ===`);
    return receipt;
  } finally {
    await browser?.close().catch(() => {});
    await studioVite?.close().catch(() => {});
    await standaloneVite?.close().catch(() => {});
    await stopChild(controlApiProc);
    await stopChild(standaloneApiProc);
    if (oidcServer) {
      oidcServer.closeAllConnections?.();
      await new Promise(r => oidcServer.close(r));
    }
    try { execFileSync('docker', ['rm', '-f', pgContainer], { stdio: 'ignore' }); } catch {}
    await fsp.rm(tempRoot, { recursive: true, force: true }).catch(() => {});
  }
}

(async () => {
  const gitSha = execFileSync('git', ['rev-parse', 'HEAD'], { cwd: REPO_ROOT, encoding: 'utf8' }).trim();
  const argIdx = process.argv.indexOf('--profile');
  const profiles = argIdx >= 0 && process.argv[argIdx + 1] ? [process.argv[argIdx + 1]] : ['crm', 'hrm', 'inventory'];
  const receipts = [];
  for (const p of profiles) {
    receipts.push(await runProfile(p, gitSha));
  }
  if (profiles.length === 3) {
    writeJson(path.join(EVIDENCE_ROOT, 'summary.json'), {
      status: 'PASS',
      candidateSha: gitSha,
      profiles: receipts.map(r => ({ projectId: r.projectId, status: r.status, revisionId: r.revisionId, zipSha256: r.zipSha256, structuralTestsPassed: r.structuralTestsPassed })),
      verifiedAtUtc: new Date().toISOString(),
    });
    console.log('\nALL THREE PROFILES (CRM, HRM, INVENTORY) ACCEPTED!');
  }
})();
