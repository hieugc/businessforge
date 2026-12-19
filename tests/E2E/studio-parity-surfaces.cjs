const assert = require('node:assert/strict');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const manifest = require('../../business/projects/crm.json');
const { studioChromium, launchStudioChromium, reportStudioSmokeFailure } = require('./studio-smoke-playwright.cjs');

async function useFixture(page) {
  let impls = [
    {
      id: 'impl-1',
      title: 'Implement Customer API',
      status: 'Planned',
      assignedAgentId: 'coder-1',
      retryCount: 0,
      specTaskId: 'spec-1',
      specVersion: 1,
    },
  ];
  const specs = [
    {
      id: 'spec-1',
      title: 'Customer Spec',
      status: 'Approved',
      version: 1,
      approvedSpecVersion: 1,
      approvedSpecSha256: 'a'.repeat(64),
    },
  ];
  const mcpTools = [
    { name: 'get_project_manifest', phase: 'SPEC', mode: 'read', requiredRole: 'Viewer' },
    { name: 'run_generation', phase: 'BUILD', mode: 'write', requiredRole: 'Editor' },
  ];

  await page.route((url) => url.pathname.startsWith('/api/'), async (route) => {
    const { pathname } = new URL(route.request().url());
    const method = route.request().method();
    if (pathname === '/api/auth/login') return route.fulfill({ json: { token: 'parity-token' } });
    if (pathname === '/api/auth/me') {
      return route.fulfill({ json: { workspaceId: 'ws-1', userId: 'editor-1', role: 'Editor' } });
    }
    if (pathname === '/api/projects') {
      return route.fulfill({ json: [{ id: 'crm', name: 'CRM acceptance', entityCount: 2 }] });
    }
    if (pathname === '/api/projects/crm/manifest') {
      return route.fulfill({
        json: {
          projectId: 'crm',
          revisionId: 'rev-1',
          digest: 'a'.repeat(64),
          schemaVersion: '1.0',
          canonicalSnapshot: JSON.stringify(manifest),
        },
      });
    }
    if (pathname === '/api/agent/specifications') return route.fulfill({ json: specs });
    if (pathname === '/api/agent/implementations') return route.fulfill({ json: impls });
    if (pathname === '/api/agent/implementations/impl-1/transition' && method === 'POST') {
      impls = [{ ...impls[0], status: 'Running' }];
      return route.fulfill({ json: impls[0] });
    }
    if (pathname === '/api/agent/agents') return route.fulfill({ json: [] });
    if (pathname === '/api/mcp/tools') return route.fulfill({ json: mcpTools });
    if (pathname === '/api/mcp/invoke' && method === 'POST') {
      return route.fulfill({ json: { ok: true, tool: 'get_project_manifest' } });
    }
    if (pathname === '/api/operations/health') {
      return route.fulfill({ json: { status: 'Healthy', database: 'Connected', worker: 'Idle' } });
    }
    if (pathname.startsWith('/api/')) return route.fulfill({ json: [] });
    return route.fulfill({ status: 404 });
  });
}

