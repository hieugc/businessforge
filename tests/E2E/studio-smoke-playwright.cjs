const path = require('node:path');

class BrowserBlocked extends Error {}

function studioChromium() {
  const configured = process.env.BF_SMOKE_PLAYWRIGHT_MODULE;
  const local = 'quality/performance/frontend/node_modules/playwright';
  const root = path.resolve(__dirname, '../..');
  const repo = process.env.BF_STUDIO_VERIFY_GIT_REPO;
  const sources = configured ? [configured] : [
    path.join(root, local),
    ...(repo && path.resolve(repo) !== root ? [path.join(repo, local)] : []),
    'playwright',
  ];
  for (const source of sources) {
    let modulePath;
    try {
      modulePath = require.resolve(source);
    } catch (error) {
      if (error.code !== 'MODULE_NOT_FOUND') throw error;
      continue;
    }
    try {
      const { chromium } = require(modulePath);
      if (typeof chromium?.launch === 'function') return chromium;
    } catch (error) {
      throw new BrowserBlocked(`Cannot load local Playwright at ${source}: ${error.message}`);
    }
  }
  throw new BrowserBlocked(`Local Playwright Chromium unavailable. Checked: ${sources.join(', ')}. Set BF_SMOKE_PLAYWRIGHT_MODULE to the local module path.`);
}

async function launchStudioChromium(chromium) {
  try {
    return await chromium.launch({ headless: true });
  } catch (error) {
    throw new BrowserBlocked(`Local Chromium could not launch: ${error.message}`);
  }
}

function reportStudioSmokeFailure(error) {
  if (error instanceof BrowserBlocked) {
    console.error('BLOCKED: ' + error.message);
    process.exitCode = 2;
  } else {
    console.error(error);
    process.exitCode = 1;
  }
}

module.exports = { studioChromium, launchStudioChromium, reportStudioSmokeFailure };
