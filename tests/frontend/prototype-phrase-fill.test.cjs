/* Static phrase-review prototypes; existing Playwright only, no service or build. */
const assert = require('node:assert/strict');
const { test, before, after } = require('node:test');
const fs = require('node:fs/promises');
const http = require('node:http');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { chromium } = require('playwright');

const root = path.resolve(__dirname, '../..');
const entries = [
  { name: 'rizhi', file: 'prototype/portal-redesign-v3/parent.html', link: '?phrase=1#/vocab/today' },
  { name: 'k3-mobile', file: 'prototype/portal-KimiK3-prototype/user-portal-redesign.html', link: '#/vocab?open=phrase' },
  { name: 'k3-desktop', file: 'prototype/portal-KimiK3-prototype/user-portal-pc-redesign.html', link: '#/vocab?open=phrase' }
];
const errors = [], external = [];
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
// Reduced motion still runs 0.01ms transitions; measure only after running finite ones end (infinite or paused ones never would).
async function settle(page) {
  await page.evaluate(async () => {
    const frame = () => new Promise(resolve => requestAnimationFrame(resolve));
    await frame(); await frame();
    await Promise.all(document.getAnimations()
      .filter(animation => animation.playState === 'running' && Number.isFinite(animation.effect?.getComputedTiming().endTime))
      .map(animation => animation.finished.catch(() => {})));
    await frame();
  });
}
async function open(entry, width = 390, height = 844, directFile = false) {
  const page = await browser.newPage({ viewport: { width, height }, reducedMotion: 'reduce' });
  page.setDefaultTimeout(5000);
  page.on('pageerror', error => errors.push(`${entry.name}: ${error.message}`));
  page.on('console', message => { if (message.type() === 'error') errors.push(`${entry.name}: ${message.text()}`); });
  page.on('request', request => { if (!request.url().startsWith(base) && !/^(file:|data:|blob:)/.test(request.url())) external.push(request.url()); });
  await page.addInitScript(() => {
    const viewport = visualViewport;
    const height = Object.getOwnPropertyDescriptor(VisualViewport.prototype, 'height').get.bind(viewport);
    const top = Object.getOwnPropertyDescriptor(VisualViewport.prototype, 'offsetTop').get.bind(viewport);
    let keyboard = null;
    Object.defineProperty(viewport, 'height', { get: () => keyboard ? keyboard.height : height() });
    Object.defineProperty(viewport, 'offsetTop', { get: () => keyboard ? keyboard.offsetTop : top() });
    window.__keyboard = value => { keyboard = value; viewport.dispatchEvent(new Event('resize')); viewport.dispatchEvent(new Event('scroll')); };
  });
  await page.goto((directFile ? pathToFileURL(path.join(root, entry.file)).href : `${base}/${entry.file}`) + entry.link);
  await page.locator('[data-fill-layout]').waitFor(); await settle(page);
  return page;
}
async function rows(page) {
  return page.locator('[data-fill-word]').evaluateAll(words => new Set(words.map(word => Math.round(word.getBoundingClientRect().top))).size);
}
async function layout(page, stacked = false) {
  assert.deepEqual(await page.locator('[data-fill-layout]').evaluate((host, stacked) => {
    const issues = [], main = host.querySelector('[data-fill-main]'), row = host.querySelector('[data-fill-words]');
    const layer = host.getBoundingClientRect(), foot = host.querySelector('[data-fill-foot]').getBoundingClientRect();
    if (document.documentElement.scrollWidth > innerWidth + 1 || row.scrollWidth > row.clientWidth + 1) issues.push('horizontal overflow');
    if (foot.bottom > layer.bottom + 1 || foot.top < layer.top) issues.push('footer outside layer');
    if (layer.top < visualViewport.offsetTop - 1 || layer.bottom > visualViewport.offsetTop + visualViewport.height + 1) issues.push(`layer ${layer.top}–${layer.bottom} outside visual viewport ${visualViewport.offsetTop}–${visualViewport.offsetTop + visualViewport.height}`);
    if (stacked && main.scrollHeight > main.clientHeight + 1) issues.push('normal-height question needs scrolling');
    if (host.querySelector('.study-dir, .vs-dir') || /填写缺少的字母|每组是一个词|短语 ·/.test(host.innerText)) issues.push('redundant visible instructions');
    for (const word of row.children) {
      const cells = Array.from(word.children, cell => cell.getBoundingClientRect());
      if (cells.some(cell => Math.abs(cell.top - cells[0].top) > 1)) issues.push('split word');
    }
    return issues;
  }, stacked), [], page.url());
  if (stacked) assert.equal(await rows(page), await page.locator('[data-fill-word]').count(), 'one word per row with spare height');
}
async function screenshot(page, name, options = {}) {
  if (!process.env.PROTOTYPE_SCREENSHOT_DIR) return;
  await fs.mkdir(process.env.PROTOTYPE_SCREENSHOT_DIR, { recursive: true });
  await page.screenshot({ path: path.join(process.env.PROTOTYPE_SCREENSHOT_DIR, name), animations: 'disabled', ...options });
}

