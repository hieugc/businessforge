const assert = require('node:assert/strict');
const fs = require('node:fs/promises');
const os = require('node:os');
const path = require('node:path');
const {pathToFileURL} = require('node:url');

(async () => {
  const source = await fs.realpath(path.resolve(process.argv[2]));
  const modules = path.resolve(process.env.BF_SMOKE_STUDIO_MODULES ||
    path.join(__dirname,'../../src/BusinessForge.Studio/node_modules'));
  const api = new URL(process.env.BF_SMOKE_API_URL);
  assert.equal(api.hostname,'127.0.0.1');
  assert.equal(api.protocol,'http:');
  const {createServer} = await import(pathToFileURL(path.join(modules,'vite/dist/node/index.js')));
  const {chromium} = require(process.env.BF_SMOKE_PLAYWRIGHT_MODULE || 'playwright');
  const cacheDir = await fs.mkdtemp(path.join(os.tmpdir(),'bf-crm-create-vite-'));
  let vite, browser;
  try {
    vite = await createServer({root:source, cacheDir, configFile:false, logLevel:'error',
      server:{host:'127.0.0.1',port:0,fs:{allow:[source,modules]},proxy:{'/api':api.origin}}});
    await vite.listen();
    const base = vite.resolvedUrls.local[0];
    const list = '#/resources/CRM.LEADS.LIST';
    const create = list+'/new';
    const leadsUrl = '/api/leads';
    const roleConnect = async (page, role) => {
      await page.getByLabel('Access token from configured identity provider').fill(role);
      await page.getByRole('button',{name:'Connect',exact:true}).click();
    };
    const isLead = (message, method) =>
      new URL(message.url()).pathname === leadsUrl && method === message.request().method();
    browser = await chromium.launch({headless:true});
    const viewerContext = await browser.newContext();
    const editorContext = await browser.newContext();
    viewerContext.setDefaultTimeout(12000);
    editorContext.setDefaultTimeout(12000);
    const viewer = await viewerContext.newPage();
    const editor = await editorContext.newPage();
    let viewerPosts = 0;
    viewer.on('request', request => {
      if (request.method() === 'POST' && new URL(request.url()).pathname === leadsUrl) viewerPosts++;
    });
    await viewer.goto(base+list);
    await roleConnect(viewer,'Viewer');
    await viewer.getByRole('table').waitFor();
    assert.equal(await viewer.getByRole('link',{name:'New record',exact:true}).count(),0);
    await viewer.goto(base+create);
    await viewer.getByRole('alert').filter({hasText:'You do not have permission to create'}).waitFor();
    assert.equal(await viewer.getByRole('button',{name:'Create',exact:true}).count(),0);
    assert.equal(viewerPosts,0);
    const denied = await viewer.request.post(base+'api/leads',{
      headers:{Authorization:'Bearer Viewer'},data:{name:'Viewer denied',source:'Website',amount:10}
    });
    assert.equal(denied.status(),403);

    await editor.goto(base+list);
    await roleConnect(editor,'Editor');
    await editor.getByRole('link',{name:'New record',exact:true}).click();
    assert.equal(new URL(editor.url()).hash,create);
    const form = editor.getByRole('group',{name:'Create Lead'});
    await form.getByLabel('Name',{exact:true}).fill('Browser authorized lead');
    await form.getByLabel('Source',{exact:true}).selectOption('Website');
    await form.getByLabel('Amount',{exact:true}).fill('1.001');
    const rejected = editor.waitForResponse(response => isLead(response,'POST'));
    await form.getByRole('button',{name:'Create',exact:true}).click();
    assert.equal((await rejected).status(),400);
    await form.getByRole('alert').filter({hasText:'Decimal(18,2)'}).waitFor();
    await form.getByLabel('Amount',{exact:true}).fill('9999999999999999.99');
    const posted = editor.waitForResponse(response => isLead(response,'POST'));
    await form.getByRole('button',{name:'Create',exact:true}).click();
    const response = await posted;
    assert.equal(response.status(),201);
    assert.match(response.request().postData(), /"amount":9999999999999999\.99(?:[,}])/);
    await editor.getByRole('cell',{name:'Browser authorized lead',exact:true}).waitFor();
    await editor.getByRole('status').filter({hasText:'Created successfully.'}).waitFor();
    assert.equal(new URL(editor.url()).hash,list);

    await editor.reload();
    await roleConnect(editor,'Editor');
    await editor.getByRole('cell',{name:'Browser authorized lead',exact:true}).waitFor();
    await viewer.goto(base+list);
    await viewer.getByRole('cell',{name:'Browser authorized lead',exact:true}).waitFor();
    assert.equal(await viewer.getByRole('link',{name:'New record',exact:true}).count(),0);
    console.log('PASS: Chromium in separate Viewer/Editor contexts; Viewer cannot create; Editor POST 201 and record persists on reload.');
  } finally {
    await browser?.close();
    await vite?.close();
    await fs.rm(cacheDir,{recursive:true,force:true});
  }
})().catch(error=>{ console.error(error); process.exitCode=1; });
