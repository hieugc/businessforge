const assert=require("node:assert/strict"), fs=require("node:fs/promises"), path=require("node:path"), crypto=require("node:crypto"), net=require("node:net");
const {pathToFileURL}=require("node:url");
const os=require("node:os");
(async()=>{
 const root=path.resolve(__dirname,"..","..","src","BusinessForge.Studio");
 const target=new URL(process.env.BF_SMOKE_URL);
 assert.ok(target.protocol==="http:" && target.hostname==="127.0.0.1" && target.port &&
   !target.username && !target.password && target.pathname==="/" && !target.search && !target.hash,
   "Use a disposable loopback Control API");
 assert.ok(process.env.BF_SMOKE_USERNAME && process.env.BF_SMOKE_PASSWORD,"Set disposable credentials in the environment");
 const {createServer}=await import(pathToFileURL(path.join(root,"node_modules/vite/dist/node/index.js")));
 const {chromium}=require(process.env.BF_SMOKE_PLAYWRIGHT_MODULE || "playwright");
 const socket=net.createServer();
 await new Promise(resolve=>socket.listen(0,"127.0.0.1",resolve));
 const port=socket.address().port;
 await new Promise(resolve=>socket.close(resolve));
 const cacheDir=await fs.mkdtemp(path.join(os.tmpdir(),"bf-studio-vite-"));
 const vite=await createServer({root,configFile:path.join(root,"vite.config.ts"),
  cacheDir,logLevel:"error",
  server:{host:"127.0.0.1",port,strictPort:true,proxy:{"/api":target.origin,"/health":target.origin}}});
 let browser;
 try{
   await vite.listen(port);
   browser=await chromium.launch({headless:true});
   const page=await browser.newPage({acceptDownloads:true});
   await page.goto("http://127.0.0.1:"+port);
   await page.getByLabel("Tên đăng nhập").fill(process.env.BF_SMOKE_USERNAME);
   await page.getByLabel("Mật khẩu").fill(process.env.BF_SMOKE_PASSWORD);
   await page.getByRole("button",{name:"Đăng nhập",exact:true}).click();
   await page.locator("article").filter({has:page.locator("code").filter({hasText:/^crm$/})}).getByRole("button",{name:"Open Studio"}).click();
   const creation=page.waitForResponse(r=>r.request().method()==="POST"&&r.url().endsWith("/api/projects/crm/generation-jobs"));
   await page.getByRole("tab",{name:/Sinh & tải/}).click();
   await page.getByRole("button",{name:"Generate application"}).click();
   const answer=await creation;
   assert.equal(answer.status(),202);
   const id=(await answer.json()).id;
   console.log("Studio sign-in and CRM generation button returned 202.");
   const complete=page.getByRole("heading",{name:"crm · Completed",exact:true});
   for(let i=0;i<85 && !(await complete.isVisible());i++){
     const polling=page.waitForResponse(r=>r.url().endsWith("/api/generation-jobs/"+id));
     await page.getByRole("button",{name:"Tải job",exact:true}).click();
     const status=(await (await polling).json()).status;
     assert.notEqual(status,"Failed","CRM job failed");
     if(status==="Completed") break;
     await page.waitForTimeout(2000);
   }
   await complete.waitFor({timeout:5000});
   const artifact=page.locator("li").filter({hasText:"generated-source.zip"});
   const waiting=page.waitForEvent("download");
   await artifact.getByRole("button",{name:"Tải artifact"}).click();
   const download=await waiting;
   assert.equal(download.suggestedFilename(),"generated-source.zip");
   const bytes=await fs.readFile(await download.path());
   assert.ok((await artifact.locator("small").textContent()).includes(crypto.createHash("sha256").update(bytes).digest("hex")));
   console.log("Studio browser: CRM Completed and ZIP download SHA-256 matched.");
 } finally {if(browser)await browser.close();await vite.close();await fs.rm(cacheDir,{recursive:true,force:true});}
})().catch(error=>{console.error(String(error).replaceAll(process.env.BF_SMOKE_PASSWORD || "__NO_PASSWORD_SET__", "[redacted]"));process.exitCode=1;});
