const assert = require('node:assert/strict');
const { mkdir } = require('node:fs/promises');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const manifest = require('../../business/projects/crm.json');
const { studioChromium, launchStudioChromium, reportStudioSmokeFailure } = require('./studio-smoke-playwright.cjs');

async function useFixture(page) {
  const projects = ['crm', 'other'].map(id => ({ id, name: id === 'crm' ? 'CRM acceptance' : 'Other acceptance', entityCount: 2 }));
  const reads = [];
  const writes = [];
  await page.route(url => url.pathname.startsWith('/api/'), route => {
    const { pathname } = new URL(route.request().url());
    if (pathname === '/api/auth/login') return route.fulfill({ json: { token: 'shell-test' } });
    if (pathname === '/api/auth/me') return route.fulfill({ json: { workspaceId: 'workspace-a', userId: 'editor-a', role: 'Editor' } });
    if (route.request().method() !== 'GET') writes.push(pathname);
    if (pathname === '/api/projects') return route.fulfill({ json: projects });
    const projectId = /^\/api\/projects\/(crm|other)\/manifest$/.exec(pathname)?.[1];
    if (projectId) {
      reads.push(projectId);
      return route.fulfill({ json: { projectId, revisionId: null, digest: '0'.repeat(64),
        schemaVersion: '1.0', canonicalSnapshot: JSON.stringify(manifest) } });
    }
    return route.fulfill({ status: 404 });
  });
  return { reads, writes };
}

async function login(page, url, username = 'fixture', password = 'fixture') {
  await page.goto(url);
  await page.getByLabel('Tên đăng nhập').waitFor().catch(async error => {
    const body = (await page.locator('body').innerText()).slice(0, 180);
    throw new Error(`Studio sign-in did not render at ${page.url()} (${body})`, { cause: error });
  });
  await page.getByLabel('Tên đăng nhập').fill(username);
  await page.getByLabel('Mật khẩu').fill(password);
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
  await page.getByRole('button', { name: 'Tìm nhanh', exact: true }).waitFor();
}

function observeRealApi(page) {
  const reads = [];
  const writes = [];
  page.on('request', request => {
    const { pathname } = new URL(request.url());
    if (!pathname.startsWith('/api/') || pathname.startsWith('/api/auth/')) return;
    const projectId = /^\/api\/projects\/(crm|other)\/manifest$/.exec(pathname)?.[1];
    if (projectId && request.method() === 'GET') reads.push(projectId);
    if (request.method() !== 'GET') writes.push(pathname);
  });
  return { reads, writes };
}

async function openDrawer(page) {
  const drawerTrigger = page.getByRole('button', { name: 'Mở điều hướng', exact: true });
  await drawerTrigger.click();
  const drawer = page.getByRole('dialog', { name: 'Điều hướng Studio', exact: true });
  await drawer.waitFor();
  return { drawer, drawerTrigger };
}

