const assert = require('node:assert/strict');
const path = require('node:path');
const {pathToFileURL} = require('node:url');
const {createServer: createHttpServer} = require('node:http');
const {once} = require('node:events');

(async () => {
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const {createServer} = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const {chromium} = require(process.env.BF_SMOKE_PLAYWRIGHT_MODULE || 'playwright');
  process.env.BF_STUDIO_API_PORT = '1';
  const vite = await createServer({root, configFile:path.join(root,'vite.config.ts'), logLevel:'silent', server:{host:'127.0.0.1',port:0}});
  let browser;
  try {
    await vite.listen();
    const url = vite.resolvedUrls.local[0];
    const outage = await fetch(url + 'api/auth/login', {method:'POST', body:'{}', headers:{'content-type':'application/json'}});
    assert.equal(outage.status, 503);
    assert.equal((await outage.json()).code,'SERVICE_UNAVAILABLE');
    browser = await chromium.launch({headless:true});
    const page = await browser.newPage({viewport:{width:360,height:740}, colorScheme:'dark'});
    await page.goto(url);
    await page.getByLabel('Tên đăng nhập').fill('fixture-admin');
    await page.getByLabel('Mật khẩu').fill('fixture-pass');
    await page.getByLabel('Ngôn ngữ').selectOption('en');
    assert.equal(await page.getByLabel('Username').inputValue(), 'fixture-admin');
    assert.equal(await page.getByLabel('Password').inputValue(), 'fixture-pass');
    assert.equal(await page.locator('html').getAttribute('lang'),'en');
    assert.equal(await page.locator('html').getAttribute('data-theme'),'dark');
    await page.emulateMedia({colorScheme:'light'});
    await page.locator('html[data-theme="light"]').waitFor();
    await page.getByLabel('Theme').selectOption('dark');
    await page.getByRole('button',{name:'Sign in',exact:true}).click();
    await page.getByText('The sign-in service is unavailable. Please try again.').waitFor();
    await page.route('**/api/auth/login', route => route.fulfill({json:{token:'fixture'}}));
    await page.route('**/api/auth/me', route => route.fulfill({json:{userId:'fixture',workspaceId:'fixture',role:'Admin'}}));
    await page.route('**/api/projects', route => route.fulfill({json:[]}));
    await page.getByLabel('Password').fill('fixture-pass');
    await page.getByRole('button',{name:'Sign in',exact:true}).click();
    await page.getByRole('button',{name:'Open navigation',exact:true}).click();
    await page.getByRole('button',{name:'Sign out',exact:true}).waitFor();
    await page.keyboard.press('Escape');
    await page.getByRole('dialog').waitFor({state:'hidden'});
    await page.getByLabel('Language').selectOption('vi');
    await page.getByRole('button',{name:'Mở điều hướng',exact:true}).click();
    await page.getByRole('button',{name:'Đăng xuất',exact:true}).waitFor();
    await page.keyboard.press('Escape');
    await page.getByRole('dialog').waitFor({state:'hidden'});
    await page.reload();
    await page.getByLabel('Ngôn ngữ').waitFor();
    assert.equal(await page.getByLabel('Giao diện').inputValue(),'dark');
    assert.equal(await page.locator('html').getAttribute('data-theme'),'dark');
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth),true);
    const stalled = createHttpServer(() => {});
    stalled.listen(0, '127.0.0.1');
    await once(stalled, 'listening');
    process.env.BF_STUDIO_API_PORT = String(stalled.address().port);
    const timeoutVite = await createServer({root,configFile:path.join(root,'vite.config.ts'),logLevel:'silent',server:{host:'127.0.0.1',port:0}});
    try {
      await timeoutVite.listen();
      const timeout = await fetch(timeoutVite.resolvedUrls.local[0] + 'api/auth/login',
        {method:'POST',signal:AbortSignal.timeout(15000)});
      assert.equal(timeout.status,504);
      assert.equal((await timeout.json()).code,'SERVICE_UNAVAILABLE');
    } finally {
      stalled.closeAllConnections();
      stalled.close();
      await timeoutVite.close();
    }
    console.log('PASS: 503/504 proxy outage, VI/EN, light/dark/system, live session, reload and 360px viewport');
  } finally {
    await browser?.close();
    await vite.close();
  }
})().catch(error => {console.error(error);process.exitCode=1});
