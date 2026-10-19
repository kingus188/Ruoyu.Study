// Serve the actual production build with controlled same-origin streaming and synthetic identity.
const assert = require('node:assert/strict')
const fs = require('node:fs/promises'), path = require('node:path'), http = require('node:http')
const { chromium } = require('playwright')
const directory = process.env.AI_TUTOR_DIST || path.resolve(__dirname, '../../src/user_portal/frontend/dist')
const students = [{ id: '11111111-1111-1111-1111-111111111111', name: '验收学生甲', gradeName: '七年级', isDefault: true }, { id: '22222222-2222-2222-2222-222222222222', name: '验收学生乙', gradeName: '八年级', isDefault: false }]
const userInfo = { userId: 'fixture-account', username: 'fixture-account', authMethod: 'Password' }
const errors = [], expectedHttpErrors = [], requests = [], external = []
let browser, base, checks = 0, nextReply = {}, gates = [], chats = [], disconnected = 0
function check(condition, message) { assert.ok(condition, message); checks++ }
const server = http.createServer(async (req, res) => {
  const url = new URL(req.url, 'http://fixture')
  const json = data => { res.setHeader('Content-Type', 'application/json'); res.end(JSON.stringify(data)) }
  if (url.pathname.startsWith('/api/')) {
    requests.push({ method: req.method, path: url.pathname })
    if (url.pathname === '/api/ai-tutor/tutoring/chat') {
      let raw = ''; for await (const part of req) raw += part
      chats.push(JSON.parse(raw)); const config = nextReply; nextReply = {}
      res.on('close', () => { if (!res.writableEnded) disconnected++ })
      if (config.status) { res.writeHead(config.status, { 'Content-Type': 'text/html' }); res.end('<h1>PRIVATE-GATEWAY-BODY</h1>'); return }
      res.writeHead(200, { 'Content-Type': 'text/plain; charset=utf-8', 'Cache-Control': 'no-store, no-transform' })
      const text = config.text || '1. 理解条件：解方程 x + 1 = 3。\n2. 两边减去 1：x = 2。\n答：x = 2。𠮷😀'
      const bytes = Buffer.from(text), split = config.split ?? Math.min(bytes.length - 2, 31)
      res.write(bytes.subarray(0, split))
      const finish = () => { if (!res.destroyed) { res.write(bytes.subarray(split)); if (config.malformed) res.write(Buffer.from([0xf0, 0x9f])); if (config.network) res.destroy(); else res.end() } }
      if (config.gate) gates.push(finish); else setTimeout(finish, 25)
      return
    }
    if (url.pathname === '/api/auth/me') { json({ success: true, userInfo, students: req.headers['x-fixture-no-student'] ? [] : students, hasStudent: !req.headers['x-fixture-no-student'] }); return }
    if (url.pathname === '/api/auth/check-teacher') { json({ isTeacher: false }); return }
    if (url.pathname === '/api/student/open-subjects') { json({ success: true, data: [{ subject: 2, subjectName: '数学' }] }); return }
    if (url.pathname === '/api/enum-options') { json({ success: true, subjects: [{ value: 2, displayName: '数学' }], grades: [] }); return }
    json({ success: true, data: [], items: [], total: 0, totalCount: 0, totalPages: 1 }); return
  }
  const file = path.resolve(directory, '.' + url.pathname)
  if (!file.startsWith(directory + path.sep) && file !== directory) { res.writeHead(403).end(); return }
  try {
    const target = url.pathname === '/' ? path.join(directory, 'index.html') : file
    const data = await fs.readFile(target)
    res.setHeader('Content-Type', ({ '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.css': 'text/css', '.woff2': 'font/woff2', '.woff': 'font/woff' })[path.extname(target)] || 'application/octet-stream')
    res.end(data)
  } catch { res.writeHead(404).end() }
})

