const assert=require('node:assert/strict');
const {verifyStudioApiValidation}=require('./studio-api-validation-browser-smoke.cjs');
const path=require('node:path');
const {pathToFileURL}=require('node:url');
const {mkdtemp,rm}=require('node:fs/promises');
const {tmpdir}=require('node:os');

async function main(){
  const api=new URL(process.env.BF_SMOKE_URL);
  assert.equal(api.origin,'http://127.0.0.1:'+api.port,'Use only the disposable loopback Control API');
  assert.ok(api.port&&!api.username&&!api.password&&!api.search&&!api.hash&&api.pathname==='/');
  assert.ok(process.env.BF_SMOKE_USERNAME&&process.env.BF_SMOKE_PASSWORD);
  const root=path.resolve(__dirname,'../../src/BusinessForge.Studio');
  const {createServer}=await import(pathToFileURL(path.join(root,'node_modules/vite/dist/node/index.js')));
  const {chromium}=require(process.env.BF_SMOKE_PLAYWRIGHT_MODULE||'playwright');
  const cacheDir=await mkdtemp(path.join(tmpdir(),'bf-studio-revision-vite-'));
  let vite,browser;
  try{
    vite=await createServer({root,configFile:false,cacheDir,logLevel:'error',
      server:{host:'127.0.0.1',port:0,proxy:{'/api':api.origin,'/health':api.origin}}});
    await vite.listen();
    browser=await chromium.launch({headless:true});
    async function openEditor(username=process.env.BF_SMOKE_USERNAME){
      // browser.newPage creates an isolated context for each editor.
      const page=await browser.newPage();
      page.setDefaultTimeout(10000);
      await page.goto(vite.resolvedUrls.local[0]);
      await page.getByLabel('Tên đăng nhập').fill(username);
      await page.getByLabel('Mật khẩu').fill(process.env.BF_SMOKE_PASSWORD);
      await page.getByRole('button',{name:'Đăng nhập',exact:true}).click();
      await page.locator('[data-tour="nav-projects"]').click();
      const manifest=page.waitForResponse(response=>response.request().method()==='GET'&&
        new URL(response.url()).pathname==='/api/projects/crm/manifest');
      await page.locator('article').filter({has:page.locator('code').filter({hasText:/^crm$/})})
        .getByRole('button',{name:'Open Studio'}).click();
      const response=await manifest;
      assert.equal(response.status(),200);
      const {revisionId}=await response.json();
      assert.match(revisionId,/^[0-9a-f-]{36}$/i);
      await page.getByRole('heading',{name:'Entities',exact:true}).waitFor();
      return {page,revisionId};
    }
    const first=await openEditor(process.env.BF_SMOKE_EDITOR_USERNAME);
    const second=await openEditor(process.env.BF_SMOKE_SECOND_EDITOR_USERNAME);
    const {page:a,revisionId:baseRevisionId}=first;
    const {page:b}=second;
    assert.equal(second.revisionId,baseRevisionId);
    await verifyStudioApiValidation(a,baseRevisionId);
    await a.getByRole('tab',{name:'JSON source',exact:true}).click();
    const json=a.getByRole('textbox',{name:'Canonical Business Definition',exact:true});
    const valid=await json.inputValue();
    const invalid=JSON.parse(valid);
    invalid.entities[0].fields[0].type='NoSuchType';
    await json.fill(JSON.stringify(invalid,null,2));
    const validation=a.waitForResponse(response=>response.request().method()==='POST'&&
      response.url().endsWith('/api/projects/crm/revisions'));
    await a.getByRole('button',{name:'Save revision',exact:true}).click();
    assert.equal((await validation).status(),422);
    await a.getByRole('alert').filter({hasText:'NoSuchType'}).waitFor();
    assert.match(await json.inputValue(),/NoSuchType/);
    await json.fill(valid);
    await a.getByRole('tab',{name:'Data model',exact:true}).click();
    const drafts=[{page:a,name:'BuyerName'},{page:b,name:'CustomerName'}];
    for(const {page,name} of drafts){
      await page.getByRole('button',{name:'Đổi tên Lead.Name',exact:true}).click();
      await page.getByLabel('Tên field mới').fill(name);
      await page.getByRole('button',{name:'Lưu tên',exact:true}).click();
    }
    async function save({page,name}){
      const waiting=page.waitForResponse(r=>r.request().method()==='POST'&&r.url().endsWith('/api/projects/crm/revisions'));
      await page.getByRole('button',{name:'Save revision',exact:true}).click();
      const response=await waiting;
      // Both editor requests were constructed from the same original head.
      assert.equal(response.request().postDataJSON().baseRevisionId,baseRevisionId);
      return {page,name,response};
    }
    const results=await Promise.all(drafts.map(save));
    assert.deepEqual(results.map(({response})=>response.status()).sort(),[201,409]);
    const winner=results.find(({response})=>response.status()===201);
    const loser=results.find(({response})=>response.status()===409);
    const stored=await winner.response.json();
    const manifest=JSON.parse(stored.canonicalSnapshot);
    const field=manifest.entities.find(entity=>entity.name==='Lead').fields.find(item=>item.name===winner.name);
    const fixture=require('../../business/projects/crm.json');
    const original=fixture.entities.find(entity=>entity.name==='Lead').fields.find(item=>item.name==='Name');
    assert.equal(field.id,original.id??'Lead.Name');
    assert.equal(manifest.relationships[0].inverseName,fixture.relationships[0].inverseName);
    await loser.page.getByRole('alert').filter({hasText:'Revision đã thay đổi'}).waitFor();
    await loser.page.getByRole('button',{name:'Đổi tên Lead.'+loser.name,exact:true}).waitFor();
    await loser.page.getByText('Xem draft và revision trên máy chủ',{exact:true}).click();
    assert.match(await loser.page.getByRole('textbox',{name:'Draft của bạn',exact:true}).inputValue(),new RegExp(loser.name));
    assert.match(await loser.page.getByRole('textbox',{name:'Revision máy chủ',exact:true}).inputValue(),new RegExp(winner.name));
    const {page:reader,revisionId:storedHead}=await openEditor();
    assert.equal(storedHead,stored.id);
    await reader.getByRole('button',{name:'Đổi tên Lead.'+winner.name,exact:true}).waitFor();
    assert.equal(await reader.getByRole('button',{name:'Đổi tên Lead.'+loser.name,exact:true}).count(),0);
    await reader.getByRole('tab',{name:'Features & rules',exact:true}).click();
    const review=reader.getByRole('region',{name:'Quyền hiệu lực của revision',exact:true});
    await review.getByRole('button',{name:'Tải quyền hiệu lực',exact:true}).click();
    const approve=review.getByRole('button',{name:'Duyệt đúng revision này',exact:true});
    await approve.waitFor();
    const approval=reader.waitForResponse(r=>r.request().method()==='POST'&&r.url().endsWith('/api/projects/crm/revision-approvals'));
    await approve.click();
    assert.equal((await approval).status(),200);
    await review.getByText('Đã duyệt revision '+stored.id,{exact:true}).waitFor();
    assert.equal(await approve.isDisabled(),true);
    await reader.getByRole('tab',{name:'Rule tests',exact:true}).click();
    const designer=reader.getByRole('region',{name:'Rule test cases',exact:true});
    await designer.getByLabel('Mã test case').fill('converted-assignment-browser');
    const saveCase=designer.getByRole('button',{name:'Lưu test case',exact:true});
    const runCase=designer.getByRole('button',{name:'Chạy case đã lưu',exact:true});
    assert.equal(await runCase.isDisabled(),true);
    await designer.getByLabel('Case JSON').fill('{');
    await saveCase.click();
    await designer.getByRole('alert').waitFor();
    assert.equal(await designer.getByRole('alert').evaluate(el=>el===document.activeElement),true);
    await designer.getByLabel('Case JSON').fill(JSON.stringify({
      featureId:'CRM.LEADS.ASSIGN',workflowId:'CRM.LEADS.LIFECYCLE',ruleIds:[],fixtureRefs:[],
      given:'Converted',input:{'lead-id':'11111111-1111-4111-8111-111111111111','owner-id':'22222222-2222-4222-8222-222222222222'},
      expected:{state:'Converted',errorCode:'LEAD_TERMINAL'},
    }));
    await saveCase.click();
    await designer.getByText(/Đã nạp case converted-assignment-browser/).waitFor();
    await reader.reload();
    await reader.locator('[data-tour="nav-projects"]').click();
    await reader.locator('article').filter({has:reader.locator('code').filter({hasText:/^crm$/})})
      .getByRole('button',{name:'Open Studio'}).click();
    await reader.getByRole('tab',{name:'Rule tests',exact:true}).click();
    await designer.getByLabel('Mã test case').fill('converted-assignment-browser');
    await designer.getByRole('button',{name:'Tải case đã lưu',exact:true}).click();
    await designer.getByText(/Đã nạp case converted-assignment-browser/).waitFor();
    assert.equal(await designer.getByText('Kết quả: passed',{exact:true}).count(),0);
    await designer.getByLabel('Case JSON').fill('{}'); // Running never uses unsaved edits.
    await runCase.click();
    await designer.getByText('Kết quả: passed',{exact:true}).waitFor();
    assert.match(await designer.locator('pre').innerText(),/LEAD_TERMINAL/);
    console.log('PASS: two Studio contexts against real Control API, HTTP 422/201/409, stable ID and inverseName, loser draft retained and compared.');
  }finally{
    if(browser)await browser.close();
    if(vite)await vite.close();
    await rm(cacheDir,{recursive:true,force:true});
  }
}
main().catch(error=>{
  console.error(String(error).replaceAll(process.env.BF_SMOKE_PASSWORD||'__NO_PASSWORD_SET__','[redacted]'));
  process.exitCode=1;
});
