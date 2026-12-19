const assert = require('node:assert/strict');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const fixture = require('../../business/projects/crm.json');

async function checkProjectNavigation(browser, site, viewport) {
  const page = await browser.newPage({ viewport });
  const project = { id: 'pp-fixture', name: 'Project process fixture', entityCount: 2 };
  const protectedNavIds = ['workbench', 'entities', 'graph', 'generation'];
  const failures = [];
  const pageErrors = [];
  page.on("pageerror", error => pageErrors.push(error.message));
  try {
    // Browser-only fixture: PP-01 exercises navigation, not authentication or persistence.
    await page.route('**/api/**', async route => {
      const pathname = new URL(route.request().url()).pathname;
      if (pathname === '/api/auth/login') return route.fulfill({ json: { token: 'fixture-token' } });
      if (pathname === '/api/auth/me') {
        return route.fulfill({ json: { role: 'Editor', userId: 'fixture', workspaceId: 'fixture' } });
      }
      if (pathname === '/api/projects') return route.fulfill({ json: [project] });
      if (pathname === '/api/projects/pp-fixture/manifest') {
        return route.fulfill({
          json: {
            projectId: project.id, revisionId: 'fixture-revision', schemaVersion: '1.0',
            canonicalSnapshot: JSON.stringify(fixture), digest: '0'.repeat(64),
          },
        });
      }
      return route.fulfill({ status: 404 });
    });

    await page.addInitScript(() => sessionStorage.setItem('bf.studio.session', JSON.stringify({
      token: 'fixture-token', role: 'Editor', userId: 'fixture', workspaceId: 'fixture',
    })));
    page.setDefaultTimeout(7000);
    await page.goto(site);
    if (viewport.width < 1024) await page.getByRole('button', { name: 'Mở điều hướng', exact: true }).click();
    const nav = page.getByRole('navigation', { name: 'Điều hướng chính' });
    await nav.waitFor().catch(error => {
      if (pageErrors.length) throw new Error(pageErrors.join("; "), { cause: error });
      throw error;
    });
    const present = [];
    for (const id of protectedNavIds) {
      if (await nav.locator(`[data-tour="nav-${id}"]`).count()) present.push(id);
    }
    if (present.length) return [`${viewport.width}px: mục còn nằm trên sidebar: ${present.join(', ')}`];

    await nav.locator('[data-tour="nav-projects"]').click();
    await page.getByRole('button', { name: 'Open Studio', exact: true }).click();
    await page.getByRole('heading', { name: /Project process fixture/ }).waitFor();
    const panel = page.getByRole('region', { name: /Tiến trình Project|Project process/i });
    await panel.waitFor();
    for (const step of [/Thiết kế|Design/i, /Đối chiếu|Review/i, /Sinh & tải|Generate/i]) {
      const control = panel.getByRole('button', { name: step }).or(panel.getByRole('tab', { name: step }));
      if (!(await control.count())) failures.push(`${viewport.width}px: thiếu bước ${step}`);
    }
    if (!failures.length) {
      const tour=page.getByRole('button',{name:'User Onboarding Tour',exact:true});
      await tour.click();
      await page.locator('.driver-popover').getByText(/Thêm entity, trường có kiểu/).waitFor();
      await page.keyboard.press('Escape');
      await page.locator('.driver-popover').waitFor({state:'hidden'});
      await panel.getByRole('tab', { name: /Đối chiếu/ }).click();
      const graph=panel.getByRole('region',{name:'Business-to-Code graph explorer'});
      await graph.waitFor();
      await tour.click();
      await page.locator('.driver-popover').getByText(/Xem ERD ở chế độ chỉ đọc/).waitFor();
      await page.keyboard.press('Escape');
      await page.locator('.driver-popover').waitFor({state:'hidden'});
      assert.equal(await graph.getByRole('button',{name:'+ If',exact:true}).count(),0);
      await graph.getByRole('button',{name:'Flow',exact:true}).click();
      await graph.getByRole('button',{name:'Chỉnh sửa Flow'}).click();
      const dialog=page.getByRole('dialog',{name:'Chỉnh sửa Flow'});
      await dialog.waitFor();
      assert.equal(await dialog.getByRole('button',{name:'Thu nhỏ'}).getAttribute('aria-pressed'),'true');
      await dialog.getByRole('button',{name:'Thu nhỏ'}).click();
      await dialog.getByRole('button',{name:'Toàn màn hình'}).click();
      assert.equal(await dialog.getByRole('button',{name:'Thu nhỏ'}).getAttribute('aria-pressed'),'true');
      await dialog.getByText('Hướng dẫn tính năng',{exact:true}).click();
      await dialog.getByText(/Chọn khối để thêm/).waitFor();
      await page.keyboard.press('Escape');
      await dialog.waitFor({state:'hidden'});
    }
    return failures;
  } finally {
    await page.close();
  }
}

(async () => {
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const { preview } = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const { studioChromium } = require('./studio-smoke-playwright.cjs');
  const chromium = studioChromium();
  const vite = await preview({ root, logLevel: 'error', preview: { host: '127.0.0.1', port: 0 } });
  let browser;
  try {
    browser = await chromium.launch({ headless: true });
    const failures = [];
    for (const viewport of [{ width: 1440, height: 900 }, { width: 390, height: 844 }]) {
      failures.push(...await checkProjectNavigation(browser, vite.resolvedUrls.local[0], viewport));
    }
    assert.deepEqual(failures, [], 'PP-01: điều hướng workspace và panel tiến trình của Project');
    console.log('PASS: PP-01, GE-01/02 smoke, tour Entity/ERD và hướng dẫn Flow desktop + viewport hẹp (API fixture).');
  } finally {
    await browser?.close();
    await new Promise(resolve => vite.httpServer.close(resolve));
  }
})().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
