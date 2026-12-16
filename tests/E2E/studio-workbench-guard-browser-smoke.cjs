const assert = require('node:assert/strict');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const fixture = require('../../business/projects/crm.json');

(async () => {
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const { createServer } = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const { chromium } = require(process.env.BF_SMOKE_PLAYWRIGHT_MODULE || 'playwright');
  const vite = await createServer({ root, logLevel: 'error', server: { host: '127.0.0.1', port: 0, proxy: {} } });
  let browser;
  try {
    await vite.listen();
    browser = await chromium.launch({ headless: true });
    const site = vite.resolvedUrls.local[0];
    let reads = 0;
    let unexpectedWrites = 0;
    const saved = JSON.stringify(fixture, null, 2);

    async function enter(role) {
      const page = await browser.newPage({ viewport: { width: 390, height: 844 } });
      await page.route((url) => url.pathname.startsWith('/api/'), async (route) => {
        const request = route.request();
        const url = new URL(request.url());
        if (url.pathname === '/api/auth/login') return route.fulfill({ json: { token: 'fixture-token' } });
        if (url.pathname === '/api/auth/me') return route.fulfill({ json: { role, userId: 'fixture-user', workspaceId: 'fixture' } });
        if (request.method() !== 'GET') unexpectedWrites++;
        if (url.pathname === '/api/projects') return route.fulfill({ json: [{ id: 'crm', name: 'CRM fixture', entityCount: 2 }] });
        if (url.pathname.endsWith('/manifest')) {
          reads++;
          return route.fulfill({ json: { revisionId: 'fixture-rev', canonicalSnapshot: saved,
            projectId: 'crm', schemaVersion: '1.0', digest: '0'.repeat(64) } });
        }
        return route.fulfill({ status: 404 });
      });
      await page.goto(site);
      await page.getByLabel('Tên đăng nhập').fill('fixture');
      await page.getByLabel('Mật khẩu').fill('fixture');
      await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
      await page.getByRole('button', { name: 'Mở điều hướng', exact: true }).click();
      await page.locator('[data-tour="nav-projects"]').click();
      await page.getByRole('button', { name: 'Open Studio' }).click();
      await page.getByRole('tab', { name: 'Data model' }).waitFor();
      return page;
    }

    const editor = await enter('Editor');
    const model = editor.getByRole('tab', { name: 'Data model' });
    const json = editor.getByRole('tab', { name: 'JSON source' });
    await model.focus();
    await editor.keyboard.press('End');
    assert.equal(await json.evaluate((element) => element === document.activeElement), true,
      'End must move actual focus to JSON source');
    assert.equal(await json.getAttribute('aria-selected'), 'true');
    const panel = editor.getByRole('tabpanel', { name: 'JSON source' });
    assert.equal(await panel.getAttribute('id'), await json.getAttribute('aria-controls'));
    await editor.keyboard.press('Home');
    assert.equal(await model.evaluate((element) => element === document.activeElement), true);
    await editor.keyboard.press('ArrowRight');
    assert.equal(await editor.getByRole('tab', { name: 'Features & rules' })
      .evaluate((element) => element === document.activeElement), true);
    await json.click();

    const textarea = editor.getByRole('textbox', { name: 'Canonical Business Definition' });
    await textarea.fill('unsaved draft');
    const back = editor.getByRole('button', { name: '← Projects' });
    const reload = editor.getByRole('button', { name: 'Reload', exact: true });
    const confirm = editor.getByRole('dialog', { name: 'Bản nháp chưa lưu' });
    const before = reads;
    await back.click();
    await confirm.waitFor();
    await editor.keyboard.press('Escape');
    await confirm.waitFor({ state: 'hidden' });
    assert.equal(await textarea.inputValue(), 'unsaved draft');
    assert.equal(await back.evaluate((element) => element === document.activeElement), true);
    await reload.click();
    await confirm.getByRole('button', { name: 'Giữ bản nháp' }).click();
    assert.equal(await textarea.inputValue(), 'unsaved draft');
    assert.equal(reads, before, 'cancel must not reload');
    await reload.click();
    await confirm.getByRole('button', { name: 'Bỏ bản nháp' }).click();
    await editor.waitForFunction(() => document.querySelector('textarea')?.value.startsWith('{'));
    assert.equal(reads, before + 1);
    await textarea.fill('second unsaved draft');
    await back.click();
    await confirm.getByRole('button', { name: 'Bỏ bản nháp' }).click();
    await editor.getByRole('main').getByRole('heading', { name: 'Projects', exact: true }).waitFor();
    assert.equal(unexpectedWrites, 0);

    const viewer = await enter('Viewer');
    assert.equal(await viewer.getByRole('tab', { name: 'Rule tests' }).count(), 0);
    await viewer.getByRole('tab', { name: 'JSON source' }).click();
    assert.equal(await viewer.getByRole('textbox', { name: 'Canonical Business Definition' }).getAttribute('readonly'), '');
    console.log('PASS: keyboard focus and panels; dirty Back/Reload cancel + discard; Viewer remains read-only.');
  } finally {
    await browser?.close();
    await vite.close();
  }
})().catch((err) => { console.error(err); process.exitCode = 1; });
