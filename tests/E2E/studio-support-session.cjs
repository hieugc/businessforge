const assert = require('node:assert/strict');
const { randomUUID } = require('node:crypto');
const { mkdir, writeFile } = require('node:fs/promises');
const path = require('node:path');
const { setTimeout: delay } = require('node:timers/promises');
const { pathToFileURL } = require('node:url');
const { studioChromium, launchStudioChromium, reportStudioSmokeFailure } = require('./studio-smoke-playwright.cjs');

const loginPath = '/api/auth/login';
const projectsPath = '/api/projects';
const sessionKey = 'bf.studio.session';

function responseFor(page, endpoint, method = 'GET') {
  return page.waitForResponse(response => new URL(response.url()).pathname === endpoint &&
    response.request().method() === method);
}

async function fillCredentials(page, username, password) {
  await page.getByLabel('Tên đăng nhập').fill(username);
  const passwordField = page.getByLabel('Mật khẩu');
  await passwordField.fill(password);
  return passwordField;
}

function expiryInMilliseconds(token) {
  const { exp } = JSON.parse(Buffer.from(token.split('.')[1], 'base64url').toString('utf8'));
  const expiry = exp * 1000;
  assert(expiry > Date.now() + 5000 && expiry <= Date.now() + 20000,
    'Use a disposable API configured with Jwt__TokenLifetime=00:00:20');
  return expiry;
}

async function signIn(page, username, password, whenPending) {
  const passwordField = await fillCredentials(page, username, password);
  const login = responseFor(page, loginPath, 'POST');
  const profile = responseFor(page, '/api/auth/me');
  const projects = responseFor(page, projectsPath);
  await passwordField.press('Enter');
  await whenPending?.();
  const responses = await Promise.all([login, profile, projects]);
  assert.deepEqual(responses.map(response => response.status()), [200, 200, 200]);
  const { token } = await responses[0].json();
  const user = await responses[1].json();
  const stored = await page.evaluate(key => JSON.parse(sessionStorage.getItem(key)), sessionKey);
  assert(stored && stored.token === token && stored.userId === user.userId, 'The issued session is stored');
  const catalog = await responses[2].json();
  assert(catalog.some(project => project.id === 'crm'), 'Scoped GET returns the persisted fixture project');
  return { ...user, expiresAt: expiryInMilliseconds(token) };
}

async function reloadRejectedSession(page) {
  const projects = responseFor(page, projectsPath);
  await page.reload();
  const rejected = await projects;
  assert.equal(rejected.status(), 401);
  await page.getByRole('heading', { name: 'Đăng nhập', exact: true }).waitFor();
  assert.equal(await page.locator('[data-tour="nav-projects"]').count(), 0);
  assert.equal(await page.evaluate(key => sessionStorage.getItem(key), sessionKey), null);
  return rejected.status();
}

async function screenshot(page, dir, name) {
  assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), name + ' fits the viewport');
  if (dir) await page.screenshot({ path: path.join(dir, name + '.png') });
}

async function checkExpiry(browser, origin, username, password, dir) {
  const page = await browser.newPage({ viewport: { width: 390, height: 844 } });
  page.setDefaultTimeout(12000);
  await page.goto(origin);
  let release;
  let notify;
  let loginRequests = 0;
  const waitingForRelease = new Promise(resolve => { release = resolve; });
  const dispatched = new Promise(resolve => { notify = resolve; });
  page.on('request', request => {
    if (new URL(request.url()).pathname === loginPath && request.method() === 'POST') loginRequests++;
  });
  await page.route('**' + loginPath, async route => {
    notify();
    await waitingForRelease;
    await route.continue();
  }, { times: 1 });
  const session = await signIn(page, username, password, async () => {
    try {
      const submit = page.getByRole('button', { name: 'Đang đăng nhập…' });
      await submit.waitFor();
      await dispatched;
      assert(await submit.isDisabled());
      assert.equal(await submit.locator('xpath=ancestor::form').getAttribute('aria-busy'), 'true');
      await page.getByLabel('Mật khẩu').press('Enter');
      await screenshot(page, dir, 'sign-in-pending-390');
      assert.equal(loginRequests, 1);
    } finally {
      release();
    }
  });
  assert.equal(loginRequests, 1);
  const slowLoginRequests = loginRequests;
  await delay(Math.max(0, session.expiresAt - Date.now() + 200));
  const expiredStatus = await reloadRejectedSession(page);
  await screenshot(page, dir, 'sign-in-after-expiry-390');
  const recovered = await signIn(page, username, password);
  assert.equal(recovered.userId, session.userId);
  assert.equal(recovered.role, session.role);
  return { expiredStatus, restored: true, slowLoginRequests };
}

