const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { mkdir, writeFile } = require('node:fs/promises');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { studioChromium, launchStudioChromium, reportStudioSmokeFailure } = require('./studio-smoke-playwright.cjs');

const fixtureUrl = '/__studio-support-primitives';
const fixtureModule = '/studio-support-primitives.jsx';
const viewports = [{ width: 1440, height: 900 }, { width: 390, height: 844 }];

async function verifyPreferences(page) {
  const language = page.getByRole('combobox', { name: 'Ngôn ngữ' });
  await page.keyboard.press('Tab');
  assert(await language.evaluate(control => document.activeElement === control), 'Locale selector receives keyboard focus');
  await page.keyboard.press('e');
  await page.waitForFunction(() => document.documentElement.lang === 'en', undefined, { timeout: 5000 });
  const theme = page.getByRole('combobox', { name: 'Theme' });
  await theme.selectOption('dark');
  await page.reload();
  assert.equal(await theme.inputValue(), 'dark');
  assert.equal(await page.locator('html').getAttribute('lang'), 'en');
  await theme.selectOption('system');
  await page.emulateMedia({ colorScheme: 'dark' });
  await page.waitForFunction(() => document.documentElement.dataset.theme === 'dark');
  await page.emulateMedia({ colorScheme: 'light' });
  await page.waitForFunction(() => document.documentElement.dataset.theme === 'light');
}

async function verifyPrimitives(page) {
  const railActive = await page.locator('html').evaluate(root =>
    getComputedStyle(root).getPropertyValue('--bf-color-sidebar-active').trim().toLowerCase());
  assert.equal(railActive, '#3662e3', 'Support active Navy rail token');
  const table = page.getByRole('table', { name: 'Studio components' });
  assert.equal(await table.getByRole('columnheader').count(), 2);
  assert.equal(await table.getByRole('cell', { name: 'Ready' }).count(), 1);
  const opener = page.getByRole('button', { name: 'Open details' });
  await opener.focus();
  await opener.press('Enter');
  const dialog = page.getByRole('dialog', { name: 'Details' });
  await dialog.waitFor();
  assert.equal(await dialog.locator('.bf-modal__body').count(), 1, 'Support modal has a scrollable body');
  await dialog.getByRole('textbox', { name: 'Name' }).fill('Example name');
  await page.keyboard.press('Escape');
  await dialog.waitFor({ state: 'hidden' });
  await page.waitForFunction(() => document.activeElement?.textContent === 'Open details');
}

async function captureVisual(page, surface, viewport) {
  const directory = process.env.BF_SMOKE_EVIDENCE_DIR;
  if (directory) await mkdir(directory, { recursive: true });
  const theme = page.getByRole('combobox', { name: 'Giao diện' });
  const controls = page.getByRole('region', { name: 'Shared controls' });
  const captureControls = async () => {
    await page.evaluate(() => {
      document.activeElement.blur();
      window.scrollTo(0, 0);
    });
    await page.mouse.move(0, 0);
    return controls.screenshot({ animations: 'disabled', caret: 'hide' });
  };

  for (const mode of ['light', 'dark']) {
    await page.emulateMedia({ colorScheme: mode });
    await theme.selectOption(mode);
    await page.waitForFunction(expected => document.documentElement.dataset.theme === expected, mode);
    const explicit = await captureControls();
    await theme.selectOption('system');
    assert.equal(await theme.inputValue(), 'system');
    const system = await captureControls();
    const evidenceName = `${surface}-${viewport.width}x${viewport.height}-${mode}`;
    if (directory && !system.equals(explicit)) {
      await writeFile(path.join(directory, `${evidenceName}-explicit.png`), explicit);
      await writeFile(path.join(directory, `${evidenceName}-system.png`), system);
    }
    assert(system.equals(explicit), `System and explicit ${mode} render identically at ${viewport.width}x${viewport.height}`);

    if (surface === 'ST-16') {
      await page.getByRole('button', { name: 'Open details' }).click();
      await page.getByRole('dialog', { name: 'Details' }).waitFor();
    }
    if (directory) {
      await page.screenshot({ path: path.join(directory, `${evidenceName}.png`), animations: 'disabled' });
    }
    if (surface === 'ST-16') {
      await page.keyboard.press('Escape');
      await page.getByRole('dialog', { name: 'Details' }).waitFor({ state: 'hidden' });
    }
  }
}

async function run() {
  const args = process.argv.slice(2);
  const [surfaceFlag, surface, modeFlag, mode] = args;
  assert(args.length === 4 && surfaceFlag === '--surface' && modeFlag === '--mode' &&
    ['ST-06', 'ST-16'].includes(surface) && ['visual', 'runtime'].includes(mode),
  'Select ST-06 or ST-16 and visual or runtime');
  const chromium = studioChromium();
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const fixtureId = path.join(root, fixtureModule.slice(1));
  const { createServer } = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const vite = await createServer({
    root,
    configFile: path.join(root, 'vite.config.ts'),
    cacheDir: 'node_modules/.vite-bf-support-adoption',
    logLevel: 'silent',
    server: { host: '127.0.0.1', port: 0 },
    plugins: [{
      name: 'studio-support-primitives-fixture',
      resolveId(id) { if (id === fixtureModule) return fixtureId; },
      load(id) {
        if (id === fixtureId) return readFileSync(path.join(__dirname, 'fixtures/studio-support-primitives.jsx'), 'utf8');
      },
    }],
  });

  let browser;
  try {
    await vite.listen();
    browser = await launchStudioChromium(chromium);
    const html = await vite.transformIndexHtml(fixtureUrl,
      `<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><div id="root"></div><script type="module" src="${fixtureModule}"></script>`);
    for (const viewport of viewports) {
      const page = await browser.newPage({ viewport, reducedMotion: 'reduce' });
      await page.route('**' + fixtureUrl, route => route.fulfill({
        contentType: 'text/html',
        body: html,
      }));
      await page.goto(new URL(fixtureUrl, vite.resolvedUrls.local[0]).toString());
      await page.getByRole('region', { name: 'Shared controls' }).waitFor();
      assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), 'No page overflow');
      if (mode === 'visual') await captureVisual(page, surface, viewport);
      else if (surface === 'ST-06') await verifyPreferences(page);
      else await verifyPrimitives(page);
      await page.close();
      console.log(`PASS ${surface} ${mode} ${viewport.width}x${viewport.height}`);
    }
  } finally {
    await browser?.close();
    await vite.close();
  }
}

run().catch(reportStudioSmokeFailure);
