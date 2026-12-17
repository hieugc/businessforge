const assert = require('node:assert/strict');
const { mkdir } = require('node:fs/promises');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { studioChromium, launchStudioChromium, reportStudioSmokeFailure } = require('./studio-smoke-playwright.cjs');

async function openWorkbench(page, origin, username, password, mobile = false) {
  page.setDefaultTimeout(12000);
  await page.goto(origin);
  await page.getByLabel('Tên đăng nhập').fill(username);
  await page.getByLabel('Mật khẩu').fill(password);
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
  await navigateWorkbench(page, mobile);
}

async function navigateWorkbench(page, mobile) {
  if (mobile) await page.getByRole('button', { name: 'Mở điều hướng' }).click();
  await page.locator('[data-tour="nav-agent-workbench"]').click();
}

async function snapshot(page, dir, name) {
  assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), name + ' fits its viewport');
  if (dir) await page.screenshot({ path: path.join(dir, name + '.png') });
}

async function verifySelectionContrast(button) {
  const contrast = await button.evaluate(element => {
    const lightness = value => value.match(/\d+/g).slice(0, 3).map(Number).map(channel => {
      const scaled = channel / 255;
      return scaled <= 0.04045 ? scaled / 12.92 : ((scaled + 0.055) / 1.055) ** 2.4;
    }).reduce((sum, channel, index) => sum + channel * [0.2126, 0.7152, 0.0722][index], 0);
    const { color, backgroundColor } = getComputedStyle(element);
    if (backgroundColor.startsWith('rgba(')) return 0;
    const luminances = [lightness(color), lightness(backgroundColor)].sort((a, b) => b - a);
    return (luminances[0] + .05) / (luminances[1] + .05);
  });
  assert(contrast >= 4.5, 'Agent and specification selections meet AA text contrast');
}

async function mutate(page, button, endpoint, status, expectedApproval, expectedAction) {
  const reply = page.waitForResponse(response => response.request().method() === 'POST' &&
    new URL(response.url()).pathname === endpoint);
  await page.getByRole('button', { name: button, exact: true }).click();
  const response = await reply;
  assert.equal(response.status(), status, await response.text());
  if (expectedAction) assert.equal(response.request().postDataJSON().action, expectedAction);
  if (expectedApproval) {
    const { expectedSpecVersion, expectedSpecSha256 } = response.request().postDataJSON();
    assert.deepEqual([expectedSpecVersion, expectedSpecSha256], expectedApproval);
  }
  return response.json();
}

