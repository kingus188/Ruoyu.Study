// Serve the actual production build with synthetic login/record responses only.
const assert = require('node:assert/strict')
const fs = require('node:fs/promises'), path = require('node:path'), http = require('node:http')
const { chromium } = require('playwright')
const directory = path.resolve(__dirname, '../../src/user_portal/frontend/dist')
const students = [{ id: '11111111-1111-1111-1111-111111111111', name: '验收学生甲', gradeName: '七年级', isDefault: true }, { id: '22222222-2222-2222-2222-222222222222', name: '验收学生乙', gradeName: '八年级', isDefault: false }]
const userInfo = { userId: 'fixture-account', username: 'fixture-account', authMethod: 'Password' }
const errors = [], requests = [], external = []
let browser, base, checks = 0
function check(condition, message) { assert.ok(condition, message); checks++ }
const server = http.createServer(async (req, res) => {
  const url = new URL(req.url, 'http://fixture')
  const json = data => { res.setHeader('Content-Type', 'application/json'); res.end(JSON.stringify(data)) }
  if (url.pathname.startsWith('/api/')) {
    requests.push({ method: req.method, path: url.pathname })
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

async function open(width, height, empty = false) {
  const page = await browser.newPage({ viewport: { width, height }, extraHTTPHeaders: empty ? { 'X-Fixture-No-Student': '1' } : {} })
  page.on('pageerror', error => errors.push(error.message))
  page.on('console', message => { if (message.type() === 'error') errors.push(message.text()) })
  page.on('request', request => { if (!request.url().startsWith(base) && !/^(data:|blob:)/.test(request.url())) external.push(request.url()) })
  await page.addInitScript(({ students, userInfo, empty }) => {
    const token = `eyJhbGciOiJub25lIn0.${btoa(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 }))}.fixture`
    localStorage.setItem('authToken', token)
    localStorage.setItem('userData', JSON.stringify({ userInfo, students: empty ? [] : students, hasStudent: !empty }))
    window.__tutorUrls = { created: 0, revoked: 0 }
    const create = URL.createObjectURL.bind(URL), revoke = URL.revokeObjectURL.bind(URL)
    URL.createObjectURL = value => { window.__tutorUrls.created++; return create(value) }
    URL.revokeObjectURL = value => { window.__tutorUrls.revoked++; return revoke(value) }
  }, { students, userInfo, empty })
  await page.clock.install()
  await page.clock.pauseAt(Date.now() + 1000)
  await page.goto(base)
  await page.getByRole('heading', { name: '记录', exact: true }).waitFor()
  await page.waitForLoadState('networkidle')
  await page.getByRole('button', { name: 'AI 辅导', exact: true }).evaluate(el => el.click())
  await page.locator('[data-ai-tutor]').waitFor()
  return page
}
async function click(page, selector) { await page.locator(selector).evaluate(el => el.click()) }
async function settle(page) { await page.clock.runFor(20000); check(await page.locator('[data-tutor-send]').innerText() === '发送 →', 'stream completed') }
async function send(page, value) { await page.locator('#ai-tutor-input').fill(value); await click(page, '[data-tutor-send]'); await settle(page) }
async function noOverflow(page) {
  check(await page.evaluate(() => {
    const view = document.querySelector('.portal-view')
    return document.documentElement.scrollWidth <= innerWidth + 1 && view.scrollWidth <= view.clientWidth + 1
  }), 'document and content have no horizontal overflow')
}

(async () => {
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve)); base = `http://127.0.0.1:${server.address().port}`
  browser = await chromium.launch({ headless: true })
  for (const [width, height] of [[360, 800], [390, 844], [1024, 900], [1440, 900]]) {
    const page = await open(width, height), before = requests.length
    await noOverflow(page)
    check(await page.getByRole('heading', { name: 'AI 辅导', exact: true }).isVisible(), 'tutoring navigation opens the real component')
    check(await page.locator('[data-tutor-hint]').isDisabled(), 'hint is locked before a question')
    check(await page.locator('[data-tutor-file="camera"]').getAttribute('capture') === 'environment', 'camera input requests the rear camera')
    if (process.env.PROTOTYPE_SCREENSHOT_DIR) {
      await fs.mkdir(process.env.PROTOTYPE_SCREENSHOT_DIR, { recursive: true })
      await page.screenshot({ path: path.join(process.env.PROTOTYPE_SCREENSHOT_DIR, `student-tutor-${width}-entry.png`), animations: 'disabled' })
    }
    await click(page, '[data-tutor-example]')
    check((await page.locator('[data-tutor-status]').innerText()).includes('正在识别'), 'recognizing stage is visible')
    await page.clock.runFor(1000)
    check((await page.locator('[data-tutor-status]').innerText()).includes('正在整理'), 'thinking stage is visible')
    await page.clock.runFor(1024)
    check((await page.locator('.tutor-message--teacher p').innerText()).length === 1, 'the reply begins with one character')
    await settle(page)
    await click(page, '[data-tutor-hint]'); await settle(page)
    await send(page, '长是 x - 5')
    check((await page.locator('.tutor-message--teacher p').last().innerText()).includes('加 5'), 'wrong answer gets corrective guidance')
    for (let i = 0; i < 3; i++) { await click(page, '[data-tutor-reply]'); await settle(page) }
    check((await page.locator('.tutor-message--teacher p').last().innerText()).includes('宽是 6 cm，长是 11 cm'), 'guided replies complete the problem')
    await click(page, '[data-tutor-solution]'); await settle(page)
    check((await page.locator('.tutor-message--teacher p').last().innerText()).includes('④ 求长并验算'), 'full solution includes verification')
    await noOverflow(page)
    check(requests.length === before, 'tutoring makes no service API requests')
    check(await page.locator('.portal-topbar').evaluate(el => el.getBoundingClientRect().top >= 0), 'automatic scrolling keeps the app header in place')
    if (width < 1024) check(await page.locator('.portal-tabbar').evaluate(el => Math.abs(el.getBoundingClientRect().bottom - innerHeight) < 2), 'mobile navigation stays at the bottom')
    if (process.env.PROTOTYPE_SCREENSHOT_DIR) {
      await page.locator('.tutor-thread').evaluate(el => el.scrollTop = el.scrollHeight)
      await page.locator('.tutor-classroom').evaluate(el => {
        const view = el.closest('.portal-view')
        view.scrollTo({ top: el.getBoundingClientRect().top - view.getBoundingClientRect().top + view.scrollTop, behavior: 'instant' })
      })
      await page.clock.runFor(100)
      await page.screenshot({ path: path.join(process.env.PROTOTYPE_SCREENSHOT_DIR, `student-tutor-${width}-conversation.png`), animations: 'disabled' })
    }

    await click(page, '[data-tutor-new]')
    await page.locator('#ai-tutor-input').fill('<img src=x onerror=alert(1)> CANARY-TUTOR')
    await page.locator('#ai-tutor-input').dispatchEvent('keydown', { key: 'Enter', isComposing: true })
    check(await page.locator('.tutor-message').count() === 0, 'IME Enter is not submitted')
    await page.locator('#ai-tutor-input').press('Enter'); await settle(page)
    check(await page.locator('.tutor-message img').count() === 0, 'text is escaped')
    check(await page.evaluate(() => Object.values(localStorage).every(value => !value.includes('CANARY-TUTOR'))), 'tutor text is not persisted')
    await click(page, '[data-tutor-new]')
    await page.locator('[data-tutor-file="album"]').setInputFiles({ name: 'invalid.txt', mimeType: 'text/plain', buffer: Buffer.from('invalid') })
    check((await page.getByRole('alert').innerText()).includes('15 MB'), 'invalid image gets a readable error')
    await page.locator('[data-tutor-file="album"]').setInputFiles({ name: 'fixture.svg', mimeType: 'image/svg+xml', buffer: Buffer.from('<svg xmlns="http://www.w3.org/2000/svg" width="120" height="80"><rect width="120" height="80" fill="white"/><text x="10" y="40">34 cm</text></svg>') })
    check(await page.locator('.tutor-preview img').evaluate(el => el.getAttribute('src').startsWith('blob:')), 'selected image stays local')
    await page.clock.runFor(2048)
    await click(page, '.student-switch')
    await page.locator('.student-card').filter({ hasText: '验收学生乙' }).evaluate(el => el.click())
    await click(page, '.confirm-btn')
    await page.clock.runFor(20000)
    check(await page.locator('.tutor-message').count() === 0, 'student switch clears an in-progress reply')
    check(await page.evaluate(() => window.__tutorUrls.created === window.__tutorUrls.revoked), 'student switch releases the local image')
    await click(page, '[data-tutor-photo]')
    await page.clock.runFor(2048)
    await page.getByRole('button', { name: '我的', exact: true }).evaluate(el => el.click())
    await page.clock.runFor(20000)
    check(await page.locator('[data-ai-tutor]').count() === 0, 'leaving unmounts the tutor')
    await page.getByRole('button', { name: 'AI 辅导', exact: true }).evaluate(el => el.click())
    check(await page.locator('.tutor-message').count() === 0, 'returning starts with a clean conversation')
    await click(page, '[data-tutor-example]')
    await page.getByRole('button', { name: '我的', exact: true }).evaluate(el => el.click())
    await page.getByRole('button', { name: /退出登录/ }).evaluate(el => el.click())
    await page.clock.runFor(20000)
    check(await page.getByRole('button', { name: 'AI 辅导', exact: true }).count() === 0, 'logout hides student navigation')
    await page.close()
  }
  const empty = await open(390, 844, true)
  check(await empty.getByRole('heading', { name: '先选择一名学生' }).isVisible(), 'missing student has a usable empty state')
  check(await empty.locator('#ai-tutor-input').count() === 0, 'missing student cannot compose a conversation')
  await empty.close()
  check(errors.length === 0, errors.join('\n'))
  check(external.length === 0, 'only loopback/data/blob requests are made')
  console.log(`Student AI tutor: 4 viewport flows, ${checks} assertions, no browser errors or external requests.`)
})().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => { if (browser) await browser.close(); server.close() })
