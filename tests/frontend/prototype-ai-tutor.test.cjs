/* Local browser coverage for the existing prototype portals; no backend or build. */
const assert = require('node:assert/strict');
const { test, before, after } = require('node:test');
const fs = require('node:fs/promises');
const http = require('node:http');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { chromium } = require('playwright');

const root = path.resolve(__dirname, '../..');
const entries = [
  { name: 'paper', file: 'prototype/portal-redesign-v2/parent.html', old: 'records', student: 'stu-cx' },
  { name: 'rizhi', file: 'prototype/portal-redesign-v3/parent.html', old: 'records', student: 'stu-cx' },
  { name: 'k3-mobile', file: 'prototype/portal-KimiK3-prototype/user-portal-redesign.html', old: 'home', student: 'c2' },
  { name: 'k3-desktop', file: 'prototype/portal-KimiK3-prototype/user-portal-pc-redesign.html', old: 'home', student: 'c2' }
];
const errors = [], requests = [];
let server, browser, base;

before(async () => {
  server = http.createServer(async (req, res) => {
    const file = path.resolve(root, '.' + decodeURIComponent(new URL(req.url, 'http://localhost').pathname));
    if (!file.startsWith(root + path.sep)) { res.writeHead(403).end(); return; }
    try {
      const data = await fs.readFile(file);
      res.setHeader('Content-Type', { '.js': 'text/javascript', '.css': 'text/css', '.html': 'text/html' }[path.extname(file)] || 'application/octet-stream');
      res.end(data);
    } catch { res.writeHead(404).end(); }
  });
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  base = `http://127.0.0.1:${server.address().port}`;
  browser = await chromium.launch({ headless: true });
});

after(async () => {
  if (browser) await browser.close();
  if (server) await new Promise(resolve => server.close(resolve));
});

