const fs = require('node:fs/promises');
const os = require('node:os');
const path = require('node:path');
const {pathToFileURL} = require('node:url');

async function serveFixture(root) {
  const modules = path.resolve(__dirname,'../../src/BusinessForge.Studio/node_modules');
  const {build, preview} = await import(pathToFileURL(path.join(modules,'vite/dist/node/index.js')));
  const outDir = await fs.mkdtemp(path.join(os.tmpdir(),'bf-browser-fixture-'));
  let server;
  async function close() {
    if(server) await new Promise((resolve,reject)=>server.httpServer.close(error=>error ? reject(error) : resolve()));
    await fs.rm(outDir,{recursive:true,force:true});
  }
  try {
    const config = {root, configFile:false, logLevel:'error', build:{outDir,emptyOutDir:false},
      resolve:{alias:{react:path.join(modules,'react'),'react-dom':path.join(modules,'react-dom')}}};
    await build(config);
    server = await preview({...config,preview:{host:'127.0.0.1',port:0}});
    return {base:server.resolvedUrls.local[0], close};
  } catch(error) {
    await close();
    throw error;
  }
}
module.exports = {serveFixture};
