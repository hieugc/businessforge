const assert = require('node:assert/strict');
const path = require('node:path');
const { pathToFileURL } = require('node:url');

(async () => {
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const { createServer } = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const { studioChromium } = require('./studio-smoke-playwright.cjs');
  const chromium = studioChromium();

  process.env.BF_STUDIO_API_PORT = '1';
  const vite = await createServer({
    root,
    configFile: path.join(root, 'vite.config.ts'),
    logLevel: 'silent',
    server: { host: '127.0.0.1', port: 0 },
  });

  let browser;
  try {
    await vite.listen();
    const url = vite.resolvedUrls.local[0];
    browser = await chromium.launch({ headless: true });
    const page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
    page.setDefaultTimeout(10000);

    const projects = [];
    await page.route('**/api/auth/login', (r) => r.fulfill({ json: { token: 'editor-token' } }));
    await page.route('**/api/auth/me', (r) =>
      r.fulfill({ json: { userId: 'ed-1', workspaceId: 'ws-1', role: 'Editor' } }),
    );
    await page.route('**/api/projects', (r) => {
      if (r.request().method() === 'POST') {
        const body = r.request().postDataJSON();
        const created = {
          id: body.slug,
          slug: body.slug,
          name: body.name,
          description: body.description ?? '',
          entityCount: 1,
        };
        projects.push(created);
        return r.fulfill({ status: 201, json: created });
      }
      return r.fulfill({ json: projects });
    });
    await page.route('**/api/projects/*/revisions', (r) => {
      const body = r.request().postDataJSON();
      return r.fulfill({
        status: 201,
        json: { id: 'rev-1', projectId: 'orders-app', digest: body.digest, canonicalSnapshot: body.canonicalSnapshot, createdAt: new Date().toISOString() },
      });
    });

    await page.goto(url);
    await page.getByLabel('Tên đăng nhập').fill('editor');
    await page.getByLabel('Mật khẩu').fill('pass');
    await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
    await page.getByRole('button', { name: 'Đăng xuất', exact: true }).waitFor();

    // Navigate to Projects: wizard card must NOT be inline; open via "Tạo project" modal
    await page.locator('[data-tour="nav-projects"]').click();
    await page.locator('dialog[open]').waitFor({ state: 'detached' });
    await page.getByRole('button', { name: 'Tạo project', exact: true }).first().click();
    const dialog = page.locator('dialog[open]');
    await dialog.waitFor();

    // Verify modal is centered in 1440x900 viewport
    const box = await dialog.boundingBox();
    assert.ok(box, 'Expected dialog boundingBox');
    assert.ok(Math.abs(box.x + box.width / 2 - 720) < 20, `Modal not horizontally centered: ${JSON.stringify(box)}`);
    assert.ok(Math.abs(box.y + box.height / 2 - 450) < 20, `Modal not vertically centered: ${JSON.stringify(box)}`);

    // Type draft, press Escape, reopen and verify state was reset
    await dialog.locator('#wiz-slug').fill('stale-draft');
    await page.keyboard.press('Escape');
    await page.locator('dialog[open]').waitFor({ state: 'detached' });
    await page.getByRole('button', { name: 'Tạo project', exact: true }).first().click();
    await dialog.waitFor();
    assert.equal(await dialog.locator('#wiz-slug').inputValue(), '');

    const wiz = dialog.getByRole('region', { name: /Wizard khởi tạo ứng dụng/i });
    await wiz.waitFor();

    await wiz.locator('#wiz-slug').fill('orders-app');
    await wiz.locator('#wiz-name').fill('Orders App');
    await wiz.getByRole('button', { name: 'Tiếp tục', exact: true }).click();

    await wiz.locator('#wiz-entity').fill('Order');
    await wiz.getByRole('button', { name: 'Tiếp tục', exact: true }).click();

    await wiz.getByLabel(/Bật Create Command/i).check();
    await wiz.getByRole('button', { name: 'Tiếp tục', exact: true }).click();

    // Step 4: Architecture Profile
    await wiz.getByRole('button', { name: 'Tiếp tục', exact: true }).click();

    // Step 5: Review & Create
    await wiz.getByText(/Project:\s*orders-app/i).waitFor();
    const postPromise = page.waitForResponse(
      (r) => r.request().method() === 'POST' && r.url().endsWith('/api/projects'),
    );
    await wiz.getByRole('button', { name: 'Khởi tạo Project', exact: true }).click();
    const res = await postPromise;
    assert.equal(res.status(), 201);
    assert.equal(projects.length, 1);
    assert.equal(projects[0].slug, 'orders-app');
    await page.locator('dialog[open]').waitFor({ state: 'detached' });
    await page.getByRole('heading', { name: /Orders App/i }).waitFor();

    // Return to Projects catalog and verify shared Edit mode opens the modal with prefilled read-only slug
    await page.locator('[data-tour="nav-projects"]').click();
    await page.getByRole('button', { name: 'Chỉnh sửa', exact: true }).first().click();
    await dialog.waitFor();
    await dialog.getByRole('heading', { name: /Chỉnh sửa cục bộ \(phiên\): Orders App/i }).waitFor();
    assert.equal(await dialog.locator('#wiz-slug').inputValue(), 'orders-app');
    assert.equal(await dialog.locator('.bf-process-stage').count(), 5);
    await page.keyboard.press('Escape');
    await page.locator('dialog[open]').waitFor({ state: 'detached' });

    console.log('PASS: ONB-T03 OnboardingWizard Process Panel create & edit modal verified (orders-app 201).');
  } finally {
    await browser?.close();
    await vite.close();
  }
})().catch((err) => {
  console.error(err);
  process.exitCode = 1;
});
