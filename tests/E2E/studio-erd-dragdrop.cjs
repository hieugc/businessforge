const assert = require('node:assert/strict');
const { mkdir } = require('node:fs/promises');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const manifest = require('../../business/projects/crm.json');
const { studioChromium, launchStudioChromium, reportStudioSmokeFailure } = require('./studio-smoke-playwright.cjs');

async function useFixture(page) {
  const savedPayloads = [];
  let currentManifest = JSON.stringify(manifest);
  let revisionId = 'rev-1';
  await page.route((url) => url.pathname.startsWith('/api/'), async (route) => {
    const { pathname } = new URL(route.request().url());
    const method = route.request().method();
    if (pathname === '/api/auth/login') return route.fulfill({ json: { token: 'erd-e2e-token' } });
    if (pathname === '/api/auth/me') {
      return route.fulfill({ json: { workspaceId: 'workspace-a', userId: 'editor-a', role: 'Editor' } });
    }
    if (pathname === '/api/projects') {
      return route.fulfill({
        json: [{ id: 'crm', name: 'CRM acceptance', entityCount: JSON.parse(currentManifest).entities.length }],
      });
    }
    if (pathname === '/api/projects/crm/manifest' && method === 'GET') {
      return route.fulfill({
        json: {
          projectId: 'crm',
          revisionId,
          digest: 'a'.repeat(64),
          schemaVersion: '1.0',
          canonicalSnapshot: currentManifest,
        },
      });
    }
    if (pathname === '/api/projects/crm/revisions' && method === 'POST') {
      const body = route.request().postDataJSON();
      savedPayloads.push(body);
      currentManifest = body.canonicalSnapshot;
      revisionId = `rev-${savedPayloads.length + 1}`;
      return route.fulfill({
        status: 201,
        json: { revisionId, digest: 'b'.repeat(64), canonicalSnapshot: currentManifest },
      });
    }
    if (pathname.startsWith('/api/projects/crm/')) return route.fulfill({ json: [] });
    return route.fulfill({ status: 404 });
  });
  return { savedPayloads };
}

async function loginAndOpenEntityDesigner(page, url) {
  await page.goto(url);
  await page.getByLabel('Tên đăng nhập').fill('editor');
  await page.getByLabel('Mật khẩu').fill('password');
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
  await page.getByRole('button', { name: 'CRM acceptance' }).first().click();
  await page.getByLabel('Interactive ERD Canvas').waitFor();
}

async function dragTemplateToCanvas(page, templateLabel) {
  const card = page.locator(`.bf-erd-template-card[aria-label="${templateLabel}"]`);
  const canvas = page.getByLabel('Interactive ERD Canvas');
  await card.waitFor();
  const dataTransfer = await page.evaluateHandle(() => new DataTransfer());
  await card.dispatchEvent('dragstart', { dataTransfer });
  await canvas.dispatchEvent('dragover', { dataTransfer });
  await canvas.dispatchEvent('drop', { dataTransfer });
}

async function verifyErdViewport(page, viewport, evidence, savedPayloads) {
  await page.locator('.bf-workflow-stage-bar').waitFor();
  await page.getByText('Đã lưu', { exact: true }).waitFor();

  // Open Figma/draw.io-style full-screen ERD workspace
  await page.getByRole('button', { name: 'Mở toàn màn hình', exact: true }).click();
  const fullDialog = page.getByRole('dialog', { name: 'Thiết kế thực thể & ERD — Không gian toàn màn hình', exact: true });
  await fullDialog.waitFor();

  if (viewport.width >= 1024) {
    await dragTemplateToCanvas(page, 'Mục danh mục');
  } else {
    const card = fullDialog.locator('.bf-erd-template-card[aria-label="Mục danh mục"]');
    await card.getByRole('button', { name: '+ Thêm', exact: true }).click();
  }

  const createdNode = fullDialog.locator('[data-erd-entity="CatalogItem"]');
  await createdNode.waitFor();
  await createdNode.getByText('Code', { exact: true }).waitFor();
  if (evidence) await page.screenshot({ path: path.join(evidence, `erd-designer-${viewport.width}.png`), fullPage: true, animations: 'disabled' });

  // Exit full-screen back to Studio shell and verify draft state + traceability
  await fullDialog.getByRole('button', { name: 'Thu gọn', exact: true }).first().click();
  await fullDialog.waitFor({ state: 'hidden' });
  await page.getByText('Chưa lưu', { exact: true }).waitFor();

  // Open ObjectTraceabilityDrawer and verify live context traceability
  await page.getByRole('button', { name: 'Truy vết', exact: true }).click();
  const traceDialog = page.getByRole('dialog', { name: 'Truy vết ngữ cảnh Studio', exact: true });
  await traceDialog.waitFor();
  await traceDialog.getByText('CRM acceptance', { exact: true }).waitFor();
  await traceDialog.getByText('Chưa lưu', { exact: true }).waitFor();
  await page.keyboard.press('Escape');
  await traceDialog.waitFor({ state: 'hidden' });

  // Save revision and verify persisted snapshot contains CatalogItem with Code unique=true
  await page.getByRole('button', { name: 'Save revision', exact: true }).click();
  await page.getByText('Đã lưu', { exact: true }).waitFor();
  assert.equal(savedPayloads.length, 1);
  const parsed = JSON.parse(savedPayloads[0].canonicalSnapshot);
  const catalogEntity = parsed.entities.find((e) => e.name === 'CatalogItem');
  assert.ok(catalogEntity, 'Saved manifest must include CatalogItem');
  assert.equal(catalogEntity.fields.find((f) => f.name === 'Code')?.unique, true);

  assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true);
}

(async () => {
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const { createServer } = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const chromium = studioChromium();
  process.env.BF_STUDIO_API_PORT = '1';
  const vite = await createServer({
    root,
    configFile: path.join(root, 'vite.config.ts'),
    cacheDir: 'node_modules/.vite-bf-erd-dragdrop',
    logLevel: 'error',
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
      page.on('pageerror', (error) => { throw error; });
      page.setDefaultTimeout(12000);
      const { savedPayloads } = await useFixture(page);
      await loginAndOpenEntityDesigner(page, vite.resolvedUrls.local[0]);
      await verifyErdViewport(page, viewport, evidence, savedPayloads);
      console.log(`PASS ERD drag-and-drop & traceability at ${viewport.width}px`);
      await page.close();
    }
  } finally {
    await browser?.close();
    await vite.close();
  }
})().catch(reportStudioSmokeFailure);
