const assert = require('node:assert/strict');
const path = require('node:path');
const { pathToFileURL } = require('node:url');

(async () => {
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const { createServer } = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const { chromium } = require(process.env.BF_SMOKE_PLAYWRIGHT_MODULE || 'playwright');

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

    await page.route('**/api/auth/login', (r) => r.fulfill({ json: { token: 'tour-token' } }));
    await page.route('**/api/auth/me', (r) =>
      r.fulfill({ json: { userId: 'u-1', workspaceId: 'ws-1', role: 'Admin' } }),
    );
    await page.route('**/api/projects', (r) => r.fulfill({ json: [] }));

    await page.goto(url);
    await page.getByLabel('Tên đăng nhập').fill('admin');
    await page.getByLabel('Mật khẩu').fill('pass');
    await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
    await page.getByRole('button', { name: 'Đăng xuất', exact: true }).waitFor();

    // Launch Driver.js User Onboarding Tour in VI
    await page.getByRole('button', { name: 'User Onboarding Tour', exact: true }).click();
    const popover = page.locator('.driver-popover');
    await popover.waitFor();
    await popover.getByText('Chọn Dự án để vào tiến trình làm ứng dụng.', { exact: true }).waitFor();

    // Advance to Step 2
    await popover.getByRole('button', { name: 'Tiếp →', exact: true }).click();
    await popover.getByText('Đổi ngôn ngữ hoặc chọn chủ đề theo hệ thống.', { exact: true }).waitFor();

    // Close via Escape
    await page.keyboard.press('Escape');
    assert.equal(await page.locator('.driver-popover').count(), 0);

    // Switch to English and verify localized Driver.js tour
    await page.getByLabel('Ngôn ngữ').selectOption('en');
    await page.getByRole('button', { name: 'User Onboarding Tour', exact: true }).click();
    await popover.waitFor();
    await popover.getByText('Open Projects to start the application journey.', { exact: true }).waitFor();
    await page.keyboard.press('Escape');

    console.log('PASS: Driver.js User Onboarding Tour verified in VI/EN with step progression and Escape close.');
  } finally {
    await browser?.close();
    await vite.close();
  }
})().catch((err) => {
  console.error(err);
  process.exitCode = 1;
});
