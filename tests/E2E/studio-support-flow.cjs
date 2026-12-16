const assert = require('node:assert/strict');
const { mkdir } = require('node:fs/promises');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { studioChromium, launchStudioChromium, reportStudioSmokeFailure } = require('./studio-smoke-playwright.cjs');

async function openFlow(page, url, { mobile, viewer = false }) {
  await page.goto(url);
  const username = page.getByLabel('Tên đăng nhập');
  await username.or(page.locator('[data-tour="preferences"]')).first().waitFor();
  if (await username.isVisible()) {
    await username.fill(viewer ? process.env.BF_SMOKE_VIEWER_USERNAME : process.env.BF_SMOKE_USERNAME);
    await page.getByLabel('Mật khẩu').fill(process.env.BF_SMOKE_PASSWORD);
    await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
  }
  if (mobile) await page.getByRole('button', { name: 'Mở điều hướng' }).click();
  await page.locator('[data-tour="nav-projects"]').click();
  await page.locator('article').filter({ has: page.locator('code').filter({ hasText: /^crm$/ }) })
    .getByRole('button', { name: 'Open Studio' }).click();
  await page.getByRole('tab', { name: /Đối chiếu/ }).click();
  await page.getByRole('button', { name: 'Flow', exact: true }).click();
  return page.getByRole('button', { name: 'Chỉnh sửa Flow', exact: true });
}

async function request(page, dialog, action, status) {
  const response = page.waitForResponse(result => result.request().method() === 'POST' &&
    new URL(result.url()).pathname === '/api/projects/crm/flows/' + action);
  await dialog.getByRole('button', { name: action === 'validate' ? 'Validate Flow' : 'Simulate Flow', exact: true }).click();
  const result = await response;
  assert.equal(result.status(), status);
  return result.json();
}

async function verifyCanvasBounds(page, count) {
  await page.waitForFunction(expected => {
    const canvas = document.querySelector('.bf-flow-canvas');
    const bounds = canvas?.getBoundingClientRect();
    const nodes = Array.from(canvas?.querySelectorAll('.react-flow__node') ?? []);
    return bounds && nodes.length === expected && nodes.every(node => {
      const box = node.getBoundingClientRect();
      const margin = 6;
      return box.width > 0 && box.height > 0 && box.top >= bounds.top + margin && box.left >= bounds.left + margin &&
        box.bottom <= bounds.bottom - margin && box.right <= bounds.right - margin;
    });
  }, count, { timeout: 4000 }).catch(async error => {
    const geometry = await page.locator('.bf-flow-canvas').evaluate(canvas => ({
      canvas: canvas.getBoundingClientRect().toJSON(),
      viewport: canvas.querySelector('.react-flow__viewport')?.style.transform,
      nodes: Array.from(canvas.querySelectorAll('.react-flow__node'), node => ({
        id: node.getAttribute('data-id'), bounds: node.getBoundingClientRect().toJSON(),
      })),
    }));
    throw new Error('Flow nodes are outside the canvas: ' + JSON.stringify(geometry), { cause: error });
  });
}

