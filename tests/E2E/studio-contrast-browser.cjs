const assert = require('node:assert/strict');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { studioChromium, launchStudioChromium, reportStudioSmokeFailure } = require('./studio-smoke-playwright.cjs');

(async () => {
  const chromium = studioChromium();
  const root = path.resolve(__dirname, '../../src/BusinessForge.Studio');
  const { createServer } = await import(pathToFileURL(path.join(root, 'node_modules/vite/dist/node/index.js')));
  const { checkPairs, contrastRatio, parseCssColor } = await import(
    pathToFileURL(path.join(root, 'src/shared/design-system/contrast.ts'))
  );

  process.env.BF_STUDIO_API_PORT = '1';
  const vite = await createServer({
    root,
    configFile: path.join(root, 'vite.config.ts'),
    cacheDir: 'node_modules/.vite-bf-contrast',
    logLevel: 'silent',
    server: { host: '127.0.0.1', port: 0 },
  });

  let browser;
  const findings = [];
  try {
    await vite.listen();
    const url = vite.resolvedUrls.local[0];
    browser = await launchStudioChromium(chromium);

    for (const viewport of [
      { width: 360, height: 740 },
      { width: 1440, height: 900 },
    ]) {
      const page = await browser.newPage({ viewport, colorScheme: 'light' });
      await page.route(requestUrl => requestUrl.pathname.startsWith('/api/'), route => route.abort());
      await page.goto(url, { waitUntil: 'networkidle' });

      // CT-T05: System follows OS changes in place; explicit modes survive reload and override the OS.
      const picker = page.getByRole('combobox', { name: 'Giao diện', exact: true });
      let previousPreference;
      for (const [preference, colorScheme] of [
        ['system', 'light'], ['system', 'dark'], ['light', 'dark'], ['dark', 'light'],
      ]) {
        await page.emulateMedia({ colorScheme });
        if (preference !== previousPreference) {
          await picker.selectOption(preference);
          if (preference !== 'system') await page.reload({ waitUntil: 'networkidle' });
          assert.equal(await picker.inputValue(), preference);
          previousPreference = preference;
        }
        const theme = preference === 'system' ? colorScheme : preference;
        await page.waitForFunction(expected => document.documentElement.getAttribute('data-theme') === expected,
          theme, { timeout: 10000 }).catch(async error => {
          const actual = await page.locator('html').getAttribute('data-theme');
          throw new Error(`Theme preference ${preference} with OS ${colorScheme}: expected ${theme}, got ${actual}`, { cause: error });
        });

        // CT-T03: Measure computed paint on SignIn controls
        const samples = await page.evaluate(() => {
          const pick = (sel) => {
            const el = document.querySelector(sel);
            if (!el) return null;
            const cs = getComputedStyle(el);
            let bg = cs.backgroundColor;
            let bgImage = cs.backgroundImage;
            let cur = el;
            while (cur && (bg === 'rgba(0, 0, 0, 0)' || bg === 'transparent')) {
              cur = cur.parentElement;
              if (cur) {
                const pcs = getComputedStyle(cur);
                bg = pcs.backgroundColor;
                if (bgImage === 'none' && pcs.backgroundImage !== 'none') bgImage = pcs.backgroundImage;
              } else {
                bg = 'rgb(255, 255, 255)';
              }
            }
            return { sel, color: cs.color, bg: bgImage !== 'none' ? bgImage : bg, borderColor: cs.borderColor };
          };
          return [
            pick('h1, h2'),
            pick('button[type="submit"]'),
            pick('input'),
          ].filter(Boolean);
        });

        assert.ok(samples.length >= 2, `Expected rendered controls at ${viewport.width}x${viewport.height}`);
        for (const s of samples) {
          if (s.bg.startsWith('linear-gradient(')) {
            const stops = s.bg.match(/rgba?\([^)]+\)|#[0-9a-fA-F]{3,8}/g) || [];
            assert.ok(stops.length >= 2, `Expected gradient color stops for ${s.sel}`);
            const fg = parseCssColor(s.color);
            const worstRatio = Math.min(...stops.map((st) => contrastRatio(fg, parseCssColor(st))));
            findings.push({
              pairId: `${viewport.width}-${s.sel}`,
              theme,
              preference,
              route: 'signin',
              selector: s.sel,
              state: 'default',
              foreground: s.color,
              background: s.bg,
              ratio: worstRatio,
              minRatio: 4.5,
              result: worstRatio >= 4.5 ? 'pass' : 'fail',
            });
            continue;
          }
          const [res] = checkPairs(
            theme,
            [{ id: `${viewport.width}-${s.sel}`, foreground: s.color, background: s.bg, minRatio: 4.5, reason: 'computed' }],
            'signin',
          );
          findings.push({ ...res, preference });
        }

        // CT-T04: Keyboard Tab focus visible on first focusable control
        await page.keyboard.press('Tab');
        const activeTag = await page.evaluate(() => document.activeElement?.tagName ?? '');
        assert.ok(activeTag && activeTag !== 'BODY', 'Expected Tab to focus a control');
      }

      // CT-T06: Gate fixture - low-contrast CSS override & gradient must fail / manual-required
      await page.addStyleTag({
        content: '#bf-ct06-bad { color: #999999; background-color: #aaaaaa; } #bf-ct06-grad { background-image: linear-gradient(#000, #fff); color: #fff; }',
      });
      await page.evaluate(() => {
        const d1 = document.createElement('div');
        d1.id = 'bf-ct06-bad';
        d1.textContent = 'Low contrast';
        const d2 = document.createElement('div');
        d2.id = 'bf-ct06-grad';
        d2.textContent = 'Gradient';
        document.body.append(d1, d2);
      });
      const gateSamples = await page.evaluate(() => {
        const b = getComputedStyle(document.getElementById('bf-ct06-bad'));
        const g = getComputedStyle(document.getElementById('bf-ct06-grad'));
        return {
          bad: { fg: b.color, bg: b.backgroundColor },
          grad: { fg: g.color, bg: g.backgroundImage },
        };
      });
      const [badFinding] = checkPairs('light', [
        { id: 'ct06-bad', foreground: gateSamples.bad.fg, background: gateSamples.bad.bg, minRatio: 4.5, reason: 'gate' },
      ]);
      assert.equal(badFinding.result, 'fail');
      const [gradFinding] = checkPairs('light', [
        { id: 'ct06-grad', foreground: gateSamples.grad.fg, background: gateSamples.grad.bg, minRatio: 4.5, reason: 'gate' },
      ]);
      assert.equal(gradFinding.result, 'manual-required');

      await page.close();
    }

    const failed = findings.filter((f) => f.result !== 'pass');
    console.log(JSON.stringify({ total: findings.length, passed: findings.length - failed.length, failed }, null, 2));
    assert.equal(failed.length, 0, `Browser contrast failures detected: ${JSON.stringify(failed)}`);
  } finally {
    if (browser) await browser.close();
    await vite.close();
  }
})().catch(reportStudioSmokeFailure);