test('both self-contained prototype copies use the same grouping and layout contract', async () => {
  for (const file of ['phrase-fill.js', 'phrase-fill.css']) {
    assert.equal(await fs.readFile(path.join(root, 'prototype/portal-redesign-v3/assets', file), 'utf8'), await fs.readFile(path.join(root, 'prototype/portal-KimiK3-prototype/assets', file), 'utf8'));
  }
  const page = await open(entries[0]);
  const words = await page.evaluate(() => {
    const holder = document.createElement('div');
    holder.innerHTML = PrototypePhrase.groups(['é', null, '-', 'x', ' ', '\t', null, "'", 's', '\n', '🙂'], slot => `<i data-pos="${slot.position}" data-blank="${slot.blank}">${slot.character === null ? '_' : slot.character}</i>`);
    return Array.from(holder.children, word => ({ text: word.textContent, slots: Array.from(word.children, cell => [Number(cell.dataset.pos), Number(cell.dataset.blank)]) }));
  });
  assert.deepEqual(words, [
    { text: 'é_-x', slots: [[0, -1], [1, 0], [2, -1], [3, -1]] },
    { text: "_'s", slots: [[6, 1], [7, -1], [8, -1]] },
    { text: '🙂', slots: [[10, -1]] }
  ]);
  await page.close();
});

test('three entry layouts keep whole words on separate rows and reveal complete answers', async () => {
  for (const entry of entries) {
    const sizes = entry.name === 'k3-desktop' ? [[1024, 768], [1440, 900]] : [[320, 667], [375, 667], [390, 844], [1440, 900]];
    for (const [width, height] of sizes) {
      const page = await open(entry, width, height);
      const examples = await page.evaluate(() => PrototypePhrase.examples);
      for (let i = 0; i < examples.length; i++) {
        const example = examples[i];
        assert.equal(await page.locator('[data-fill-title]').innerText(), example.prompt);
        assert.deepEqual(await page.locator('[data-fill-word]').evaluateAll(words => words.map(word => Array.from(word.children, cell => cell.tagName === 'INPUT' ? '_' : cell.textContent).join(''))), example.pattern.map(ch => ch === null ? '_' : ch).join('').split(/\s+/));
        await layout(page, true);
        if (i === 0 && (width === 390 || entry.name === 'k3-desktop' && width === 1440)) await screenshot(page, `${entry.name}-phrase.png`);
        await page.getByRole('button', { name: '不认识', exact: true }).click(); await settle(page);
        assert.equal(await page.locator('[data-fill-answer]').innerText(), example.word);
        assert.equal(await page.locator('[data-fill-audio]').isVisible(), true);
        await layout(page);
        if (i < examples.length - 1) { await page.getByRole('button', { name: '下一题', exact: true }).click(); await settle(page); }
      }
      await page.close();
    }
    const file = await open(entry, entry.name === 'k3-desktop' ? 1440 : 390, 844, true);
    await layout(file, true); await file.close();
  }
});

