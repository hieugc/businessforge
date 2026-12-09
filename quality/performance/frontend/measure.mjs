import { chromium } from 'playwright';
import { readFile, writeFile } from 'node:fs/promises';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const [address, output, count = '3'] = process.argv.slice(2);
const url = new URL(address);
if (url.protocol !== 'http:' || !['127.0.0.1', 'localhost', '[::1]'].includes(url.hostname)
    || !url.port || url.username || url.password || url.search || url.hash) {
  throw new Error('Use a local HTTP development URL with an explicit port and no credentials, query or fragment.');
}
if (!/^[1-9]$/.test(count)) throw new Error('Run count must be between 1 and 9.');

const library = dirname(fileURLToPath(import.meta.resolve('web-vitals')));
const webVitals = await readFile(join(library, 'web-vitals.iife.js'), 'utf8');
const metricNames = ['TTFB', 'FCP', 'LCP', 'CLS'];
const sampleMs = 1000;
const samples = [];
const browser = await chromium.launch({ channel: 'chrome', headless: true, timeout: 15000 });
const version = browser.version();
try {
  for (let index = 0; index < Number(count); index++) {
    // A new context isolates cookies/cache; no successful run can silently use a logged-in profile.
    const context = await browser.newContext({ serviceWorkers: 'block', viewport: { width: 1440, height: 900 } });
    try {
      await context.route('**/*', (route) => new URL(route.request().url()).origin === url.origin
        ? route.continue() : route.abort());
      await context.addInitScript({ content: webVitals + '\n;globalThis.performanceSample = {};\n'
        + 'for (const name of ["TTFB","FCP","LCP","CLS"]) {'
        + 'webVitals["on" + name](({value}) => { globalThis.performanceSample[name] = value; }, {reportAllChanges: true});}' });
      const page = await context.newPage();
      const response = await page.goto(url.href, { waitUntil: 'load', timeout: 15000 });
      if (!response?.ok() || new URL(page.url()).origin !== url.origin) {
        throw new Error('Studio navigation did not return a successful same-origin page.');
      }
      await page.locator('#root > *').first().waitFor({ timeout: 10000 });
      await page.waitForTimeout(sampleMs);
      const metrics = await page.evaluate(() => globalThis.performanceSample);
      samples.push(Object.fromEntries(metricNames.map((name) => [
        name, Number.isFinite(metrics[name]) ? metrics[name] : null
      ])));
    } finally {
      await context.close();
    }
  }
} finally {
  await browser.close();
}

function median(name) {
  const values = samples.map((sample) => sample[name]).filter(Number.isFinite).sort((a, b) => a - b);
  if (!values.length) return null;
  const center = Math.floor(values.length / 2);
  return values.length % 2 ? values[center] : (values[center - 1] + values[center]) / 2;
}

if (!samples.some((sample) => Number.isFinite(sample.LCP) && Number.isFinite(sample.FCP))) {
  throw new Error('No browser paint metrics were captured.');
}
const report = { profile: 'desktop-cold-navigation', browser: version, url: url.href,
  postRenderSampleMs: sampleMs, units: { TTFB: 'ms', FCP: 'ms', LCP: 'ms', CLS: 'score' },
  medians: Object.fromEntries(metricNames.map((name) => [name, median(name)])), samples };
await writeFile(output, JSON.stringify(report, null, 2) + '\n', { flag: 'wx', mode: 0o600 });
console.log(JSON.stringify(report.medians));
