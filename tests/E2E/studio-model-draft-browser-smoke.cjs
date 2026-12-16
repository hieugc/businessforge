const assert = require('node:assert/strict');
const path = require('node:path');
const {pathToFileURL} = require('node:url');
const {createHash} = require('node:crypto');
const fixture = require('../../business/projects/crm.json');

(async () => {
  const root=path.resolve(__dirname,'../../src/BusinessForge.Studio');
  const {createServer}=await import(pathToFileURL(path.join(root,'node_modules/vite/dist/node/index.js')));
  const {chromium}=require(process.env.BF_SMOKE_PLAYWRIGHT_MODULE||'playwright');
  const vite=await createServer({root,configFile:false,logLevel:'error',server:{host:'127.0.0.1',port:0}});
  let browser;
  try {
    await vite.listen();
    browser=await chromium.launch({headless:true});
    let head={revisionId:null,canonicalSnapshot:JSON.stringify(fixture),projectId:'crm',schemaVersion:'1.0',digest:'0'.repeat(64)};
    let commits=0,attempts=0,denyWrites=false;
    let queuedJob;
    const jobId='00000000-0000-4000-8000-000000000777';
    async function editor(role) {
      const page=await browser.newPage();
      await page.route((url) => url.pathname.startsWith('/api/'),async route=>{
        const url=new URL(route.request().url());
        if(url.pathname==='/api/auth/login')return route.fulfill({json:{token:'fixture-token'}});
        if(url.pathname==='/api/auth/me')return route.fulfill({json:{userId:'fixture-user',workspaceId:'fixture-workspace',role}});
        if(url.pathname==='/api/projects')return route.fulfill({json:[{id:'crm',name:'CRM fixture',entityCount:fixture.entities.length}]});
        if(url.pathname.endsWith('/manifest'))return route.fulfill({json:head});
        if(url.pathname==='/api/projects/crm/generation-jobs') {
          const body=route.request().postDataJSON();
          assert.equal(body.manifestSha256,head.digest);
          assert.equal(body.manifestVersion,head.schemaVersion);
          assert.ok(route.request().headers()['idempotency-key']);
          queuedJob={id:jobId,status:'Queued',projectId:'crm',artifactRefs:[],...body};
          return route.fulfill({status:201,json:queuedJob});
        }
        if(url.pathname==='/api/generation-jobs/'+jobId)
          return route.fulfill({json:queuedJob});
        if(url.pathname.endsWith('/revisions')) {
          attempts++;
          const data=route.request().postDataJSON();
          if(denyWrites||role==='Viewer')return route.fulfill({status:403,json:{error:'revoked'}});
          if(data.baseRevisionId!==head.revisionId)return route.fulfill({status:409,json:{error:'stale'}});
          assert.equal(data.digest,createHash('sha256').update(data.canonicalSnapshot).digest('hex'));
          const id='ui-'+ ++commits;
          head={...head,revisionId:id,canonicalSnapshot:data.canonicalSnapshot,digest:data.digest};
          return route.fulfill({status:201,json:{id,...head}});
        }
        return route.fulfill({status:404});
      });
      await page.goto(vite.resolvedUrls.local[0]);
      await page.getByLabel('Tên đăng nhập').fill('fixture');
      await page.getByLabel('Mật khẩu').fill('fixture');
      await page.getByRole('button',{name:'Đăng nhập',exact:true}).click();
      await page.locator('[data-tour="nav-projects"]').click();
      await page.getByRole('button',{name:'Open Studio'}).click();
      await page.getByRole('heading',{name:'Entities',exact:true}).waitFor();
      return page;
    }
    async function rename(page,from,to) {
      await page.getByRole('button',{name:'Đổi tên '+from,exact:true}).click();
      await page.getByLabel('Tên field mới').fill(to);
      await page.getByRole('button',{name:'Lưu tên',exact:true}).click();
    }
    const a=await editor('Editor'), b=await editor('Editor');
    await a.getByRole('tab',{name:'JSON source',exact:true}).click();
    const permissionSource=a.getByRole('textbox',{name:'Canonical Business Definition',exact:true});
    const originalDraft=await permissionSource.inputValue();
    const grantDraft=JSON.parse(originalDraft);
    grantDraft.grants.push({roleId:'Viewer',featureId:'CRM.LEADS.ASSIGN',action:'Update',scopeKind:'workspace'});
    await permissionSource.fill(JSON.stringify(grantDraft,null,2));
    await a.getByRole('tab',{name:'Features & rules',exact:true}).click();
    const review=a.getByRole('region',{name:'Đối chiếu quyền khai báo',exact:true});
    const newGrant=review.getByRole('row').filter({hasText:'CRM.LEADS.ASSIGN'});
    await newGrant.getByRole('cell',{name:'Thêm',exact:true}).waitFor();
    assert.equal(await newGrant.getByRole('cell',{name:'Viewer',exact:true}).count(),1);
    await a.getByRole('tab',{name:'JSON source',exact:true}).click();
    await permissionSource.fill(originalDraft);
    await a.getByRole('tab',{name:'Data model',exact:true}).click();
    await a.getByText('Relationship graph · 1 links',{exact:true}).waitFor();
    const lead=a.getByRole('button',{name:'Nối từ Lead',exact:true});
    const contact=a.getByRole('button',{name:'Nối từ Contact',exact:true});
    await contact.focus();
    await a.keyboard.press('Enter');
    await lead.focus();
    await a.keyboard.press('Enter');
    assert.equal(await a.getByLabel('From',{exact:true}).inputValue(),'Contact');
    assert.equal(await a.getByLabel('To',{exact:true}).inputValue(),'Lead');

    await lead.locator('xpath=ancestor::*[local-name()="svg"]').evaluate(svg =>
      svg.scrollIntoView({block:'center',inline:'nearest'}));
    const from=await lead.boundingBox(),to=await contact.boundingBox();
    assert.ok(from&&to);
    for (const [name, box] of [['Lead', from], ['Contact', to]]) {
      const hit=await a.evaluate(({x,y,width,height}) => document.elementFromPoint(x+width/2,y+height/2)
        ?.closest('[data-relationship-node]')?.getAttribute('data-relationship-node'),box);
      assert.equal(hit,name,'Drag endpoint must be visible and unobscured');
    }
    await a.mouse.move(from.x+from.width/2,from.y+from.height/2);
    await a.mouse.down();
    await a.mouse.move(to.x+to.width/2,to.y+to.height/2,{steps:10});
    await a.mouse.up();
    assert.equal(await a.getByLabel('From',{exact:true}).inputValue(),'Lead');
    assert.equal(await a.getByLabel('To',{exact:true}).inputValue(),'Contact');
    assert.equal(await a.getByRole('button',{name:'Save revision',exact:true}).isDisabled(),true);

    await a.getByPlaceholder('e.g. LeadContacts').fill('AdditionalContacts');
    await a.getByPlaceholder('e.g. LeadId').fill('LeadId');
    await a.getByLabel('Inverse name').fill('AdditionalLead');
    await a.getByRole('button',{name:'Add relationship',exact:true}).click();
    await a.getByText('Relationship graph · 2 links',{exact:true}).waitFor();
    await a.getByLabel('New entity').fill('Invoice');
    await a.getByRole('tab',{name:'JSON source'}).click();
    await a.getByRole('tab',{name:'Data model'}).click();
    assert.equal(await a.getByLabel('New entity').inputValue(),'Invoice');
    await a.getByRole('button',{name:'Add entity',exact:true}).click();
    await a.getByText('Invoice',{exact:true}).first().waitFor();
    await a.getByRole('tab',{name:/Sinh & tải/}).click();
    await a.getByRole('button',{name:'Generate application',exact:true}).isDisabled().then(value=>assert.equal(value,true));
    await a.getByRole('tab',{name:/Thiết kế/}).click();
    const original=fixture.entities.find(e=>e.name==='Lead').fields.find(f=>f.name==='Name');
    assert.ok(original);
    await rename(a,'Lead.Name','FullName');
    await a.getByRole('button',{name:'Xóa Contact.LeadId',exact:true}).click();
    await a.getByRole('alert').filter({hasText:'relationship Contacts'}).waitFor();
    await a.getByRole('button',{name:'Hoàn tác',exact:true}).click();
    await a.getByRole('button',{name:'Đổi tên Lead.Name',exact:true}).waitFor();
    await a.getByRole('button',{name:'Làm lại',exact:true}).click();
    await a.getByRole('button',{name:'Đổi tên Lead.FullName',exact:true}).waitFor();
    await a.getByRole('tab',{name:'JSON source'}).click();
    const json=a.getByRole('textbox',{name:'Canonical Business Definition'});
    const draft=await json.inputValue();
    await json.fill('{');
    assert.equal(await a.getByRole('button',{name:'Save revision',exact:true}).isDisabled(),true);
    await json.fill(draft);
    await a.getByRole('button',{name:'Save revision',exact:true}).click();
    await a.getByText('Revision đã được lưu: ui-1',{exact:true}).waitFor();
    const saved=JSON.parse(head.canonicalSnapshot);
    assert.equal(saved.entities.find(e=>e.name==='Lead').fields.find(f=>f.name==='FullName').id,original.id??'Lead.Name');
    assert.equal(saved.relationships[0].inverseName,fixture.relationships[0].inverseName);
    assert.ok(saved.entities.some(entity=>entity.name==='Invoice'));
    assert.equal(saved.relationships.find(item=>item.name==='AdditionalContacts').inverseName,'AdditionalLead');
    await a.getByRole('tab',{name:/Sinh & tải/}).click();
    await a.getByRole('button',{name:'Generate application',exact:true}).click();
    await a.getByRole('heading',{name:'crm · Queued',exact:true}).waitFor();

    await rename(b,'Lead.Name','AlternativeName');
    await b.getByRole('button',{name:'Save revision',exact:true}).click();
    await b.getByRole('alert').filter({hasText:'Revision đã thay đổi'}).waitFor();
    assert.equal(commits,1);
    await b.getByRole('button',{name:'Đổi tên Lead.AlternativeName',exact:true}).waitFor();
    denyWrites=true;
    await b.getByRole('button',{name:'Save revision',exact:true}).click();
    await b.getByRole('alert').filter({hasText:'Quyền chỉnh sửa đã bị thu hồi'}).waitFor();
    assert.equal(await b.getByRole('button',{name:'Save revision',exact:true}).count(),0);
    const viewer=await editor('Viewer');
    assert.equal(await viewer.getByRole('button',{name:'Add field',exact:true}).count(),0);
    assert.equal(await viewer.getByRole('button',{name:'Nối từ Lead',exact:true}).count(),0);
    assert.equal(await viewer.getByRole('button',{name:'Generate application',exact:true}).count(),0);
    await viewer.getByRole('tab',{name:'JSON source'}).click();
    assert.equal(await viewer.getByRole('textbox',{name:'Canonical Business Definition'}).isEditable(),false);
    assert.equal(attempts,3);
    console.log('PASS: Studio keyboard/drag relationships, tab form preservation, visual rename, FK guard, undo/redo, JSON recovery, inverseName, concurrent-draft 409 and live role denial.');
  } finally {
    if(browser)await browser.close();
    await vite.close();
  }
})().catch(error=>{console.error(error);process.exitCode=1;});