test('keyboard-only viewport changes compact whole words, retain focus and recover', async () => {
  // Desktop (>= 1024px) sessions stay in the page beside the navigation and do not follow the visual viewport.
  for (const entry of entries.filter(item => item.name !== 'k3-desktop')) {
    const page = await open(entry, 390, 844);
    for (let example = 0; example < 2; example++) {
      const inputs = page.locator('[data-fill-words] input'), count = await inputs.count();
      for (const blank of [0, Math.floor(count / 2), count - 1]) {
        await inputs.nth(blank).focus();
        for (const box of [{ height: 380, offsetTop: 0 }, { height: 320, offsetTop: 120 }, { height: 260, offsetTop: 80 }]) {
          await page.evaluate(value => window.__keyboard(value), box); await settle(page);
          await page.waitForFunction(height => document.querySelector('[data-fill-layout]').clientHeight === height, box.height);
          assert.equal(await page.evaluate(() => innerHeight), 844, 'layout viewport remains unchanged');
          await layout(page);
          assert.ok(await rows(page) < await page.locator('[data-fill-word]').count() || box.height === 380 && example === 0, 'short visual viewport packs complete words');
          assert.equal(await page.locator('[data-fill-main]').evaluate(main => {
            const bounds = main.getBoundingClientRect(), active = document.activeElement.getBoundingClientRect();
            return active.top >= bounds.top && active.bottom <= bounds.bottom;
          }), true, 'active blank remains inside question area');
          assert.equal(await page.locator('[data-fill-main]').evaluate(main => {
            main.scrollTop = 0;
            return main.querySelector('[data-fill-title]').getBoundingClientRect().top >= main.getBoundingClientRect().top;
          }), true, 'prompt remains reachable at scroll top');
          await inputs.nth(blank).focus();
          await page.evaluate(() => window.__keyboard(null)); await settle(page); await layout(page, true);
        }
      }
      await page.evaluate(() => window.__keyboard({ height: 320, offsetTop: 120 })); await settle(page);
      if (example === 0) await screenshot(page, `${entry.name}-phrase-keyboard.png`, { clip: { x: 0, y: 120, width: entry.name === 'k3-desktop' ? 1024 : 390, height: 320 } });
      await page.getByRole('button', { name: '不认识', exact: true }).click(); await settle(page); await layout(page);
      assert.equal(await page.locator('[data-fill-answer]').isVisible(), true);
      assert.equal(await page.locator('[data-fill-audio]').isVisible(), true);
      await page.evaluate(() => window.__keyboard(null));
      await page.getByRole('button', { name: '下一题', exact: true }).click(); await settle(page);
    }
    await page.close();
  }
});

test('typing across words, empty Backspace, paste, IME, result and exit remain usable', async () => {
  for (const entry of entries) {
    const page = await open(entry, entry.name === 'k3-desktop' ? 1440 : 390);
    const inputs = page.locator('[data-fill-words] input');
    await inputs.first().pressSequentially('oo');
    assert.equal(await inputs.nth(2).evaluate(input => input === document.activeElement), true, 'typing advances into next word');
    await inputs.nth(2).press('Backspace'); assert.equal(await inputs.nth(1).inputValue(), '');
    assert.equal(await inputs.nth(1).evaluate(input => input === document.activeElement), true);
    await inputs.first().evaluate(input => {
      const clipboardData = new DataTransfer(); clipboardData.setData('text/plain', 'OoOwRo');
      input.dispatchEvent(new ClipboardEvent('paste', { bubbles: true, cancelable: true, clipboardData }));
    });
    assert.equal(await inputs.first().inputValue(), 'O', 'paste preserves case');
    await inputs.last().dispatchEvent('compositionstart');
    await inputs.last().dispatchEvent('keydown', { key: 'Enter', isComposing: true });
    assert.equal(await page.getByRole('button', { name: '提交', exact: true }).isDisabled(), true);
    await inputs.last().dispatchEvent('compositionend');
    await inputs.last().press('Enter');
    await page.getByRole('button', { name: '下一题', exact: true }).waitFor();
    assert.equal(await page.locator('[data-fill-words] input.ok').count(), 6);
    await page.getByRole('button', { name: '下一题', exact: true }).click(); await settle(page);
    await inputs.first().evaluate(input => {
      const clipboardData = new DataTransfer(); clipboardData.setData('text/plain', 'xxxxxx');
      input.dispatchEvent(new ClipboardEvent('paste', { bubbles: true, cancelable: true, clipboardData }));
    });
    await inputs.last().press('Enter');
    await page.getByRole('button', { name: '下一题', exact: true }).waitFor();
    assert.equal(await page.locator('[data-fill-words] input.bad').count(), 6);
    await page.getByRole('button', { name: '退出背单词', exact: true }).click();
    assert.equal(await page.locator('[data-fill-layout]').count(), 0);
    await page.locator('[data-vmode="new"], [data-act="start-quiz"][data-mode="new"]').first().click();
    await page.getByRole('button', { name: '退出背单词', exact: true }).waitFor();
    assert.equal(await page.locator('[data-fill-layout]').count(), 0, 'normal choice questions retain their own layout');
    await page.keyboard.press('Escape');
    await page.close();
  }
});

test('prototype flows have no browser errors or external requests', () => {
  assert.deepEqual(errors, []); assert.deepEqual(external, []);
});
