const assert = require('node:assert/strict');
const { mkdir } = require('node:fs/promises');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { studioChromium, launchStudioChromium, reportStudioSmokeFailure } = require('./studio-smoke-playwright.cjs');

const projects = [
  { id: 'crm', name: 'CRM acceptance', description: 'Relationships', entityCount: 1 },
  { id: 'other', name: 'Other acceptance', description: 'Catalog', entityCount: 2 },
];

async function signIn(page, url, mobile, username, password) {
  await page.goto(url);
  await page.getByLabel('Tên đăng nhập').fill(username);
  await page.getByLabel('Mật khẩu').fill(password);
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
  if (mobile) await page.getByRole('button', { name: 'Mở điều hướng', exact: true }).click();
  await page.locator('[data-tour="nav-projects"]').click();
}

async function verifyCatalog(page, viewport, evidence, isReal) {
  const rows = page.locator('.bf-project-catalog article');
  const search = page.getByRole('searchbox', { name: 'Tìm dự án' });
  await search.fill('  OTHER  ');
  assert.deepEqual(await rows.getByRole('heading').allTextContents(), ['Other acceptance']);
  await search.fill('does not match a project');
  await page.getByRole('heading', { name: 'Không tìm thấy dự án' }).waitFor();
  await page.getByRole('button', { name: 'Xóa bộ lọc' }).click();
  const order = page.getByRole('combobox', { name: 'Sắp xếp dự án' });
  await order.selectOption('entities');
  await rows.first().getByRole('heading', { name: isReal ? 'CRM acceptance' : 'Other acceptance' }).waitFor();
  assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), 'Projects page fits its viewport');
  if (evidence) await page.screenshot({ path: path.join(evidence, `projects-${viewport.width}.png`) });
}

async function createProject(page) {
  await page.getByRole('button', { name: 'Tạo project', exact: true }).first().click();
  const wizard = page.getByRole('dialog', { name: /Wizard khởi tạo/ });
  await wizard.getByLabel('Slug').fill('u03orders');
  await wizard.getByLabel('Tên ứng dụng').fill('U03 Orders');
  for (let step = 1; step < 5; step++) {
    await wizard.getByRole('button', { name: 'Tiếp tục', exact: true }).click();
  }
  const create = page.waitForResponse(response => response.request().method() === 'POST' && response.url().endsWith('/api/projects'));
  await wizard.getByRole('button', { name: 'Khởi tạo Project' }).click();
  assert.equal((await create).status(), 201);
  await wizard.waitFor({ state: 'hidden' });
  await page.getByRole('heading', { name: 'U03 Orders', exact: true }).waitFor();
  await page.reload();
  await page.locator('[data-tour="nav-projects"]').click();
  await page.getByRole('heading', { name: 'U03 Orders', exact: true }).waitFor();
}

async function verifyPermissionTableKeyboard(page, permissions, featureTab, evidence) {
  const scrollport = permissions.locator('.bf-data-table');
  const focused = () => scrollport.evaluate(element => document.activeElement === element);
  assert(await scrollport.evaluate(element => element.scrollWidth > element.clientWidth),
    'The fixture must put the permission scope outside the initial narrow scrollport');
  await featureTab.focus();
  for (let step = 0; step < 30 && !(await focused()); step++) await page.keyboard.press('Tab');
  assert(await focused(), 'Tab must reach the horizontally scrollable permission table');
  assert(await scrollport.evaluate(element => element.matches(':focus-visible') && getComputedStyle(element).outlineStyle !== 'none'),
    'The permission table must show keyboard focus');

  for (let step = 0; step < 10; step++) await page.keyboard.press('ArrowRight');
  await page.waitForFunction(element => element.scrollLeft > 0, await scrollport.elementHandle());
  const scope = permissions.getByRole('row', { name: /Viewer CRM\.LEADS\.LIST/ })
    .getByRole('cell', { name: 'workspace', exact: true });
  await scope.waitFor();
  await page.waitForFunction(element => {
    const { right } = element.getBoundingClientRect();
    return right <= element.closest('.bf-data-table').getBoundingClientRect().right + 1;
  }, await scope.elementHandle());
  assert.equal(await page.evaluate(() => window.scrollX), 0, 'Arrow keys scroll the table without scrolling the page sideways');
  if (evidence) await permissions.screenshot({ path: path.join(evidence, 'business-permissions-keyboard-390.png') });
  console.log('PASS permission-table keyboard scrolling at 390px');
}