async function verifyNavigation(page, viewport, evidence, calls) {
  const main = page.getByRole('main');
  const skipLink = page.getByRole('link', { name: 'Đến nội dung chính' });
  await skipLink.focus();
  await skipLink.press('Enter');
  assert(await main.evaluate(node => node === document.activeElement), 'Skip link moves focus to main');
  await page.locator('.bf-stat-card').filter({ hasText: 'Projects trong workspace' }).getByText('2', { exact: true }).waitFor();
  assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
  if (evidence) await page.screenshot({ path: path.join(evidence, `overview-${viewport.width}.png`) });
  if (viewport.width === 390) {
    const { drawer, drawerTrigger } = await openDrawer(page);
    assert(await drawer.getByRole('navigation', { name: 'Điều hướng chính' }).count());
    await page.keyboard.press('Tab');
    assert(await drawer.evaluate(node => node.contains(document.activeElement)), 'Tab stays in the open drawer');
    if (evidence) await page.screenshot({ path: path.join(evidence, 'mobile-drawer.png') });
    await page.keyboard.press('Escape');
    await drawer.waitFor({ state: 'hidden' });
    assert(await drawerTrigger.evaluate(node => document.activeElement === node));
  } else {
    await page.getByRole('button', { name: 'Thu gọn thanh bên' }).click();
    assert.equal(await page.locator('.bf-shell').getAttribute('data-rail-collapsed'), 'true');
    await page.getByRole('button', { name: 'Mở rộng thanh bên' }).click();
    assert.equal(await page.locator('.bf-shell').getAttribute('data-rail-collapsed'), 'false');
  }

  await page.getByRole('button', { name: 'Tìm nhanh', exact: true }).focus();
  await page.keyboard.press('Control+k');
  const palette = page.getByRole('dialog', { name: 'Tìm nhanh' });
  const search = palette.getByRole('combobox');
  await search.fill('Dự án');
  assert(await search.getAttribute('aria-activedescendant'));
  if (evidence) await page.screenshot({ path: path.join(evidence, `palette-${viewport.width}.png`) });
  await search.press('Home');
  await search.press('Enter');
  await palette.waitFor({ state: 'hidden' });
  await main.getByRole('heading', { name: 'Projects', exact: true }).waitFor();
  await page.getByRole('button', { name: 'Ghim trang' }).click();
  await page.getByRole('button', { name: 'Tìm nhanh', exact: true }).click();
  await palette.getByText('Yêu thích', { exact: true }).waitFor();
  await search.fill('Workspace management');
  assert.equal(await palette.getByRole('option').count(), 0);
  await page.keyboard.press('Escape');
  await palette.waitFor({ state: 'hidden' });
  await page.waitForFunction(() => document.activeElement?.getAttribute('data-tour') === 'palette-trigger');

  await page.locator('.bf-project-catalog article').filter({ hasText: 'CRM acceptance' })
    .getByRole('button', { name: 'Open Studio' }).click();
  await page.getByRole('tab', { name: 'JSON source' }).press('Enter');
  const editor = page.getByRole('textbox', { name: 'Canonical Business Definition' });
  await editor.fill('unsaved draft');
  const readsBeforeSwitch = calls.reads.slice();
  assert(readsBeforeSwitch.length > 0 && readsBeforeSwitch.every(id => id === 'crm'));
  if (viewport.width === 390) await openDrawer(page);
  const selector = page.getByRole('combobox', { name: 'Dự án đang mở' });
  await selector.focus();
  await selector.selectOption('other');
  const discard = page.getByRole('dialog', { name: 'Bản nháp chưa lưu' });
  await discard.getByRole('button', { name: 'Giữ bản nháp' }).click().catch(async error => {
    const status = await page.evaluate(() => ({
      dialogs: Array.from(document.querySelectorAll('dialog[open]'), dialog => dialog.innerText.slice(0, 160)),
      title: document.querySelector('main h1')?.textContent,
      text: document.querySelector('textarea')?.value,
    }));
    throw new Error(`Project switch did not open the draft guard: ${JSON.stringify(status)}. Reads: ${calls.reads}`, { cause: error });
  });
  await discard.waitFor({ state: 'hidden' });
  assert.equal(await editor.inputValue(), 'unsaved draft');
  const returnTarget = viewport.width === 390
    ? page.getByRole('button', { name: 'Mở điều hướng', exact: true }) : selector;
  assert(await returnTarget.evaluate(node => node === document.activeElement), 'Cancel returns focus to a visible control');
  assert.deepEqual(calls.reads, readsBeforeSwitch);
  if (viewport.width === 390) await openDrawer(page);
  await selector.selectOption('other');
  await discard.getByRole('button', { name: 'Bỏ bản nháp' }).click();
  await page.getByRole('main').getByRole('heading', { name: 'Other acceptance', exact: false }).waitFor();
  await page.waitForFunction(() => document.activeElement?.id === 'studio-content');
  await page.getByRole('tab', { name: 'Data model' }).waitFor();
  const readsAfterSwitch = calls.reads.slice(readsBeforeSwitch.length);
  assert(readsAfterSwitch.length > 0 && readsAfterSwitch.every(id => id === 'other'));
  assert.deepEqual(calls.writes, []);

  for (const [destination, region] of [
    ['templates', 'template-catalog'], ['factory', 'factory-inventory'], ['guide', 'feature-guide'],
  ]) {
    if (viewport.width === 390) await openDrawer(page);
    await page.locator(`[data-tour="nav-${destination}"]`).click();
    await main.locator(`[data-tour="${region}"]`).waitFor();
  }
}

