const assert = require('node:assert/strict');
const { mkdir, writeFile } = require('node:fs/promises');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { studioChromium, launchStudioChromium, reportStudioSmokeFailure } = require('./studio-smoke-playwright.cjs');

const unavailable = {
  'ST-03': ['Workspaces', 'Workspace Administration'],
  'ST-04': ['Users & Roles', 'User Administration'],
  'ST-05': ['Repositories', 'Repository Registry'],
  'ST-11': ['Entity Lifecycle', 'Lifecycle Editor'],
  'ST-12': ['Execution Flow', 'Flow'],
  'ST-13': ['Architecture Profiles'],
  'ST-14': ['App Designer Hub', 'Application Designer'],
  'ST-21': ['Releases', 'Release Console'],
  'ST-24': ['Security Audit', 'Audit Feed'],
  'AW-06': ['Skills Registry'],
  'AW-07': ['Tool Registry'],
  'AP-01': ['Page Builder'],
  'AP-02': ['Layout Designer'],
  'AP-03': ['Form Designer'],
  'AP-04': ['Table Designer'],
  'AP-05': ['Dashboard Designer'],
  'AP-06': ['Theme Editor'],
  'AP-07': ['API Binding'],
  'AP-08': ['Permission Actions'],
  'MCP-01': ['MCP Host Panel', 'MCP Host'],
};

async function assertMenu(page, selected, role, scope, mobile) {
  const drawer = page.getByRole('dialog', { name: 'Studio navigation' });
  if (mobile) await page.getByRole('button', { name: 'Open navigation' }).click();
  const sidebar = page.getByRole('navigation', { name: 'Main navigation' });
  await sidebar.getByRole('button', { name: 'Projects', exact: true }).waitFor();
  const entryNames = await sidebar.getByRole('button').allTextContents();
  if (mobile) {
    await page.keyboard.press('Escape');
    await drawer.waitFor({ state: 'hidden' });
  }
  const projectNav = page.getByRole('navigation', { name: 'Project navigation' });
  if (scope === 'project') {
    await projectNav.getByRole('button', { name: 'Business Workbench', exact: true }).waitFor();
  } else {
    assert.equal(await projectNav.count(), 0);
  }
  const contextNames = await projectNav.getByRole('button').allTextContents();
  const portal = page.getByRole('button', { name: 'Quick search', exact: true });
  await portal.click();
  const palette = page.getByRole('dialog', { name: 'Quick search' });
  await palette.getByRole('option', { name: 'Projects', exact: true }).waitFor();
  const trail = page.locator('.bf-context-trail').getByRole('button', { includeHidden: true });
  const allNames = [...entryNames, ...contextNames, ...await palette.getByRole('option').allTextContents(),
    ...await trail.allTextContents()].map(item => item.trim());
  assert(allNames.length > 0);
  for (const id of selected) {
    for (const label of unavailable[id]) {
      assert(!allNames.includes(label), `${id} exposes unavailable destination ${label} in ${role} ${scope}`);
    }
  }
  assert(!allNames.some(name => /\b(?:ST|AW|AP|DLG)-\d+\b/.test(name)), 'Technical identifiers leaked to navigation');
  await page.keyboard.press('Escape');
  await palette.waitFor({ state: 'hidden' });
}

(async () => {
  const [flag, surface] = process.argv.slice(2);
  assert(!flag || (flag === '--surface' && Object.hasOwn(unavailable, surface) && process.argv.length === 4),
    'Select a mapped gap with --surface or run all absence checks');
  const selected = flag ? [surface] : Object.keys(unavailable);
  const { BF_SMOKE_URL: apiUrl, BF_SMOKE_USERNAME: admin, BF_SMOKE_PASSWORD: password, BF_SMOKE_VIEWER_USERNAME: viewer,
    BF_SMOKE_EVIDENCE_DIR: evidence } = process.env;
  if (!apiUrl || !admin || !viewer || !password) {
    console.error('BLOCKED: disposable Control API and Admin/Viewer credentials required.');
    process.exitCode = 2;
    return;
  }
  const api = new URL(apiUrl);
  assert(/^http:\/\/127\.0\.0\.1:\d+\/$/.test(api.href), 'Use a disposable loopback Control API');
  process.env.BF_STUDIO_API_PORT = api.port;
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const { createServer } = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const vite = await createServer({ root, logLevel: 'silent', cacheDir: 'node_modules/.vite-bf-support-gaps',
    server: { host: '127.0.0.1', port: 0, hmr: false, watch: null } });
  let browser;
  try {
    await vite.listen();
    browser = await launchStudioChromium(studioChromium());
    for (const [role, username, width] of [['Admin', admin, 1440], ['Viewer', viewer, 390]]) {
      const mobile = width === 390;
      const page = await browser.newPage({ viewport: { width, height: mobile ? 844 : 900 } });
      page.setDefaultTimeout(12000);
      await page.goto(vite.resolvedUrls.local[0]);
      await page.getByRole('combobox', { name: 'Ngôn ngữ' }).selectOption('en');
      await page.getByLabel('Username', { exact: true }).fill(username);
      await page.getByLabel('Password', { exact: true }).fill(password);
      await page.getByRole('button', { name: 'Sign in', exact: true }).click();
      await assertMenu(page, selected, role, 'workspace', mobile);
      if (mobile) await page.getByRole('button', { name: 'Open navigation' }).click();
      await page.locator('[data-tour="nav-projects"]').click();
      await page.locator('article').filter({ has: page.locator('code').filter({ hasText: /^crm$/ }) })
        .getByRole('button', { name: 'Open Studio' }).click();
      await page.getByRole('heading', { name: 'Entities', exact: true }).waitFor();
      await assertMenu(page, selected, role, 'project', mobile);
      await page.close();
    }
    if (evidence) {
      await mkdir(evidence, { recursive: true });
      await writeFile(path.join(evidence, 'capability-absence.json'),
        JSON.stringify({ checked: selected, roles: ['Admin', 'Viewer'], contexts: ['workspace', 'project'],
          viewports: [1440, 390], controls: ['rail', 'drawer', 'palette', 'breadcrumbs', 'project navigation'], result: 'PASS' }, null, 2));
    }
    console.log(`PASS authenticated capability absence for ${selected.join(', ')}`);
  } finally {
    await browser?.close();
    await vite.close();
  }
})().catch(reportStudioSmokeFailure);
