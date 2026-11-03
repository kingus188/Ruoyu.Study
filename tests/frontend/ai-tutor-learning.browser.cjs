// Controlled browser acceptance against the real production build; no real account or model.
const assert = require('node:assert/strict')
const http = require('node:http'), fs = require('node:fs/promises'), path = require('node:path')
const { chromium } = require('playwright')
const dist = path.resolve(__dirname, '../../src/user_portal/frontend/dist')
const student = { id: '11111111-1111-4111-8111-111111111111', name: '验收学生', isDefault: true }
const userInfo = { userId: 'fixture-account', username: 'fixture-account' }
const id = '22222222-2222-4222-8222-222222222222', executionId = '33333333-3333-4333-8333-333333333333'
let sourceStatus = 200, sourceReads = 0, browser, checks = 0
const errors = []
const server = http.createServer(async (req, res) => {
  const url = new URL(req.url, 'http://fixture')
  const json = data => { res.setHeader('Content-Type', 'application/json'); res.end(JSON.stringify(data)) }
  if (url.pathname.startsWith('/api/')) {
    if (url.pathname === '/api/auth/me') return json({ success: true, userInfo, students: [student], hasStudent: true })
    if (url.pathname === '/api/auth/check-teacher') return json({ isTeacher: false })
    if (url.pathname === '/api/enum-options') return json({ success: true, subjects: [{ value: 2, displayName: '数学' }], grades: [] })
    if (url.pathname === '/api/student/open-subjects') return json({ success: true, data: [{ subject: 2, subjectName: '数学' }] })
    if (url.pathname === '/api/ai-tutor/tutoring/chat') {
      for await (const _ of req) { /* Consume the synthetic question. */ }
      res.writeHead(200, { 'Content-Type': 'text/event-stream; charset=utf-8', 'X-Conversation-Id': id, 'X-Execution-Id': executionId })
      res.end(`event: text\ndata: ${JSON.stringify({ text: `请先尝试这道题。[查看错题来源](mistake:${id})` })}\n\nevent: done\ndata: ${JSON.stringify({ conversationId: id, executionId })}\n\n`)
      return
    }
    if (url.pathname === `/api/ai-tutor/tutoring/mistakes/${id}`) {
      sourceReads++
      assert.equal(url.searchParams.get('studentId'), student.id)
      res.statusCode = sourceStatus
      return json(sourceStatus === 200 ? { id, type: 'mistake', subjectName: '数学', description: '<script>source evidence</script>', createdAt: '2026-11-03T00:00:00Z', imageUrls: [] } : { error: 'PRIVATE-GATEWAY' })
    }
    return json({ success: true, data: [], items: [], total: 0, totalPages: 1 })
  }
  const target = path.resolve(dist, '.' + (url.pathname === '/' ? '/index.html' : url.pathname))
  if (!target.startsWith(dist + path.sep)) return res.writeHead(403).end()
  try {
    res.setHeader('Content-Type', ({ '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.woff2': 'font/woff2' })[path.extname(target)] || 'application/octet-stream')
    res.end(await fs.readFile(target))
  } catch { res.writeHead(404).end() }
})
function check(value, message) { assert.ok(value, message); checks++ }
;(async () => {
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const base = `http://127.0.0.1:${server.address().port}`
  browser = await chromium.launch({ headless: true })
  for (const viewport of [{ width: 390, height: 844 }, { width: 1280, height: 900 }]) {
    const page = await browser.newPage({ viewport })
    page.on('pageerror', error => errors.push(error.message))
    await page.addInitScript(({ student, userInfo }) => {
      localStorage.setItem('authToken', `eyJhbGciOiJub25lIn0.${btoa(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 }))}.fixture`)
      localStorage.setItem('userData', JSON.stringify({ userInfo, students: [student], hasStudent: true }))
    }, { student, userInfo })
    await page.goto(base)
    await page.waitForLoadState('networkidle')
    await page.getByRole('button', { name: '答疑', exact: true }).click()
    await page.locator('#ai-tutor-input').fill('复习最近一周数学错题')
    await page.locator('[data-tutor-send]').click()
    const source = page.getByRole('button', { name: '查看错题来源', exact: true })
    await source.waitFor()
    await page.locator('[data-tutor-send]').waitFor()
    sourceStatus = 200
    await source.focus(); await page.keyboard.press('Enter')
    const drawer = page.locator('.detail-drawer')
    await drawer.waitFor()
    await drawer.getByText('<script>source evidence</script>', { exact: true }).waitFor()
    check(await drawer.evaluate(el => {
      const bounds = el.getBoundingClientRect(), hit = document.elementFromPoint(bounds.left + bounds.width / 2, bounds.top + bounds.height / 2)
      return el.contains(hit)
    }), 'source drawer is above the mobile tutor and remains interactive')
    check(await drawer.locator('script').count() === 0, 'source analysis stays literal text')
    await page.keyboard.press('Escape')
    await drawer.waitFor({ state: 'detached' })
    check(await page.locator('[data-ai-tutor]').isVisible(), 'closing source keeps tutoring open')
    check(await page.locator('.tutor-confirm').count() === 0, 'source Escape does not ask to exit the conversation')
    check(await source.isVisible(), 'closing source preserves the sourced answer')
    sourceStatus = 404
    await source.click()
    await page.getByRole('alert').filter({ hasText: '该错题已不可用或无权查看' }).waitFor()
    check(await drawer.count() === 0, 'unavailable source clears its drawer')
    check(!(await page.locator('[data-ai-tutor]').innerText()).includes('PRIVATE-GATEWAY'), 'source failure does not expose gateway content')
    await page.close()
  }
  assert.deepEqual(errors, [])
  console.log(`PASS: ${checks} browser checks; ${sourceReads} selected-student source reads; mobile and desktop; real production build with synthetic SSE/data.`)
})().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => { await browser?.close(); server.close() })
