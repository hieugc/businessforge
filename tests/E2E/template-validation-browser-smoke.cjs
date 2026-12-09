const assert = require('node:assert/strict');
const fs = require('node:fs/promises');
const os = require('node:os');
const path = require('node:path');
const {pathToFileURL} = require('node:url');

(async () => {
  const source = await fs.realpath(path.resolve(process.argv[2], 'frontend'));
  const root = path.resolve(__dirname, '../..');
  const {createServer} = await import(pathToFileURL(path.join(root, 'src/BusinessForge.Studio/node_modules/vite/dist/node/index.js')));
  const {chromium} = require(process.env.BF_SMOKE_PLAYWRIGHT_MODULE || 'playwright');
  const cacheDir = await fs.mkdtemp(path.join(os.tmpdir(), 'bf-validation-browser-'));
  let vite, browser;
  try {
    vite = await createServer({root: source, cacheDir, configFile:false, logLevel:'error',
      server:{host:'127.0.0.1', port:0, fs:{allow:[source, path.join(root,'src/BusinessForge.Studio')]}}});
    await vite.listen();
    const base = vite.resolvedUrls.local[0];
    browser = await chromium.launch({headless:true});
    const listRoute='#/resources/FORGE.TEMPLATES.LIST';
    const createRoute=listRoute+'/new';
    let posts = 0;
    let items = [{id:'demo', name:'Read-only lookup', version:'1.0.0', description:null}];
    async function connect(token, fragment='') {
      const page = await browser.newPage();
      const diagnostics = [];
      page.on('pageerror', error => diagnostics.push(error.message));
      page.on('requestfailed', request => diagnostics.push(request.url()+': '+request.failure()?.errorText));
      await page.route('**/*', async route => {
        const url = new URL(route.request().url());
        if (url.origin !== new URL(base).origin) return route.abort();
        if (!url.pathname.startsWith('/api/')) return route.continue();
        assert.equal(url.pathname, '/api/templates');
        assert.equal(route.request().headers().authorization, 'Bearer ' + token);
        if (route.request().method() === 'GET') return route.fulfill({json:{items,total:items.length,page:1,pageSize:25,canCreate:token==='editor'}});
        assert.equal(token, 'editor');
        assert.equal(route.request().method(), 'POST');
        posts++;
        const body = route.request().postDataJSON();
        if (posts === 1) return route.fulfill({status:400, json:{title:'Invalid record',errors:{name:['Name rejected by API fixture.']}}});
        assert.equal(body.name, 'Accepted');
        const item = {...body,id:'new'};
        items = [...items, item];
        return route.fulfill({status:201,json:item});
      });
      await page.goto(base+fragment);
      await page.getByLabel('Access token from configured identity provider').fill(token);
      await page.getByRole('button',{name:'Connect',exact:true}).click();
      if (!fragment) {
        try { await page.getByRole('cell',{name:'Read-only lookup',exact:true}).waitFor({timeout:5000}); }
        catch (error) { throw new Error((await page.locator('body').innerText())+'\n'+diagnostics.join('\n'),{cause:error}); }
      }
      return page;
    }
    const viewer = await connect('viewer');
    assert.equal(await viewer.getByRole('button',{name:'Create',exact:true}).count(),0);
    assert.equal(await viewer.getByRole('link',{name:'New record'}).count(),0);
    await viewer.close();
    const denied = await connect('viewer',createRoute);
    await denied.getByRole('alert').filter({hasText:'do not have permission'}).waitFor();
    assert.equal(await denied.getByRole('button',{name:'Create',exact:true}).count(),0);
    assert.equal(posts,0);
    await denied.close();
    const editor = await connect('editor');
    await editor.getByRole('link',{name:'New record'}).click();
    assert.equal(new URL(editor.url()).hash,createRoute);
    await editor.getByRole('link',{name:'Back to results'}).click();
    await editor.getByRole('cell',{name:'Read-only lookup',exact:true}).waitFor();
    await editor.goBack();
    const create = editor.getByRole('button',{name:'Create',exact:true});
    const form = editor.locator('form').filter({has:create});
    await form.getByLabel('Name',{exact:true}).fill('  ');
    await form.getByLabel('Version',{exact:true}).fill('2.0.0');
    await create.click();
    await editor.getByText('Name is required.',{exact:true}).waitFor();
    assert.equal(posts,0);
    await form.getByLabel('Name',{exact:true}).fill('Rejected');
    await create.click();
    await editor.getByText('Name rejected by API fixture.',{exact:true}).waitFor();
    await form.getByLabel('Name',{exact:true}).fill(' Accepted ');
    await create.click();
    await editor.getByRole('cell',{name:'Accepted',exact:true}).waitFor();
    assert.equal(new URL(editor.url()).hash,listRoute);
    await editor.getByRole('status').filter({hasText:'Created successfully.'}).waitFor();
    assert.equal(posts,2);
    console.log('PASS: Viewer deep link denied; Editor new route/back; local and API validation; successful create returns to refreshed list.');
  } finally {
    if (browser) await browser.close();
    if (vite) await vite.close();
    await fs.rm(cacheDir,{recursive:true,force:true});
  }
})().catch(error=>{console.error(error);process.exitCode=1;});