async function verifyEditor(page, url, width, directory) {
  const mobile = width < 1024;
  await page.emulateMedia({ colorScheme: mobile ? 'dark' : 'light' });
  const opener = await openFlow(page, url, { mobile });
  await opener.click();
  const dialog = page.getByRole('dialog', { name: 'Chỉnh sửa Flow' });
  const palette = dialog.getByRole('complementary', { name: 'Thư viện khối' });
  await palette.waitFor();
  await dialog.locator(mobile ? '.react-flow.dark' : '.react-flow.light').waitFor();
  await verifyCanvasBounds(page, 1);
  const trace = dialog.getByRole('region', { name: 'Kết quả mô phỏng' });
  await request(page, dialog, 'simulate', 422);
  await trace.getByText('Flow requires at least one End node.', { exact: true }).waitFor();

  await palette.getByRole('button', { name: '+ If', exact: true }).click();
  await dialog.getByLabel('Toán hạng trái').fill('total');
  await dialog.getByLabel('Toán hạng phải').fill('10');
  await dialog.getByRole('button', { name: 'Áp dụng điều kiện' }).click();
  if (directory) {
    await dialog.getByRole('complementary', { name: 'Condition inspector' })
      .screenshot({ path: path.join(directory, `flow-inspector-${width}.png`) });
  }
  for (let i = 0; i < 2; i++) await palette.getByRole('button', { name: '+ End', exact: true }).click();
  await verifyCanvasBounds(page, 4);
  await palette.getByText('Nối khối bằng bàn phím', { exact: true }).click();
  async function connect(source, target, branch) {
    await palette.getByLabel('Nhánh nối').selectOption(branch);
    await palette.getByLabel('Khối nguồn').selectOption(source);
    await palette.getByLabel('Khối đích').selectOption(target);
    await palette.getByRole('button', { name: 'Nối khối', exact: true }).press('Enter');
  }
  await connect('node-start', 'node-if-2', 'default');
  await connect('node-if-2', 'node-end-3', 'true');
  await connect('node-if-2', 'node-end-4', 'false');
  assert.equal((await request(page, dialog, 'validate', 200)).valid, true);
  const simulation = await request(page, dialog, 'simulate', 200);
  const expected = ['node-start', 'node-if-2', 'node-end-4'];
  assert.deepEqual(simulation.trace, expected);
  assert.equal(simulation.branchTaken, 'false');
  await trace.getByText('Completed', { exact: true }).waitFor();
  assert.deepEqual(await trace.locator('li[data-node-id]').evaluateAll(items =>
    items.map(item => item.getAttribute('data-node-id'))), expected);
  await dialog.locator('.react-flow__node[data-id="node-if-2"]').click();
  await dialog.getByRole('complementary', { name: 'Condition inspector' }).waitFor();
  await verifyCanvasBounds(page, 4);
  assert(await dialog.locator('.bf-flow-workspace').evaluate(board => board.scrollWidth <= board.clientWidth + 1));
  if (directory) {
    await dialog.screenshot({ path: path.join(directory, `flow-editor-${width}.png`) });
    await dialog.locator('.bf-flow-canvas').screenshot({ path: path.join(directory, `flow-canvas-${width}.png`) });
    await trace.screenshot({ path: path.join(directory, `flow-trace-${width}.png`) });
  }

  await page.keyboard.press('Escape');
  await dialog.getByText('Bỏ thay đổi chưa áp dụng?', { exact: true }).waitFor();
  await dialog.getByRole('button', { name: 'Tiếp tục chỉnh', exact: true }).click();
  await dialog.getByRole('button', { name: 'Áp dụng vào bản nháp', exact: true }).click();
  await dialog.getByRole('alert').filter({ hasText: 'Bản nháp này chưa thể lưu vào revision.' }).waitFor();
  assert(await page.getByText('Saved revision', { exact: true }).isVisible());
  await dialog.getByRole('button', { name: 'Giữ bản xem thử trong phiên', exact: true }).click();
  await dialog.waitFor({ state: 'hidden' });
  assert(await opener.evaluate(element => element === document.activeElement));
  await opener.click();
  await dialog.getByRole('button', { name: 'Validate Flow', exact: true }).waitFor();
  assert.equal((await request(page, dialog, 'validate', 200)).valid, true);
  await page.keyboard.press('Escape');
  await dialog.waitFor({ state: 'hidden' });
  await page.reload();
  await openFlow(page, url, { mobile });
  await page.getByText('Chưa có Flow trong bản nháp Project.', { exact: true }).waitFor();
}