async function checkRevocation(browser, origin, api, admin, password, dir) {
  const adminLogin = await fetch(new URL(loginPath, api), { method: 'POST',
    headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ username: admin, password }) });
  assert.equal(adminLogin.status, 200);
  const { token } = await adminLogin.json();
  const headers = { Authorization: 'Bearer ' + token, 'Content-Type': 'application/json' };

  const username = 'u08-session-' + randomUUID().slice(0, 8);
  const registered = await fetch(new URL('/api/auth/register', api), { method: 'POST', headers,
    body: JSON.stringify({ username, password, role: 'Editor' }) });
  assert.equal(registered.status, 201);
  const { id, workspaceId } = await registered.json();
  const page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
  page.setDefaultTimeout(12000);
  await page.goto(origin);
  const before = await signIn(page, username, password);
  assert.equal(before.userId, id);
  assert.equal(before.workspaceId, workspaceId);
  assert.equal(before.role, 'Editor');

  const changed = await fetch(new URL('/api/users/' + encodeURIComponent(id) + '/role', api), {
    method: 'PUT', headers, body: JSON.stringify({ role: 'Viewer' }) });
  assert.equal(changed.status, 200);
  const revokedStatus = await reloadRejectedSession(page);
  assert(Date.now() < before.expiresAt, 'Backend rejected the stale role before the issued token expired');
  await screenshot(page, dir, 'sign-in-after-role-change-1440');
  const after = await signIn(page, username, password);
  assert.equal(after.userId, before.userId);
  assert.equal(after.workspaceId, before.workspaceId);
  assert.equal(after.role, 'Viewer');
  return { revokedStatus, rejectedBeforeExpiry: true, roleBefore: before.role, roleAfter: after.role };
}

(async () => {
  const api = new URL(process.env.BF_SMOKE_URL);
  assert(/^http:\/\/127\.0\.0\.1:\d+\/$/.test(api.href), 'Use a disposable loopback Control API');
  const { BF_SMOKE_USERNAME: admin, BF_SMOKE_PASSWORD: password, BF_SMOKE_EVIDENCE_DIR: dir } = process.env;
  assert(admin && password, 'Disposable Admin credentials required');
  if (dir) await mkdir(dir, { recursive: true });
  process.env.BF_STUDIO_API_PORT = api.port;
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const { createServer } = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const vite = await createServer({ root, logLevel: 'silent', cacheDir: 'node_modules/.vite-bf-support-session',
    server: { host: '127.0.0.1', port: 0, hmr: false, watch: null } });
  let browser;
  try {
    await vite.listen();
    const origin = vite.resolvedUrls.local[0];
    browser = await launchStudioChromium(studioChromium());
    const expiration = await checkExpiry(browser, origin, admin, password, dir);
    const revocation = await checkRevocation(browser, origin, api, admin, password, dir);
    if (dir) await writeFile(path.join(dir, 'session-runtime.json'), JSON.stringify({ expiration, revocation }, null, 2));
    console.log('PASS real slow login, token expiration, stale role rejection and reauthentication');
  } finally {
    await browser?.close();
    await vite.close();
  }
})().catch(reportStudioSmokeFailure);
