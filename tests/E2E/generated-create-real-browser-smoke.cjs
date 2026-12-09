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
  const cacheDir = await fs.mkdtemp(path.join(os.tmpdir(),'bf-create-real-browser-'));
  let vite, browser;
  try {
    vite = await createServer({root: source, cacheDir, configFile: false, logLevel:'error',
      resolve:{alias:{react:path.join(modules,'react'),'react-dom':path.join(modules,'react-dom')}},
      server:{host:'127.0.0.1',port:0,fs:{allow:[source,modules]},proxy:{'/api':api.origin}}});
    await vite.listen();
    const base = vite.resolvedUrls.local[0];
    const list = '#/resources/FORGE.TEMPLATES.LIST';
    const create = list+'/new';
    browser = await chromium.launch({headless:true});

    async function connect(page, token, route) {
      await page.goto(base+route);
      await page.getByLabel('Access token from configured identity provider').fill(token);
      await page.getByRole('button',{name:'Connect',exact:true}).click();
    }
    const capabilitiesPath = base+'api/_businessforge/resource-capabilities';
    const scope = await browser.newPage();
    const fetchCapabilities = token => scope.request.get(capabilitiesPath,{
      headers:token ? {Authorization:'Bearer '+token} : {},
    });
    assert.equal((await fetchCapabilities()).status(),401);
    assert.equal((await fetchCapabilities('wrong-workspace')).status(),403);
    const safeResponse = await fetchCapabilities('viewer');
    assert.match(safeResponse.headers()['cache-control'],/no-store/);
    assert.deepEqual((await safeResponse.json()).entries,[{featureId:'FORGE.TEMPLATES.LIST',action:'List',allowed:true}]);
    const noEntries = await fetchCapabilities('wrong-role');
    assert.equal(noEntries.status(),200);
    assert.deepEqual((await noEntries.json()).entries,[]);
    let deniedListRequested = false;
    scope.on('request', request=>{if(new URL(request.url()).pathname==='/api/templates') deniedListRequested = true;});
    await scope.goto(base+list);
    assert.equal(await scope.getByRole('link',{name:'ListTemplates'}).count(),0);
    await scope.getByLabel('Access token from configured identity provider').fill('wrong-role');
    await scope.getByRole('button',{name:'Connect',exact:true}).click();
    await scope.getByRole('alert').filter({hasText:'not available to your account'}).waitFor();
    assert.equal(await scope.getByRole('link',{name:'ListTemplates'}).count(),0);
    assert.equal(deniedListRequested,false);
    await scope.getByRole('button',{name:'Sign out'}).click();
    await scope.getByLabel('Access token from configured identity provider').fill('viewer');
    await scope.getByRole('button',{name:'Connect',exact:true}).click();
    await scope.getByRole('link',{name:'ListTemplates'}).waitFor();
    await scope.getByRole('cell',{name:'Read-only lookup',exact:true}).waitFor();
    await scope.getByRole('button',{name:'Sign out'}).click();
    assert.equal(await scope.getByRole('link',{name:'ListTemplates'}).count(),0);
    await scope.close();
    console.log('PASS: real capabilities 401/403, role-filtered navigation and fresh reconnect.');

    const viewer = await browser.newPage();
    let viewerPosts = 0;
    viewer.on('request', request => {
      if (request.method() === 'POST' && new URL(request.url()).pathname === '/api/templates') viewerPosts++;
    });
    await connect(viewer,'viewer',create);
    await viewer.getByRole('alert').filter({hasText:'You do not have permission to create'}).waitFor();
    assert.equal(await viewer.getByRole('button',{name:'Create',exact:true}).count(),0);
    assert.equal(viewerPosts,0);
    const denied = await viewer.request.post(base+'api/templates',{
      headers:{Authorization:'Bearer viewer'},data:{name:'Viewer denied',version:'2.0.0'}
    });
    assert.equal(denied.status(),403);
    await viewer.close();

    const editor = await browser.newPage();
    await connect(editor,'editor',list);
    await editor.getByRole('cell',{name:'Read-only lookup',exact:true}).waitFor();
    await editor.getByRole('link',{name:'New record'}).click();
    assert.equal(new URL(editor.url()).hash,create);
    const form = editor.getByRole('group',{name:'Create Template'});
    await form.getByLabel('Name',{exact:true}).fill('Browser authorized create');
    await form.getByLabel('Version',{exact:true}).fill('2.0.0');
    const post = editor.waitForResponse(response =>
      response.request().method() === 'POST' && new URL(response.url()).pathname === '/api/templates');
    await form.getByRole('button',{name:'Create',exact:true}).click();
    const created = await post;
    assert.equal(created.status(),201);
    const {id} = await created.json();
    const detail = list+'/'+id;
    const edit = detail+'/edit';
    await editor.getByRole('cell',{name:'Browser authorized create',exact:true}).waitFor();
    await editor.getByRole('status').filter({hasText:'Created successfully.'}).waitFor();
    assert.equal(new URL(editor.url()).hash,list);
    console.log('PASS: real Browser→API Viewer denied, Editor POST 201, and list refresh.');

    const readOnly = await browser.newPage();
    await connect(readOnly,'viewer',edit);
    await readOnly.getByRole('alert').filter({hasText:'Editing is not available'}).waitFor();
    assert.equal(await readOnly.getByRole('button',{name:'Save changes'}).count(),0);
    await readOnly.getByRole('link',{name:'Back to detail'}).click();
    await readOnly.getByText('Browser authorized create',{exact:true}).waitFor();
    assert.equal(await readOnly.getByRole('link',{name:'Edit record'}).count(),0);
    await readOnly.close();

    await editor.getByRole('row').filter({hasText:'Browser authorized create'}).getByRole('link',{name:'View'}).click();
    await editor.getByRole('link',{name:'Edit record'}).click();
    assert.equal(new URL(editor.url()).hash,edit);
    const current = editor.getByRole('group',{name:'Edit fields'});
    await current.waitFor();
    assert.equal(await current.getByLabel('Name',{exact:true}).inputValue(),'Browser authorized create');

    const staleEditor = await browser.newPage();
    await connect(staleEditor,'editor',edit);
    const stale = staleEditor.getByRole('group',{name:'Edit fields'});
    await stale.waitFor();
    await stale.getByLabel('Name',{exact:true}).fill('Stale draft that must not overwrite');

    function updateResponse(page) {
      return page.waitForResponse(response =>
        response.request().method() === 'PUT' && new URL(response.url()).pathname === '/api/templates/'+id);
    }
    await current.getByLabel('Name',{exact:true}).fill('Browser authorized edit');
    const write = updateResponse(editor);
    await current.getByRole('button',{name:'Save changes'}).click();
    const updated = await write;
    assert.equal(updated.status(),200);
    const initialTag = updated.request().headers()['if-match'];
    const updatedTag = updated.headers()['etag'];
    assert.match(initialTag,/^"[a-f0-9]{64}"$/i);
    assert.match(updatedTag,/^"[a-f0-9]{64}"$/i);
    assert.notEqual(updatedTag,initialTag);
    await editor.getByText('Browser authorized edit',{exact:true}).waitFor();
    await editor.getByRole('status').filter({hasText:'Updated successfully.'}).waitFor();
    assert.equal(new URL(editor.url()).hash,detail);

    const failedWrite = updateResponse(staleEditor);
    await stale.getByRole('button',{name:'Save changes'}).click();
    const conflict = await failedWrite;
    assert.equal(conflict.status(),412);
    assert.equal(conflict.request().headers()['if-match'],initialTag);
    await staleEditor.getByRole('alert').filter({hasText:'Your draft is still here'}).waitFor();
    assert.equal(await stale.getByLabel('Name',{exact:true}).inputValue(),'Stale draft that must not overwrite');
    assert.equal(await stale.getByRole('button',{name:'Save changes'}).isEnabled(),false);
    await staleEditor.getByRole('button',{name:'Discard draft and reload'}).click();
    await stale.locator('input[value="Browser authorized edit"]').waitFor();
    assert.equal(await stale.getByLabel('Name',{exact:true}).inputValue(),'Browser authorized edit');
    console.log('PASS: generated edit capability, strong If-Match PUT, 412 draft retention, and explicit reload.');

  } finally {
    if (browser) await browser.close();
    if (vite) await vite.close();
    await fs.rm(cacheDir,{recursive:true,force:true});
  }
})().catch(error=>{console.error(error);process.exitCode=1;});
