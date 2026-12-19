const assert = require('node:assert/strict');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const manifest = require('../../business/projects/crm.json');
const { studioChromium, launchStudioChromium, reportStudioSmokeFailure } = require('./studio-smoke-playwright.cjs');

async function useFixture(page) {
  await page.route(url => url.pathname.startsWith('/api/'), route => {
    const { pathname } = new URL(route.request().url());
    if (pathname === '/api/auth/login') return route.fulfill({ json: { token: 'rem-test' } });
    if (pathname === '/api/auth/me') return route.fulfill({ json: { workspaceId: 'ws-1', userId: 'admin-1', role: 'Admin' } });
    if (pathname === '/api/projects') return route.fulfill({ json: [{ id: 'crm', name: 'CRM acceptance', entityCount: 2 }] });
    if (pathname === '/api/projects/crm/manifest') {
      return route.fulfill({
        json: {
          projectId: 'crm',
          revisionId: null,
          digest: '0'.repeat(64),
          schemaVersion: '1.0',
          canonicalSnapshot: JSON.stringify(manifest),
        },
      });
    }
    if (pathname === '/api/workspaces') return route.fulfill({ json: [{ id: 'ws-1', name: 'Default Workspace', slug: 'default' }] });
    if (pathname === '/api/users') return route.fulfill({ json: [{ id: 'admin-1', username: 'admin', role: 'Admin' }] });
    if (pathname === '/api/architecture-profiles') return route.fulfill({ json: [{ id: 'clean-dotnet10-react', name: 'Clean .NET 10 + React' }] });
    if (pathname === '/api/operations/health') return route.fulfill({ json: { status: 'Healthy', postgres: 'Connected' } });
    if (pathname === '/api/operations/observability') return route.fulfill({ json: { events: [], total: 0 } });
    if (pathname === '/api/operations/policies') return route.fulfill({ json: [] });
    if (pathname === '/api/operations/checkpoints') return route.fulfill({ json: [] });
    if (pathname === '/api/operations/audit-feed') return route.fulfill({ json: [] });
    if (pathname === '/api/operations/skills') return route.fulfill({ json: [] });
    if (pathname === '/api/operations/tools') return route.fulfill({ json: [] });
    if (pathname === '/api/operations/memory-entries') return route.fulfill({ json: [] });
    if (pathname === '/api/mcp/tools') return route.fulfill({ json: [{ name: 'describe_project', phase: 'Phase2', mode: 'read', requiredRole: 'Viewer' }] });
    if (pathname === '/api/mcp/invoke') return route.fulfill({ json: { tool: 'describe_project', status: 'Executed' } });
    return route.fulfill({ json: [] });
  });
}

(async () => {
  const studioRoot = path.resolve('src/BusinessForge.Studio');
  const { createServer } = await import(pathToFileURL(path.join(studioRoot, 'node_modules/vite/dist/node/index.js')));
  const vite = await createServer({
    root: studioRoot,
    configFile: path.join(studioRoot, 'vite.config.ts'),
    logLevel: 'error',
    server: { host: '127.0.0.1', port: 0, strictPort: false, hmr: false },
  });
  await vite.listen();
  const port = vite.httpServer.address().port;
  const url = `http://127.0.0.1:${port}`;

  const chromium = studioChromium();
  const browser = await launchStudioChromium(chromium);
  try {
    for (const viewport of [{ width: 1440, height: 900 }, { width: 390, height: 844 }]) {
      const mobile = viewport.width === 390;
      const context = await browser.newContext({ viewport });
      const page = await context.newPage();
      await useFixture(page);
      await page.goto(url);
      await page.getByLabel('Tên đăng nhập').fill('admin');
      await page.getByLabel('Mật khẩu').fill('AdminPass123!');
      await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
      await page.getByRole('heading', { level: 1 }).waitFor();

      for (const navTour of ['nav-projects', 'nav-operations']) {
        if (mobile) await page.getByRole('button', { name: 'Mở điều hướng', exact: true }).click();
        await page.locator(`[data-tour="${navTour}"]`).click();
        assert(page.url().includes('#section='), `URL hash should sync for ${navTour}: ${page.url()}`);
        assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), `No horizontal overflow at ${viewport.width} on ${navTour}`);
      }

      // Verify MCP Host (MCP-01) tab inside Operations
      await page.getByRole('tab', { name: 'MCP Host' }).click();
      await page.getByRole('heading', { name: /MCP Host Bridge/ }).waitFor();
      await page.getByRole('button', { name: 'Run' }).first().click();
      await page.getByText(/Executed MCP tool/).waitFor();

      // Open ProjectWorkbench and verify Lifecycle + App designer tabs
      if (mobile) await page.getByRole('button', { name: 'Mở điều hướng', exact: true }).click();
      await page.locator('[data-tour="nav-projects"]').click();
      await page.getByRole('button', { name: 'Open Studio' }).click();
      await page.getByRole('tab', { name: 'Lifecycle' }).click();
      await page.getByRole('tab', { name: 'App designer' }).click();
      await page.getByRole('heading', { name: /Generated App Designer|Thiết kế giao diện ứng dụng/ }).waitFor();
      assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), `No horizontal overflow in AppDesigner at ${viewport.width}`);
      console.log(`PASS REM-* screens & URL hash routing at ${viewport.width}px`);
      await context.close();
    }
  } catch (err) {
    reportStudioSmokeFailure(err);
    throw err;
  } finally {
    await browser.close();
    await vite.close();
  }
})();