async function pageFor(entry, width = 1440) {
  const page = await browser.newPage({ viewport: { width, height: width < 600 ? 844 : 1000 } });
  page.on('pageerror', error => errors.push(`${entry.name}: ${error.message}`));
  page.on('console', message => { if (message.type() === 'error') errors.push(`${entry.name}: ${message.text()}`); });
  page.on('request', request => {
    if (!request.url().startsWith(base) && !/^(data:|blob:|file:)/.test(request.url())) requests.push(request.url());
    if (/\/api\//.test(request.url())) requests.push(request.url());
  });
  return page;
}
async function action(page, name) {
  const control = page.locator(`[data-tutor-action="${name}"]`);
  assert.equal(await control.isEnabled(), true, `${name} is enabled`);
  await control.evaluate(el => el.click());
}
async function settle(page) {
  await page.clock.runFor(16000);
  assert.equal(await page.locator('[data-tutor]').getAttribute('data-busy'), 'false');
}
async function input(page, value) {
  await page.locator('#tutorInput').fill(value);
  await page.locator('[data-tutor-send]').evaluate(el => el.click());
  await settle(page);
}
async function scrollToPanel(page) {
  await page.locator('.tutor-classroom').evaluate(el => {
    const view = el.closest('#view');
    view.scrollTo({ top: el.getBoundingClientRect().top - view.getBoundingClientRect().top + view.scrollTop, behavior: 'instant' });
  });
}

test('all User Portal entries expose AI tutoring with responsive layouts and direct-file support', async () => {
  for (const entry of entries) {
    const widths = entry.name === 'k3-desktop' ? [1024, 1440] : [360, 390, 768, 1024, 1440];
    const page = await pageFor(entry);
    for (const width of widths) {
      await page.setViewportSize({ width, height: width < 600 ? 844 : 1000 });
      await page.goto(`${base}/${entry.file}#/${entry.old}`);
      await page.locator('[data-tab="tutor"]:visible').click();
      await page.locator('[data-tutor] h1').waitFor();
      assert.equal(await page.locator('[data-tutor] h1').innerText(), 'AI 辅导');
      assert.equal(await page.locator('[data-tutor-action="hint"]').isDisabled(), true);
      assert.equal(await page.locator('[data-tutor-send]').isDisabled(), true);
      assert.equal(await page.locator('[data-tutor-file="camera"]').getAttribute('capture'), 'environment');
      assert.ok(await page.evaluate(() => {
        const view = document.querySelector('#view');
        return document.documentElement.scrollWidth <= innerWidth + 1 && view.scrollWidth <= view.clientWidth + 1;
      }), `${entry.name} has no overflow at ${width}px`);
      if (entry.name !== 'k3-mobile' && width === 1440) {
        const material = await page.locator('.tutor-material').boundingBox();
        const classroom = await page.locator('.tutor-classroom').boundingBox();
        assert.ok(classroom.x > material.x + material.width, `${entry.name} uses desktop columns`);
      }
    }
    await page.goto(pathToFileURL(path.join(root, entry.file)).href + '#/tutor');
    await page.locator('[data-tutor] h1').waitFor();
    await page.close();
  }
});

test('the original paper and Rizhi family destinations still render', async () => {
  for (const entry of entries.slice(0, 2)) {
    const page = await pageFor(entry);
    for (const width of [360, 1440]) {
      await page.setViewportSize({ width, height: 900 });
      for (const route of ['records', 'mistakes', 'homework', 'vocab/today', 'vocab/plans', 'vocab/stats', 'me']) {
        await page.goto(`${base}/${entry.file}#/${route}`);
        assert.ok((await page.locator('#view').innerText()).length > 30, `${entry.name}/${route} renders`);
        assert.ok(await page.evaluate(() => {
          const view = document.querySelector('#view');
          return document.documentElement.scrollWidth <= innerWidth + 1 && view.scrollWidth <= view.clientWidth + 1;
        }), `${entry.name}/${route} has no overflow at ${width}px`);
      }
    }
    await page.close();
  }
});

test('all four layouts run the same complete, cancellable tutoring scenario', { concurrency: true }, async t => {
  await Promise.all(entries.map(entry => t.test(entry.name, async () => {
    const page = await pageFor(entry, entry.name === 'k3-mobile' ? 390 : 1440);
    await page.clock.install();
    await page.clock.pauseAt(Date.now() + 1000);
    await page.goto(`${base}/${entry.file}#/tutor`);
    await page.clock.runFor(1000);
    await action(page, 'example');
    assert.equal(await page.locator('[data-tutor]').getAttribute('data-phase'), '1');
    await page.clock.runFor(1000);
    assert.equal(await page.locator('[data-tutor]').getAttribute('data-phase'), '2');
    if (entry.name === 'k3-mobile') {
      assert.ok(await page.locator('#appbar').evaluate(el => el.getBoundingClientRect().top >= 0), 'mobile camera flow keeps the header in place');
    }
    assert.match(await page.locator('[data-tutor-question]').innerText(), /34 cm/);
    await page.clock.runFor(1000);
    assert.equal(await page.locator('[data-tutor]').getAttribute('data-phase'), '3');
    await page.clock.runFor(24);
    const first = await page.locator('.tutor-message--teacher p').last().innerText();
    assert.equal(Array.from(first).length, 1, 'reply starts with one character');
    await page.clock.runFor(240);
    const next = await page.locator('.tutor-message--teacher p').last().innerText();
    assert.ok(next.length > first.length && next.length < 30, 'reply streams incrementally');
    assert.equal(await page.locator('[data-tutor-action="hint"]').isDisabled(), true);
    await settle(page);

    await input(page, '长是 x - 5');
    assert.match(await page.locator('.tutor-message--teacher p').last().innerText(), /加 5/);
    await action(page, 'hint'); await settle(page);
    assert.match(await page.locator('.tutor-message--teacher p').last().innerText(), /x \+ 5/);
    await action(page, 'reply'); await settle(page);
    assert.match(await page.locator('.tutor-message--teacher p').last().innerText(), /周长公式/);
    await action(page, 'reply'); await settle(page);
    assert.match(await page.locator('.tutor-message--teacher p').last().innerText(), /2x = 12/);
    await input(page, 'x = 16');
    assert.doesNotMatch(await page.locator('.tutor-message--teacher p').last().innerText(), /算对了/);
    await action(page, 'reply'); await settle(page);
    assert.match(await page.locator('.tutor-message--teacher p').last().innerText(), /宽是 6 cm，长是 11 cm/);
    await input(page, '为什么周长要除以 2？');
    assert.match(await page.locator('.tutor-message--teacher p').last().innerText(), /两条长和两条宽/);
    await action(page, 'solution'); await settle(page);
    assert.match(await page.locator('.tutor-message--teacher p').last().innerText(), /① 设未知数[\s\S]*④ 求长并验算[\s\S]*长 11 cm，宽 6 cm/);
    assert.equal(await page.locator('.tutor-process .is-done').count(), 3);

    if (process.env.PROTOTYPE_SCREENSHOT_DIR) {
      await fs.mkdir(process.env.PROTOTYPE_SCREENSHOT_DIR, { recursive: true });
      await page.locator('[data-tutor-thread]').evaluate(el => el.scrollTop = el.scrollHeight);
      await scrollToPanel(page);
      await page.screenshot({ path: path.join(process.env.PROTOTYPE_SCREENSHOT_DIR, `${entry.name}-conversation.png`), animations: 'disabled' });
      await page.locator('#view').evaluate(el => el.scrollTo({ top: 0, behavior: 'instant' }));
      await page.screenshot({ path: path.join(process.env.PROTOTYPE_SCREENSHOT_DIR, `${entry.name}-entry.png`), animations: 'disabled' });
      if (!entry.name.startsWith('k3')) {
        await page.setViewportSize({ width: 390, height: 844 });
        await page.locator('#view').evaluate(el => el.scrollTo({ top: 0, behavior: 'instant' }));
        await page.screenshot({ path: path.join(process.env.PROTOTYPE_SCREENSHOT_DIR, `${entry.name}-mobile-entry.png`), animations: 'disabled' });
        await page.locator('[data-tutor-thread]').evaluate(el => el.scrollTop = el.scrollHeight);
        await scrollToPanel(page);
        await page.screenshot({ path: path.join(process.env.PROTOTYPE_SCREENSHOT_DIR, `${entry.name}-mobile-conversation.png`), animations: 'disabled' });
        await page.setViewportSize({ width: 1440, height: 1000 });
      }
    }

    await action(page, 'new');
    assert.equal(await page.locator('.tutor-message').count(), 0);
    await page.locator('#tutorInput').fill('<img src=x onerror=alert(1)> 我不会这道示例题');
    await page.locator('#tutorInput').dispatchEvent('keydown', { key: 'Enter', code: 'Enter', isComposing: true });
    assert.equal(await page.locator('.tutor-message').count(), 0, 'IME Enter does not submit');
    await page.locator('#tutorInput').press('Enter');
    await settle(page);
    assert.equal(await page.locator('.tutor-message img').count(), 0, 'student input remains text');
    await action(page, 'new');

    await action(page, 'photo');
    await page.clock.runFor(1200);
    assert.equal(await page.locator('[data-tutor-preview] img').count(), 1);
    await action(page, 'new');
    await page.clock.runFor(16000);
    assert.equal(await page.locator('.tutor-message').count(), 0, 'new question cancels pending reply');
    assert.equal(await page.locator('[data-tutor-preview] img').count(), 0);

    await page.locator('[data-tutor-file="album"]').setInputFiles({ name: 'invalid.txt', mimeType: 'text/plain', buffer: Buffer.from('invalid') });
    assert.match(await page.locator('[data-tutor-error]').innerText(), /15 MB/);
    const image = { name: 'demo.png', mimeType: 'image/png', buffer: Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jD1sAAAAASUVORK5CYII=', 'base64') };
    await page.locator('[data-tutor-file="album"]').setInputFiles(image);
    assert.match(await page.locator('[data-tutor-preview] img').getAttribute('src'), /^blob:/);
    await settle(page);
    await page.locator('[data-tutor-file="album"]').setInputFiles(image);
    await settle(page);
    assert.equal(await page.locator('.tutor-message--teacher').count(), 1, 'replacing an image starts a fresh problem');

    await action(page, 'new'); await action(page, 'example');
    if (entry.name.startsWith('k3')) {
      await page.evaluate(() => openWhoSheet());
      await page.locator(`[data-kid="${entry.student}"]`).evaluate(el => el.click());
    } else {
      await page.locator('#topbar [data-act="switch-student"]').evaluate(el => el.click());
      await page.clock.runFor(50);
      await page.locator(`[data-act="choose-student"][data-id="${entry.student}"]`).evaluate(el => el.click());
    }
    await page.clock.runFor(16000);
    assert.equal(await page.locator('.tutor-message').count(), 0, 'student change cancels the old conversation');

    await action(page, 'example');
    await page.locator(`[data-tab="${entry.old}"]`).first().evaluate(el => el.click());
    await page.locator('[data-tutor]').waitFor({ state: 'detached' });
    await page.clock.runFor(16000);
    assert.ok((await page.locator('#view').innerText()).length > 10, 'original record screen or student-specific empty state still renders');
    await page.locator('[data-tab="tutor"]').first().evaluate(el => el.click());
    await page.locator('[data-tutor]').waitFor();
    assert.equal(await page.locator('.tutor-message').count(), 0, 'leaving cancels the unfinished response');
    await page.close();
  })));
});

test('browser has no runtime errors or backend/external requests', () => {
  assert.deepEqual(errors, []);
  assert.deepEqual(requests, []);
});