async function verifyWorkbench(page, viewport, evidence) {
  await page.locator('article').filter({ has: page.getByRole('heading', { name: 'CRM acceptance', exact: true }) })
    .getByRole('button', { name: 'Open Studio' }).click();
  const featureTab = page.getByRole('tab', { name: 'Features & rules' });
  await featureTab.click();
  await page.getByRole('heading', { name: 'Business capabilities' }).waitFor();
  assert(await page.locator('.bf-workbench-feature-layout .summary-grid').evaluate(grid =>
    [...grid.children].every(card => card.getBoundingClientRect().right <= grid.getBoundingClientRect().right + 1)));
  assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), 'Workbench page fits its viewport');
  if (evidence) await page.screenshot({ path: path.join(evidence, `business-workbench-${viewport.width}.png`) });
  const rules = page.getByRole('region', { name: 'Business rules' });
  await rules.getByRole('heading', { name: 'LEAD_AMOUNT_MIN' }).waitFor();
  const permissions = page.getByRole('region', { name: 'Declared permissions' });
  await permissions.getByRole('cell', { name: 'CRM.LEADS.LIST' }).waitFor();
  if (evidence) {
    await rules.screenshot({ path: path.join(evidence, `business-rules-${viewport.width}.png`) });
    await permissions.screenshot({ path: path.join(evidence, `business-permissions-${viewport.width}.png`) });
  }
  if (viewport.width === 390) await verifyPermissionTableKeyboard(page, permissions, featureTab, evidence);
}

(async () => {
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const { createServer } = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const realApi = process.env.BF_SMOKE_URL && new URL(process.env.BF_SMOKE_URL);
  if (realApi) {
    assert(/^http:\/\/127\.0\.0\.1:\d+\/$/.test(realApi.href), 'Use a disposable loopback Control API');
    assert(process.env.BF_SMOKE_USERNAME && process.env.BF_SMOKE_PASSWORD, 'Disposable credentials required');
  }
  process.env.BF_STUDIO_API_PORT = realApi ? realApi.port : '1';
  const evidence = process.env.BF_SMOKE_EVIDENCE_DIR;
  if (evidence) await mkdir(evidence, { recursive: true });
  const vite = await createServer({ root, configFile: path.join(root, 'vite.config.ts'), logLevel: 'silent',
    cacheDir: 'node_modules/.vite-bf-support-projects', server: { host: '127.0.0.1', port: 0 } });
  let browser;
  try {
    await vite.listen();
    browser = await launchStudioChromium(studioChromium());
    for (const viewport of [{ width: 1440, height: 900 }, { width: 390, height: 844 }]) {
      const page = await browser.newPage({ viewport, reducedMotion: 'reduce' });
      page.setDefaultTimeout(12000);
      if (!realApi) {
        await page.route('**/api/auth/login', route => route.fulfill({ json: { token: 'catalog-fixture' } }));
        await page.route('**/api/auth/me', route => route.fulfill({ json: { userId: 'u1', workspaceId: 'w1', role: 'Editor' } }));
        await page.route('**/api/projects', route => route.fulfill({ json: projects }));
      }
      await signIn(page, vite.resolvedUrls.local[0], viewport.width < 1024,
        process.env.BF_SMOKE_USERNAME ?? 'fixture', process.env.BF_SMOKE_PASSWORD ?? 'fixture');
      await verifyCatalog(page, viewport, evidence, !!realApi);
      if (realApi && viewport.width === 1440) await createProject(page);
      if (realApi) await verifyWorkbench(page, viewport, evidence);
      console.log(`PASS Projects at ${viewport.width}px (${realApi ? 'real Control API' : 'API fixture'})`);
      await page.close();
    }
  } finally {
    await browser?.close();
    await vite.close();
  }
})().catch(reportStudioSmokeFailure);
