// Serve the actual production build with controlled same-origin streaming and synthetic identity.
const assert = require('node:assert/strict')
const fs = require('node:fs/promises'), path = require('node:path'), http = require('node:http')
const { randomUUID } = require('node:crypto')
const { chromium } = require('playwright')
const directory = process.env.AI_TUTOR_DIST || path.resolve(__dirname, '../../src/user_portal/frontend/dist')
const students = [{ id: '11111111-1111-1111-1111-111111111111', name: '验收学生甲', gradeName: '七年级', isDefault: true }, { id: '22222222-2222-2222-2222-222222222222', name: '验收学生乙', gradeName: '八年级', isDefault: false }]
const userInfo = { userId: 'fixture-account', username: 'fixture-account', authMethod: 'Password' }
const errors = [], expectedHttpErrors = [], requests = [], external = []
let browser, base, checks = 0, nextReply = {}, gates = [], chats = [], disconnected = 0
function check(condition, message) { assert.ok(condition, message); checks++ }
const conversations = new Map(), executions = new Map(), resumed = []
const viewers = new Map()
let historyGate
const sse = (event, data) => 'event: ' + event + '\ndata: ' + JSON.stringify(data) + '\n\n'
function streamHeaders(res, run) {
  res.writeHead(200, { 'Content-Type': 'text/event-stream; charset=utf-8', 'Cache-Control': 'no-store, no-transform',
    'X-Conversation-Id': run.conversationId, 'X-Execution-Id': run.id })
}
function finishRun(run, status) {
  run.status = status
  for (const viewer of viewers.get(run.id) ?? []) {
    viewer.end(sse('terminal', { status, errorCode: run.errorCode ?? null }))
  }
  viewers.delete(run.id)
}
function streamAnswer(res, run, config) {
  const text = config.text ?? '1. 理解条件：解方程 x + 1 = 3。\n2. 两边减去 1：x = 2。\n答：x = 2。𠮷😀'
  const split = config.split ?? text.indexOf('\n') + 1
  const chunks = config.chunks ?? [{ type: 'text', text: text.slice(0, split) }, { type: 'text', text: text.slice(split) }]
  const frames = chunks.map(({ type, text }) => Buffer.from(sse(type, { text })))
  if (config.splitUtf8) {
    const astral = frames[1].indexOf(Buffer.from('𠮷'))
    assert.ok(astral >= 0)
    // The browser sees the first event while the second ends mid-codepoint.
    // The test releases the remaining bytes after checking the rendered first event.
    frames[0] = Buffer.concat([frames[0], frames[1].subarray(0, astral + 1)])
    frames[1] = frames[1].subarray(astral + 1)
  }
  const conversation = conversations.get(run.conversationId)
  streamHeaders(res, run)
  res.on('close', () => { if (!res.writableEnded) disconnected++ })
  function emit(i) {
    if (run.status !== 'running') return
    const { type, text } = chunks[i]
    if (type === 'text') {
      run.answer += text
      for (const viewer of viewers.get(run.id) ?? []) viewer.write(sse('text', { text }))
    }
    if (!res.destroyed) res.write(frames[i])
    if (i + 1 < chunks.length) {
      if (config.gate || config.chunks) gates.push(() => emit(i + 1))
      else setImmediate(() => emit(i + 1))
    } else if (config.interrupt) {
      run.errorCode = 'STREAM_INTERRUPTED'
      finishRun(run, 'interrupted')
      res.end(sse('error', { code: 'STREAM_INTERRUPTED', message: 'Answer interrupted.' }))
    } else {
      conversation.messages.push(...run.inputs, { role: 'assistant', content: run.answer })
      finishRun(run, 'completed')
      res.end(sse('done', { conversationId: run.conversationId, executionId: run.id }))
    }
  }
  if (config.hold) gates.push(() => emit(0))
  else emit(0)
}
async function requestJson(req) {
  const parts = []
  for await (const part of req) parts.push(part)
  return JSON.parse(Buffer.concat(parts).toString('utf8'))
}
// The browser names each attempt, so it can be stopped before the response starts. It may send an ID again
// only when the server has no record of it.
function freshExecutionId(req) {
  const id = req.headers['x-client-execution-id']
  assert.match(id, /^[a-f0-9]{8}-[a-f0-9]{4}-4[a-f0-9]{3}-[89ab][a-f0-9]{3}-[a-f0-9]{12}$/)
  assert.ok(!executions.has(id), 'a recorded execution ID is never reused')
  return id
}
async function startChat(req, res, studentId, json) {
  assert.equal(req.method, 'POST')
  assert.equal(req.headers.accept, 'text/event-stream')
  const executionId = freshExecutionId(req)
  const body = await requestJson(req)
  chats.push(body)
  const config = nextReply
  nextReply = {}
  const failure = { error: { code: 'FIXTURE_ERROR', message: 'PRIVATE-GATEWAY-BODY' } }
  if (config.status && config.status < 500) return json(failure, config.status)

  const id = body.conversationId ?? randomUUID()
  if (!body.conversationId) conversations.set(id, { id, studentId, messages: [] })
  const conversation = conversations.get(id)
  if (conversation?.studentId !== studentId) return json({}, 404)
  const run = { id: executionId, conversationId: id, inputs: body.messages, answer: '', status: 'running' }
  executions.set(run.id, run)
  conversation.execution = run
  if (config.status) {
    run.status = 'failed'
    res.setHeader('X-Execution-Id', run.id)
    res.setHeader('X-Conversation-Id', id)
    return json(failure, config.status)
  }
  streamAnswer(res, run, config)
}
async function serveTutor(req, res, url, json) {
  const studentId = url.searchParams.get('studentId')
  assert.ok(students.some(s => s.id === studentId), 'tutor requests specify the selected student')
  const [resource, id, action] = url.pathname.slice('/api/ai-tutor/tutoring/'.length).split('/')
  if (resource === 'chat') return startChat(req, res, studentId, json)
  if (resource === 'conversations') {
    assert.equal(req.method, 'GET')
    if (!id) {
      const gate = historyGate; historyGate = undefined
      if (gate) await gate
      const rows = [...conversations.values()].filter(c => c.studentId === studentId)
      return json(rows.map(c => ({ id: c.id, title: c.title || 'Fixture', createdAt: '2026-01-01T00:00:00Z', updatedAt: '2026-01-01T00:00:00Z' })))
    }
    const conversation = conversations.get(id)
    return conversation?.studentId === studentId
      ? json({ id, messages: conversation.messages, execution: conversation.execution }) : json({}, 404)
  }
  const run = executions.get(id)
  if (resource !== 'executions' || !run || conversations.get(run.conversationId).studentId !== studentId) return json({}, 404)
  if (action === 'stop' || action === 'resume') {
    assert.equal(req.method, 'POST')
    assert.deepEqual(await requestJson(req), {})
    if (action === 'stop') {
      finishRun(run, 'cancelled')
      return json(run)
    }
    // The URL names the previous attempt, which keeps its record; the saved question runs again as a new one.
    assert.ok(['cancelled', 'interrupted', 'failed'].includes(run.status))
    const next = { id: freshExecutionId(req), conversationId: run.conversationId, inputs: run.inputs, answer: '', status: 'running' }
    resumed.push(id)
    executions.set(next.id, next)
    conversations.get(run.conversationId).execution = next
    return streamAnswer(res, next, {})
  }
  assert.equal(req.method, 'GET')
  if (!action) return json(run)
  if (action !== 'events') return json({}, 404)
  streamHeaders(res, run)
  res.write(sse('snapshot', { text: run.answer }))
  if (run.status !== 'running') return res.end(sse('terminal', { status: run.status }))
  if (!viewers.has(id)) viewers.set(id, new Set())
  viewers.get(id).add(res)
  res.once('close', () => viewers.get(id)?.delete(res))
}
const server = http.createServer(async (req, res) => {
  const url = new URL(req.url, 'http://fixture')
  const json = (data, status = 200) => { res.writeHead(status, { 'Content-Type': 'application/json' }); res.end(JSON.stringify(data)) }
  if (url.pathname.startsWith('/api/')) {
    requests.push({ method: req.method, path: url.pathname })
    if (url.pathname.startsWith('/api/ai-tutor/tutoring/')) return serveTutor(req, res, url, json)
    if (url.pathname === '/api/auth/me') { json({ success: true, userInfo, students: req.headers['x-fixture-no-student'] ? [] : students, hasStudent: !req.headers['x-fixture-no-student'], studentLookupConfirmed: true, isTeacher: false }); return }
    if (url.pathname === '/api/auth/check-teacher') { json({ success: true, isTeacher: false }); return }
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
  if (empty) {
    await page.getByRole('heading', { name: '当前账号暂无可用站点' }).waitFor()
    return page
  }
  await page.getByRole('button', { name: '答疑', exact: true }).first().waitFor()
  await page.waitForLoadState('networkidle')
  await page.getByRole('button', { name: '答疑', exact: true }).evaluate(el => el.click())
  await page.locator('[data-ai-tutor]').waitFor()
  await page.locator('[data-ai-tutor]').evaluate(el => Promise.all(el.getAnimations().map(animation => animation.finished)))
  return page
}
async function click(page, selector) { await page.locator(selector).evaluate(el => el.click()) }
async function settle(page) { await page.locator('[data-tutor-send]').waitFor({ state: 'visible' }); await page.waitForFunction(() => !document.querySelector('[data-tutor-stop]')) }
async function send(page, value) { await page.locator('#ai-tutor-input').fill(value); await click(page, '[data-tutor-send]'); await settle(page) }
// Wide windows keep the history docked open; elsewhere it opens from the toolbar.
async function openHistory(page) { if (!await page.locator('#tutor-history-list').count()) await page.locator('.tutor-history-toggle').click() }
async function noOverflow(page) {
  check(await page.evaluate(() => {
    const layer = document.querySelector('[data-ai-tutor]'), thread = document.querySelector('.tutor-thread')
    return document.documentElement.scrollWidth <= innerWidth + 1 && layer.scrollWidth <= layer.clientWidth + 1 && (!thread || thread.scrollWidth <= thread.clientWidth + 1)
  }), 'document and conversation have no horizontal overflow')
}
async function composerFits(page) {
  check(await page.locator('.tutor-composer').evaluate(el => {
    const bounds = el.getBoundingClientRect(), layer = el.closest('[data-ai-tutor]').getBoundingClientRect()
    return bounds.left >= 0 && bounds.right <= innerWidth + 1 && bounds.top >= layer.top && bounds.bottom <= visualViewport.height + visualViewport.offsetTop + 1
  }), 'composer sits at the bottom of the visible viewport')
}
async function layout(page) {
  if (await page.evaluate(() => innerWidth >= 1024)) {
    check(await page.evaluate(() => {
      const layer = document.querySelector('[data-ai-tutor]'), view = document.querySelector('.portal-view').getBoundingClientRect(), box = layer.getBoundingClientRect()
      return layer.closest('.portal-view') && !document.querySelector('.portal-shell').inert && box.left >= view.left && box.right <= view.right + 1 && box.bottom <= view.bottom + 1 &&
        !document.querySelector('[data-tutor-exit]') && layer.getAttribute('role') === 'region' && document.body.style.overflow === '' && getComputedStyle(document.querySelector('.portal-rail')).display !== 'none'
    }), 'desktop tutoring stays in the page beside the navigation rail')
  } else {
    check(await page.evaluate(() => {
      const layer = document.querySelector('[data-ai-tutor]').getBoundingClientRect()
      return layer.left === 0 && layer.top <= 0 && Math.abs(layer.width - innerWidth) < 1 && layer.bottom >= visualViewport.height - 1 && document.querySelector('.portal-shell').inert
    }), 'mobile tutoring covers the whole viewport and the portal shell is inert')
  }
}
async function verifyReturn(page, reopen) {
  const run = [...executions.values()].at(-1)
  const before = chats.length
  assert.equal(run.status, 'running')
  gates.shift()()
  await reopen()
  const summary = page.locator('.tutor-reasoning-excerpt')
  await summary.filter({ hasText: '先读题。再列式。' }).waitFor()
  gates.shift()()
  await summary.filter({ hasText: '先读题。再列式。检查单位。' }).waitFor()
  check(run.answer === '' && await page.locator('[data-tutor-stop]').isVisible(), 'thinking remains live before the first answer token')
  gates.shift()()
  await settle(page)
  await page.locator('.tutor-message--assistant').filter({ hasText: '答：x = 2。𠮷😀' }).waitFor()
  check(await page.locator('.tutor-message--user').innerText() === 'Leave while streaming' && chats.length === before,
    'returning restores the saved turn without submitting another chat')
  await reset(page)
}
async function reset(page) { await click(page, '[data-tutor-new]'); await page.waitForFunction(() => !document.querySelector('.tutor-message')) }
/** Copying, one-tap follow-ups, pasted and dropped photos, the length notice, following growth, recents and history search. */
async function verifyConversationTools() {
  const page = await open(1440, 700)
  await page.evaluate(() => { document.addEventListener('copy', () => { window.__copied = document.activeElement.value }, true) })
  const reply = '### 第一步\n\n' + '已知 $x+1=3$，移项。\n\n'.repeat(20) + '**答：$x=2$。**'
  nextReply = { text: reply }
  await send(page, '怎么移项？')
  await page.locator('.tutor-answer .katex').first().waitFor()
  await page.waitForFunction(() => { const el = document.querySelector('.tutor-thread'); return el.scrollHeight > el.clientHeight + 200 && el.scrollHeight - el.scrollTop - el.clientHeight < 2 })
  check(await page.locator('[data-tutor-jump]').count() === 0, 'late formula rendering does not leave the reader behind')
  await click(page, '[data-tutor-copy]')
  await page.getByRole('button', { name: '已复制' }).waitFor()
  check(await page.evaluate(() => window.__copied) === reply, 'copy takes the original answer text')
  const follow = page.getByRole('group', { name: '接着问' })
  await page.locator('#ai-tutor-input').fill('自己的问题')
  check(await follow.getByRole('button').first().isDisabled(), 'a follow-up never replaces a typed draft')
  await page.locator('#ai-tutor-input').fill('')
  const label = await follow.getByRole('button').first().innerText(), before = chats.length
  await follow.getByRole('button').first().click(); await settle(page)
  check(chats.length === before + 1 && chats.at(-1).messages[0].content === label && !!chats.at(-1).conversationId, 'a follow-up sends exactly its visible words in the same conversation')
  check(await follow.count() === 1 && await page.locator('[data-tutor-copy]').count() === 2, 'only the newest answer offers follow-ups')
  await page.locator('[data-tutor-file]').setInputFiles({ name: 'staged.png', mimeType: 'image/png', buffer: png })
  await page.locator('.tutor-preview').waitFor()
  check(await follow.getByRole('button').first().isDisabled(), 'a staged photo holds the follow-ups back')
  await click(page, '[data-tutor-remove]')
  check(await follow.getByRole('button').first().isEnabled(), 'removing the photo offers the follow-ups again')
  await reset(page)
  await page.locator('#ai-tutor-input').fill('还没发送的问题')
  await page.locator('[data-tutor-file]').setInputFiles({ name: 'notes.pdf', mimeType: 'application/pdf', buffer: png })
  await page.locator('.tutor-error').waitFor()
  await click(page, '[data-tutor-new]')
  check(await page.locator('.tutor-error').count() === 0 && await page.locator('#ai-tutor-input').inputValue() === '还没发送的问题', 'dismissing an error before the first question keeps the draft')
  await page.locator('.tutor-history-item').first().click(); await page.locator('.tutor-message').first().waitFor()
  check(await page.locator('#ai-tutor-input').inputValue() === '还没发送的问题', 'opening a saved conversation keeps the draft')
  await reset(page)
  await page.locator('.tutor-history-fold').focus(); await page.keyboard.press('Enter')
  await page.waitForFunction(() => document.activeElement?.matches('.tutor-bar .tutor-history-toggle'))
  await page.keyboard.press('Enter')
  await page.waitForFunction(() => document.activeElement?.matches('.tutor-history-fold'))
  check(true, 'folding and reopening the history from the keyboard keeps the focus on its toggle')
  // The list read that starts with the new conversation is still running when its reply finishes.
  await page.locator('#tutor-history-list[aria-busy="false"]').waitFor()
  const listReads = () => requests.filter(item => item.method === 'GET' && item.path === '/api/ai-tutor/tutoring/conversations').length
  const readsReach = async count => { for (let i = 0; i < 100 && listReads() < count; i++) await page.waitForTimeout(50); return listReads() === count }
  let releaseList; historyGate = new Promise(resolve => { releaseList = resolve })
  const readsBefore = listReads()
  nextReply = { gate: true }
  await page.locator('#ai-tutor-input').fill('历史还在读取'); await click(page, '[data-tutor-send]')
  check(await readsReach(readsBefore + 1), 'a new conversation reads the list while its reply is still arriving')
  gates.shift()(); await settle(page)
  check(listReads() === readsBefore + 1, 'only one list request runs at a time')
  releaseList()
  await page.waitForFunction(count => document.querySelectorAll('.tutor-history-item').length === count, conversations.size)
  check(await readsReach(readsBefore + 2), 'a reply that finishes meanwhile reads the list once more')
  await reset(page)
  await page.locator('#ai-tutor-input').evaluate((el, bytes) => {
    const file = new File([Uint8Array.from(atob(bytes), c => c.charCodeAt(0))], 'paste.png', { type: 'image/png' })
    const paste = text => { const data = new DataTransfer(); data.items.add(file); if (text) data.setData('text/plain', text); return el.dispatchEvent(new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true })) }
    window.__pasted = [paste('文档里的文字'), paste('')]
  }, png.toString('base64'))
  await page.locator('.tutor-preview').waitFor()
  check(await page.evaluate(() => window.__pasted.join()) === 'true,false', 'a screenshot becomes a photo while copied document text still pastes as text')
  const drag = (type, files) => page.locator('.tutor-main').evaluate((el, { type, files, bytes }) => {
    const data = new DataTransfer()
    if (files) data.items.add(new File([Uint8Array.from(atob(bytes), c => c.charCodeAt(0))], 'drop.png', { type: 'image/png' })); else data.setData('text/plain', 'x')
    return el.dispatchEvent(new DragEvent(type, { dataTransfer: data, bubbles: true, cancelable: true }))
  }, { type, files, bytes: png.toString('base64') })
  check(await drag('dragenter', false) && await page.locator('.tutor-drop').count() === 0, 'dragged text keeps the browser default')
  await drag('dragenter', true); await page.locator('.tutor-drop').waitFor()
  await drag('drop', true); await page.locator('.tutor-preview').nth(1).waitFor()
  check(await page.locator('.tutor-drop').count() === 0, 'a photo dropped anywhere on the page is staged')
  await page.locator('#ai-tutor-input').fill('字'.repeat(2003))
  check(await page.locator('.tutor-count').innerText() === '超出 3 字', 'the field says when a question is too long')
  await reset(page)
  await page.locator('#ai-tutor-input').fill('')
  const titles = Array.from({ length: 8 }, (_, i) => i ? `练习 ${i}` : '浮力实验')
  for (const title of titles) { const id = randomUUID(); conversations.set(id, { id, studentId: students[0].id, title, messages: [] }) }
  await page.reload(); await page.getByRole('button', { name: '答疑', exact: true }).click()
  await page.getByRole('searchbox', { name: '按标题搜索对话' }).fill('浮力')
  check(await page.locator('.tutor-history-item').count() === 1, 'the history filters by title')
  await page.keyboard.press('Escape')
  check(await page.locator('.tutor-history-item').count() > 1, 'Escape clears the search before anything folds')
  check(await page.locator('.tutor-recents').count() === 0, 'recent conversations are not repeated beside the docked list')
  await page.getByRole('button', { name: '收起对话历史' }).click()
  check(await page.locator('.tutor-recent').count() === 3, 'the folded page offers the latest conversations')
  await page.reload(); await page.getByRole('button', { name: '答疑', exact: true }).click(); await page.locator('.tutor-recent').first().waitFor()
  check(await page.locator('#tutor-history-list').count() === 0, 'folding the history is remembered in this browser')
  await page.close(); conversations.clear()
  // Phones: the list covers the conversation, so it must leave even when the opened reply is unfinished.
  const id = randomUUID(), executionId = randomUUID()
  const execution = { id: executionId, conversationId: id, inputs: [{ role: 'user', content: '没答完的题' }], answer: '部分', status: 'interrupted' }
  conversations.set(id, { id, studentId: students[0].id, title: '没答完的题', messages: [], execution }); executions.set(executionId, execution)
  for (let i = 0; i < 2; i++) { const other = randomUUID(); conversations.set(other, { id: other, studentId: students[0].id, title: `旧题 ${i}`, messages: [] }) }
  const phone = await open(360, 560)
  await phone.locator('.tutor-recent').nth(2).waitFor()
  await phone.evaluate(() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done))))
  check(await phone.locator('.tutor-thread').evaluate(el => el.scrollTop) === 0, 'recent conversations never scroll the welcome out of view')
  await openHistory(phone)
  await phone.locator('.tutor-history-item').filter({ hasText: '没答完的题' }).click()
  await phone.locator('[data-tutor-retry]').waitFor()
  check(await phone.locator('#tutor-history-list').count() === 0, 'opening an unfinished conversation uncovers it on a phone')
  await phone.close(); conversations.clear(); executions.clear()
}
const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aH4cAAAAASUVORK5CYII=', 'base64')
async function screenshot(page, name) {
  if (!process.env.PROTOTYPE_SCREENSHOT_DIR) return
  await fs.mkdir(process.env.PROTOTYPE_SCREENSHOT_DIR, { recursive: true })
  await page.screenshot({ path: path.join(process.env.PROTOTYPE_SCREENSHOT_DIR, name + '.png'), animations: 'disabled' })
}
(async () => {
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve)); base = `http://127.0.0.1:${server.address().port}`
  browser = await chromium.launch({ headless: true })
  for (const width of [390, 1440]) {
    const page = await open(width, 900)
    await send(page, '第一道练习')
    const target = conversations.get([...executions.values()].at(-1).conversationId)
    target.title = target.messages[0].content + ' ' + width
    await reset(page)
    await page.locator('#ai-tutor-input').fill('未提交的草稿')
    // The fixture renamed the conversation after the docked list was read; opening the list reads it again.
    if (width === 1440) await page.locator('.tutor-history-toggle').click()
    await openHistory(page)
    const item = page.locator('.tutor-history-item').filter({ hasText: target.title })
    await item.hover()
    assert.equal(await page.getByRole('button', { name: /删除|清除|清空/ }).count(), 0)
    if (width === 1440) {
      await click(page, '[data-tutor-new]')
      check(await page.locator('#ai-tutor-input').inputValue() === '未提交的草稿', 'the docked new chat button keeps an unsent draft')
    }
    await item.click()
    await page.locator('.tutor-message').filter({ hasText: target.messages[0].content }).waitFor()
    check(target.messages.length === 2 && await page.locator('#ai-tutor-input').inputValue() === '未提交的草稿', 'saved conversations reopen after starting a new chat and keep the draft')
    await page.close()
    conversations.clear(); executions.clear()
  }
  await verifyConversationTools()
  for (const [width, height] of [[320, 568], [360, 800], [390, 844], [768, 1024], [1024, 900], [1440, 900]]) {
    const page = await open(width, height)
    await noOverflow(page)
    await composerFits(page)
    await layout(page)
    check(await page.locator('.tutor-material, .tutor-capture, .tutor-classroom-heading, .tutor-message-avatar').count() === 0, 'single conversation omits the old card/banner/avatar hierarchy')
    check(await page.locator('.tutor-intro').isVisible() && await page.locator('[data-tutor-example],.tutor-note,.tutor-example-row').count() === 0, 'empty state is one short question without example or disclaimer filler')
    check(await page.getByRole(width >= 1024 ? 'region' : 'dialog', { name: '答疑', exact: true }).isVisible() &&
      !await page.locator('.tutor-bar').getByRole('heading').count(), 'the conversation has an accessible name without a duplicate visible title')
    check(await page.getByRole('button', { name: '辅导记忆' }).count() === 0, 'the tutor header omits the memory action')
    check(await page.locator('.tutor-bar').getByRole('button', { name: /学生/ }).count() === 0, 'the tutor header omits the student switch')
    check(await page.locator('[data-tutor-solution]').count() === 0, 'no detailed-answer unlock exists')
    check(await page.locator('[data-tutor-image]').count() === 1 && await page.locator('[data-tutor-file]').count() === 1, 'one image entry replaces separate photo and album buttons')
    check(await page.locator('[data-tutor-file]').getAttribute('capture') === null, 'the system picker offers both camera and album')
    check(await page.locator('[data-tutor-file]').getAttribute('accept') === 'image/jpeg,image/png,image/webp', 'only compatible file formats are advertised')
    await screenshot(page, `student-tutor-${width}-entry`)
    if (width === 390) await page.clock.install()
    nextReply = { gate: true, hold: true, splitUtf8: true }
    await page.locator('#ai-tutor-input').fill('Solve x + 1 = 3 with detailed steps.')
    await click(page, '[data-tutor-send]')
    await page.locator('[data-tutor-typing]').waitFor()
    check(await page.locator('#ai-tutor-input').getAttribute('placeholder') === '还想问点什么？', 'the active conversation invites another question')
    const historyButton = await page.locator('.tutor-history-toggle').boundingBox()
    const newChat = await page.locator('[data-tutor-new]').boundingBox()
    if (width < 1024) {
      const exitButton = await page.locator('[data-tutor-exit]').boundingBox()
      check(exitButton.y === newChat.y && exitButton.y === historyButton.y && exitButton.x < historyButton.x && historyButton.x + historyButton.width <= newChat.x,
        'exit, history and new conversation share one mobile row')
    } else if (width >= 1280) {
      check(await page.locator('.tutor-history.is-docked').isVisible() && newChat.y > historyButton.y, 'wide desktop docks the history with its new conversation button')
    } else {
      check(Math.abs(historyButton.y + historyButton.height / 2 - newChat.y - newChat.height / 2) < 2, 'desktop history and new conversation share one toolbar')
    }
    if (width === 1440) {
      await page.locator('.tutor-history-toggle').click()
      check((await page.locator('.tutor-field').boundingBox()).width >= 1000, 'folding the history gives the conversation the wider reading column')
      await page.locator('.tutor-history-toggle').click()
    }
    check(await page.locator('.tutor-message--assistant [data-tutor-typing]').isVisible(), 'typing indicator appears inside the reply before the first bytes')
    check(await page.locator('[data-tutor-typing]').innerText().then(text => text.includes('正在等待解答') && text.includes('已等待')), 'waiting status and elapsed time are visible without reasoning output')
    check(await page.locator('[data-tutor-reasoning]').count() === 0, 'no summary is invented while waiting')
    if (width === 390) {
      await page.clock.fastForward(16000)
      check(await page.locator('[data-tutor-elapsed]').innerText().then(text => /已等待 1[6-9] 秒/.test(text)), 'elapsed time advances while the provider has sent no headers')
      check(!(await page.locator('.tutor-thread').innerText()).includes('停止生成'), 'a long wait does not repeat the stop control in the conversation')
      check(await page.locator('[data-tutor-stop]').isVisible(), 'stop remains available throughout a long wait')
    }
    await screenshot(page, `student-tutor-${width}-waiting`)
    gates.shift()()
    await page.waitForFunction(() => document.querySelector('.tutor-message--assistant')?.textContent.includes('理解条件'))
    check(await page.locator('[data-tutor-stop]').count() === 1, 'first text visible before continuation and EOF')
    check(await page.locator('[data-tutor-send]').count() === 0, 'stop replaces send, serializing pending sends')
    check(await page.locator('.tutor-intro,[data-tutor-typing]').count() === 0, 'conversation replaces the welcome and the typing indicator')
    await page.locator('.tutor-answer.is-streaming').waitFor()
    check(await page.locator('.tutor-answer.is-streaming').evaluate(el => {
      // Before the first frame renders, the empty answer itself carries the caret.
      const last = el.lastElementChild?.lastElementChild, target = !last ? el : last.matches('ol, ul') ? last.lastElementChild : last
      return getComputedStyle(target, '::after').content !== 'none'
    }), 'the streamed reply shows a writing caret')
    check(chats.at(-1).messages[0].content === 'Solve x + 1 = 3 with detailed steps.', 'actual first question sent')
    await screenshot(page, `student-tutor-${width}-streaming`)
    gates.shift()(); await settle(page)
    check((await page.locator('.tutor-message--assistant').innerText()).includes('答：x = 2。𠮷😀'), 'detailed first answer and split UTF-8 stay readable')
    await screenshot(page, `student-tutor-${width}-detailed-first`); await send(page, 'What is 7 × 8?')
    check(chats.at(-1).messages.length === 1 && chats.at(-1).messages[0].content === 'What is 7 × 8?' && conversations.get(chats.at(-1).conversationId).messages.length === 4, 'different real question and ordered completed history')
    await reset(page)
    const event = (type, text) => ({ type, text })
    const stablePrefix = '### 第 1 题\n\n第一题答案为 $x=2$。\n\n```text\n' + 'wide_equation_'.repeat(70) + '\n```\n\n'
      + '已完成的解释段落。\n\n'.repeat(16) + '### 第 2 题\n\n继续'
    const stableTail = '解答第二题，结果为 $y=3$。\n\n检查完毕。'
    const longExcerpt = '先整理题目给出的数量关系，再把每一步用到的条件写清楚。'.repeat(6) + '列出两个方程。'
    const nextExcerpt = '接下来用代入法消去未知数，再检查结果是否满足原题。'
    nextReply = { chunks: [event('reasoning', longExcerpt), event('reasoning', nextExcerpt), event('reasoning', '再确认单位。'), event('text', stablePrefix), event('text', stableTail)] }
    await page.locator('#ai-tutor-input').fill('这两道方程题该怎么解？'); await click(page, '[data-tutor-send]')
    await page.locator('[data-tutor-reasoning]').waitFor()
    check(await page.locator('.tutor-reasoning-excerpt').innerText() === longExcerpt, 'a real summary fragment previews inside the disclosure')
    check(await page.locator('[data-tutor-reasoning] [data-tutor-elapsed]').isVisible() && !await page.locator('[data-tutor-typing]').count(), 'summary and elapsed time share one row')
    check(!(await page.locator('[data-tutor-reasoning]').evaluate(el => el.open)), 'summary is compact by default')
    const excerpt = page.locator('.tutor-reasoning-excerpt')
    function excerptBounds(el) {
      const row = el.getBoundingClientRect(), text = el.firstElementChild.getBoundingClientRect()
      return { start: text.left - row.left, end: text.right - row.right, height: row.height, lines: text.height / row.height }
    }
    // Measure both chunks after the message entrance animation and font swap.
    await excerpt.evaluate(async el => {
      await document.fonts.ready
      await Promise.all(el.closest('.tutor-message').getAnimations().map(animation => animation.finished))
    })
    const before = await excerpt.evaluate(excerptBounds)
    if (width === 390) await screenshot(page, 'folded-reasoning-before')
    gates.shift()()
    await page.waitForFunction(tail => document.querySelector('.tutor-reasoning-excerpt')?.textContent.endsWith(tail), nextExcerpt)
    const after = await excerpt.evaluate(excerptBounds)
    check(after.start < before.start && Math.abs(after.end) < 1 && after.height === before.height && after.lines === 1,
      'appended text beyond 120 characters moves the folded single line left and keeps its end visible')
    if (width === 390) await screenshot(page, 'folded-reasoning-after')
    await click(page, '[data-tutor-reasoning] summary'); gates.shift()()
    await page.waitForFunction(() => document.querySelector('[data-tutor-reasoning] p')?.textContent.includes('再确认单位'))
    check(await page.locator('[data-tutor-reasoning]').evaluate(el => el.open), 'incoming summary fragments preserve the reader expansion choice')
    check(!await page.locator('.tutor-reasoning-excerpt').isVisible(), 'opening the full text hides the duplicate excerpt')
    await screenshot(page, `student-tutor-${width}-summary`)
    gates.shift()()
    await page.locator('.tutor-answer h3').nth(1).waitFor()
    await page.evaluate(() => {
      const heading = document.querySelector('.tutor-answer h3'), formula = document.querySelector('.tutor-answer .katex'), code = document.querySelector('.tutor-answer pre')
      const selection = getSelection(), range = document.createRange()
      range.selectNodeContents(heading); selection.removeAllRanges(); selection.addRange(range)
      code.scrollLeft = 40
      window.__tutorStable = { heading, formula, code, scrollLeft: code.scrollLeft, selection: selection.toString() }
      const thread = document.querySelector('.tutor-thread'); thread.scrollTop = 0; thread.dispatchEvent(new Event('scroll'))
    })
    gates.shift()(); await settle(page)
    check(await page.evaluate(() => {
      const saved = window.__tutorStable
      return saved.heading === document.querySelector('.tutor-answer h3') && saved.formula === document.querySelector('.tutor-answer .katex')
        && saved.code === document.querySelector('.tutor-answer pre') && saved.code.scrollLeft === saved.scrollLeft
        && getSelection().toString() === saved.selection
    }), 'completed headings, formulas, selection and horizontal scroll survive later streamed content and EOF')
    check(await page.locator('.tutor-thread').evaluate(el => el.scrollTop === 0), 'stream completion does not pull a reader away from earlier paragraphs')
    check(await page.locator('[data-tutor-reasoning] summary').innerText() === '思路摘要', 'summary remains available after the answer')
    check(await page.locator('[data-tutor-typing]').count() === 0, 'elapsed status ends when answer text arrives')
    await send(page, 'Continue')
    check(conversations.get(chats.at(-1).conversationId).messages[1].content === stablePrefix + stableTail && !JSON.stringify(chats.at(-1)).includes('再确认单位'), 'render caching preserves original history and excludes summaries')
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
    await page.locator('[data-tutor-file]').setInputFiles({ name: 'invalid.svg', mimeType: 'image/svg+xml', buffer: Buffer.from('<svg/>') })
    check((await page.getByRole('alert').innerText()).includes('JPEG'), 'unsupported image is rejected')
    await page.locator('[data-tutor-file]').setInputFiles({ name: 'question.png', mimeType: 'image/png', buffer: png })
    await page.locator('.tutor-preview img').waitFor()
    check(await page.locator('.tutor-preview img').evaluate(el => el.naturalWidth === 1), 'real PNG preview decodes')
    const beforeRemove = chats.length
    await click(page, '[data-tutor-remove]')
    check(await page.locator('.tutor-preview').count() === 0 && chats.length === beforeRemove, 'staged image can be removed without sending')
    await page.locator('[data-tutor-file]').setInputFiles({ name: 'question.png', mimeType: 'image/png', buffer: png })
    await page.locator('.tutor-preview img').waitFor()
    nextReply = { text: '1. 完整步骤\n' + '解'.repeat(2001) + '\n答：56 cm。' }
    await click(page, '[data-tutor-send]'); await settle(page)
    check(chats.at(-1).messages[0].image === 'data:image/png;base64,' + png.toString('base64'), 'actual selected photo bytes reach chat')
    await click(page, '[data-tutor-zoom]'); await page.locator('.image-preview-overlay').waitFor()
    check(await page.locator('.is-current .preview-image-highres').getAttribute('src') === chats.at(-1).messages[0].image, 'a sent photo opens enlarged')
    await page.keyboard.press('Escape'); await page.locator('.image-preview-overlay').waitFor({ state: 'detached' })
    check(await page.locator('[data-tutor-leave]').count() === 0 && await page.locator('.tutor-message').count() === 2, 'Escape closes the enlarged photo and keeps the conversation')
    await send(page, 'Explain the units')
    check(chats.at(-1).messages.length === 1 && !chats.at(-1).messages[0].image && conversations.get(chats.at(-1).conversationId).messages[0].image.endsWith(png.toString('base64')) && Array.from(conversations.get(chats.at(-1).conversationId).messages[1].content).length > 2000, 'photo and long assistant history retained')
    if (width === 390) {
      await reset(page)
      // A PNG above the 10 MiB single-file threshold: smooth worksheet-like
      // content plus one incompressible noise band, so the re-encoded JPEG shrinks well below it.
      const oversized = await page.evaluate(() => {
        const canvas = document.createElement('canvas')
        canvas.width = 4000; canvas.height = 3000
        const context = canvas.getContext('2d')
        const background = context.createLinearGradient(0, 0, canvas.width, canvas.height)
        background.addColorStop(0, '#f5f0e6'); background.addColorStop(1, '#dcd5c6')
        context.fillStyle = background; context.fillRect(0, 0, canvas.width, canvas.height)
        context.fillStyle = '#2c2620'; context.font = '600 120px sans-serif'
        for (let row = 0; row < 14; row++) context.fillText(`第 ${row + 1} 题 计算与证明 ${(row * 7) % 90 + 1}`, 160, 300 + row * 200)
        const noise = context.getImageData(0, 1200, 3500, 1600)
        for (let i = 0; i < noise.data.length; i += 4) {
          noise.data[i] = Math.random() * 256 | 0; noise.data[i + 1] = Math.random() * 256 | 0; noise.data[i + 2] = Math.random() * 256 | 0; noise.data[i + 3] = 255
        }
        context.putImageData(noise, 0, 1200)
        return new Promise(resolve => canvas.toBlob(blob => {
          const reader = new FileReader(); reader.onload = () => resolve(reader.result); reader.readAsDataURL(blob)
        }, 'image/png'))
      })
      check(Buffer.from(oversized.split(',')[1], 'base64').length > 10 * 1024 * 1024, 'synthetic photo starts beyond the encoded budget')
      await page.locator('[data-tutor-file]').setInputFiles({ name: 'oversized.png', mimeType: 'image/png', buffer: Buffer.from(oversized.split(',')[1], 'base64') })
      await page.locator('.tutor-preview img').waitFor()
      check(await page.locator('.tutor-preview span').innerText() === 'oversized.png', 'the compressed photo keeps its original name')
      await click(page, '[data-tutor-send]'); await settle(page)
      const sent = chats.at(-1).messages.at(-1).image
      check(sent.startsWith('data:image/jpeg;base64,') && Buffer.from(sent.split(',')[1], 'base64').length <= 10 * 1024 * 1024 && sent.length < oversized.length, 'an over-budget photo is automatically compressed into an in-budget JPEG before sending')
      check(await page.evaluate(async url => {
        const decoded = await createImageBitmap(await (await fetch(url)).blob())
        const longest = Math.max(decoded.width, decoded.height); decoded.close()
        return longest > 0 && longest <= 2560
      }, sent), 'the compressed image is decodable with its longest edge within 2560 px')
    }
    await noOverflow(page)
    await composerFits(page)
    await screenshot(page, `student-tutor-${width}-conversation`)
    await page.locator('.tutor-thread').evaluate(el => el.scrollTop = 0); await screenshot(page, `student-tutor-${width}-photo-history`); await page.locator('.tutor-thread').evaluate(el => el.scrollTop = el.scrollHeight)
    check(await page.locator('.tutor-bar').evaluate(el => el.getBoundingClientRect().top >= 0), 'automatic scrolling keeps the exit bar in place')
    await layout(page)
    await reset(page)
    const prefix = '## 解题步骤\n\n**先计算**：$\\frac{1}{'
    const formatted = prefix + String.raw`2}$，然后求 $x^2$ 与 \(\sqrt{x}\)。

1. 代入已知条件。
2. 检查计算结果。

$$\frac{x+1}{2}=3$$

\[
` + Array.from({ length: 50 }, (_, i) => `x_{${i + 1}}`).join(' + ') + String.raw`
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
    nextReply = { text: formatted, split: prefix.length, gate: true }
    await page.locator('#ai-tutor-input').fill('**原题**：请解释分数和平方根。')
    await click(page, '[data-tutor-send]')
    await page.locator('.tutor-answer h2').waitFor()
    check(await page.locator('.tutor-answer strong').innerText() === '先计算', 'formatting is visible before the stream finishes')
    check(!(await page.locator('.tutor-answer').innerText()).includes('\\frac'), 'an unfinished formula is held back instead of flashing raw LaTeX')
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
    check(conversations.get(chats.at(-1).conversationId).messages[1].content === formatted, 'follow-up history retains original Markdown and LaTeX rather than HTML')
    await reset(page); nextReply = { gate: true }; await page.locator('#ai-tutor-input').fill('Stop this answer'); await click(page, '[data-tutor-send]')
    await page.waitForFunction(() => document.querySelector('.tutor-message--assistant')?.textContent.length > 0)
    await click(page, '[data-tutor-stop]'); await settle(page)
    check((await page.locator('.tutor-message--assistant small').innerText()).includes('未完成'), 'stop retains incomplete display')
    const stoppedRun = [...executions.values()].at(-1)
    const beforeRetry = chats.length
    assert.equal(stoppedRun.status, 'cancelled')
    gates.shift()(); await click(page, '[data-tutor-retry]'); await settle(page)
    const retriedRun = [...executions.values()].at(-1)
    check(resumed.at(-1) === stoppedRun.id && stoppedRun.status === 'cancelled' && chats.length === beforeRetry,
      'explicit retry names the stopped execution and leaves its record alone')
    check(retriedRun.id !== stoppedRun.id && retriedRun.status === 'completed', 'the retried question completes under a new execution ID')
    if (width === 390) {
      for (const status of [400, 413, 502, 503, 504]) {
        await reset(page); nextReply = { status }; expectedHttpErrors.push(status); await send(page, 'error scenario')
        check(await page.locator('[data-tutor-retry]').count() === 1 && !(await page.getByRole('alert').innerText()).includes('PRIVATE'), `safe ${status} and explicit retry`)
      }
      await reset(page); nextReply = { text: 'Partial detail', interrupt: true }; await send(page, 'interrupted answer')
      await page.getByRole('alert').filter({ hasText: '上次回答未完成' }).waitFor()
      check((await page.locator('.tutor-message--assistant').innerText()).includes('Partial detail'), 'interrupted answer retains its partial text')
      const interruptedRun = [...executions.values()].at(-1)
      const beforeResume = chats.length
      await click(page, '[data-tutor-retry]'); await settle(page)
      check(resumed.at(-1) === interruptedRun.id && chats.length === beforeResume &&
        conversations.get(interruptedRun.conversationId).messages.length === 2, 'resume completes the original question once')
    }
    await reset(page); nextReply = { gate: true }; await page.locator('#ai-tutor-input').fill('Old student'); await click(page, '[data-tutor-send]')
    await page.waitForFunction(() => document.querySelector('.tutor-message--assistant')?.textContent.length > 0)
    if (width < 1024) {
      await page.locator('[data-tutor-exit]').click()
      await page.locator('[data-tutor-leave]').click()
    }
    await page.locator('.student-switch').click()
    await page.locator('.student-card').filter({ hasText: '验收学生乙' }).click()
    await page.locator('.confirm-btn').click()
    if (width < 1024) await page.getByRole('button', { name: '答疑', exact: true }).click()
    await page.locator('.tutor-intro').waitFor()
    await page.waitForFunction(() => !document.querySelector('.tutor-message')); gates.shift()()
    check(await page.evaluate(() => window.__tutorUrls.created === window.__tutorUrls.revoked), 'student switch releases previews')
    await page.waitForFunction(() => document.activeElement?.closest('[data-ai-tutor]'))
    check(true, 'focus stays inside the tutor after switching student')
    nextReply = { chunks: [event('reasoning', '先读题。'), event('reasoning', '再列式。'), event('reasoning', '检查单位。'), event('text', '答：x = 2。𠮷😀')] }
    await page.locator('#ai-tutor-input').fill('Leave while streaming'); await click(page, '[data-tutor-send]')
    await page.locator('.tutor-reasoning-excerpt').filter({ hasText: '先读题。' }).waitFor()
    await page.locator('.tutor-thread').evaluate(el => { el.style.paddingBottom = '2000px'; for (const top of [900, 0]) { el.scrollTop = top; el.dispatchEvent(new Event('scroll')) } })
    await page.locator('[data-tutor-jump]').waitFor()
    await click(page, '[data-tutor-jump]')
    await page.waitForFunction(() => { const el = document.querySelector('.tutor-thread'); return el.scrollHeight - el.scrollTop - el.clientHeight < 80 })
    await page.locator('[data-tutor-jump]').waitFor({ state: 'detached', timeout: 3000 })
    check(true, 'jump-to-latest returns to the newest content and hides itself')
    await page.locator('.tutor-thread').evaluate(el => { el.style.paddingBottom = '' })
    if (width < 1024) {
      await click(page, '[data-tutor-exit]')
      check(await page.getByRole('alertdialog', { name: '离开答疑？' }).isVisible(), 'leaving an active conversation asks once')
      check(await page.evaluate(() => ['.tutor-bar', '.tutor-stage', '.tutor-composer'].every(selector => document.querySelector(selector).inert)), 'the confirmation keeps keyboard focus out of the conversation behind it')
      await click(page, '[data-tutor-stay]')
      check(await page.locator('.tutor-message').count() === 2 && await page.locator('[data-tutor-leave]').count() === 0, 'continuing keeps the conversation')
      await page.keyboard.press('Escape')
      check(await page.locator('[data-tutor-leave]').count() === 1, 'Escape asks to leave as well')
      await click(page, '[data-tutor-leave]'); await page.locator('[data-ai-tutor]').waitFor({ state: 'detached' })
      check(await page.evaluate(() => !document.querySelector('.portal-shell').inert && document.body.style.overflow === ''), 'leaving restores the portal shell and page scrolling')
      check(await page.getByRole('button', { name: '收录', exact: true }).first().isVisible(), 'leaving returns to the previous destination')
      await verifyReturn(page, () => page.getByRole('button', { name: '答疑', exact: true }).evaluate(el => el.click()))
      await page.keyboard.press('Escape'); await page.locator('[data-ai-tutor]').waitFor({ state: 'detached' })
      check(await page.locator('[data-tutor-leave]').count() === 0, 'an empty tutor closes without confirmation')
    } else {
      await page.keyboard.press('Escape')
      check(await page.locator('.tutor-message').count() === 2 && await page.locator('[data-tutor-leave]').count() === 0, 'desktop Escape keeps the in-page conversation')
      await page.locator('.rail-nav-item').filter({ hasText: '收录' }).click(); await page.locator('[data-ai-tutor]').waitFor({ state: 'detached' })
      check(await page.getByRole('button', { name: '收录', exact: true }).first().isVisible(), 'the navigation rail stays usable beside the desktop tutor')
      await verifyReturn(page, () => page.locator('.rail-nav-item').filter({ hasText: '答疑' }).click())
    }
    await page.getByRole('button', { name: '我的', exact: true }).evaluate(el => el.click()); await page.getByRole('button', { name: /退出登录/ }).evaluate(el => el.click())
    check(await page.getByRole('button', { name: '答疑', exact: true }).count() === 0, 'logout hides navigation')
    await page.close()
  }
  const keyboard = await open(390, 844, false, true)
  await keyboard.locator('#ai-tutor-input').focus()
  for (const withPhoto of [false, true]) {
    if (withPhoto) {
      await keyboard.locator('[data-tutor-file]').setInputFiles({ name: 'keyboard.png', mimeType: 'image/png', buffer: png })
      await keyboard.locator('.tutor-preview img').waitFor()
    }
    for (const height of [380, 320, 260]) {
      await keyboard.evaluate(height => {
        Object.assign(window.__tutorViewport, { height, offsetTop: height === 320 ? 24 : 0 })
        window.__tutorViewport.dispatchEvent(new Event('resize'))
        window.__tutorViewport.dispatchEvent(new Event('scroll'))
      }, height)
      await composerFits(keyboard)
      check(await keyboard.locator('[data-ai-tutor]').evaluate((el, height) => {
        const box = el.getBoundingClientRect()
        return Math.abs(box.top - visualViewport.offsetTop) < 1 && Math.abs(box.height - height) < 1
      }, height), 'the layer follows the visible viewport above the keyboard')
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
  check(await keyboard.locator('.tutor-intro').isVisible(), 'welcome recovers after keyboard dismissal')
  await click(keyboard, '[data-tutor-remove]')
  check(await keyboard.evaluate(() => window.__tutorUrls.created === window.__tutorUrls.revoked), 'keyboard photo cleanup releases its preview')
  await keyboard.close()
  const empty = await open(390, 844, true)
  check(await empty.getByRole('button', { name: '答疑', exact: true }).count() === 0, 'an unmapped student cannot enter the tutor')
  check(await empty.locator('#ai-tutor-input').count() === 0, 'missing student cannot compose'); await empty.close()
  check(chats.every(body => Object.keys(body).every(key => ['conversationId','messages','reasoning'].includes(key)) && body.reasoning === true
    && body.messages.every(m => m.role === 'user')), 'real chat payloads contain only messages and the existing reasoning opt-in')
  check(!requests.some(r => /ai-tutor.*(recognize|solve)/.test(r.path)), 'no recognition or solve preflight')
  check(disconnected >= 4, 'closing a viewer disconnects its HTTP stream')
  check(errors.length === expectedHttpErrors.length && errors.every((text, i) => text === `Failed to load resource: the server responded with a status of ${expectedHttpErrors[i]} (${{400:'Bad Request',413:'Payload Too Large',502:'Bad Gateway',503:'Service Unavailable',504:'Gateway Timeout'}[expectedHttpErrors[i]]})`), errors.join('\n')); check(external.length === 0, 'only loopback/data/blob requests')
  console.log(`Student AI tutor: 6 viewport flows and 6 keyboard-only states, ${checks} assertions, ${chats.length} controlled chat requests, ${disconnected} stream disconnects, no unexpected browser errors or external requests.`)
})().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => { for (const gate of gates) gate(); if (browser) await browser.close(); server.close() })