async function open(width, height, empty = false, keyboard = false) {
  const page = await browser.newPage({ viewport: { width, height }, extraHTTPHeaders: empty ? { 'X-Fixture-No-Student': '1' } : {} })
  page.on('pageerror', error => errors.push(error.message))
  page.on('console', message => { if (message.type() === 'error') errors.push(message.text()) })
  page.on('request', request => { if (!request.url().startsWith(base) && !/^(data:|blob:)/.test(request.url())) external.push(request.url()) })
  await page.addInitScript(({ students, userInfo, empty, keyboard }) => {
    const token = `eyJhbGciOiJub25lIn0.${btoa(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 }))}.fixture`
    localStorage.setItem('authToken', token)
    localStorage.setItem('userData', JSON.stringify({ userInfo, students: empty ? [] : students, hasStudent: !empty }))
    window.__tutorUrls = { created: 0, revoked: 0 }
    const create = URL.createObjectURL.bind(URL), revoke = URL.revokeObjectURL.bind(URL)
    URL.createObjectURL = value => { window.__tutorUrls.created++; return create(value) }
    URL.revokeObjectURL = value => { window.__tutorUrls.revoked++; return revoke(value) }
    if (keyboard) {
      window.__tutorViewport = Object.assign(new EventTarget(), { width: innerWidth, height: innerHeight, offsetTop: 0, offsetLeft: 0, scale: 1 })
      Object.defineProperty(window, 'visualViewport', { configurable: true, value: window.__tutorViewport })
    }
  }, { students, userInfo, empty, keyboard })
  await page.goto(base)
  await page.getByRole('heading', { name: '记录', exact: true }).waitFor()
  await page.waitForLoadState('networkidle')
  await page.getByRole('button', { name: 'AI 辅导', exact: true }).evaluate(el => el.click())
  await page.locator('[data-ai-tutor]').waitFor()
  return page
}
async function click(page, selector) { await page.locator(selector).evaluate(el => el.click()) }
async function settle(page) { await page.locator('[data-tutor-send]').waitFor({ state: 'visible' }); await page.waitForFunction(() => !document.querySelector('[data-tutor-stop]')) }
async function send(page, value) { await page.locator('#ai-tutor-input').fill(value); await click(page, '[data-tutor-send]'); await settle(page) }
async function noOverflow(page) {
  check(await page.evaluate(() => {
    const view = document.querySelector('.portal-view')
    return document.documentElement.scrollWidth <= innerWidth + 1 && view.scrollWidth <= view.clientWidth + 1
  }), 'document and content have no horizontal overflow')
}
async function composerFits(page) {
  check(await page.locator('.tutor-composer').evaluate(el => {
    const bounds = el.getBoundingClientRect(), view = el.closest('.portal-view').getBoundingClientRect()
    return bounds.left >= view.left && bounds.right <= view.right + 1 && bounds.top >= view.top && bounds.bottom <= Math.min(view.bottom, visualViewport.height + visualViewport.offsetTop) + 1
  }), 'composer fits above mobile navigation and inside the visible viewport')
}
async function reset(page) { await click(page, '[data-tutor-new]'); await page.waitForFunction(() => !document.querySelector('.tutor-message')) }
const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aH4cAAAAASUVORK5CYII=', 'base64')
async function screenshot(page, name) {
  if (!process.env.PROTOTYPE_SCREENSHOT_DIR) return
  await fs.mkdir(process.env.PROTOTYPE_SCREENSHOT_DIR, { recursive: true })
  await page.screenshot({ path: path.join(process.env.PROTOTYPE_SCREENSHOT_DIR, name + '.png'), animations: 'disabled' })
}
(async () => {
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve)); base = `http://127.0.0.1:${server.address().port}`
  browser = await chromium.launch({ headless: true })
  for (const [width, height] of [[320, 568], [360, 800], [390, 844], [768, 1024], [1024, 900], [1440, 900]]) {
    const page = await open(width, height)
    await noOverflow(page)
    await composerFits(page)
    check(await page.locator('.tutor-material, .tutor-capture, .tutor-classroom-heading, .tutor-message-avatar').count() === 0, 'single conversation omits the old card/banner/avatar hierarchy')
    check(await page.locator('.tutor-intro').isVisible() && await page.locator('[data-tutor-example]').isVisible(), 'empty state has one question and one example entry')
    check(await page.getByRole('heading', { name: 'AI 辅导', exact: true }).isVisible(), 'tutoring navigation opens the real component')
    check(await page.locator('[data-tutor-solution]').count() === 0, 'no detailed-answer unlock exists')
    check(await page.locator('[data-tutor-file="camera"]').getAttribute('capture') === 'environment', 'camera requests rear camera')
    check(await page.locator('[data-tutor-file="album"]').getAttribute('accept') === 'image/jpeg,image/png,image/webp', 'only compatible file formats are advertised')
    await screenshot(page, `student-tutor-${width}-entry`)
    nextReply = { gate: true }
    await page.locator('#ai-tutor-input').fill('Solve x + 1 = 3 with detailed steps.')
    await click(page, '[data-tutor-send]')
    await page.waitForFunction(() => document.querySelector('.tutor-message--assistant')?.textContent.includes('理解条件'))
    check(await page.locator('[data-tutor-stop]').count() === 1, 'first text visible before continuation and EOF')
    check(await page.locator('[data-tutor-send]').isDisabled(), 'serializes pending sends')
    check(await page.locator('.tutor-intro,[data-tutor-example]').count() === 0, 'conversation replaces welcome and example')
    check(chats.at(-1).messages[0].content === 'Solve x + 1 = 3 with detailed steps.', 'actual first question sent')
    await screenshot(page, `student-tutor-${width}-streaming`)
    gates.shift()(); await settle(page)
    check((await page.locator('.tutor-message--assistant').innerText()).includes('答：x = 2。𠮷😀'), 'detailed first answer and split UTF-8 stay readable')
    await screenshot(page, `student-tutor-${width}-detailed-first`); await send(page, 'What is 7 × 8?')
    check(chats.at(-1).messages.length === 3 && chats.at(-1).messages[2].content === 'What is 7 × 8?', 'different real question and ordered completed history')
    await reset(page)
    await page.locator('#ai-tutor-input').fill('<img src=x onerror=alert(1)> CANARY-TUTOR')
    await page.locator('#ai-tutor-input').dispatchEvent('keydown', { key: 'Enter', isComposing: true })
    check(await page.locator('.tutor-message').count() === 0, 'IME Enter does not send')
    await page.locator('#ai-tutor-input').press('Shift+Enter')
    check(await page.locator('.tutor-message').count() === 0, 'Shift Enter only inserts a newline')
    nextReply = { text: '1. <script>UNTRUSTED</script>\n2. 计算 7 × 8 = 56。\n答：56。' }
    await page.locator('#ai-tutor-input').press('Enter'); await settle(page)
    check(await page.locator('.tutor-message img,.tutor-message script').count() === 0, 'both user and model HTML are escaped')
    check(await page.evaluate(() => Object.values(localStorage).every(value => !value.includes('CANARY-TUTOR'))), 'tutor content is not persisted')
    await reset(page)
    await page.locator('[data-tutor-file="album"]').setInputFiles({ name: 'invalid.svg', mimeType: 'image/svg+xml', buffer: Buffer.from('<svg/>') })
    check((await page.getByRole('alert').innerText()).includes('JPEG'), 'unsupported image is rejected')
    await page.locator('[data-tutor-file="album"]').setInputFiles({ name: 'question.png', mimeType: 'image/png', buffer: png })
    await page.locator('.tutor-preview img').waitFor()
    check(await page.locator('.tutor-preview img').evaluate(el => el.naturalWidth === 1), 'real PNG preview decodes')
    const beforeRemove = chats.length
    await click(page, '[data-tutor-remove]')
    check(await page.locator('.tutor-preview').count() === 0 && chats.length === beforeRemove, 'staged image can be removed without sending')
    await page.locator('[data-tutor-file="album"]').setInputFiles({ name: 'question.png', mimeType: 'image/png', buffer: png })
    await page.locator('.tutor-preview img').waitFor()
    nextReply = { text: '1. 完整步骤\n' + '解'.repeat(2001) + '\n答：56 cm。' }
    await click(page, '[data-tutor-send]'); await settle(page)
    check(chats.at(-1).messages[0].image === 'data:image/png;base64,' + png.toString('base64'), 'actual selected photo bytes reach chat')
    await send(page, 'Explain the units')
    check(chats.at(-1).messages[0].image.endsWith(png.toString('base64')) && Array.from(chats.at(-1).messages[1].content).length > 2000, 'photo and long assistant history retained')
    await noOverflow(page)
    await composerFits(page)
    await screenshot(page, `student-tutor-${width}-conversation`)
    await page.locator('.tutor-thread').evaluate(el => el.scrollTop = 0); await screenshot(page, `student-tutor-${width}-photo-history`); await page.locator('.tutor-thread').evaluate(el => el.scrollTop = el.scrollHeight)
    check(await page.locator('.portal-topbar').evaluate(el => el.getBoundingClientRect().top >= 0), 'automatic scrolling keeps header fixed')
    if (width < 1024) check(await page.locator('.portal-tabbar').evaluate(el => Math.abs(el.getBoundingClientRect().bottom - innerHeight) < 2), 'mobile navigation stays at bottom')
    await reset(page)
    const prefix = '## 解题步骤\n\n**先计算**：$\\frac{1}{'
    const formatted = prefix + String.raw`2}$，然后求 $x^2$ 与 \(\sqrt{x}\)。

1. 代入已知条件。
2. 检查计算结果。

$$\frac{x+1}{2}=3$$

\[
` + Array.from({ length: 25 }, (_, i) => `x_{${i + 1}}`).join(' + ') + String.raw`
\]

| 项目 | 结果 |
| --- | --- |
| 分数 | 二分之一 |

` + '```text\n' + 'literal_code_'.repeat(80) + '\n```\n\n' + String.raw`<img src=x onerror=alert(1)><script>UNTRUSTED</script>

[参考](https://untrusted.invalid/page) ![示意图](https://untrusted.invalid/image.png)

$\includegraphics{https://untrusted.invalid/math.png}$
$\href{javascript:alert(1)}{click}$
$\htmlStyle{background:url(https://untrusted.invalid/style)}{x}$
$\errmessage{PRIVATE-CONSOLE-CANARY}$`
    nextReply = { text: formatted, split: Buffer.byteLength(prefix), gate: true }
    await page.locator('#ai-tutor-input').fill('**原题**：请解释分数和平方根。')
    await click(page, '[data-tutor-send]')
    await page.locator('.tutor-answer h2').waitFor()
    check(await page.locator('.tutor-answer strong').innerText() === '先计算', 'formatting is visible before the stream finishes')
    check((await page.locator('.tutor-answer').innerText()).includes('\\frac{1}{'), 'split formula remains readable before its closing delimiter')
    check(await page.locator('[data-tutor-stop]').count() === 1, 'math rendering does not wait for EOF')
    gates.shift()(); await settle(page)
    check(await page.locator('.tutor-answer .katex').count() >= 5, 'dollar and bracket formulas render after the next fragment')
    check(await page.locator('.tutor-answer ol li').count() === 2 && await page.locator('.tutor-answer table').count() === 1, 'numbered steps and tables render structurally')
    check(await page.locator('.tutor-answer script,.tutor-answer img,.tutor-answer a,.tutor-answer iframe').count() === 0, 'HTML, external media and model links cannot create active content')
    check(await page.locator('.tutor-message--user p').innerText() === '**原题**：请解释分数和平方根。', 'user questions remain literal text')
    await page.evaluate(() => document.fonts.ready)
    check(await page.locator('.tutor-answer .katex').first().evaluate(el => getComputedStyle(el).fontFamily.includes('KaTeX')), 'bundled math styles and fonts are applied')
    check(await page.locator('.tutor-answer .katex-display').last().evaluate(el => el.scrollWidth > el.clientWidth), 'wide equations scroll inside the answer')
    await noOverflow(page); await composerFits(page)
    await page.locator('.tutor-thread').evaluate(el => el.scrollTop = 0)
    await screenshot(page, `student-tutor-${width}-formatted`)
    await send(page, '继续解释这一步')
    check(chats.at(-1).messages[1].content === formatted, 'follow-up history retains original Markdown and LaTeX rather than HTML')
    await reset(page); nextReply = { gate: true }; await page.locator('#ai-tutor-input').fill('Stop this answer'); await click(page, '[data-tutor-send]')
    await page.waitForFunction(() => document.querySelector('.tutor-message--assistant')?.textContent.length > 0)
    await click(page, '[data-tutor-stop]'); await settle(page)
    check((await page.locator('.tutor-message--assistant small').innerText()).includes('未完成'), 'stop retains incomplete display')
    gates.shift()(); await click(page, '[data-tutor-retry]'); await settle(page)
    check(chats.at(-1).messages.length === 1, 'explicit retry excludes partial turns')
    if (width === 390) {
      for (const status of [400, 413, 502, 503, 504]) {
        await reset(page); nextReply = { status }; expectedHttpErrors.push(status); await send(page, 'error scenario')
        check(await page.locator('[data-tutor-retry]').count() === 1 && !(await page.getByRole('alert').innerText()).includes('PRIVATE'), `safe ${status} and explicit retry`)
      }
      await reset(page); nextReply = { text: 'Partial detail（连接中断了，请再发一次）' }; await send(page, 'known suffix')
      check((await page.locator('.tutor-message--assistant').innerText()).includes('连接中断'), 'genuine interruption remains visible')
      await click(page, '[data-tutor-retry]'); await settle(page); check(chats.at(-1).messages.length === 1, 'interruption excluded from retry history')
    }
    await reset(page); nextReply = { gate: true }; await page.locator('#ai-tutor-input').fill('Old student'); await click(page, '[data-tutor-send]')
    await page.waitForFunction(() => document.querySelector('.tutor-message--assistant')?.textContent.length > 0)
    await click(page, '.student-switch'); await page.locator('.student-card').filter({ hasText: '验收学生乙' }).evaluate(el => el.click()); await click(page, '.confirm-btn')
    await page.waitForFunction(() => !document.querySelector('.tutor-message')); gates.shift()()
    check(await page.evaluate(() => window.__tutorUrls.created === window.__tutorUrls.revoked), 'student switch releases previews')
    nextReply = { gate: true }; await click(page, '[data-tutor-example]'); await page.waitForFunction(() => document.querySelector('.tutor-message--assistant')?.textContent.length > 0)
    await page.getByRole('button', { name: '我的', exact: true }).evaluate(el => el.click()); gates.shift()()
    await page.getByRole('button', { name: 'AI 辅导', exact: true }).evaluate(el => el.click())
    check(await page.locator('.tutor-message').count() === 0, 'navigation clears conversation')
    await page.getByRole('button', { name: '我的', exact: true }).evaluate(el => el.click()); await page.getByRole('button', { name: /退出登录/ }).evaluate(el => el.click())
    check(await page.getByRole('button', { name: 'AI 辅导', exact: true }).count() === 0, 'logout hides navigation')
    await page.close()
  }
  const keyboard = await open(390, 844, false, true)
  await keyboard.locator('#ai-tutor-input').focus()
  for (const withPhoto of [false, true]) {
    if (withPhoto) {
      await keyboard.locator('[data-tutor-file="album"]').setInputFiles({ name: 'keyboard.png', mimeType: 'image/png', buffer: png })
      await keyboard.locator('.tutor-preview img').waitFor()
    }
    for (const height of [380, 320, 260]) {
      await keyboard.evaluate(height => {
        Object.assign(window.__tutorViewport, { height, offsetTop: height === 320 ? 24 : 0 })
        window.__tutorViewport.dispatchEvent(new Event('resize'))
        window.__tutorViewport.dispatchEvent(new Event('scroll'))
      }, height)
      await composerFits(keyboard)
      check(await keyboard.locator('[data-tutor-send]').isVisible(), 'send remains available in a keyboard-only viewport change')
      if (withPhoto) check(await keyboard.locator('[data-tutor-remove]').evaluate(el => {
        const b = el.getBoundingClientRect(), composer = el.closest('form').getBoundingClientRect()
        return b.top >= composer.top && b.bottom <= composer.bottom && b.right <= composer.right
      }), 'photo removal stays inside the compact composer')
      await screenshot(keyboard, `student-tutor-keyboard-${height}${withPhoto ? '-photo' : ''}`)
    }
  }
  await keyboard.evaluate(() => {
    Object.assign(window.__tutorViewport, { height: innerHeight, offsetTop: 0 })
    window.__tutorViewport.dispatchEvent(new Event('resize'))
  })
  check(await keyboard.locator('.tutor-intro').isVisible() && await keyboard.locator('[data-tutor-example]').isVisible(), 'welcome and example recover after keyboard dismissal')
  await click(keyboard, '[data-tutor-remove]')
  check(await keyboard.evaluate(() => window.__tutorUrls.created === window.__tutorUrls.revoked), 'keyboard photo cleanup releases its preview')
  await keyboard.close()
  const empty = await open(390, 844, true)
  check(await empty.getByRole('heading', { name: '先选择一名学生' }).isVisible(), 'missing student empty state')
  check(await empty.locator('#ai-tutor-input').count() === 0, 'missing student cannot compose'); await empty.close()
  check(chats.every(body => Object.keys(body).join() === 'messages' && body.messages.every(m => ['user', 'assistant'].includes(m.role))), 'messages-only real chat payloads')
  check(!requests.some(r => /ai-tutor.*(recognize|solve)/.test(r.path)), 'no recognition or solve preflight')
  check(disconnected >= 4, 'stop/navigation cancels live HTTP streams')
  check(errors.length === expectedHttpErrors.length && errors.every((text, i) => text === `Failed to load resource: the server responded with a status of ${expectedHttpErrors[i]} (${{400:'Bad Request',413:'Payload Too Large',502:'Bad Gateway',503:'Service Unavailable',504:'Gateway Timeout'}[expectedHttpErrors[i]]})`), errors.join('\n')); check(external.length === 0, 'only loopback/data/blob requests')
  console.log(`Student AI tutor: 6 viewport flows and 6 keyboard-only states, ${checks} assertions, ${chats.length} controlled chat requests, ${disconnected} stream disconnects, no unexpected browser errors or external requests.`)
})().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => { for (const gate of gates) gate(); if (browser) await browser.close(); server.close() })
