const assert = require('node:assert/strict');
const { mkdir } = require('node:fs/promises');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { studioChromium, launchStudioChromium, reportStudioSmokeFailure } = require('./studio-smoke-playwright.cjs');

async function signIn(page, url, username, password, compact) {
  await page.goto(url);
  await page.getByLabel('Tên đăng nhập').fill(username);
  await page.getByLabel('Mật khẩu').fill(password);
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
  if (compact) await page.getByRole('button', { name: 'Mở điều hướng' }).click();
  await openProject(page);
}

async function openProject(page) {
  await page.locator('[data-tour="nav-projects"]').click();
  await page.locator('article').filter({ has: page.locator('code').filter({ hasText: /^crm$/ }) })
    .getByRole('button', { name: 'Open Studio' }).click();
  await page.getByRole('heading', { name: 'Entities', exact: true }).waitFor();
}

async function verifyErd(page, width, directory) {
  await page.getByRole('tab', { name: '2. Đối chiếu mô hình' }).click();
  const palette = page.getByRole('region', { name: 'Entity palette' });
  const search = palette.getByRole('searchbox', { name: 'Find entities' });
  await search.fill('  lead  ');
  const entity = palette.getByRole('option', { name: 'Lead' });
  await entity.focus();
  assert.equal(await palette.getByRole('option').count(), 1);
  await page.keyboard.press('Enter');
  const id = await entity.getAttribute('data-node-id');
  assert(id);
  await page.locator('.react-flow__node.selected').and(page.locator(`[data-id="${id}"]`)).waitFor();
  const inspector = page.getByRole('complementary', { name: 'Impact and pinned source inspector' });
  await inspector.waitFor();
  await search.fill('');
  assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
  if (directory) {
    await page.screenshot({ path: path.join(directory, `erd-${width}.png`) });
    await inspector.screenshot({ path: path.join(directory, `erd-inspector-${width}.png`) });
  }
  return id;
}

async function addPersistedRelationship(page) {
  await page.getByRole('tab', { name: '1. Thiết kế' }).click();
  const form = page.locator('.relationship-form');
  await form.getByLabel('Name', { exact: true }).fill('AdditionalContacts');
  await form.getByLabel('Foreign key').fill('MissingFk');
  const add = form.getByRole('button', { name: 'Add relationship' });
  await add.click();
  await page.getByRole('alert').filter({ hasText: 'Foreign key' }).waitFor();
  const save = page.getByRole('button', { name: 'Save revision', exact: true });
  assert(await save.isDisabled());
  await form.getByLabel('From', { exact: true }).selectOption('Lead');
  await form.getByLabel('To', { exact: true }).selectOption('Contact');
  await form.getByLabel('Foreign key').fill('LeadId');
  await form.getByLabel('Inverse name').fill('AdditionalLead');
  await add.click();
  await page.getByText('Relationship graph · 2 links', { exact: true }).waitFor();
  const committed = page.waitForResponse(response => response.request().method() === 'POST' &&
    new URL(response.url()).pathname === '/api/projects/crm/revisions');
  await save.click();
  const response = await committed;
  assert.equal(response.status(), 201, await response.text());
  await page.getByText('Saved revision', { exact: true }).waitFor();
}

(async () => {
  const api = new URL(process.env.BF_SMOKE_URL);
  assert(/^http:\/\/127\.0\.0\.1:\d+\/$/.test(api.href), 'Use a disposable loopback Control API');
  const { BF_SMOKE_USERNAME: editor, BF_SMOKE_VIEWER_USERNAME: viewer, BF_SMOKE_PASSWORD: password,
    BF_SMOKE_EVIDENCE_DIR: directory } = process.env;
  assert(editor && viewer && password, 'Disposable Editor and Viewer credentials required');
  if (directory) await mkdir(directory, { recursive: true });
  process.env.BF_STUDIO_API_PORT = api.port;
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const { createServer } = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const vite = await createServer({ root, logLevel: 'silent', cacheDir: 'node_modules/.vite-bf-support-entities',
    server: { host: '127.0.0.1', port: 0 } });
  let browser;
  try {
    await vite.listen();
    browser = await launchStudioChromium(studioChromium());
    const desktop = await browser.newPage({ viewport: { width: 1440, height: 900 }, reducedMotion: 'reduce' });
    desktop.setDefaultTimeout(12000);
    const url = vite.resolvedUrls.local[0];
    await signIn(desktop, url, editor, password, false);
    const initialId = await verifyErd(desktop, 1440, directory);
    assert(await desktop.getByRole('button', { name: 'Save revision', exact: true }).isDisabled());
    await addPersistedRelationship(desktop);
    const mobile = await browser.newPage({ viewport: { width: 390, height: 844 }, reducedMotion: 'reduce' });
    mobile.setDefaultTimeout(12000);
    await signIn(mobile, url, viewer, password, true);
    await mobile.getByText('AdditionalContacts', { exact: true }).waitFor();
    assert.equal(await mobile.getByRole('button', { name: 'Add relationship' }).count(), 0);
    assert.equal(await verifyErd(mobile, 390, directory), initialId);
    console.log('PASS real Entities/ERD at 1440/390, foreign key guard, persisted relationship and stable graph selection');
  } finally {
    await browser?.close();
    await vite.close();
  }
})().catch(reportStudioSmokeFailure);
