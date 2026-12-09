const assert=require('node:assert/strict');
const path=require('node:path');
const {realpath}=require('node:fs/promises');
const {serveFixture}=require('./generated-frontend-fixture.cjs');

(async()=>{
  const app=await realpath(path.resolve(process.argv[2]));
  const {chromium}=require(process.env.BF_SMOKE_PLAYWRIGHT_MODULE || 'playwright');
  let server, browser;
  try {
    server=await serveFixture(app);
    browser=await chromium.launch({headless:true});
    const caps = {workspaceId:'5f62c995-90c8-4e76-b1fb-28bf512028ac',revision:'a'.repeat(64),
      entries:[{featureId:'FORGE.PROFILES.LIST',action:'List',allowed:true}]};
    const capsUrl = '**/api/_businessforge/resource-capabilities';
    async function viewer(profileKey) {
      const page=await browser.newPage();
      await page.route(capsUrl, route=>route.fulfill({json:caps}));
      await page.route('**/api/architecture-profiles?*', route=>{
        assert.equal(route.request().headers().authorization,'Bearer fixture-only');
        return route.fulfill({json:{items:[{id:'fixture',profileKey,topology:'ModularMonolith'}],total:1,page:1,pageSize:25}});
      });
      await page.goto(server.base);
      await page.getByLabel('Access token from configured identity provider').fill('fixture-only');
      await page.getByRole('button',{name:'Connect'}).click();
      return page;
    }
    const custom=await viewer('fixture');
    await custom.getByText(/Custom profiles:.*Topology/).waitFor();
    assert.equal(await custom.getByRole('link',{name:'AuditArchitectureProfiles'}).count(),0);
    await custom.goto(server.base+'#/resources/FORGE.PROFILES.AUDIT');
    await custom.getByRole('alert').filter({hasText:'not available to your account'}).waitFor();
    assert.equal(await custom.getByText(/Custom profiles:.*Topology/).count(),0);

    const revoked = await browser.newPage();
    let permissionCalls = 0;
    await revoked.route(capsUrl, route=>route.fulfill({json:++permissionCalls===1 ? caps : {...caps,entries:[]}}));
    await revoked.route('**/api/architecture-profiles?*', route=>route.fulfill({status:403}));
    await revoked.goto(server.base);
    await revoked.getByLabel('Access token from configured identity provider').fill('fixture-only');
    await revoked.getByRole('button',{name:'Connect'}).click();
    await revoked.getByRole('alert').filter({hasText:'Refresh permissions to continue'}).waitFor();
    assert.equal(await revoked.getByRole('link',{name:'ListArchitectureProfiles'}).count(),0);
    assert.equal(permissionCalls,1);
    await revoked.getByRole('button',{name:'Retry permissions'}).click();
    await revoked.getByText('No list resources are available to your account.').waitFor();
    assert.equal(permissionCalls,2);

    const broken=await viewer('crash');
    await broken.getByRole('alert').getByText('Custom view unavailable. Showing the default view.').waitFor();
    await broken.getByRole('cell',{name:'ModularMonolith'}).waitFor();
    const mobile=await browser.newPage({viewport:{width:390,height:844}});
    const base=server.base;
    const id='5b381906-a5d8-416e-a868-d96be1dd50d4';
    const listRoute='#/resources/FORGE.PROFILES.LIST';
    const detailRoute=listRoute+'/'+id;
    let unauthorized=0;
    let allowDetail=false;
    let detailRequests=0;
    await mobile.route(capsUrl, route=>route.fulfill({json:caps}));
    await mobile.route('**/api/architecture-profiles?*', route=>route.fulfill({json:{items:[],total:0,page:1,pageSize:25}}));
    await mobile.route('**/api/architecture-profiles/'+id, route=>{
      detailRequests++;
      const token=route.request().headers().authorization;
      if (token==='Bearer expired') {
        unauthorized++;
        return route.fulfill({status:401});
      }
      assert.equal(token,'Bearer fixture-only');
      if (!allowDetail) return route.fulfill({status:403});
      return route.fulfill({json:{id,profileKey:'deep-link-profile'}});
    });
    const tokenInput=mobile.getByLabel('Access token from configured identity provider');
    const connect=mobile.getByRole('button',{name:'Connect'});
    await mobile.goto(base+detailRoute);
    await tokenInput.waitFor();
    assert.equal(detailRequests,0);
    await tokenInput.fill('expired');
    await connect.click();
    await tokenInput.waitFor();
    assert.equal(unauthorized,1);
    assert.ok(mobile.url().endsWith(detailRoute));
    await tokenInput.fill('fixture-only');
    await connect.click();
    await mobile.getByRole('alert').filter({hasText:'403'}).waitFor();
    assert.equal(await mobile.getByText('deep-link-profile').count(),0);
    allowDetail=true;
    await mobile.getByRole('button',{name:'Menu',exact:true}).click();
    const drawer=mobile.getByRole('dialog',{name:'Resource menu'});
    await drawer.getByRole('link',{name:'ListArchitectureProfiles'}).click();
    await drawer.waitFor({state:'hidden'});
    assert.ok(await mobile.getByRole('button',{name:'Menu',exact:true}).evaluate(button=>document.activeElement===button));
    await mobile.waitForURL('**/'+listRoute);
    await mobile.goBack();
    await mobile.getByText('deep-link-profile').waitFor();
    assert.equal(await mobile.getByRole('link',{name:'Edit record'}).count(),0);
    await mobile.goto(base+detailRoute+'/edit');
    await mobile.getByRole('heading',{name:'Resource not found'}).waitFor();
    assert.equal(detailRequests,3);
    await mobile.goto(base+listRoute+'/%2e%2e');
    await mobile.getByRole('heading',{name:'Resource not found'}).waitFor();
    assert.equal(detailRequests,3);
    await mobile.goto(base+'#/resources/not-a-resource');
    await mobile.getByRole('heading',{name:'Resource not found'}).waitFor();
    console.log('PASS: cold detail link through 401/reconnect; 403 hides detail; mobile drawer; back; unknown route; no undeclared editor.');
    console.log('PASS: custom view mounts after regeneration; rendering exception returns to default view.');
  } finally {
    if(browser)await browser.close();
    if(server)await server.close();
  }
})().catch(error=>{console.error(error);process.exitCode=1;});
