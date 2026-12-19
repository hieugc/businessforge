const assert = require('node:assert/strict');
const { mkdir, stat } = require('node:fs/promises');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { studioChromium, launchStudioChromium, reportStudioSmokeFailure } = require('./studio-smoke-playwright.cjs');

async function main() {
  const studioRoot = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const outDir = path.resolve(__dirname, '../../docs/evidence/visual-baseline');
  await mkdir(outDir, { recursive: true });

  const { createServer } = await import(pathToFileURL(path.join(studioRoot, 'node_modules/vite/dist/node/index.js')));
  const vite = await createServer({
    root: studioRoot,
    server: { host: '127.0.0.1', port: 0, strictPort: false },
    logLevel: 'silent',
  });
  await vite.listen();
  const baseUrl = vite.resolvedUrls.local[0];
  let browser;
  try {
    const pw = studioChromium();
    browser = await launchStudioChromium(pw);

    const viewports = [
      { name: 'desktop-1440', width: 1440, height: 900 },
      { name: 'mobile-390', width: 390, height: 844 },
    ];

    for (const vp of viewports) {
      for (const theme of ['dark', 'light']) {
        const page = await browser.newPage({ viewport: { width: vp.width, height: vp.height } });
        const errors = [];
        page.on('pageerror', (e) => errors.push(e.message));
        await page.addInitScript((t) => {
          window.localStorage.setItem('businessforge.theme', t);
        }, theme);
        await page.route('**/api/auth/login', (r) => r.fulfill({ json: { token: 'vb-token' } }));
        await page.route('**/api/auth/me', (r) => r.fulfill({ json: { userId: 'u-1', workspaceId: 'ws-1', role: 'Editor' } }));
        await page.route('**/api/projects', (r) => r.fulfill({ json: [] }));

        await page.goto(baseUrl);
        await page.getByLabel('Tên đăng nhập').fill('editor');
        await page.getByLabel('Mật khẩu').fill('password');
        await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
        await page.getByRole('button', { name: 'Tìm nhanh', exact: true }).waitFor();

        const noOverflow = await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth);
        assert.equal(noOverflow, true, `Overflow at ${vp.name}-${theme}`);
        assert.equal(errors.length, 0, `Page errors at ${vp.name}-${theme}: ${errors.join('; ')}`);

        const pngPath = path.join(outDir, `studio-${vp.name}-${theme}.png`);
        await page.screenshot({ path: pngPath, fullPage: true, animations: 'disabled' });
        const info = await stat(pngPath);
        assert.ok(info.size > 1000, `Expected non-empty PNG at ${pngPath}`);
        await page.close();
      }
    }
    console.log('PASS: Visual PNG baseline captured and verified for 1440x900 & 390x844 (dark/light).');
  } finally {
    await browser?.close();
    await vite.close();
  }
}

main().catch((err) => {
  reportStudioSmokeFailure(err);
  process.exit(1);
});
