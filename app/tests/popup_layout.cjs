const assert = require('node:assert/strict');

async function verifyPopupLayout(browser, origin) {
  for (const width of [320, 360, 400, 480]) {
    const page = await browser.newPage();
    try {
      await page.setViewportSize({width, height: 600});
      const forcedColors = width === 320 || width === 400;
      await page.emulateMedia({forcedColors: forcedColors ? 'active' : 'none',
        colorScheme: width === 320 || width === 480 ? 'dark' : 'light'});
      if (forcedColors) {
        const session = await browser.newCDPSession(page);
        await session.send('Emulation.setDeviceMetricsOverride', {
          width, height: 600, deviceScaleFactor: 2, mobile: false
        });
      }
      // Exercise the real popup renderers without touching the native queue or browser downloads.
      await page.addInitScript(() => {
        if (location.protocol !== 'chrome-extension:') return;
        const filename = 'session-recording-'.repeat(12) + '.mp4';
        const requestId = 'capture:stream:layout';
        const url = 'https://example.invalid/' + 'long-path-'.repeat(30);
        const copies = [1, 2, 3].map(id => ({id, start: 'fixture-' + id, at: id}));
        window.layoutFixture = {filename, requestId, url, stage: 'Downloading', done: 256};
        chrome.runtime.sendNativeMessage = async (_host, {action}) => action === 'ping'
          ? {ok: true, running: true, version: '9.4.0', protocol: 2, queue: true, arch: 'fixture'}
          : {ok: true, requestId, state: window.layoutFixture.stage, done: window.layoutFixture.done,
            total: 1024, speed: 128, pause: true, cancel: true};
        chrome.downloads.search = async ({state}) => state !== 'in_progress' ? [] :
          copies.map(({id, start}) => ({id, startTime: start, state, paused: true, danger: 'safe', filename}));
        const get = chrome.storage.session.get.bind(chrome.storage.session);
        chrome.storage.session.get = keys => keys === null ?
          Promise.resolve(Object.fromEntries(copies.map(copy => ['capture.' + copy.id, copy]))) : get(keys);
      });
      await page.goto(origin + 'popup.html');
      await page.waitForFunction(() => document.querySelector('#connection').dataset.ready === 'true');
      await page.evaluate(() => {
        const {filename, requestId, url} = window.layoutFixture;
        updateStatus({
          last: 'The desktop could not confirm the finished file. The browser can resume ' + url,
          receipt: {name: filename, requestId, folder: url, at: Date.now(), engine: 'Hyperion'},
          captureDiagnostic: {reason: 'The server rejected the following URL: ' + url}
        });
        files = Array.from({length: 9}, (_, i) => ({
          name: filename, url: url + i, kind: 'Video', stream: true, detail: url
        }));
        selected = new Set([files[0]]);
        $('panel').hidden = false;
        render();
      });
      await page.waitForFunction(() => document.querySelector('#fallbackList').children.length === 3);
      const announcement = page.getByRole('status').and(page.locator('#queueAnnouncement'));
      await announcement.filter({hasText: /^Downloading$/}).waitFor();
      const progress = page.getByRole('progressbar', {name: 'Relay transfer progress'});
      assert.equal(await progress.getAttribute('value'), '25');
      await page.locator('summary').focus();
      await page.keyboard.press('Enter');
      assert.equal(await page.locator('details').evaluate(details => details.open), true);

      const layout = await page.evaluate(() => {
        const viewport = document.documentElement.clientWidth;
        const controls = [...document.querySelectorAll('button,input,summary,select,textarea')]
          .filter(control => control.getClientRects().length && !control.disabled);
        const outside = controls.filter(control => {
          const {left, right, width} = control.getBoundingClientRect();
          return left < 0 || right > viewport || width === 0;
        }).map(control => control.id || control.textContent || control.type);
        return {viewport, scroll: document.scrollingElement.scrollWidth, outside,
          scale: devicePixelRatio, forcedColors: matchMedia('(forced-colors: active)').matches};
      });
      assert.equal(layout.viewport, width);
      assert(layout.scroll <= width, `Popup overflow at ${width}px: ${layout.scroll}px`);
      assert.deepEqual(layout.outside, [], `Unreachable controls at ${width}px`);
      assert.equal(layout.forcedColors, forcedColors);
      if (forcedColors) assert.equal(layout.scale, 2);
      const stopIds = ['pauseJob', 'cancelJob', 'saveRules', 'scan', 'streamFormat', 'query', 'send'];
      const visited = new Set();
      await page.locator('#openDesktop').focus();
      for (let i = 0; i < 60 && stopIds.some(id => !visited.has(id)); i++) {
        await page.keyboard.press('Tab');
        visited.add(await page.evaluate(() => document.activeElement.id));
      }
      assert.deepEqual(stopIds.filter(id => !visited.has(id)), [], `Missing keyboard stops at ${width}px`);

      for (const [stage, done, label, value] of [
        ['Downloading', 512, 'Downloading', '50'],
        ['Processing', 1024, 'Processing local media', null],
        ['Completed', 1024, 'Completed', '100']
      ]) {
        await page.evaluate(async ({stage, done}) => {
          Object.assign(window.layoutFixture, {stage, done});
          await refreshQueue();
        }, {stage, done});
        await announcement.filter({hasText: new RegExp('^' + label + '$')}).waitFor();
        assert.equal(await progress.getAttribute('value'), value);
      }
    } finally {
      await page.close();
    }
  }
  console.log('PASS Companion popup layout, controls and progress at 320/360/400/480 CSS px');
}

module.exports = verifyPopupLayout;
