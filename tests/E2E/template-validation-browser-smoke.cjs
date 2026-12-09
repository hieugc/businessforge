const assert = require('node:assert/strict');
const fs = require('node:fs/promises');
const path = require('node:path');
const {serveFixture} = require('./generated-frontend-fixture.cjs');

(async () => {
  const source = await fs.realpath(path.resolve(process.argv[2], 'frontend'));
  const {chromium} = require(process.env.BF_SMOKE_PLAYWRIGHT_MODULE || 'playwright');
  let server, browser;
  try {
    server = await serveFixture(source);
    const {base} = server;
    browser = await chromium.launch({headless:true});
    const listRoute='#/resources/FORGE.TEMPLATES.LIST';
    const createRoute=listRoute+'/new';
    let posts = 0;
    let items = [{id:'demo', name:'Read-only lookup', version:'1.0.0', description:null}];
    async function connect(token, fragment='') {
      const page = await browser.newPage();
      const diagnostics = [];
      page.on('pageerror', error => diagnostics.push(error.message));
      page.on('response', response => {
        if (new URL(response.url()).pathname.startsWith('/api/')) diagnostics.push(response.status()+' '+new URL(response.url()).pathname);
      });
      page.on('requestfailed', request => diagnostics.push(request.url()+': '+request.failure()?.errorText));
      await page.route((url) => url.pathname.startsWith('/api/'), async route => {
        const url = new URL(route.request().url());
        if (url.origin !== new URL(base).origin) return route.abort();
        if (url.pathname === '/api/_businessforge/resource-capabilities') {
          assert.equal(route.request().headers().authorization,'Bearer '+token);
          return route.fulfill({json:{workspaceId:'5f62c995-90c8-4e76-b1fb-28bf512028ac',revision:'a'.repeat(64),
            entries:[{featureId:'FORGE.TEMPLATES.LIST',action:'List',allowed:true}]}});
        }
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
    if (server) await server.close();
  }
})().catch(error=>{console.error(error);process.exitCode=1;});
