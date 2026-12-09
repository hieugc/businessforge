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
    assert.equal((await post).status(),201);
    await editor.getByRole('cell',{name:'Browser authorized create',exact:true}).waitFor();
    await editor.getByRole('status').filter({hasText:'Created successfully.'}).waitFor();
    assert.equal(new URL(editor.url()).hash,list);
    console.log('PASS: real Browser→API Viewer denied, Editor POST 201, and list refresh.');
  } finally {
    if (browser) await browser.close();
    if (vite) await vite.close();
    await fs.rm(cacheDir,{recursive:true,force:true});
  }
})().catch(error=>{console.error(error);process.exitCode=1;});
