const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { studioChromium, launchStudioChromium, reportStudioSmokeFailure } = require('./studio-smoke-playwright.cjs');

async function checkParentClose(browser, vite, url, fixtureModule) {
  const page = await browser.newPage();
  const fixturePath = '/__bf-guide-fixture';
  const html = await vite.transformIndexHtml(fixturePath,
    `<!doctype html><html lang="en"><div id="root"></div><script type="module" src="${fixtureModule}"></script></html>`);
  await page.route('**' + fixturePath, route => route.fulfill({ contentType: 'text/html', body: html }));
  await page.goto(new URL(fixturePath, url).href);

  const opener = page.getByRole('button', { name: 'Open controlled Guide' });
  const dialog = page.locator('dialog');
  for (const alreadyClosed of [false, true]) {
    await opener.focus();
    await page.keyboard.press('Enter');
    await dialog.waitFor({ state: 'visible' });
    if (alreadyClosed) {
      await dialog.evaluate(el => el.close());
      await page.getByRole('button', { name: 'Other control' }).focus();
    }
    await page.evaluate(() => window.dispatchEvent(new Event('fixture:parent-close')));
    await dialog.waitFor({ state: 'hidden' });
    await page.waitForFunction(() => document.activeElement?.textContent === 'Open controlled Guide');
    assert.equal(await page.getByRole('main').getAttribute('data-dismissals'), '0',
      'Parent open=false must restore focus without requesting dismissal');
  }
  await page.close();
}

(async () => {
  const chromium = studioChromium();
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const { createServer } = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const fixtureModule = '/__bf_guide_control.jsx';
  const fixtureId = path.join(root, fixtureModule.slice(1));

  process.env.BF_STUDIO_API_PORT = '1';
  const vite = await createServer({
    root,
    configFile: path.join(root, 'vite.config.ts'),
    cacheDir: 'node_modules/.vite-bf-a11y',
    logLevel: 'silent',
    server: { host: '127.0.0.1', port: 0 },
    plugins: [{
      name: 'studio-controlled-guide-fixture',
      resolveId(id) { if (id === fixtureModule) return fixtureId; },
      load(id) {
        if (id === fixtureId) return readFileSync(path.join(__dirname, 'fixtures/studio-guide-control.jsx'), 'utf8');
      },
    }],
  });

  let browser;
  try {
    await vite.listen();
    const url = vite.resolvedUrls.local[0];
    browser = await launchStudioChromium(chromium);

    for (const viewport of [
      { width: 1440, height: 900 },
      { width: 1024, height: 768 },
      { width: 720, height: 450 }, // 1440x900 @ 200% browser zoom CSS viewport
      { width: 390, height: 844 },
      { width: 320, height: 720 },
    ]) {
      const page = await browser.newPage({ viewport, reducedMotion: 'reduce' });
      page.setDefaultTimeout(10000);
      await page.route(requestUrl => requestUrl.pathname.startsWith('/api/'), route => route.abort());
      await page.route('**/api/auth/login', (r) => r.fulfill({ json: { token: 'a11y-token' } }));
      await page.route('**/api/auth/me', (r) =>
        r.fulfill({ json: { userId: 'u-1', workspaceId: 'ws-1', role: 'Editor' } }),
      );
      await page.route('**/api/projects', (r) => r.fulfill({ json: [] }));

      await page.goto(url);
      await page.getByLabel('Tên đăng nhập').fill('editor');
      await page.getByLabel('Mật khẩu').fill('pass');
      await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
      const narrow = viewport.width < 1024;
      if (narrow) await page.getByRole('button', { name: 'Mở điều hướng', exact: true }).click();
      await page.getByRole('button', { name: 'Đăng xuất', exact: true }).waitFor();
      if (narrow) {
        await page.keyboard.press('Escape');
        await page.getByRole('dialog').waitFor({ state: 'hidden' });
      }

      // Zero horizontal clipping at desktop/tablet/200%-zoom/mobile reflow
      const noOverflow = await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth);
      assert.equal(noOverflow, true, `Horizontal overflow at ${viewport.width}x${viewport.height}`);

      // VI/EN toggle updates html lang & UI labels
      await page.getByLabel('Ngôn ngữ').selectOption('en');
      assert.equal(await page.locator('html').getAttribute('lang'), 'en');
      if (narrow) await page.getByRole('button', { name: 'Open navigation', exact: true }).click();
      await page.getByRole('button', { name: 'Sign out', exact: true }).waitFor();
      if (narrow) {
        await page.keyboard.press('Escape');
        await page.getByRole('dialog').waitFor({ state: 'hidden' });
      }
      await page.getByLabel('Language').selectOption('vi');
      assert.equal(await page.locator('html').getAttribute('lang'), 'vi');

      // Keyboard Tab does not trap focus
      for (let i = 0; i < 4; i++) {
        await page.keyboard.press('Tab');
      }
      const activeTag = await page.evaluate(() => document.activeElement?.tagName ?? '');
      assert.ok(activeTag && activeTag !== 'BODY', 'Focus must remain on interactive controls');

      // Guide modal opens as <dialog> and closes on Escape (GM-AC01/GM-AC02)
      if (narrow) await page.getByRole('button', { name: 'Mở điều hướng', exact: true }).click();
      const guideBtn = page.getByRole('button', { name: /Hướng dẫn nhanh/i });
      await guideBtn.focus();
      await page.keyboard.press('Enter');
      const dialog = page.getByRole('dialog', { name: 'Hướng dẫn sử dụng' });
      await dialog.waitFor();
      await page.keyboard.press('Escape');
      await dialog.waitFor({ state: 'hidden' });
      assert.ok(await guideBtn.evaluate(el => document.activeElement === el), 'Escape must return focus to the Guide button');
      if (narrow) {
        await page.keyboard.press('Escape');
        await page.getByRole('dialog').waitFor({ state: 'hidden' });
      }

      await page.close();
    }

    await checkParentClose(browser, vite, url, fixtureModule);
    console.log('PASS: Dashboard reflow at 1440, 1024, 720 (200% equivalent), 390 and 320px; VI/EN; Guide Enter/Escape and controlled open=false focus return.');
  } finally {
    await browser?.close();
    await vite.close();
  }
})().catch(reportStudioSmokeFailure);
