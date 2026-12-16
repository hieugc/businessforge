const assert=require("node:assert/strict"), fs=require("node:fs/promises"), path=require("node:path"), crypto=require("node:crypto"), net=require("node:net");
const {pathToFileURL}=require("node:url");
const os=require("node:os");

async function openGeneration(page, mobile) {
  if (mobile) await page.getByRole('button', { name: 'Mở điều hướng' }).click();
  await page.locator('[data-tour="nav-projects"]').click();
  await page.locator('article').filter({ has: page.locator('code').filter({ hasText: /^crm$/ }) })
    .getByRole('button', { name: 'Open Studio' }).click();
  await page.getByRole('tab', { name: /Sinh & tải/ }).click();
}

async function signIn(page, origin) {
  await page.goto(origin);
  await page.getByLabel('Tên đăng nhập').fill(process.env.BF_SMOKE_USERNAME);
  await page.getByLabel('Mật khẩu').fill(process.env.BF_SMOKE_PASSWORD);
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
}

async function submitJobLookup(page, id) {
  await page.getByLabel('Job ID', { exact: true }).fill(id);
  await page.getByRole('button', { name: 'Tải job', exact: true }).click();
}

async function loadJob(page, id) {
  const response = page.waitForResponse(result => result.request().method() === 'GET' &&
    new URL(result.url()).pathname === '/api/generation-jobs/' + id, { timeout: 6000 });
  await submitJobLookup(page, id);
  return response;
}

async function interruptJobLookup(page, id) {
  const endpoint = '/api/generation-jobs/' + id;
  await page.route('**' + endpoint, route => route.abort('failed'), { times: 1 });
  const failed = page.waitForEvent('requestfailed', { predicate: request => new URL(request.url()).pathname === endpoint });
  await submitJobLookup(page, id);
  await failed;
  const failure = page.locator('.bf-generation-explorer').getByRole('alert').filter({ hasText: 'Failed to fetch' });
  await failure.waitFor();
  assert.equal(await page.locator('.bf-generation-job').count(), 0);
  return failure;
}

async function captureStatus(page, evidence, job, status, width) {
  await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
  const panel = page.locator('.bf-generation-job');
  const heading = panel.getByRole('heading', { name: 'crm · ' + status, exact: true });
  await heading.waitFor({ timeout: 12000 });
  await panel.getByText('SHA-256: ' + job.manifestSha256, { exact: true }).waitFor();
  await panel.getByText('Chưa có artifact.', { exact: true }).waitFor();
  assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
  if (evidence) {
    await panel.screenshot({ path: path.join(evidence, `generation-${status.toLowerCase()}-${width}.png`) });
    assert(await heading.isVisible(), `${status} still displayed after capture`);
  }
}

async function captureLiveStates(page, queuedPage, origin, evidence, submitted, runningResponse) {
  const result = await runningResponse;
  assert.equal(result.status(), 200);
  const running = await result.json();
  assert.equal(running.id, submitted.id);
  assert.equal(running.revisionId, submitted.revisionId);
  assert.equal(running.manifestSha256, submitted.manifestSha256);
  assert.equal(running.attemptCount, 1);
  assert(running.claimedAt);

  const token = await queuedPage.evaluate(() => JSON.parse(sessionStorage.getItem('bf.studio.session')).token);
  const headers = { authorization: 'Bearer ' + token };
  const queuedResponse = await queuedPage.request.post(origin + '/api/projects/crm/generation-jobs', {
    headers: { ...headers, 'Idempotency-Key': crypto.randomUUID() },
    data: { manifestVersion: submitted.manifestVersion, manifestSha256: submitted.manifestSha256 },
  });
  assert.equal(queuedResponse.status(), 202);
  const queued = await queuedResponse.json();
  assert.equal(queued.status, 'Pending');
  assert.equal(queued.revisionId, submitted.revisionId);
  assert.notEqual(queued.id, running.id);

  const pendingResponse = await loadJob(queuedPage, queued.id);
  assert.equal(pendingResponse.status(), 200);
  const persistedPending = await pendingResponse.json();
  assert.equal(persistedPending.id, queued.id);
  assert.equal(persistedPending.revisionId, submitted.revisionId);
  assert.equal(persistedPending.status, 'Pending');
  assert.equal(persistedPending.attemptCount, 0);
  await captureStatus(queuedPage, evidence, queued, 'Pending', 390);
  await captureStatus(queuedPage, evidence, queued, 'Pending', 1440);
  await captureStatus(page, evidence, running, 'Running', 390);
  await captureStatus(page, evidence, running, 'Running', 1440);

  const cancelledResponse = await queuedPage.request.post(origin + '/api/generation-jobs/' + queued.id + '/cancel', { headers });
  assert.equal(cancelledResponse.status(), 200);
  const cancelled = await cancelledResponse.json();
  assert.equal(cancelled.status, 'Cancelled');
  assert.equal(cancelled.attemptCount, 0);
  if (evidence) await fs.writeFile(path.join(evidence, 'generation-active.json'), JSON.stringify({
    running: { id: running.id, status: running.status, attemptCount: running.attemptCount },
    pending: { id: queued.id, status: persistedPending.status, attemptCount: persistedPending.attemptCount },
    cancelled: cancelled.status,
  }, null, 2));
  await queuedPage.close();
}