(async () => {
  const api = new URL(process.env.BF_SMOKE_URL);
  assert(/^http:\/\/127\.0\.0\.1:\d+\/$/.test(api.href), 'Use a disposable loopback Control API');
  const { BF_SMOKE_USERNAME: admin, BF_SMOKE_PASSWORD: password, BF_SMOKE_EDITOR_USERNAME: editor,
    BF_SMOKE_VIEWER_USERNAME: viewer, BF_SMOKE_EVIDENCE_DIR: dir } = process.env;
  assert(admin && editor && viewer && password, 'Disposable Admin, Editor and Viewer credentials required');
  if (dir) await mkdir(dir, { recursive: true });
  process.env.BF_STUDIO_API_PORT = api.port;
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const { createServer } = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const vite = await createServer({ root, logLevel: 'silent', cacheDir: 'node_modules/.vite-bf-support-agents',
    server: { host: '127.0.0.1', port: 0 } });
  let browser;
  try {
    await vite.listen();
    const origin = vite.resolvedUrls.local[0];
    browser = await launchStudioChromium(studioChromium());
    const author = await browser.newPage({ viewport: { width: 1440, height: 900 } });
    const mobile = await browser.newPage({ viewport: { width: 390, height: 844 } });
    await openWorkbench(mobile, origin, viewer, password, true);
    await mobile.getByRole('heading', { name: 'Specification Tasks' }).waitFor();
    await snapshot(mobile, dir, 'specification-390');
    await openWorkbench(author, origin, editor, password);
    const specsPath = '/api/agent/specifications';
    await author.getByPlaceholder('e.g. Customer CSV Export').fill('Customer Export Acceptance');
    const spec = await mutate(author, 'Create Specification Task', specsPath, 201);
    await author.getByText('Created specification task "Customer Export Acceptance".').waitFor();
    await verifySelectionContrast(author.getByRole('button', { name: /Customer Export Acceptance/ }));
    await snapshot(author, dir, 'specification-1440');
    await author.getByRole('tab', { name: /Spec Editor/ }).click();
    const originalContent = '# Customer Export Acceptance\nExport customers within the active workspace.';
    await author.getByRole('textbox', { name: 'Specification / Candidates / Plan Content' }).fill(originalContent);
    await author.getByRole('tab', { name: /Approval & History/ }).click();
    assert(await author.getByRole('button', { name: 'Approve', exact: true }).isDisabled());
    const specTransition = specsPath + '/' + spec.id + '/transition';
    assert.equal((await mutate(author, 'New Version', specTransition, 200)).version, 2);

    const reviewer = await browser.newPage({ viewport: { width: 1440, height: 900 } });
    await openWorkbench(reviewer, origin, admin, password);
    await reviewer.getByRole('tab', { name: /Approval & History/ }).click();
    const approval = await mutate(reviewer, 'Approve', specTransition, 200);
    assert.equal(approval.status, 'Approved');
    assert.equal(approval.approvedSpecVersion, 2);
    assert.match(approval.approvedSpecSha256, /^[a-f0-9]{64}$/);
    await snapshot(reviewer, dir, 'review-1440');
    assert.equal((await mutate(reviewer, 'Hand Off to Implementation', specTransition, 200)).status, 'HandedOff');
    await reviewer.getByPlaceholder('e.g. Implement API + tests').fill('Implement Export Acceptance');
    const taskPath = '/api/agent/implementations';
    const originalPin = [2, approval.approvedSpecSha256];
    const task = await mutate(reviewer, 'Generate Plan Task', taskPath, 201, originalPin);
    assert.equal(task.specTaskId, spec.id);
    assert.equal(task.specContentSnapshot, originalContent);
    await reviewer.getByRole('button', { name: /Implement Export Acceptance/ }).press('Enter');
    await snapshot(reviewer, dir, 'implementation-1440');
    const taskTransition = taskPath + '/' + task.id + '/transition';
    const releaseButton = reviewer.getByRole('button', { name: 'Release', exact: true });
    for (const [label, action, status] of [
      ['Start', 'start', 'Running'], ['Pause', 'pause', 'Paused'], ['Resume', 'resume', 'Running'],
    ]) {
      assert(await releaseButton.isDisabled(), 'Release must stay disabled before acceptance');
      const changed = await mutate(reviewer, label, taskTransition, 200, undefined, action);
      assert.equal(changed.status, status);
      assert.equal(changed.retryCount, task.retryCount, action + ' must not increment retries');
      await reviewer.getByRole('button', { name: /Implement Export Acceptance/ })
        .getByText(status, { exact: true }).waitFor();
    }
    const retryToken = await reviewer.evaluate(() => JSON.parse(sessionStorage.getItem('bf.studio.session')).token);
    const failReply = await reviewer.request.post(new URL(taskTransition, origin).href, {
      headers: { Authorization: 'Bearer ' + retryToken }, data: { action: 'fail' },
    });
    assert.equal(failReply.status(), 200);
    const failed = await failReply.json();
    assert.equal(failed.status, 'Failed');
    const retryRow = reviewer.getByRole('button', { name: /Implement Export Acceptance/ });
    for (const status of ['Failed', 'Running']) {
      await reviewer.reload();
      await navigateWorkbench(reviewer, false);
      await reviewer.getByRole('tab', { name: /Implementation Factory/ }).click();
      await retryRow.getByText(status, { exact: true }).waitFor();
      await retryRow.press('Enter');
      if (status === 'Failed') {
        const running = await mutate(reviewer, 'Retry', taskTransition, 200, undefined, 'retry');
        assert.equal(running.status, 'Running');
        assert.equal(running.retryCount, failed.retryCount + 1);
        await retryRow.getByText('Running', { exact: true }).waitFor();
      } else {
        const detail = reviewer.getByRole('region', { name: 'Chi tiết Task' });
        await detail.getByText('Retries: ' + (failed.retryCount + 1), { exact: true }).waitFor();
      }
    }
    await reviewer.getByLabel('Assigned Agent').fill('coder-2');
    await reviewer.getByLabel('Worktree Path').fill('/tmp/other-fixture-worktree');
    const review = await mutate(reviewer, 'Submit Review', taskTransition, 200);
    assert.equal(review.status, 'ReviewPending');
    assert.equal(review.assignedAgentId, task.assignedAgentId);
    assert.equal(review.worktreePath, task.worktreePath);
    assert.deepEqual(JSON.parse(review.changedFilesJson), []);
    assert.deepEqual(JSON.parse(review.testSummaryJson), {});
    await reviewer.getByLabel('Code Review / Evidence Notes').fill('Accepted UI fixture transition');
    const accepted = await mutate(reviewer, 'Accept', taskTransition, 200);
    assert.equal(accepted.status, 'Accepted');
    await reviewer.getByRole('region', { name: 'Chi tiết Task' })
      .getByText('Accepted', { exact: true }).waitFor();
    assert(await releaseButton.isEnabled(), 'Admin can release an accepted task');
    assert.deepEqual(JSON.parse(accepted.acceptanceEvidenceJson), {});
    await reviewer.getByRole('tab', { name: /Agent Management/ }).click();
    await reviewer.getByLabel('Agent key', { exact: true }).fill('coder-1');
    await mutate(reviewer, 'Register / Update Agent', '/api/agent/agents', 200);
    await reviewer.getByText('Impl.submit-review', { exact: true }).waitFor();
    await snapshot(reviewer, dir, 'agent-history-1440');
    await mobile.reload();
    await navigateWorkbench(mobile, true);
    await mobile.getByRole('tab', { name: /Approval & History/ }).click();
    const mobileReview = mobile.getByRole('region', { name: '10. Approval & History' });
    await mobileReview.getByRole('button', { name: 'Approve', exact: true }).waitFor();
    assert(await mobileReview.getByRole('button', { name: 'Approve', exact: true }).isDisabled());
    if (dir) await mobileReview.screenshot({ path: path.join(dir, 'review-390.png') });
    await mobile.getByRole('tab', { name: /Implementation Factory/ }).click();
    assert.equal(await mobile.getByRole('button', { name: 'Generate Plan Task' }).count(), 0);
    await mobile.getByRole('button', { name: /Implement Export Acceptance/ }).press('Enter');
    const viewerDetail = mobile.getByRole('region', { name: 'Chi tiết Task' });
    await viewerDetail.getByText('Accepted', { exact: true }).waitFor();
    for (const action of ['Start', 'Pause', 'Resume', 'Retry', 'Submit Review', 'Accept', 'Reject', 'Release']) {
      assert.equal(await viewerDetail.getByRole('button', { name: action, exact: true }).count(), 0,
        'Viewer cannot use ' + action);
    }
    await snapshot(mobile, dir, 'implementation-390');
    await mobile.getByRole('tab', { name: /Agent Management/ }).click();
    await mobile.getByRole('button', { name: /coder-1/ }).press('Enter');
    await mobile.getByText('Impl.submit-review', { exact: true }).waitFor();
    await verifySelectionContrast(mobile.getByRole('button', { name: /coder-1/ }));
    assert(await mobile.getByRole('button', { name: 'Register / Update Agent' }).isDisabled());
    await snapshot(mobile, dir, 'agent-history-390');
    if (dir) {
      for (const [page, width] of [[reviewer, 1440], [mobile, 390]]) {
        await page.getByRole('region', { name: 'Agent event history' })
          .screenshot({ path: path.join(dir, `execution-events-${width}.png`) });
      }
    }
    let release;
    let requestStarted;
    const blocked = new Promise(resolve => { release = resolve; });
    const waiting = new Promise(resolve => { requestStarted = resolve; });
    await mobile.route('**/api/agent/agents/coder-1/history', async route => {
      const response = await route.fetch();
      requestStarted();
      await blocked;
      await route.fulfill({ response });
    }, { times: 1 });
    const other = mobile.getByRole('button', { name: /coder-2/ });
    await other.click();
    await mobile.getByText('No execution events for this agent.').waitFor();
    await mobile.getByRole('button', { name: /coder-1/ }).click();
    const lateResponse = mobile.waitForResponse(response => response.url().endsWith('/coder-1/history'));
    try {
      await waiting;
      await other.click();
      await mobile.getByText('No execution events for this agent.').waitFor();
    } finally {
      release();
    }
    const late = await lateResponse;
    assert.equal(late.status(), 200);
    assert.equal(await late.finished(), null);
    await mobile.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve))));
    assert.equal(await mobile.getByText('Impl.submit-review', { exact: true }).count(), 0);

    const mobileEditor = await browser.newPage({ viewport: { width: 390, height: 844 } });
    await openWorkbench(mobileEditor, origin, editor, password, true);
    await mobileEditor.getByRole('tab', { name: /Implementation Factory/ }).click();
    await mobileEditor.getByRole('button', { name: /Implement Export Acceptance/ }).press('Enter');
    const editorDetail = mobileEditor.getByRole('region', { name: 'Chi tiết Task' });
    await editorDetail.getByText('Accepted', { exact: true }).waitFor();
    assert.equal(await editorDetail.getByRole('button', { name: 'Release', exact: true }).count(), 0);
    const dispatcher = mobileEditor.getByRole('region', { name: 'Danh sách Task triển khai' });
    const mobileTitle = 'Implement Mobile Export Acceptance';
    await dispatcher.getByPlaceholder('e.g. Implement API + tests').fill(mobileTitle);
    await snapshot(mobileEditor, null, 'editor-dispatch-390');
    await dispatcher.getByLabel('Approved Spec').locator(`option[value="${spec.id}"]`).waitFor({ state: 'attached' });
    assert.equal(await dispatcher.getByLabel('Approved Spec').inputValue(), spec.id);
    if (dir) await dispatcher.locator('form').screenshot({ path: path.join(dir, 'editor-dispatch-390.png') });
    const adminToken = await reviewer.evaluate(() => JSON.parse(sessionStorage.getItem('bf.studio.session')).token);
    const headers = { Authorization: 'Bearer ' + adminToken };
    const revisedContent = originalContent + '\nAudit the export.';
    const reapproval = await reviewer.request.post(new URL(specTransition, origin).href, { headers, data: { action: 'approve', specContent: revisedContent } });
    assert.equal(reapproval.status(), 200);
    const refreshedApproval = await reapproval.json();
    assert.notEqual(refreshedApproval.approvedSpecSha256, approval.approvedSpecSha256);
    assert.equal((await reviewer.request.post(new URL(specTransition, origin).href, { headers, data: { action: 'handoff' } })).status(), 200);
    const unpinned = await reviewer.request.post(new URL(specsPath, origin).href, { headers, data: { projectId: 'crm', title: 'Unpinned approval' } });
    assert.equal(unpinned.status(), 201);
    const unpinnedId = (await unpinned.json()).id;
    assert.equal((await reviewer.request.post(new URL(specsPath + '/' + unpinnedId + '/transition', origin).href, { headers, data: { action: 'approve' } })).status(), 200);
    let posts = 0;
    mobileEditor.on('request', request => {
      if (request.method() === 'POST' && new URL(request.url()).pathname === taskPath) posts++;
    });
    const conflict = await mutate(mobileEditor, 'Generate Plan Task', taskPath, 409, originalPin);
    assert.equal(conflict.code, 'SPEC_APPROVAL_CONFLICT');
    await mobileEditor.getByRole('alert').filter({ hasText: /Phê duyệt spec đã thay đổi/ }).waitFor();
    assert.equal(await dispatcher.getByPlaceholder('e.g. Implement API + tests').inputValue(), mobileTitle);
    assert.equal(await dispatcher.getByLabel('Approved Spec').inputValue(), spec.id);
    assert.equal(posts, 1);
    const refreshedPin = [2, refreshedApproval.approvedSpecSha256];
    const mobileTask = await mutate(mobileEditor, 'Generate Plan Task', taskPath, 201, refreshedPin);
    assert.equal(posts, 2);
    assert.equal(mobileTask.specTaskId, spec.id);
    assert.equal(mobileTask.title, mobileTitle);
    assert.equal(mobileTask.status, 'Planned');
    assert.equal(mobileTask.specContentSnapshot, revisedContent);
    assert.equal(mobileTask.specSha256, refreshedPin[1]);
    await mobileEditor.reload();
    await navigateWorkbench(mobileEditor, true);
    await mobileEditor.getByRole('tab', { name: /Implementation Factory/ }).click();
    const taskRow = dispatcher.getByRole('button', { name: /Implement Mobile Export Acceptance/ });
    await taskRow.press('Enter');
    await taskRow.getByText('Planned', { exact: true }).waitFor();
    assert.match(await taskRow.getAttribute('class'), /\bis-selected\b/);
    const detail = mobileEditor.getByRole('region', { name: 'Chi tiết Task' });
    await detail.getByTitle(mobileTask.specSha256).waitFor();
    if (dir) await dispatcher.screenshot({ path: path.join(dir, 'editor-dispatch-persisted-390.png') });
    await mobileEditor.reload();
    await navigateWorkbench(mobileEditor, true);
    await mobileEditor.getByRole('tab', { name: /Implementation Factory/ }).click();
    await dispatcher.getByLabel('Approved Spec').selectOption(unpinnedId);
    await dispatcher.getByText(/Spec này cần được duyệt lại/).waitFor();
    assert(await dispatcher.getByRole('button', { name: 'Generate Plan Task' }).isDisabled());
    assert.equal(posts, 2);
    console.log('PASS real Agent Workbench version, approval, handoff, dispatch, review and event history');
  } finally {
    await browser?.close();
    await vite.close();
  }
})().catch(reportStudioSmokeFailure);
