// Controlled browser acceptance against the real production build; no real account or model.
const assert = require('node:assert/strict')
const http = require('node:http'), fs = require('node:fs/promises'), path = require('node:path')
const serveOnly = process.argv.includes('--serve')
const chromium = serveOnly ? null : require('playwright').chromium
const dist = path.resolve(__dirname, '../../src/user_portal/frontend/dist')
const student = { id: '11111111-1111-4111-8111-111111111111', name: '验收学生', isDefault: true }
const userInfo = { userId: 'fixture-account', username: 'fixture-account' }
const id = '22222222-2222-4222-8222-222222222222', executionId = '33333333-3333-4333-8333-333333333333'
let sourceStatus = 200, sourceReads = 0, browser, checks = 0
const errors = [], chatRequests = []
const assetId = '55555555-5555-4555-8555-555555555555'
let savedMessages = []
let reconnectRun
let reconnectReasoning
const reconnectQuestion = "离开页面后继续解答"
let conversationImages = false, failFollowup = false, imageReads = 0
const imageEvidence = []
const image = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aH4cAAAAASUVORK5CYII=', 'base64')
const question = '两张照片是同一道题，请一起看。'
const history = [
  { id: '66666666-6666-4666-8666-666666666666', title: '解方程时，两边为什么可以同时减去同一个数？', answer: '等式两边原本相等。同时减去同一个数，两边的差还是零，所以等式仍然成立。', updatedAt: '2026-11-23T01:24:37Z' },
  { id: '77777777-7777-4777-8777-777777777777', title: '怎样判断两个三角形全等？', answer: '可以先看三组对应边是否分别相等。', updatedAt: '2026-11-23T01:24:08Z' },
]
const server = http.createServer(async (req, res) => {
  const url = new URL(req.url, 'http://fixture')
  const json = data => { res.setHeader('Content-Type', 'application/json'); res.end(JSON.stringify(data)) }
  if (url.pathname === '/__control' && req.method === 'POST') {
    const parts = []; for await (const part of req) parts.push(part)
    const input = JSON.parse(Buffer.concat(parts).toString('utf8'))
    if (typeof input.conversationImages === 'boolean') conversationImages = input.conversationImages
    if (typeof input.failFollowup === 'boolean') failFollowup = input.failFollowup
    if (Number.isInteger(input.sourceStatus)) sourceStatus = input.sourceStatus
    return json({ conversationImages, failFollowup, sourceStatus })
  }
  if (url.pathname === '/__evidence') return json({ imageReads, imageEvidence, chats: chatRequests.length })
  if (url.pathname.startsWith('/api/')) {
    if (url.pathname === '/api/auth/me') return json({ success: true, userInfo, students: [student], hasStudent: true, studentLookupConfirmed: true, isTeacher: false })
    if (url.pathname === '/api/auth/check-teacher') return json({ isTeacher: false })
    if (url.pathname === '/api/enum-options') return json({ success: true, subjects: [{ value: 2, displayName: '数学' }], grades: [] })
    if (url.pathname === '/api/student/open-subjects') return json({ success: true, data: [{ subject: 2, subjectName: '数学' }] })
    if (url.pathname === '/api/ai-tutor/tutoring/chat') {
      const parts = []
      for await (const part of req) parts.push(part)
      const body = JSON.parse(Buffer.concat(parts).toString('utf8'))
      chatRequests.push(body)
      if (body.messages[0]?.content === reconnectQuestion) {
        reconnectRun = {id:req.headers['x-client-execution-id'], conversationId:id, status:'running', answer:'', input:body.messages[0]}
        reconnectReasoning = '先看题目。'
        res.writeHead(200, {'Content-Type':'text/event-stream','X-Execution-Id':reconnectRun.id,'X-Conversation-Id':id})
        res.write('event: reasoning\ndata: ' + JSON.stringify({text:reconnectReasoning}) + '\n\n')
        return
      }
      if (failFollowup && body.conversationId) { res.statusCode = 503; return json({ error: "Controlled follow-up failure" }) }
      const answer = body.turnSize === 2 ? '把两张照片的条件合起来即可解题。' : `请先尝试这道题。[查看错题来源](mistake:${id})`
      savedMessages = [...body.messages, { role: 'assistant', content: answer }]
      res.writeHead(200, { 'Content-Type': 'text/event-stream; charset=utf-8', 'X-Conversation-Id': id, 'X-Execution-Id': executionId })
      res.end(`event: text\ndata: ${JSON.stringify({ text: answer })}\n\nevent: done\ndata: ${JSON.stringify({ conversationId: id, executionId })}\n\n`)
      return
    }
    if (reconnectRun && url.pathname.startsWith('/api/ai-tutor/tutoring/executions/' + reconnectRun.id)) {
      assert.equal(req.method, 'GET'); assert.equal(url.searchParams.get('studentId'), student.id)
      if (!url.pathname.endsWith('/events')) { const {viewer, ...run} = reconnectRun; return json(run) }
      res.writeHead(200, {'Content-Type':'text/event-stream','X-Execution-Id':reconnectRun.id,'X-Conversation-Id':id})
      res.write('event: snapshot\ndata: ' + JSON.stringify({text:reconnectRun.answer, reasoning:reconnectReasoning}) + '\n\n')
      if (reconnectRun.status !== 'running') return res.end('event: terminal\ndata: ' + JSON.stringify({status:reconnectRun.status}) + '\n\n')
      reconnectRun.viewer = res
      return
    }
    if (reconnectRun && url.pathname.endsWith('/conversations/' + id)) {
      const {viewer, ...execution} = reconnectRun
      return json({id, messages: execution.status === 'completed' ? [execution.input,{role:'assistant',content:execution.answer}] : [], execution})
    }
    if (url.pathname === '/api/ai-tutor/tutoring/conversations') {
      assert.equal(req.method, 'GET')
      return json(history.map(({ id, title, updatedAt }) => ({ id, title, updatedAt, createdAt: '2026-11-22T00:00:00Z' })))
    }
    const entry = history.find(row => url.pathname === `/api/ai-tutor/tutoring/conversations/${row.id}`)
    if (entry) return json({ id: entry.id, messages: [{ role: 'user', content: entry.title }, { role: 'assistant', content: entry.answer }] })
    if (url.pathname === `/api/ai-tutor/tutoring/conversations/${id}`) return json({ id, messages: savedMessages.map((message, position) => ({ ...message, position, ...(position === 0 ? { meta: { version: 1, status: 'prepared', problems: [{ id, statement: '2 + 2 = ?', assetIds: [assetId], outcome: 'incorrect' }] } } : {}) })) })
    if (url.pathname === `/api/ai-tutor/tutoring/conversations/${id}/assets/${assetId}`) {
      assert.equal(url.searchParams.get('studentId'), student.id)
      return json({ id: assetId, image: `data:image/jpeg;base64,${image.toString('base64')}` })
    }
    if (url.pathname === `/api/ai-tutor/tutoring/mistakes/${id}`) {
      sourceReads++
      assert.equal(url.searchParams.get('studentId'), student.id)
      res.statusCode = sourceStatus
      return json(sourceStatus === 200 ? { id, type: 'mistake', subjectName: '数学', description: '<script>source evidence</script>', createdAt: '2026-11-03T00:00:00Z', ...Object.fromEntries(Object.entries({ imageUrls: '&size=small', thumbnailUrls: '&size=thumbnail', fullscreenUrls: '&size=medium', originalUrls: '' })
        .map(([key, suffix]) => [key, conversationImages ? [`/api/mistake/${id}/images/0?studentId=${student.id}${suffix}`] : []])) } : { error: 'PRIVATE-GATEWAY' })
    }
    if (url.pathname === `/api/mistake/${id}/images/0`) {
      imageReads++; imageEvidence.push({ studentId: url.searchParams.get('studentId'), authenticated: !!req.headers.authorization })
      if (!req.headers.authorization || url.searchParams.get('studentId') !== student.id) return res.writeHead(403).end()
      res.writeHead(200, { 'Content-Type': 'image/png', 'Cache-Control': 'no-store' }); return res.end(image)
    }
    return json({ success: true, data: [], items: [], total: 0, totalPages: 1 })
  }
  const target = path.resolve(dist, '.' + (url.pathname === '/' ? '/index.html' : url.pathname))
  if (!target.startsWith(dist + path.sep)) return res.writeHead(403).end()
  try {
    res.setHeader('Content-Type', ({ '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.woff2': 'font/woff2' })[path.extname(target)] || 'application/octet-stream')
    let bytes = await fs.readFile(target)
    if (serveOnly && path.extname(target) === '.html') {
      const token = `fixture.${Buffer.from(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 })).toString('base64')}.fixture`
      const setup = `<script>localStorage.setItem('authToken',${JSON.stringify(token)});localStorage.setItem('userData',${JSON.stringify(JSON.stringify({ userInfo, students: [student], hasStudent: true }))});</script>`
      bytes = Buffer.from(bytes.toString('utf8').replace('<head>', '<head>' + setup))
    }
    res.end(bytes)
  } catch { res.writeHead(404).end() }
})
function check(value, message) { assert.ok(value, message); checks++ }
if (serveOnly) {
  server.listen(Number(process.env.PORT || 5189), '127.0.0.1', () => console.log(`Conversation fixture: http://127.0.0.1:${server.address().port}/ (synthetic data, production dist)`))
} else (async () => {
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const base = `http://127.0.0.1:${server.address().port}`
  browser = await chromium.launch({ headless: true })
  for (const viewport of [{ width: 390, height: 844 }, { width: 1200, height: 900 }]) {
    const page = await browser.newPage({ viewport, timezoneId: 'Asia/Shanghai' })
    await page.clock.setFixedTime(new Date('2026-12-01T00:00:00Z'))
    page.on('pageerror', error => errors.push(error.message))
    await page.addInitScript(({ student, userInfo }) => {
      localStorage.setItem('authToken', `eyJhbGciOiJub25lIn0.${btoa(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 }))}.fixture`)
      localStorage.setItem('userData', JSON.stringify({ userInfo, students: [student], hasStudent: true }))
    }, { student, userInfo })
    await page.goto(base)
    await page.waitForLoadState('networkidle')
    await page.getByRole('button', { name: '答疑', exact: true }).click()
    const toggle = page.getByRole('button', { name: /对话历史/ })
    const list = page.getByRole('region', { name: '该学生的对话历史' })
    assert.equal(await toggle.getAttribute('aria-expanded'), 'false')
    await toggle.click()
    await list.locator('button.tutor-history-item').filter({ hasText: history[0].title }).click()
    await page.getByText(history[0].answer, { exact: true }).waitFor()
    assert.equal(await toggle.getAttribute('aria-expanded'), 'false')
    const input = page.locator('#ai-tutor-input')
    await input.fill('那两边同时加上一个数也可以吗？')
    await toggle.click()
    await list.locator('time').first().waitFor()
    assert.deepEqual(await list.locator('time').allTextContents(), ['11月23日 09:24', '11月23日 09:24'])
    assert.deepEqual(await list.locator('time').evaluateAll(nodes => nodes.map(n => n.dateTime)), history.map(item => item.updatedAt))
    assert.equal(await toggle.getAttribute('aria-expanded'), 'true')
    assert.equal(await page.getByRole('button', { name: /清除|清空/ }).count(), 0)
    assert.equal(await list.getByRole('button', { name: /^删除对话：/ }).count(), history.length)
    for (const state of ['expanded', 'collapsed']) {
      if (state === 'collapsed') {
        await toggle.click()
        assert.equal(await list.isVisible(), false)
        assert.equal(await input.inputValue(), '那两边同时加上一个数也可以吗？')
        assert.equal(await page.getByText(history[0].answer, { exact: true }).isVisible(), true)
      }
      if (process.env.PROTOTYPE_SCREENSHOT_DIR) {
        await fs.mkdir(process.env.PROTOTYPE_SCREENSHOT_DIR, { recursive: true })
        await page.screenshot({ path: path.join(process.env.PROTOTYPE_SCREENSHOT_DIR, `history-${viewport.width}-${state}.png`), animations: 'disabled' })
      }
    }
    await page.locator('[data-tutor-new]').click()
    const beforeReconnect = chatRequests.length
    await page.locator('#ai-tutor-input').fill(reconnectQuestion)
    await page.locator('[data-tutor-send]').click()
    await page.waitForFunction(() => Object.keys(sessionStorage).some(k => k.startsWith('tutor:execution:')))
    const excerpt = page.locator('.tutor-reasoning-excerpt')
    await excerpt.getByText('先看题目。', {exact:true}).waitFor()
    await page.locator('#ai-tutor-input').fill('还没发送的草稿')
    await page.evaluate(() => {
      Object.defineProperty(document, 'visibilityState', { configurable: true, value: 'hidden' })
      document.dispatchEvent(new Event('visibilitychange'))
    })
    reconnectReasoning += '读完条件。'
    await page.evaluate(() => {
      delete document.visibilityState
      document.dispatchEvent(new Event('visibilitychange'))
      window.dispatchEvent(new PageTransitionEvent('pageshow', {persisted:true}))
    })
    await excerpt.getByText(reconnectReasoning, {exact:true}).waitFor()
    assert.equal(await page.locator('#ai-tutor-input').inputValue(), '还没发送的草稿')
    await page.context().setOffline(true)
    await page.waitForFunction(() => !navigator.onLine)
    reconnectReasoning += '核对数据。'
    await page.context().setOffline(false)
    await excerpt.getByText(reconnectReasoning, {exact:true}).waitFor()
    reconnectReasoning += '再列式。'
    await page.reload()
    await excerpt.getByText(reconnectReasoning, {exact:true}).waitFor()
    reconnectRun.viewer.write('event: reasoning\ndata: {"text":"最后验算。"}\n\n')
    reconnectReasoning += '最后验算。'
    await excerpt.getByText(reconnectReasoning, {exact:true}).waitFor()
    await page.reload()
    await excerpt.getByText(reconnectReasoning, {exact:true}).waitFor()
    reconnectRun.answer = '方程的解为二。'
    reconnectRun.viewer.write('event: text\ndata: ' + JSON.stringify({text:reconnectRun.answer}) + '\n\n')
    await page.getByText(reconnectRun.answer, {exact:true}).waitFor()
    await page.context().setOffline(true)
    await page.waitForFunction(() => !navigator.onLine)
    reconnectRun.status = 'completed'
    reconnectReasoning = '' // A finished execution releases the server's live summary.
    await page.context().setOffline(false)
    await page.locator('[data-tutor-send]').waitFor()
    assert.equal(chatRequests.length, beforeReconnect + 1)
    assert.equal(await page.locator('.tutor-message--assistant').count(), 1)
    assert.equal(await page.locator('[data-tutor-reasoning] p').textContent(), '先看题目。读完条件。核对数据。再列式。最后验算。')
    reconnectRun = undefined
    await page.locator('[data-tutor-new]').click()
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
    if (process.env.CONVERSATION_SCREENSHOT) await page.screenshot({ path: process.env.CONVERSATION_SCREENSHOT.replace(/\.png$/, `-${viewport.width}.png`), fullPage: true })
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
    await page.locator('[data-tutor-new]').click()
    const pickerEvent = page.waitForEvent('filechooser')
    await page.locator('[data-tutor-image]').click()
    const picker = await pickerEvent
    check(picker.isMultiple(), 'the attachment button opens a multiple-file picker')
    const filenames = ['题干.png', '续页.png']
    await picker.setFiles(filenames.map(name => ({ name, mimeType: 'image/png', buffer: image })))
    const previews = page.locator('.tutor-preview')
    await previews.nth(1).waitFor()
    assert.deepEqual(await previews.allTextContents(), filenames, 'only the original filenames label the attachments')
    await page.locator('#ai-tutor-input').fill(question)
    await page.locator('[data-tutor-send]').click()
    await page.getByText('把两张照片的条件合起来即可解题。', { exact: true }).waitFor()
    await page.locator('[data-tutor-send]').waitFor()
    const sent = `data:image/png;base64,${image.toString('base64')}`
    assert.deepEqual(chatRequests.at(-1).messages, [
      { role: 'user', content: '', image: sent },
      { role: 'user', content: question, image: sent },
    ])
    check(chatRequests.at(-1).turnSize === 2, 'two attachments are submitted as the same turn')
    check(await page.locator('[data-tutor-zoom]').count() === 2, 'both sent attachments appear in the conversation')
    const captions = await page.locator('.tutor-message--user > p').allTextContents()
    assert.deepEqual(captions, [question], 'the photos share the one caption the student entered')
    await page.close()
  }
  assert.deepEqual(errors, [])
  console.log(`PASS: ${checks} browser checks; ${sourceReads} selected-student source reads; mobile and desktop; real production build with synthetic SSE/data.`)
})().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => { await browser?.close(); server.close() })
