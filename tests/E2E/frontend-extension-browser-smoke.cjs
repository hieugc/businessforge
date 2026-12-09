const assert=require('node:assert/strict');
const path=require('node:path');
const {realpath}=require('node:fs/promises');
const {pathToFileURL}=require('node:url');

(async()=>{
  const app=await realpath(path.resolve(process.argv[2]));
  const studio=path.resolve(__dirname,'../../src/BusinessForge.Studio');
  const {createServer}=await import(pathToFileURL(path.join(studio,'node_modules/vite/dist/node/index.js')));
  const {chromium}=require(process.env.BF_SMOKE_PLAYWRIGHT_MODULE || 'playwright');
  const vite=await createServer({root:app,configFile:false,logLevel:'error',resolve:{alias:{
    'react-dom':path.join(studio,'node_modules/react-dom'),
    react:path.join(studio,'node_modules/react')
  }},server:{host:'127.0.0.1',port:0,fs:{allow:[app,studio]}}});
  let browser;
  try {
    await vite.listen();
    browser=await chromium.launch({headless:true});
    async function viewer(profileKey) {
      const page=await browser.newPage();
      await page.route('**/api/architecture-profiles?*', route=>{
        assert.equal(route.request().headers().authorization,'Bearer fixture-only');
        return route.fulfill({json:{items:[{id:'fixture',profileKey,topology:'ModularMonolith'}],total:1,page:1,pageSize:25}});
      });
      await page.goto(vite.resolvedUrls.local[0]);
      await page.getByLabel('Access token from configured identity provider').fill('fixture-only');
      await page.getByRole('button',{name:'Connect'}).click();
      return page;
    }
    const custom=await viewer('fixture');
    await custom.getByText(/Custom profiles:.*Topology/).waitFor();

    const broken=await viewer('crash');
    await broken.getByRole('alert').getByText('Custom view unavailable. Showing the default view.').waitFor();
    await broken.getByRole('cell',{name:'ModularMonolith'}).waitFor();
    console.log('PASS: custom view mounts after regeneration; rendering exception returns to default view.');
  } finally {
    if(browser)await browser.close();
    await vite.close();
  }
})().catch(error=>{console.error(error);process.exitCode=1;});