async function verifySavedFlow(browser, url, directory) {
  const editor = await browser.newPage({ viewport: { width: 390, height: 844 } });
  editor.setDefaultTimeout(8000);
  const opener = await openFlow(editor, url, { mobile: true });
  await opener.click();
  const dialog = editor.getByRole('dialog', { name: 'Chỉnh sửa Flow' });
  const palette = dialog.getByRole('complementary', { name: 'Thư viện khối' });
  await palette.getByRole('button', { name: '+ If', exact: true }).click();
  await dialog.getByLabel('Toán hạng trái').fill('eligible');
  await dialog.getByLabel('Toán tử').selectOption('==');
  await dialog.getByLabel('Toán hạng phải').fill('true');
  await dialog.getByRole('button', { name: 'Áp dụng điều kiện' }).click();
  for (let i = 0; i < 2; i++) await palette.getByRole('button', { name: '+ End', exact: true }).click();
  await palette.getByText('Nối khối bằng bàn phím', { exact: true }).click();
  const links = [['node-start', 'node-if-2', 'default'], ['node-if-2', 'node-end-3', 'true'], ['node-if-2', 'node-end-4', 'false']];
  for (const [source, target, branch] of links) {
    await palette.getByLabel('Nhánh nối').selectOption(branch);
    await palette.getByLabel('Khối nguồn').selectOption(source);
    await palette.getByLabel('Khối đích').selectOption(target);
    await palette.getByRole('button', { name: 'Nối khối', exact: true }).press('Enter');
  }
  const revisionPath = '/api/projects/crm/revisions';
  const isCommit = request => request.method() === 'POST' && new URL(request.url()).pathname === revisionPath;
  let commitCount = 0;
  editor.on('request', request => { if (isCommit(request)) commitCount++; });
  await dialog.getByRole('button', { name: 'Áp dụng vào bản nháp', exact: true }).click();
  await dialog.waitFor({ state: 'hidden' });
  await editor.getByText('Unsaved changes', { exact: true }).waitFor();
  assert.equal(commitCount, 0);
  const completed = editor.waitForResponse(response => isCommit(response.request()));
  await editor.getByRole('button', { name: 'Save revision', exact: true }).click();
  const response = await completed;
  assert.equal(response.status(), 201, await response.text());
  const revision = await response.json();
  const flows = JSON.parse(revision.canonicalSnapshot).businessFlows;
  assert(flows.some(flow => flow.id === 'reference-flow'));
  const storedFlow = flows.find(flow => flow.id === 'studio-flow');
  assert.deepEqual(storedFlow.edges.map(({ from, to, branch }) => [from, to, branch]), links.map(([from, to, branch]) => [from, to, branch === 'default' ? 'next' : branch]));
  assert.deepEqual(storedFlow.inputs, [{ id: 'eligible', type: 'bool' }]);
  assert.equal(commitCount, 1);
  const bearer = await editor.evaluate(() => JSON.parse(sessionStorage.getItem('bf.studio.session')).token);
  const stale = await editor.request.post(new URL(revisionPath, url).href, {
    headers: { Authorization: 'Bearer ' + bearer }, data: response.request().postDataJSON(),
  });
  assert.equal(stale.status(), 409);
  await editor.reload();
  await openFlow(editor, url, { mobile: true });
  await opener.click();
  await dialog.locator('.react-flow__node[data-id="node-end-4"]').waitFor();
  assert.equal((await request(editor, dialog, 'simulate', 200)).branchTaken, 'false');
  if (directory) await dialog.screenshot({ path: path.join(directory, 'saved-flow-editor-390.png') });
  await dialog.getByRole('button', { name: 'Áp dụng vào bản nháp', exact: true }).click();
  await dialog.waitFor({ state: 'hidden' });
  assert(await editor.getByRole('button', { name: 'Save revision', exact: true }).isDisabled());

  const viewer = await browser.newPage({ viewport: { width: 1440, height: 900 } });
  const viewerOpener = await openFlow(viewer, url, { mobile: false, viewer: true });
  await viewer.locator('.bf-graph-preview .react-flow__node[data-id="node-end-4"]').waitFor();
  assert.equal(await viewerOpener.count(), 0);
  assert(await viewer.getByRole('button', { name: 'Save revision', exact: true }).count() === 0);
  if (directory) await viewer.locator('.bf-graph-preview').screenshot({ path: path.join(directory, 'saved-flow-viewer-1440.png') });
  console.log('PASS real persisted Flow editor and read-only viewer reload');
}

(async () => {
  const api = new URL(process.env.BF_SMOKE_URL);
  assert(/^http:\/\/127\.0\.0\.1:\d+\/$/.test(api.href), 'Use a disposable loopback Control API');
  const directory = process.env.BF_SMOKE_EVIDENCE_DIR;
  if (directory) await mkdir(directory, { recursive: true });
  process.env.BF_STUDIO_API_PORT = api.port;
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const { createServer } = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const vite = await createServer({ root, logLevel: 'silent', cacheDir: 'node_modules/.vite-bf-support-flow',
    server: { host: '127.0.0.1', port: 0, hmr: false, watch: null } });
  let browser;
  try {
    await vite.listen();
    browser = await launchStudioChromium(studioChromium());
    if (process.env.BF_SMOKE_PERSIST_FLOW === '1') {
      await verifySavedFlow(browser, vite.resolvedUrls.local[0], directory);
      return;
    }
    for (const width of [1440, 390]) {
      const page = await browser.newPage({ viewport: { width, height: width === 390 ? 844 : 900 } });
      page.setDefaultTimeout(12000);
      await verifyEditor(page, vite.resolvedUrls.local[0], width, directory);
      await page.close();
    }
    const viewer = await browser.newPage({ viewport: { width: 390, height: 844 } });
    viewer.setDefaultTimeout(12000);
    const viewerOpener = await openFlow(viewer, vite.resolvedUrls.local[0], { mobile: true, viewer: true });
    await viewer.getByText('Chưa có Flow trong bản nháp Project.', { exact: true }).waitFor();
    assert.equal(await viewerOpener.count(), 0);
    console.log('PASS real transient Flow at 1440/390, API 422/200, ordered branch trace, focus and Viewer');
  } finally {
    await browser?.close();
    await vite.close();
  }
})().catch(reportStudioSmokeFailure);