async function captureFailed(page, evidence, submitted) {
  await captureStatus(page, evidence, submitted, 'Failed', 1440);
  await page.setViewportSize({ width: 390, height: 844 });
  await page.reload();
  await openGeneration(page, true);
  const response = await loadJob(page, submitted.id);
  assert.equal(response.status(), 200);
  const failed = await response.json();
  assert.equal(failed.id, submitted.id);
  assert.equal(failed.status, 'Failed');
  assert.equal(failed.revisionId, submitted.revisionId);
  assert.equal(failed.manifestSha256, submitted.manifestSha256);
  assert.equal(failed.attemptCount, 3);
  assert.deepEqual(failed.artifactRefs, []);
  const attempts = failed.executionHistory.map(({ attemptNumber, status, failureCode }) => [attemptNumber, status, failureCode]);
  assert.deepEqual(attempts, [1, 2, 3].map(attempt => [attempt, 'Failed', 'DirectoryNotFoundException']));
  await captureStatus(page, evidence, submitted, 'Failed', 390);
  if (evidence) await fs.writeFile(path.join(evidence, 'generation-failed.json'), JSON.stringify({
    id: failed.id, status: failed.status, attemptCount: failed.attemptCount,
    attempts,
  }, null, 2));
}

(async()=>{
 const root=path.resolve(__dirname,"..","..","src","BusinessForge.Studio");
 const target=new URL(process.env.BF_SMOKE_URL);
 assert.ok(target.protocol==="http:" && target.hostname==="127.0.0.1" && target.port &&
   !target.username && !target.password && target.pathname==="/" && !target.search && !target.hash,
   "Use a disposable loopback Control API");
 assert.ok(process.env.BF_SMOKE_USERNAME && process.env.BF_SMOKE_PASSWORD,"Set disposable credentials in the environment");
 process.env.BF_STUDIO_API_PORT=target.port;
 const {createServer}=await import(pathToFileURL(path.join(root,"node_modules/vite/dist/node/index.js")));
 const {chromium}=require(process.env.BF_SMOKE_PLAYWRIGHT_MODULE || "playwright");
 const socket=net.createServer();
 await new Promise(resolve=>socket.listen(0,"127.0.0.1",resolve));
 const port=socket.address().port;
 await new Promise(resolve=>socket.close(resolve));
 const cacheDir=await fs.mkdtemp(path.join(os.tmpdir(),"bf-studio-vite-"));
 const vite=await createServer({root,configFile:path.join(root,"vite.config.ts"),
  cacheDir,logLevel:"error",
  server:{host:"127.0.0.1",port,strictPort:true,hmr:false,watch:null}});
 let browser;
 try{
   await vite.listen(port);
   browser=await chromium.launch({headless:true});
   const page=await browser.newPage({acceptDownloads:true,viewport:{width:1440,height:900}});
   const evidence=process.env.BF_SMOKE_EVIDENCE_DIR;
   if(evidence) await fs.mkdir(evidence,{recursive:true});
   const origin = 'http://127.0.0.1:' + port;
   await signIn(page, origin);
   await openGeneration(page, false);
   let queuedPage;
   if (process.env.BF_SMOKE_GENERATION_ACTIVE_STATES === '1') {
     queuedPage = await browser.newPage({ viewport: { width: 390, height: 844 } });
     await signIn(queuedPage, origin);
     await openGeneration(queuedPage, true);
   }
   const creation=page.waitForResponse(r=>r.request().method()==="POST"&&r.url().endsWith("/api/projects/crm/generation-jobs"));
   const running = queuedPage && page.waitForResponse(async r => r.ok() &&
     r.request().method() === 'GET' && new URL(r.url()).pathname.startsWith('/api/generation-jobs/') &&
     (await r.json()).status === 'Running', { timeout: 12000 });
   await page.getByRole("button",{name:"Generate application"}).click();
   const answer=await creation;
   assert.equal(answer.status(),202);
   const submitted=await answer.json();
   const id=submitted.id;
   assert(submitted.revisionId, "A real revision pins this job");
   assert.match(submitted.manifestSha256,/^[a-f0-9]{64}$/);
   if (process.env.BF_SMOKE_GENERATION_EXPECT_FAILURE === '1') {
     await captureFailed(page, evidence, submitted);
     console.log('Studio browser: real worker failure persisted and reread at 390px.');
     return;
   }
   if (queuedPage) await captureLiveStates(page, queuedPage, origin, evidence, submitted, running);
   console.log("Studio sign-in and CRM generation button returned 202.");
   const complete=page.getByRole("heading",{name:"crm · Completed",exact:true});
   const failed=page.getByRole("heading",{name:"crm · Failed",exact:true});
   await complete.or(failed).waitFor({timeout:180000});
   assert.equal(await failed.count(),0,"CRM worker reported Failed");
   const stages=page.getByRole("list",{name:"Generation stage receipts"});
   await stages.getByText("Clean-Room Acceptance",{exact:true}).waitFor();
   await stages.getByRole("listitem").filter({hasText:"Clean-Room Acceptance"}).getByText("NotRun",{exact:true}).waitFor();
   if(evidence) await stages.screenshot({path:path.join(evidence,"generation-stages-1440.png")});
   const report=page.locator("li").filter({hasText:"test-report.json"});
   await report.getByRole("button",{name:"Xem JSON"}).click();
   const reportPanel=page.getByRole("region",{name:"Build and test checks"});
   await reportPanel.getByRole("heading",{name:"Kết quả kiểm tra (Passed)"}).waitFor();
   const counts=await reportPanel.locator("dd").allTextContents();
   assert(Number(counts[0])>0,"Production report exposes its actual passed count");
   assert.deepEqual(counts.slice(1),["0","0","0"]);
   if(evidence) {
     await reportPanel.screenshot({path:path.join(evidence,"generation-checks-1440.png")});
     await complete.evaluate(heading=>heading.scrollIntoView({block:"center"}));
     await page.screenshot({path:path.join(evidence,"generation-job-1440.png")});
   }
   const artifact=page.locator("li").filter({hasText:"generated-source.zip"});
   const waiting=page.waitForEvent("download");
   await artifact.getByRole("button",{name:"Tải ứng dụng ZIP"}).click();
   const download=await waiting;
   assert.equal(download.suggestedFilename(),"generated-source.zip");
   const bytes=await fs.readFile(await download.path());
   assert.ok((await artifact.locator("small").textContent()).includes(crypto.createHash("sha256").update(bytes).digest("hex")));
   if(evidence) await artifact.screenshot({path:path.join(evidence,"generation-artifact-1440.png")});
   await page.setViewportSize({width:390,height:844});
   await page.reload();
   await openGeneration(page, true);
   const lookupFailure = await interruptJobLookup(page, id);
   if(evidence) await lookupFailure.screenshot({path:path.join(evidence,'generation-lookup-interrupted-390.png')});
   assert.equal((await loadJob(page, id)).status(), 200);
   await complete.waitFor();
   assert.equal(await page.locator('.bf-generation-explorer').getByRole('alert').count(), 0);
   await page.locator(".bf-generation-job > p").filter({hasText:"SHA-256: "+submitted.manifestSha256}).waitFor();
   assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
   if(evidence) {
     await complete.evaluate(heading=>heading.scrollIntoView({block:"center"}));
     await page.screenshot({path:path.join(evidence,"generation-job-390.png")});
     await stages.screenshot({path:path.join(evidence,"generation-stages-390.png")});
     await artifact.screenshot({path:path.join(evidence,"generation-artifact-390.png")});
     await report.getByRole("button",{name:"Xem JSON"}).click();
     await reportPanel.screenshot({path:path.join(evidence,"generation-checks-390.png")});
   }
   console.log("Studio browser: CRM Completed and ZIP download SHA-256 matched.");
 } finally {if(browser)await browser.close();await vite.close();await fs.rm(cacheDir,{recursive:true,force:true});}
})().catch(error=>{console.error(String(error).replaceAll(process.env.BF_SMOKE_PASSWORD || "__NO_PASSWORD_SET__", "[redacted]"));process.exitCode=1;});
