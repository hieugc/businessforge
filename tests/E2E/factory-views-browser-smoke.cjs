const assert = require('node:assert/strict');
const path = require('node:path');
const fs = require('node:fs/promises');
const os = require('node:os');
const { pathToFileURL } = require('node:url');

(async () => {
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const { createServer } = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const { chromium } = require(process.env.BF_SMOKE_PLAYWRIGHT_MODULE || 'playwright');
  const cacheDir = await fs.mkdtemp(path.join(os.tmpdir(), 'bf-factory-views-browser-'));
  let vite, browser;
  try {
    vite = await createServer({root, cacheDir, configFile: false, logLevel: 'error',
      server: {host: '127.0.0.1', port: 0}});
    await vite.listen();
    const origin = vite.resolvedUrls.local[0];
    browser = await chromium.launch({headless: true});
    const page = await browser.newPage();
    const apiPaths = [];
    await page.route('**/*', async route => {
      const url = new URL(route.request().url());
      if (url.origin !== new URL(origin).origin) return route.abort();
      if (!url.pathname.startsWith('/api/')) return route.continue();
      apiPaths.push(url.pathname);
      const respond = json => route.fulfill({json});
      if (url.pathname === '/api/auth/login') return respond({token:'factory-view-fixture'});
      assert.equal(route.request().headers().authorization, 'Bearer factory-view-fixture');
      if (url.pathname === '/api/auth/me') return respond({userId:'viewer', workspaceId:'test', role:'Viewer'});
      if (url.pathname === '/api/projects') return respond([]);
      return route.fulfill({status: 404, json: {error:'Unexpected API route'}});
    });
    await page.goto(origin);
    assert.equal(await page.getByText('Factory model/view inventory', {exact:false}).count(), 0);
    await page.getByLabel('Tên đăng nhập').fill('viewer');
    await page.getByLabel('Mật khẩu').fill('fixture-only');
    await page.getByRole('button',{name:'Đăng nhập',exact:true}).click();
    await page.getByText('Factory model/view inventory (14)', {exact:true}).click();
    await page.getByRole('heading',{name:'FlowDefinition',exact:true}).waitFor();
    await page.getByRole('heading',{name:'PublicationReceipt',exact:true}).waitFor();
    assert.equal(await page.locator('details article').count(), 14);
    assert.deepEqual([...new Set(apiPaths)], ['/api/auth/login','/api/auth/me','/api/projects']);
    console.log('PASS: 14 definitions in actual Studio shell; no standalone API routes requested (session fixture).');
  } finally {
    if (browser) await browser.close();
    if (vite) await vite.close();
    await fs.rm(cacheDir, {recursive:true,force:true});
  }
})().catch(error => {console.error(error); process.exitCode = 1;});
