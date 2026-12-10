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

    for (const viewport of [
      { width: 1440, height: 900 },
      { width: 390, height: 844 },
    ]) {
      const page = await browser.newPage({ viewport, reducedMotion: 'reduce' });
      page.setDefaultTimeout(10000);
      await page.route('**/api/auth/login', (r) => r.fulfill({ json: { token: 'a11y-token' } }));
      await page.route('**/api/auth/me', (r) =>
        r.fulfill({ json: { userId: 'u-1', workspaceId: 'ws-1', role: 'Editor' } }),
      );
      await page.route('**/api/projects', (r) => r.fulfill({ json: [] }));

      await page.goto(url);
      await page.getByLabel('Tên đăng nhập').fill('editor');
      await page.getByLabel('Mật khẩu').fill('pass');
      await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
      await page.getByRole('button', { name: 'Đăng xuất', exact: true }).waitFor();

      // Zero horizontal clipping at 1440x900 and 390x844
      const noOverflow = await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth);
      assert.equal(noOverflow, true, `Horizontal overflow at ${viewport.width}x${viewport.height}`);

      // VI/EN toggle updates html lang & UI labels
      await page.getByLabel('Ngôn ngữ').selectOption('en');
      assert.equal(await page.locator('html').getAttribute('lang'), 'en');
      await page.getByRole('button', { name: 'Sign out', exact: true }).waitFor();
      await page.getByLabel('Language').selectOption('vi');
      assert.equal(await page.locator('html').getAttribute('lang'), 'vi');

      // Keyboard Tab does not trap focus
      for (let i = 0; i < 4; i++) {
        await page.keyboard.press('Tab');
      }
      const activeTag = await page.evaluate(() => document.activeElement?.tagName ?? '');
      assert.ok(activeTag && activeTag !== 'BODY', 'Focus must remain on interactive controls');

      // Guide modal opens as <dialog> and closes on Escape (GM-AC01/GM-AC02)
      const guideBtn = page.getByRole('button', { name: /Hướng dẫn nhanh/i });
      await guideBtn.click();
      const dialog = page.locator('dialog[open]');
      await dialog.waitFor();
      await page.keyboard.press('Escape');
      assert.equal(await page.locator('dialog[open]').count(), 0);

      await page.close();
    }

    console.log('PASS: UIA-T02 + GM-AC01/02 (1440x900 & 390x844, reducedMotion, VI/EN, focus, Guide dialog Escape).');
  } finally {
    await browser?.close();
    await vite.close();
  }
})().catch((err) => {
  console.error(err);
  process.exitCode = 1;
});