async function verifyParityAtViewport(page, url, viewport) {
  await page.goto(url);
  await page.getByLabel('Tên đăng nhập').fill('editor');
  await page.getByLabel('Mật khẩu').fill('password');
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
  await page.getByRole('button', { name: 'CRM acceptance' }).first().click();

  // 1. ST-11 Entity Lifecycle Graph + Fullscreen
  await page.getByRole('tab', { name: 'Lifecycle', exact: true }).click();
  await page.getByLabel('Lifecycle State Machine Canvas').waitFor();
  await page.getByRole('button', { name: 'Mở toàn màn hình', exact: true }).click();
  const lcFull = page.getByRole('dialog', { name: 'Entity Lifecycle — Không gian toàn màn hình', exact: true });
  await lcFull.waitFor();
  await lcFull.getByLabel('Lifecycle State Machine Canvas').waitFor();
  await page.keyboard.press('Escape');
  await lcFull.waitFor({ state: 'hidden' });

  // 2. ST-14 & AP-01..08 Visual App Designer + Fullscreen
  await page.getByRole('tab', { name: 'App designer', exact: true }).click();
  await page.getByLabel('Generated App Visual Preview').waitFor();
  await page.getByRole('button', { name: 'Mở toàn màn hình', exact: true }).click();
  const apFull = page.getByRole('dialog', { name: 'App Designer — Không gian toàn màn hình', exact: true });
  await apFull.waitFor();
  await apFull.getByRole('button', { name: '390px', exact: true }).click();
  await apFull.getByRole('button', { name: '1440px', exact: true }).click();
  await page.keyboard.press('Escape');
  await apFull.waitFor({ state: 'hidden' });

  // 3. ST-15 / ST-16 Design System & Component Catalog
  if (viewport.width < 1024) {
    await page.getByRole('button', { name: 'Mở điều hướng', exact: true }).click();
    await page.getByRole('dialog', { name: 'Điều hướng Studio' }).getByRole('button', { name: 'Mẫu', exact: true }).click();
  } else {
    await page.getByRole('navigation', { name: 'Điều hướng chính' }).getByRole('button', { name: 'Mẫu', exact: true }).click();
  }
  await page.getByText('Design System & Live Tokens (ST-16)').waitFor();

  // 4. AW-04 Kanban Task Board
  if (viewport.width < 1024) {
    await page.getByRole('button', { name: 'Mở điều hướng', exact: true }).click();
    await page.getByRole('dialog', { name: 'Điều hướng Studio' }).getByRole('button', { name: 'Không gian Agent', exact: true }).click();
  } else {
    await page.getByRole('navigation', { name: 'Điều hướng chính' }).getByRole('button', { name: 'Không gian Agent', exact: true }).click();
  }
  await page.getByRole('tab', { name: /Implementation Factory/i }).click();
  await page.getByLabel('Kanban Task Board', { exact: true }).waitFor();
  await page.getByLabel('Kanban Task Board', { exact: true }).getByRole('button', { name: 'Start', exact: true }).click();
  await page.getByText(/-> Running/).waitFor();

  // 5. MCP-01 Host Playground
  if (viewport.width < 1024) {
    await page.getByRole('button', { name: 'Mở điều hướng', exact: true }).click();
    await page.getByRole('dialog', { name: 'Điều hướng Studio' }).getByRole('button', { name: 'Vận hành', exact: true }).click();
  } else {
    await page.getByRole('navigation', { name: 'Điều hướng chính' }).getByRole('button', { name: 'Vận hành', exact: true }).click();
  }
  await page.getByRole('tab', { name: 'MCP Host', exact: true }).click();
  await page.getByRole('button', { name: 'Read', exact: true }).click();
  await page.getByRole('button', { name: 'Run', exact: true }).first().click();
  await page.getByLabel('MCP tool result').waitFor();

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
    cacheDir: 'node_modules/.vite-bf-parity-surfaces',
    logLevel: 'error',
    server: { host: '127.0.0.1', port: 0 },
  });
  let browser;
  try {
    await vite.listen();
    browser = await launchStudioChromium(chromium);
    for (const viewport of [{ width: 1440, height: 900 }, { width: 390, height: 844 }]) {
      const page = await browser.newPage({ viewport, reducedMotion: 'reduce' });
      page.on('pageerror', (error) => { throw error; });
      page.setDefaultTimeout(12000);
      await useFixture(page);
      await verifyParityAtViewport(page, vite.resolvedUrls.local[0], viewport);
      console.log(`PASS parity surfaces (ST-11, AP-01..08, ST-16, AW-04, MCP-01) at ${viewport.width}px`);
      await page.close();
    }
  } finally {
    await browser?.close();
    await vite.close();
  }
})().catch(reportStudioSmokeFailure);