async function verifyViewerWorkspace(page, url, viewport, username, password) {
  if (viewport.width === 390) await openDrawer(page);
  await page.getByRole('button', { name: 'Đăng xuất', exact: true }).click();
  await login(page, url, username, password);
  const main = page.getByRole('main');
  await main.getByText('Chưa có project', { exact: true }).waitFor();
  assert.equal(await main.getByText('CRM acceptance').count(), 0);
  assert.equal(await main.getByRole('button', { name: 'Tạo project mới' }).count(), 0);
  await page.getByRole('button', { name: 'Tìm nhanh', exact: true }).click();
  const palette = page.getByRole('dialog', { name: 'Tìm nhanh' });
  await palette.getByRole('combobox').fill('Định nghĩa nghiệp vụ');
  assert.equal(await palette.getByRole('option').count(), 0);
  assert.equal(await palette.getByText('Yêu thích', { exact: true }).count(), 0);
  await page.keyboard.press('Escape');
  const status = await page.evaluate(async () => {
    const { token } = JSON.parse(sessionStorage.getItem('bf.studio.session'));
    return (await fetch('/api/projects/crm/manifest', { headers: { Authorization: 'Bearer ' + token } })).status;
  });
  assert.equal(status, 404, 'Backend denies a project from the prior workspace');
}

(async () => {
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const { createServer } = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const chromium = studioChromium();
  const realApi = process.env.BF_SMOKE_URL && new URL(process.env.BF_SMOKE_URL);
  if (realApi) {
    assert(/^http:\/\/127\.0\.0\.1:\d+\/$/.test(realApi.href), 'Use a disposable loopback Control API');
    assert(process.env.BF_SMOKE_USERNAME && process.env.BF_SMOKE_PASSWORD, 'Disposable credentials required');
  }
  process.env.BF_STUDIO_API_PORT = realApi ? realApi.port : '1';
  const vite = await createServer({
    root, configFile: path.join(root, 'vite.config.ts'), cacheDir: 'node_modules/.vite-bf-support-navigation', logLevel: 'error',
    server: { host: '127.0.0.1', port: 0 },
  });
  const evidence = process.env.BF_SMOKE_EVIDENCE_DIR;
  if (evidence) await mkdir(evidence, { recursive: true });
  let browser;
  try {
    await vite.listen();
    browser = await launchStudioChromium(chromium);
    for (const viewport of [{ width: 1440, height: 900 }, { width: 390, height: 844 }]) {
      const page = await browser.newPage({ viewport, reducedMotion: 'reduce' });
      page.on('pageerror', error => console.error(error.message));
      page.setDefaultTimeout(12000);
      const calls = realApi ? observeRealApi(page) : await useFixture(page);
      await login(page, vite.resolvedUrls.local[0], process.env.BF_SMOKE_USERNAME, process.env.BF_SMOKE_PASSWORD);
      await verifyNavigation(page, viewport, evidence, calls);
      if (realApi && process.env.BF_SMOKE_VIEWER_USERNAME) {
        assert(process.env.BF_SMOKE_VIEWER_PASSWORD, 'Disposable Viewer credentials required');
        await verifyViewerWorkspace(page, vite.resolvedUrls.local[0], viewport,
          process.env.BF_SMOKE_VIEWER_USERNAME, process.env.BF_SMOKE_VIEWER_PASSWORD);
      }
      console.log(`PASS shell navigation at ${viewport.width}px (${realApi ? 'real Control API' : 'API fixture'})`);
      await page.close();
    }
  } finally {
    await browser?.close();
    await vite.close();
  }
})().catch(reportStudioSmokeFailure);
