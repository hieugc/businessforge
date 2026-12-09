const assert = require('node:assert/strict');
const path = require('node:path');
const {pathToFileURL} = require('node:url');

(async () => {
  const target = new URL(process.env.BF_TEMPLATE_BROWSER_API);
  assert.ok(target.protocol === 'http:' && target.hostname === '127.0.0.1' && target.port &&
    !target.username && !target.password && !target.search && !target.hash && target.pathname === '/');
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const {createServer} = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const {chromium} = require(process.env.BF_SMOKE_PLAYWRIGHT_MODULE || 'playwright');
  const vite = await createServer({root, configFile:false, logLevel:'error',
    server:{host:'127.0.0.1', port:0, proxy:{'/api':target.origin}}});
  let browser;
  try {
    await vite.listen();
    browser = await chromium.launch({headless:true});
    const page = await browser.newPage();
    let writes = 0;
    page.on('request', request => {
      if (new URL(request.url()).pathname === '/api/templates' && request.method() === 'POST') writes++;
    });
    await page.goto(vite.resolvedUrls.local[0]);
    await page.getByLabel('Tên đăng nhập').fill(process.env.BF_TEMPLATE_BROWSER_USER);
    await page.getByLabel('Mật khẩu').fill(process.env.BF_TEMPLATE_BROWSER_PASSWORD);
    await page.getByRole('button',{name:'Đăng nhập',exact:true}).click();
    await page.getByText('Danh mục Template',{exact:true}).click();
    await page.getByRole('list',{name:'Danh sách Template'}).getByText('Read-only lookup',{exact:true}).waitFor();
    await page.getByLabel('Name',{exact:true}).fill('  ');
    await page.getByLabel('Version',{exact:true}).fill('1.0.0');
    await page.getByRole('button',{name:'Create',exact:true}).click();
    await page.getByText('Name is required.',{exact:true}).waitFor();
    assert.equal(writes,0);
    console.log('PASS: native Studio login, real PostgreSQL catalog and client validation before POST.');
  } finally {
    if (browser) await browser.close();
    await vite.close();
  }
})().catch(error => {
  let message = String(error);
  if (process.env.BF_TEMPLATE_BROWSER_PASSWORD) message = message.replaceAll(process.env.BF_TEMPLATE_BROWSER_PASSWORD, '[redacted]');
  console.error(message);
  process.exitCode = 1;
});
