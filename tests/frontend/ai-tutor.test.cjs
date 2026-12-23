const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const portal = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const ts = portal('typescript'), vue = portal('vue'), compiler = portal('@vue/compiler-sfc')
const tick = async () => { for (let i = 0; i < 8; i++) await Promise.resolve() }
const deferred = () => { let resolve, reject; const promise = new Promise((a, b) => { resolve = a; reject = b }); return { promise, resolve, reject } }
const png = 'data:image/png;base64,iVBORw0KGgo='
const image = { name: 'question.png', type: 'image/png', size: 8 }
const compressed = 'data:image/jpeg;base64,' + 'Q'.repeat(64)
const cannotCompress = '当前浏览器无法压缩这张图片，请选择较小的图片。'
// Controlled createImageBitmap/canvas substitutes: one deferred decode, recorded draw/encode calls.
function compressionStubs(bitmap = { width: 4096, height: 3072 }, encoded = { name: 'compressed.jpg', size: 1024 }) {
  const evidence = { decodes: [], draws: [], encodes: [], closed: 0 }
  const pendingDecodes = []
  class Context { fillRect() {} drawImage(...args) { evidence.draws.push(args) } }
  class Canvas {
    getContext(type) { return type === '2d' ? new Context() : null }
    toBlob(callback, type, quality) { evidence.encodes.push({ type, quality }); callback(encoded) }
  }
  const document = { createElement: () => new Canvas() }
  const createImageBitmap = (file, options) => { evidence.decodes.push({ file, options }); const value = deferred(); pendingDecodes.push(value); return value.promise }
  return { globals: { document, createImageBitmap }, evidence, pendingDecodes,
    resolveDecode: (override = bitmap) => pendingDecodes.shift().resolve({ ...override, close() { evidence.closed++ } }) }
}
function harness(key = 'account-a:student-a', globals = {}, selectedStudent) {
  const owner = vue.ref(key), created = [], revoked = [], effects = [], requests = [], files = [], responses = []
  const timers = new Map(); let now = 0, timerId = 0
  class FileReader {
    readyState = 0; result = null
    readAsDataURL(file) { this.readyState = 1; this.input = file; files.push(this) }
    finish(value = png) { this.result = value; this.readyState = 2; this.onload?.() }
    abort() { this.readyState = 2; this.aborted = true; this.onabort?.() }
  }
  const context = vm.createContext({ exports: {}, AbortController, AbortSignal, TextDecoder, TextEncoder, TypeError, Error, FileReader,
    performance: { now: () => now },
    setTimeout, clearTimeout, setInterval: callback => { timers.set(++timerId, callback); return timerId }, clearInterval: id => timers.delete(id),
    URL: { createObjectURL: file => { created.push(file.name); return `blob:fixture-${created.length}` }, revokeObjectURL: url => revoked.push(url) },
    localStorage: { setItem: (...args) => effects.push(['storage', ...args]) }, sessionStorage: { setItem: (...args) => effects.push(['storage', ...args]) },
    console: { log: (...args) => effects.push(['log', ...args]), error: (...args) => effects.push(['log', ...args]) },
    ...globals })
  const source = fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/composables/useAiTutor.ts'), 'utf8')
  const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  const sse = {}, sseSource = fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/utils/tutorSse.ts'), 'utf8')
  const sseCode = ts.transpileModule(sseSource, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext(`(function(exports){${sseCode}\n})`, context)(sse)
  const photo = {}
  const photoSource = fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/utils/chatWorksheetPhoto.ts'), 'utf8')
  const photoCode = ts.transpileModule(photoSource, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext('(function(exports){' + photoCode + '\n})', context)(photo)
  const meta = {}, metaSource = fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/utils/tutorQuestionMeta.ts'), 'utf8')
  const metaCode = ts.transpileModule(metaSource, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext(`(function(exports){${metaCode}\n})`, context)(meta)
  vm.runInContext(`(function(require,exports){${code}\n})`, context)(id => id === '../utils/chatWorksheetPhoto' ? photo : id === 'vue' ? vue : id === '../utils/tutorQuestionMeta' ? meta : sse, context.exports)
  const apiFetch = (url, init) => { requests.push({ url, init, body: init.body ? JSON.parse(init.body) : undefined }); const value = deferred(); responses.push(value); return value.promise }
  const student = selectedStudent === undefined ? undefined : vue.ref(selectedStudent)
  const scope = vue.effectScope(), state = scope.run(() => context.exports.useAiTutor(owner, apiFetch, student))
  return { state, owner, student, created, revoked, effects, files, requests, responses, timers,
    advance: milliseconds => { now += milliseconds; for (const callback of timers.values()) callback() },
    stop: () => { scope.stop(); assert.equal(timers.size, 0, 'disposing the conversation releases its waiting clock') },
    serialize: context.exports.serializeTutorRequest, suffix: context.exports.interruptedEnding }
}

const savedConversation = '22222222-2222-2222-2222-222222222222', savedExecution = '33333333-3333-3333-3333-333333333333'
const sseEvent = (event, data) => `event: ${event}\ndata: ${JSON.stringify(data)}\n\n`
const doneEvent = () => sseEvent('done', { conversationId: savedConversation, executionId: savedExecution })
test('multiple selected images append in order, remove individually and reach one saved turn', async () => {
  const h = harness('account-a:student-a', {}, 'student-a'), s = h.state
  const pending = s.selectImages([image, { ...image, name: 'second.png' }, { ...image, name: 'third.png' }])
  h.files[0].finish(png); await tick()
  h.files[1].finish('data:image/png;base64,BBBB'); await tick()
  h.files[2].finish('data:image/png;base64,CCCC'); await pending
  assert.equal(s.previews.value.length, 3)
  s.removeImage(s.previews.value[1].url)
  assert.equal(s.previews.value.length, 2)
  s.draft.value = 'Compare both images'
  const sending = s.send()
  assert.equal(h.requests.length, 1)
  assert.equal(h.requests[0].body.turnSize, 2)
  assert.deepEqual(h.requests[0].body.messages, [
    { role: 'user', content: '', image: png },
    { role: 'user', content: 'Compare both images', image: 'data:image/png;base64,CCCC' },
  ])
  assert.equal(s.previews.value.length, 0)
  const output = stream(h, 0, { 'Content-Type': 'text/event-stream', 'X-Conversation-Id': savedConversation, 'X-Execution-Id': savedExecution })
  output.write(sseEvent('text', { text: 'Both images answered' }) + doneEvent()); output.end(); await sending
  assert.equal(s.history.value.length, 3)
  assert.ok(s.messages.value.every(message => message.state === 'complete'))
  s.draft.value = 'Follow-up'; const next = s.send()
  assert.equal(h.requests[1].body.conversationId, savedConversation)
  assert.equal(h.requests[1].body.messages.length, 1)
  h.responses[1].resolve(new Response('', { status: 503 })); await next
  assert.equal(h.created.length, h.revoked.length)
  h.stop()
})

test('a failed or cancelled multi-image selection preserves existing attachments and releases staged URLs', async () => {
  const h = harness(), s = h.state
  let pending = s.selectImages([image]); h.files[0].finish(); await pending
  await s.selectImages(Array(9).fill(image))
  assert.match(s.error.value, /9/); assert.equal(h.files.length, 1)
  pending = s.selectImages([image, image]); h.files[1].finish(); await tick()
  h.files[2].onerror(); await pending
  assert.equal(s.previews.value.length, 1); assert.equal(h.revoked.length, 1)
  pending = s.selectImages([image, image]); h.files[3].finish(); await tick()
  h.owner.value = 'account-a:student-b'; await pending
  assert.equal(s.previews.value.length, 0); assert.equal(h.created.length, h.revoked.length)
  h.stop()
})

test('the full multi-image body is budgeted before staging, without dropping old attachments', async () => {
  const h = harness(), s = h.state
  const large = 'data:image/png;base64,' + 'A'.repeat(4300000)
  let pending = s.selectImages([image]); h.files[0].finish(large); await pending
  pending = s.selectImages([image]); h.files[1].finish(large); await pending
  assert.equal(s.error.value, ''); assert.equal(s.previews.value.length, 2)
  assert.equal(h.created.length, 2); assert.equal(h.requests.length, 0)
  h.stop(); assert.equal(h.revoked.length, 2)
})

test('interrupted multi-image executions restore and explicitly resume the complete input batch', async () => {
  const h = harness('account-a:student-a', {}, 'student-a'), s = h.state
  const inputs = [{ role: 'user', content: '', image: png }, { role: 'user', content: 'Both', image: 'data:image/png;base64,BBBB' }]
  const loading = s.loadConversation(savedConversation)
  h.responses[0].resolve(new Response(JSON.stringify({ id: savedConversation, messages: [], execution: {
    id: savedExecution, conversationId: savedConversation, status: 'interrupted', answer: 'Partial', inputs,
  } }), { headers: { 'Content-Type': 'application/json' } }))
  await loading
  assert.equal(s.messages.value.length, 3); assert.equal(s.canRetry.value, true)
  const retry = s.retry()
  assert.match(h.requests[1].url, /resume/); assert.deepEqual(h.requests[1].body, {})
  const output = stream(h, 1, { 'Content-Type': 'text/event-stream', 'X-Conversation-Id': savedConversation, 'X-Execution-Id': savedExecution })
  output.write(sseEvent('text', { text: 'Complete' }) + doneEvent()); output.end(); await retry
  assert.deepEqual(JSON.parse(JSON.stringify(s.history.value.slice(0, 2))), inputs)
  assert.deepEqual(Array.from(s.messages.value, m => [m.content, m.state]), [['', 'complete'], ['Both', 'complete'], ['Partial', 'incomplete'], ['Complete', 'complete']])
  h.stop()
})

test('single deletion while another chat streams preserves its viewer, draft and remaining history', async () => {
  const h = harness('a:s', {}, 's'), s = h.state
  const other = 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb'
  const sending = s.send('A'), stream = savedStream(h)
  stream.write(sseEvent('text', { text: '继续生成' })); await tick()
  const history = s.refreshHistory()
  h.responses[1].resolve(Response.json([savedConversation, other].map(id => ({ id, title: id, createdAt: '', updatedAt: '' }))))
  await history
  s.draft.value = '未发送的追问'
  const removing = s.deleteConversation(other)
  assert.equal(h.requests[2].init.method, 'DELETE')
  assert.equal(h.requests[2].url, '/api/ai-tutor/tutoring/conversations/' + other + '?studentId=s')
  h.responses[2].resolve(Response.json({ id: other }))
  assert.equal(await removing, true); assert.equal(s.busy.value, true)
  assert.deepEqual(Array.from(s.conversations.value, c => c.id), [savedConversation])
  assert.equal(s.draft.value, '未发送的追问'); assert.equal(h.requests[0].init.signal.aborted, false)
  stream.write(doneEvent()); stream.end(); await sending
  assert.equal(s.conversationId.value, savedConversation)
  assert.equal(s.history.value.at(-1).content, '继续生成')
  const current = s.deleteConversation(savedConversation)
  h.responses[3].resolve(Response.json({ id: savedConversation }))
  assert.equal(await current, true); assert.equal(s.conversationId.value, null)
  assert.equal(s.messages.value.length, 0); assert.equal(s.draft.value, '未发送的追问')
  h.stop()
})

test('a failed or stale delete cannot remove local history for a different conversation or student', async () => {
  const h = harness('a:s', {}, 's'), s = h.state
  s.conversations.value = [{ id: savedConversation }]
  for (const response of [Response.json({ id: savedExecution }), Response.json({}, { status: 409 })]) {
    const deleting = s.deleteConversation(savedConversation)
    h.responses.at(-1).resolve(response)
    assert.equal(await deleting, false); assert.equal(s.conversations.value.length, 1)
  }
  const pending = s.deleteConversation(savedConversation)
  h.owner.value = 'a:new'; h.student.value = 'new'
  s.conversations.value = [{ id: savedConversation }]
  h.responses.at(-1).resolve(Response.json({ id: savedConversation }))
  assert.equal(await pending, false); assert.equal(s.conversations.value.length, 1)
  h.stop()
})

test('clearing saved history uses the student boundary, prevents duplicate writes and keeps unsent input', async () => {
  const h = harness('account-a:student-a', {}, 'student-a'), s = h.state
  s.conversations.value = [{ id: savedConversation, title: 'old', createdAt: '', updatedAt: '' }]
  s.conversationId.value = savedConversation
  s.messages.value = [{ id: 1, role: 'user', content: 'old', state: 'complete' }]
  s.history.value = [{ role: 'user', content: 'old' }]
  s.draft.value = 'unsent'
  const preview = s.selectImages([image]); h.files[0].finish(); await preview
  const pending = s.clearHistory()
  assert.equal(s.clearingHistory.value, true); assert.equal(s.busy.value, true)
  assert.equal(await s.clearHistory(), false)
  assert.equal(h.requests.length, 1)
  assert.equal(h.requests[0].url, '/api/ai-tutor/tutoring/conversations?studentId=student-a')
  assert.equal(h.requests[0].init.method, 'DELETE')
  h.responses[0].resolve(new Response('{"deletedCount":1}', { headers: { 'Content-Type': 'application/json' } }))
  assert.equal(await pending, true)
  assert.equal(s.conversations.value.length, 0); assert.equal(s.messages.value.length, 0); assert.equal(s.history.value.length, 0)
  assert.equal(s.conversationId.value, null); assert.equal(s.execution.value, null)
  assert.equal(s.draft.value, 'unsent'); assert.equal(s.previews.value[0].image, png)
  assert.equal(s.clearingHistory.value, false); assert.equal(s.busy.value, false)
  assert.match(s.announcement.value, /已清除/); assert.equal(h.revoked.length, 0)
  h.stop(); assert.equal(h.revoked.length, 1)
})

test('clear failures keep local history and distinguish busy from an unknown write result', async () => {
  for (const status of [409, 502, 200, 'network']) {
    const h = harness('account-a:student-a', {}, 'student-a'), s = h.state
    s.conversations.value = [{ id: savedConversation }]; s.conversationId.value = savedConversation
    s.messages.value = [{ id: 1, role: 'user', content: 'old', state: 'complete' }]
    const pending = s.clearHistory()
    if (status === 'network') h.responses[0].reject(new TypeError('offline'))
    else h.responses[0].resolve(new Response('{"deletedCount":-1}', { status, headers: { 'Content-Type': 'application/json' } }))
    assert.equal(await pending, false)
    assert.equal(s.conversations.value.length, 1); assert.equal(s.messages.value.length, 1)
    assert.equal(s.conversationId.value, savedConversation)
    assert.match(s.error.value, status === 409 ? /先停止/ : /结果未确认/)
    assert.equal(s.clearingHistory.value, false); assert.equal(s.busy.value, false)
    h.stop()
  }
})

test('clear cannot erase a replacement student session or run during generation', async () => {
  const h = harness('account-a:student-a', {}, 'student-a'), s = h.state
  s.execution.value = { id: savedExecution, conversationId: savedConversation, status: 'running', answer: '' }
  assert.equal(await s.clearHistory(), false); assert.equal(h.requests.length, 0)
  s.execution.value = null
  const pending = s.clearHistory()
  h.owner.value = 'account-b:student-b'; h.student.value = 'student-b'
  assert.equal(h.requests[0].init.signal.aborted, true)
  s.conversations.value = [{ id: 'new-student-conversation' }]; s.draft.value = 'new student draft'
  h.responses[0].resolve(new Response('{"deletedCount":1}', { headers: { 'Content-Type': 'application/json' } }))
  assert.equal(await pending, false)
  assert.equal(s.conversations.value.length, 1); assert.equal(s.draft.value, 'new student draft')
  assert.equal(s.announcement.value, ''); h.stop()
})

test('memory update failure does not discard a completed answer and clears on session change', async () => {
  const h = harness('account-a:student-a', {}, 'student-a'), s = h.state
  s.draft.value = '问题'; const pending = s.send(), output = savedStream(h)
  output.write(sseEvent('text', { text: '完整回答' }) + sseEvent('done', { conversationId: savedConversation, executionId: savedExecution, memoryStatus: 'unavailable' })); output.end(); await pending
  assert.equal(s.phase.value, 'complete'); assert.equal(s.history.value.length, 2)
  assert.match(s.memoryNotice.value, /回答已保存/)
  h.owner.value = null; assert.equal(s.memoryNotice.value, ''); h.stop()
})
function savedStream(h) { return stream(h, h.responses.length - 1, { 'Content-Type': 'text/event-stream; charset=utf-8', 'X-Conversation-Id': savedConversation, 'X-Execution-Id': savedExecution }) }

test('student-scoped SSE handles split UTF-8 and requires done before committing history', async () => {
  const h = harness('account-a:student-a', {}, 'student-a'), s = h.state
  s.draft.value = '第一题'; let pending = s.send()
  assert.equal(h.requests[0].url, '/api/ai-tutor/tutoring/chat?studentId=student-a')
  assert.equal(h.requests[0].init.headers.Accept, 'text/event-stream')
  let output = savedStream(h)
  const bytes = new TextEncoder().encode(sseEvent('reasoning', { text: '摘要' }) + sseEvent('text', { text: '解答😀' }))
  for (const byte of bytes) output.write(Uint8Array.of(byte))
  await tick(); assert.equal(s.history.value.length, 0)
  output.write(doneEvent()); output.end(); await pending
  assert.equal(s.phase.value, 'complete'); assert.equal(s.history.value.length, 2)
  assert.equal(s.messages.value[1].reasoning, '摘要'); assert.equal(s.history.value[1].content, '解答😀')
  s.draft.value = '追问'; pending = s.send(); output = savedStream(h)
  assert.equal(h.requests[1].body.conversationId, savedConversation)
  assert.equal(h.requests[1].body.messages.length, 1, 'saved history is loaded by AI Tutor')
  output.write(sseEvent('text', { text: '续答' }) + doneEvent()); output.end(); await pending
  assert.equal(s.history.value.length, 4); h.stop()
})

test('SSE EOF without done stays incomplete and explicit retry targets the same execution', async () => {
  const h = harness('account-a:student-a', {}, 'student-a'), s = h.state
  s.draft.value = '问题'; let pending = s.send(), output = savedStream(h)
  output.write(sseEvent('text', { text: '未完成' })); output.end(); await pending
  assert.equal(s.phase.value, 'incomplete'); assert.equal(s.history.value.length, 0)
  assert.equal(s.execution.value.status, 'interrupted')
  pending = s.retry(); assert.match(h.requests[1].url, /executions\/33333333-3333-3333-3333-333333333333\/resume\?studentId=student-a$/)
  assert.deepEqual(h.requests[1].body, {})
  output = savedStream(h); output.write(sseEvent('text', { text: '完整回答' }) + doneEvent()); output.end(); await pending
  assert.equal(s.history.value.length, 2); assert.equal(s.messages.value.length, 3)
  assert.equal(s.messages.value[1].content, '未完成'); assert.equal(s.messages.value[1].state, 'incomplete')
  assert.equal(s.history.value[1].content, '完整回答'); h.stop()
})

test('a new question failing before response headers cannot resume the previous completed answer', async () => {
  const h = harness('account-a:student-a', {}, 'student-a'), s = h.state
  s.draft.value = '第一题'; let pending = s.send(), output = savedStream(h)
  output.write(sseEvent('text', { text: '第一题答案' }) + doneEvent()); output.end(); await pending
  s.draft.value = '第二题'; pending = s.send()
  assert.equal(s.execution.value, null)
  h.responses[1].resolve(new Response('{}', { status: 502 })); await pending
  const retry = s.retry()
  assert.equal(h.requests[2].url, '/api/ai-tutor/tutoring/chat?studentId=student-a')
  assert.equal(h.requests[2].body.messages[0].content, '第二题')
  h.owner.value = null; h.responses[2].resolve(new Response('{}', { status: 401 })); await retry; h.stop()
})

test('a failed admitted question retains its own execution id for explicit recovery', async () => {
  const h = harness('account-a:student-a', {}, 'student-a'), s = h.state
  s.draft.value = '问题'; let pending = s.send()
  h.responses[0].resolve(new Response('{}', { status: 502, headers: { 'X-Conversation-Id': savedConversation, 'X-Execution-Id': savedExecution } }))
  await pending; assert.equal(s.execution.value.status, 'failed')
  pending = s.retry(); assert.match(h.requests[1].url, /executions\/.+\/resume\?studentId=student-a$/)
  const output = savedStream(h); output.write(sseEvent('text', { text: '恢复后的答案' }) + doneEvent()); output.end(); await pending
  assert.equal(s.history.value.length, 2); h.stop()
})

test('saved history restores completed messages and partial execution separately without replay', async () => {
  const h = harness('account-a:student-a', {}, 'student-a'), s = h.state
  const pending = s.loadConversation(savedConversation)
  assert.equal(h.requests[0].init.method, 'GET')
  h.responses[0].resolve(new Response(JSON.stringify({ id: savedConversation, messages: [{ role: 'user', content: '旧题' }, { role: 'assistant', content: '旧答案' }],
    execution: { id: savedExecution, conversationId: savedConversation, status: 'interrupted', answer: '部分', input: { role: 'user', content: '新题' } } }), { headers: { 'Content-Type': 'application/json' } }))
  await pending
  assert.equal(s.history.value.length, 2); assert.equal(s.messages.value.length, 4)
  assert.equal(s.messages.value[3].state, 'incomplete'); assert.equal(s.canRetry.value, true)
  assert.equal(h.requests.length, 1, 'reading history must not automatically replay generation')
  h.owner.value = 'account-b:student-b'; h.student.value = 'student-b'; await tick()
  assert.equal(s.messages.value.length, 0); assert.equal(s.execution.value, null); assert.equal(s.conversationId.value, null); h.stop()
})

test('a turn can finish off page and its summary stays in memory until the student leaves the completed conversation', async () => {
  const h = harness('a:student-a', {}, 'student-a'), s = h.state
  const sending = s.send('题目')
  s.draft.value = '未发送的追问'
  s.leavePage()
  assert.equal(s.draft.value, '')
  assert.equal(h.requests[0].init.signal.aborted, false)
  const output = savedStream(h)
  output.write(sseEvent('reasoning', { text: '先列式' }) + sseEvent('text', { text: '答案' }) + doneEvent())
  output.end(); await sending
  await s.restorePending()
  assert.equal(h.requests.length, 1)
  assert.equal(s.messages.value[1].reasoning, '先列式')
  assert.equal(s.history.value[1].content, '答案')
  assert.equal(s.history.value[1].reasoning, undefined)
  s.leavePage()
  assert.equal(s.messages.value.length, 0)
  h.stop()
})

test('reloading before headers remembers only the scoped ID; remount follows the same execution', async () => {
  const items = new Map()
  const globals = { crypto: require('node:crypto').webcrypto, sessionStorage: {
    setItem: (k,v) => items.set(k,v), getItem: k => items.get(k), removeItem: k => items.delete(k)
  } }
  const h = harness('a:student-a', globals, 'student-a')
  const pending = h.state.send('private question')
  const id = h.requests[0].init.headers['X-Client-Execution-Id']
  assert.match(id, /^[0-9a-f-]{36}$/)
  assert.deepEqual([...items.values()], [id])
  h.advance(5000)
  const statusFeed = stream(h, 1, {'Content-Type':'text/event-stream','X-Execution-Id':id})
  statusFeed.write(sseEvent('status', {retrying:true}))
  await tick(); assert.match(h.state.status.value, /自动重试/)
  h.stop()
  assert.equal(h.requests.length, 2)
  h.responses[0].reject(new TypeError('viewer left')); await pending

  const again = harness('a:student-a', globals, 'student-a')
  const opening = again.state.restorePending()
  const run = {id, conversationId:savedConversation, status:'running', answer:'', input:{role:'user',content:'private question'}}
  assert.match(again.requests[0].url, new RegExp(id))
  again.responses[0].resolve(Response.json(run)); await tick()
  again.responses[1].resolve(Response.json({id:savedConversation, messages:[], execution:run})); await opening
  const feed = stream(again, 2, {'Content-Type':'text/event-stream','X-Execution-Id':id,'X-Conversation-Id':savedConversation})
  feed.write(sseEvent('snapshot',{text:'first '}) + sseEvent('text',{text:'part'}))
  await tick(); assert.equal(last(again), 'first part')
  assert.equal(again.requests.some(r => r.init.method === 'POST'), false)
  again.stop()
})

test('a delayed history response cannot enter a replacement student session', async () => {
  const h = harness('account-a:student-a', {}, 'student-a'), pending = h.state.refreshHistory()
  h.owner.value = 'account-b:student-b'; h.student.value = 'student-b'
  h.responses[0].resolve(new Response(JSON.stringify([{ id: savedConversation, title: '旧学生', createdAt: '2026-11-02', updatedAt: '2026-11-02' }]), { headers: { 'Content-Type': 'application/json' } }))
  await pending; assert.equal(h.state.conversations.value.length, 0); h.stop()
})

test('waking during upload preserves the POST until admission and ignores a late probe for a different student', async () => {
  const h = harness('a:s', { crypto: require('node:crypto').webcrypto }, 's'), s = h.state
  const sending = s.send('题目'), post = h.requests[0].init
  const pending = s.reconnect()
  await s.reconnect()
  assert.equal(h.requests.length, 2)
  h.responses[1].resolve(new Response('{}', { status: 404 }))
  await pending
  assert.equal(post.signal.aborted, false)
  const waking = s.reconnect()
  h.owner.value = 'a:other'; h.student.value = 'other'
  h.responses[2].resolve(Response.json({id: post.headers['X-Client-Execution-Id'], conversationId: savedConversation, status:'running', answer:''}))
  await waking
  assert.equal(s.messages.value.length, 0)
  assert.equal(h.requests.length, 3)
  h.responses[0].reject(new TypeError('cancelled')); await sending; h.stop()
})

test('a silent stream and a dropped recovery feed reattach by snapshot without duplicating the question or text', async () => {
  const backoff = deferred()
  const h = harness('a:s', { crypto: require('node:crypto').webcrypto, setTimeout(callback, ms) {
    assert.equal(ms, 500); backoff.resolve(callback)
  } }, 's'), s = h.state
  const sending = s.send('题目'), original = savedStream(h)
  original.write(sseEvent('reasoning', { text:'先读题。' }))
  await tick(); s.draft.value = '草稿'
  h.advance(31000)
  assert.match(h.requests[1].url, /\/events\?studentId=s$/)
  assert.equal(h.requests[0].init.signal.aborted, true)
  await sending
  const feed = savedStream(h)
  feed.write(sseEvent('snapshot', {text:'第一步。'}))
  await tick()
  assert.equal(s.messages.value[1].reasoning, '先读题。', 'a legacy answer-only snapshot preserves the visible summary')
  feed.end()
  const resumeRead = await backoff.promise
  resumeRead(); await tick()
  assert.match(h.requests[2].url, /\/events\?studentId=s$/)
  const next = savedStream(h)
  next.write(sseEvent('snapshot', {reasoning:'先读题。', text:'第一步。'}) + sseEvent('text',{text:'第二步。'}))
  await tick()
  assert.equal(last(h), '第一步。第二步。')
  assert.equal(s.messages.value.length, 2)
  assert.equal(s.draft.value, '草稿')
  assert.equal(h.requests.filter(r => r.init.method === 'POST').length, 1)
  h.stop()
})

test('an admitted upload can reattach before chat headers and stop targets the same execution', async () => {
  const h = harness('a:s', { crypto: require('node:crypto').webcrypto }, 's'), s = h.state
  const sending = s.send('题目'), id = h.requests[0].init.headers['X-Client-Execution-Id']
  const run = {id, conversationId:savedConversation, status:'running', answer:''}
  const waking = s.reconnect()
  h.responses[1].resolve(Response.json(run)); await waking
  assert.equal(h.requests[0].init.signal.aborted, true)
  assert.match(h.requests[2].url, new RegExp(id + '/events'))
  const feed = stream(h, 2, {'Content-Type':'text/event-stream', 'X-Execution-Id':id, 'X-Conversation-Id':savedConversation})
  feed.write(sseEvent('snapshot', {reasoning:'已接回', text:''}))
  await tick()
  assert.equal(s.messages.value[1].reasoning, '已接回')
  h.responses[0].reject(new TypeError('old connection closed')); await sending
  s.stop(); await s.reconnect()
  assert.equal(h.requests.length, 4)
  assert.match(h.requests[3].url, new RegExp(id + '/stop'))
  h.responses[3].resolve(Response.json({...run,status:'cancelled'}))
  await new Promise(resolve => setImmediate(resolve))
  await s.reconnect(); assert.equal(h.requests.length, 4)
  h.stop()
})

test('opening a saved conversation keeps the unsent question and its photos', async () => {
  const h = harness('a:s', {}, 's'), s = h.state
  s.draft.value = '还没发送的问题'
  s.previews.value = [{ url: 'blob:staged', name: 'staged.png', image: 'data:image/png;base64,AA==' }]
  const opening = s.loadConversation(savedConversation)
  h.responses[0].resolve(Response.json({ id: savedConversation, messages: [{ role: 'user', content: '旧题' }, { role: 'assistant', content: '旧答案' }] })); await opening
  assert.equal(s.conversationId.value, savedConversation); assert.equal(s.messages.value.length, 2)
  assert.equal(s.draft.value, '还没发送的问题'); assert.equal(s.previews.value.length, 1)
  h.stop()
})

test('waking before resume is admitted leaves the explicit resume request running', async () => {
  const h = harness('a:s', {}, 's'), s = h.state
  const previous = {id:savedExecution, conversationId:savedConversation, status:'interrupted', answer:'', input:{role:'user', content:'题目'}}
  const opening = s.loadConversation(savedConversation)
  h.responses[0].resolve(Response.json({id:savedConversation, messages:[], execution:previous})); await opening
  const resuming = s.retry()
  const waking = s.reconnect()
  h.responses[2].resolve(Response.json(previous)); await waking
  assert.equal(h.requests[1].init.signal.aborted, false)
  const output = stream(h, 1, {'Content-Type':'text/event-stream','X-Execution-Id':savedExecution,'X-Conversation-Id':savedConversation})
  output.write(sseEvent('text', {text:'答案'}) + doneEvent()); output.end(); await resuming
  assert.equal(last(h), '答案'); h.stop()
})

test('loaded running execution blocks the shared send entry, including Enter submission', async () => {
  const h = harness('account-a:student-a', {}, 'student-a'), s = h.state
  const pending = s.loadConversation(savedConversation)
  h.responses[0].resolve(new Response(JSON.stringify({ id: savedConversation, messages: [], execution: { id: savedExecution, conversationId: savedConversation, status: 'running', answer: '部分', input: { role: 'user', content: '执行中的题目' } } }), { headers: { 'Content-Type': 'application/json' } }))
  await pending; s.draft.value = '不能抢占的新题目'
  assert.equal(s.canSend.value, false); await s.send()
  assert.equal(h.requests.length, 2); assert.match(h.requests[1].url, /executions\/.+\/events/)
  assert.equal(s.execution.value.id, savedExecution)
  const feed = savedStream(h)
  feed.write(sseEvent('snapshot', {text:'部分'}) + sseEvent('text', {text:'答案'}))
  await tick(); assert.equal(s.messages.value[1].content, '部分答案'); assert.equal(s.phase.value, 'streaming')
  feed.write(sseEvent('terminal', {status:'completed'})); feed.end()
  await new Promise(resolve => setImmediate(resolve))
  assert.match(h.requests[2].url, /conversations\//)
  h.responses[2].resolve(Response.json({id:savedConversation,messages:[{role:'user',content:'执行中的题目'},{role:'assistant',content:'部分答案'}]}))
  await new Promise(resolve => setImmediate(resolve)); assert.equal(s.phase.value, 'complete'); assert.equal(s.history.value.length,2)
  assert.equal(h.requests.some(r => r.init.method === 'POST'), false)
  h.stop()
})

test('stop before response headers blocks resubmission until the original run is confirmed', async () => {
  const h = harness('a:s', {crypto:require('node:crypto').webcrypto}, 's'), s = h.state
  const sending = s.send('original')
  const id = h.requests[0].init.headers['X-Client-Execution-Id']
  s.stop(); h.responses[0].reject(new TypeError('left')); await sending
  s.draft.value = 'next'
  assert.equal(s.canSend.value, false); assert.equal(s.canRetry.value, false)
  await s.send(); await s.retry(); assert.equal(h.requests.length, 2)
  h.responses[1].resolve(Response.json({id, conversationId:savedConversation, status:'cancelled', answer:''}))
  await tick(); assert.equal(s.canRetry.value, true); assert.equal(s.execution.value.id, id)
  h.stop()
})

test('history read failure after locating an admitted request never creates a second execution', async () => {
  const h = harness('a:s', {crypto:require('node:crypto').webcrypto}, 's'), s = h.state
  const sending = s.send('original')
  const id = h.requests[0].init.headers['X-Client-Execution-Id']
  h.responses[0].reject(new TypeError('lost headers')); await sending
  const run = {id, conversationId:savedConversation, status:'completed', answer:''}
  h.responses[1].resolve(Response.json(run)); await tick()
  h.responses[2].resolve(new Response('{}',{status:502})); await tick()
  const retry = s.retry()
  assert.equal(h.requests[3].init.method ?? 'GET', 'GET')
  h.responses[3].resolve(Response.json(run)); await tick()
  h.responses[4].resolve(Response.json({id:savedConversation,execution:run,messages:[{role:'user',content:'original'},{role:'assistant',content:'saved'}]}))
  await retry; assert.equal(last(h),'saved')
  assert.equal(h.requests.filter(r=>r.init.method==='POST').length,1); h.stop()
})

test('stop racing with a committed answer reloads server history before allowing the next question', async () => {
  const h = harness('account-a:student-a', {}, 'student-a'), s = h.state
  s.draft.value = '第一题'; const sending = s.send(), output = savedStream(h)
  output.write(sseEvent('text', { text: '已保存的答案' })); await tick()
  s.stop(); await sending
  s.draft.value = '下一题草稿'
  h.responses[1].resolve(new Response(JSON.stringify({ id: savedExecution, conversationId: savedConversation, status: 'completed', answer: '' }), { headers: { 'Content-Type': 'application/json' } }))
  await tick(); assert.match(h.requests[2].url, /conversations\/22222222-2222-2222-2222-222222222222/)
  h.responses[2].resolve(new Response(JSON.stringify({ id: savedConversation, messages: [{ role: 'user', content: '第一题' }, { role: 'assistant', content: '已保存的答案' }] }), { headers: { 'Content-Type': 'application/json' } }))
  await tick()
  assert.equal(s.history.value.length, 2); assert.equal(s.messages.value[1].state, 'complete')
  assert.equal(s.phase.value, 'complete'); assert.equal(s.error.value, '')
  assert.equal(s.draft.value, '下一题草稿', 'stop acknowledgement must not discard newly typed input')
  h.stop()
})

test('a failed execution refresh preserves the visible conversation, recovery id and new draft', async () => {
  const h = harness('account-a:student-a', {}, 'student-a'), s = h.state
  let pending = s.loadConversation(savedConversation)
  h.responses[0].resolve(new Response(JSON.stringify({ id: savedConversation, messages: [], execution: { id: savedExecution, conversationId: savedConversation, status: 'interrupted', answer: '部分', input: { role: 'user', content: '问题' } } }), { headers: { 'Content-Type': 'application/json' } }))
  await pending; s.draft.value = '新草稿'; pending = s.refreshExecution()
  h.responses[1].resolve(new Response('{}', { status: 502 })); await pending
  assert.equal(s.conversationId.value, savedConversation); assert.equal(s.execution.value.id, savedExecution)
  assert.equal(s.messages.value[1].content, '部分'); assert.equal(s.draft.value, '新草稿')
  assert.equal(s.canRetry.value, true); h.stop()
})

test('confirmed save with a failed history reload blocks new questions until synchronization succeeds', async () => {
  const h = harness('account-a:student-a', {}, 'student-a'), s = h.state
  s.draft.value = '已保存的第一题'; const sending = s.send(), output = savedStream(h)
  output.write(sseEvent('text', { text: '第一题答案' })); await tick(); s.stop(); await sending
  s.draft.value = '下一题草稿'
  h.responses[1].resolve(new Response(JSON.stringify({ id: savedExecution, conversationId: savedConversation, status: 'completed', answer: '' }), { headers: { 'Content-Type': 'application/json' } }))
  await tick(); h.responses[2].resolve(new Response('{}', { status: 502 })); await tick()
  assert.equal(s.execution.value.status, 'completed'); assert.equal(s.history.value.length, 0)
  assert.equal(s.canSend.value, false); await s.send(); assert.equal(h.requests.length, 3)
  const synchronizing = s.retry(); assert.equal(h.requests[3].init.method, 'GET')
  h.responses[3].resolve(new Response(JSON.stringify({ id: savedConversation, messages: [{ role: 'user', content: '已保存的第一题' }, { role: 'assistant', content: '第一题答案' }] }), { headers: { 'Content-Type': 'application/json' } }))
  await synchronizing; assert.equal(s.history.value.length, 2); assert.equal(s.draft.value, '下一题草稿')
  assert.equal(s.canSend.value, true); h.stop()
})

test('SSE decoder handles CRLF boundaries, comments, multiline data and an unterminated event', () => {
  const source = fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/utils/tutorSse.ts'), 'utf8')
  const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  const exports = {}; vm.runInThisContext(`(function(exports){${code}\n})`)(exports)
  const events = [], parser = exports.createTutorSseDecoder((event, data) => events.push([event, data]))
  for (const character of '\uFEFF:comment\r\nevent: text\r\ndata: {\r\ndata: "text":"hello"}\r\n\r\nevent: done\ndata: {}') parser.push(character)
  assert.deepEqual(events, [['text', '{\n"text":"hello"}']])
})
function stream(h, index = h.responses.length - 1, headers = { 'Content-Type': 'text/plain; charset=utf-8' }) {
  let controller, cancels = 0
  const body = new ReadableStream({ start(value) { controller = value }, cancel() { cancels++ } })
  h.responses[index].resolve(new Response(body, { headers }))
  return { body, write: value => controller.enqueue(typeof value === 'string' ? new TextEncoder().encode(value) : value), end: () => controller.close(), fail: () => controller.error(new TypeError('synthetic failure')), get cancels() { return cancels } }
}
async function answer(h, text = '1. 计算\n2. 验算\n答：2 cm。') { const pending = h.state.send(); const s = stream(h); s.write(text); s.end(); await pending; return s }
const last = h => h.state.messages.value.at(-1)?.content

test('actual SFC compiles and retains safe rendering, keyboard and app session boundaries', () => {
  const filename = path.join(root, 'src/user_portal/frontend/src/components/AiTutor.vue'), source = fs.readFileSync(filename, 'utf8')
  const { descriptor, errors } = compiler.parse(source, { filename }); assert.deepEqual(errors, [])
  const script = compiler.compileScript(descriptor, { id: 'ai-tutor' })
  assert.deepEqual(compiler.compileTemplate({ source: descriptor.template.content, filename, id: 'ai-tutor', compilerOptions: { bindingMetadata: script.bindings } }).errors, [])
  assert.doesNotMatch(source, /v-html|useAiTutorDemo|samplePhoto|data-tutor-solution|maxlength=/)
  assert.match(source, /!event\.isComposing && event\.keyCode !== 229/); assert.match(source, /aria-live="polite"/)
  assert.doesNotMatch(source, /capture=|data-tutor-example|tutor-note/, 'one image entry, no example or disclaimer')
  assert.match(source, /white-space: pre-wrap/); assert.match(source, /:role="desktop \? 'region' : 'dialog'"/); assert.match(source, /<Teleport to="body" :disabled="desktop">/); assert.match(source, /DESKTOP_QUERY/)
  assert.match(source, /removeEventListener\('resize', syncViewport\)/); assert.match(source, /closeModal\(\)/)
  assert.match(source, /if \(reasoning && nearLatest\(reasoning\)\) nextTick\(\(\) => \{ reasoning\.scrollTop = reasoning\.scrollHeight \}\)/, 'streamed thinking stays visible inside its capped box')
  const app = fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/App.vue'), 'utf8')
  assert.match(app, /:key="tutorSessionKey \|\| 'no-student'"/)
  assert.match(app, /:immersive="isLoggedIn && !desktop && \(activeTab === 'tutor' \|\|/); assert.match(app, /@exit="activeTab = tabBeforeTutor"/)
})

test('two real questions, gated split Unicode and detailed first answer use only messages chat', async () => {
  const h = harness(), s = h.state
  s.draft.value = '  Solve x + 1 = 3.  '; const pending = s.send(); s.send('duplicate')
  assert.equal(h.requests.length, 1); assert.equal(h.requests[0].url, '/api/ai-tutor/tutoring/chat')
  assert.deepEqual(h.requests[0].body, { messages: [{ role: 'user', content: '  Solve x + 1 = 3.  ' }], reasoning: true })
  assert.equal(h.requests[0].init.headers.Accept, 'application/x-ndjson, text/plain')
  assert.equal(h.requests[0].init.signal.aborted, false)
  const output = stream(h), bytes = new TextEncoder().encode('1. 解题𠮷😀\n')
  output.write(bytes.slice(0, 10)); await tick(); assert.equal(s.busy.value, true); assert.ok(last(h).startsWith('1. ')); assert.equal(s.history.value.length, 0)
  output.write(bytes.slice(10)); await tick(); assert.match(last(h), /解题𠮷😀/)
  output.write('2. x = 3 − 1\n答：x = 2。'); output.end(); await pending
  assert.equal(s.history.value.length, 2); assert.equal(s.messages.value[0].state, 'complete'); assert.equal(s.busy.value, false)
  s.draft.value = 'What is 7 × 8?'; await answer(h, '7 × 8 = 56。')
  assert.equal(h.requests[1].body.messages[0].content, '  Solve x + 1 = 3.  ')
  assert.match(h.requests[1].body.messages[1].content, /答：x = 2/)
  assert.equal(h.requests[1].body.messages[2].content, 'What is 7 × 8?')
  assert.deepEqual(h.effects, []); h.stop()
})

test('rendering does not replace original Markdown and formula text in follow-up history', async () => {
  const h = harness(), s = h.state
  const question = '**原题**：$x + 1 = 3$'
  const reply = '**答案**：$x = 2$。\n\n$$\\frac{4}{2}=2$$'
  s.draft.value = question
  await answer(h, reply)
  s.draft.value = '解释这个分数'
  await answer(h)
  assert.equal(h.requests[1].body.messages[0].content, question)
  assert.equal(h.requests[1].body.messages[1].content, reply)
  assert.equal(s.messages.value[1].content, reply)
  assert.deepEqual(h.effects, [])
  h.stop()
})

test('actual image bytes and every historical image plus long assistant replies survive followups', async () => {
  const h = harness(), s = h.state
  let pending = s.selectImages([image]); h.files[0].finish(); await pending
  assert.equal(h.requests.length, 0); assert.equal(s.canSend.value, true)
  await answer(h, '😀'.repeat(2001)); assert.equal(h.requests[0].body.messages[0].image, png); assert.equal(h.revoked.length, 1)
  pending = s.selectImages([{ ...image, name: 'second.webp', type: 'image/webp' }]); h.files[1].finish('data:image/webp;base64,AAAA'); await pending
  s.draft.value = 'Compare these photos'; await answer(h)
  s.draft.value = 'Explain the units'; await answer(h)
  const history = h.requests[2].body.messages
  assert.equal(history.length, 5); assert.equal(history[0].image, png); assert.equal(history[2].image, 'data:image/webp;base64,AAAA')
  assert.equal(Array.from(history[1].content).length, 2001); assert.deepEqual(h.effects, []); h.stop()
})

test('removing a staged image preserves text/history, releases its URL and cannot interrupt a file read', async () => {
  const h = harness(), s = h.state
  let pending = s.selectImages([image]); h.files[0].finish(); await pending
  await answer(h)
  pending = s.selectImages([image]); h.files[1].finish(); await pending
  s.draft.value = 'Keep this follow-up'
  pending = s.selectImages([{ ...image, name: 'additional.png' }])
  s.removeImage('blob:fixture-2')
  assert.equal(s.previews.value[0].url, 'blob:fixture-2', 'busy file selection retains its existing preview')
  h.files[2].finish(); await pending
  s.removeImage('blob:fixture-2'); s.removeImage('blob:fixture-3')
  assert.equal(s.previews.value.length, 0)
  assert.equal(s.draft.value, 'Keep this follow-up')
  assert.equal(s.history.value[0].image, png)
  assert.deepEqual(h.revoked, ['blob:fixture-1', 'blob:fixture-2', 'blob:fixture-3'])
  assert.equal(h.requests.length, 1, 'removal never sends a request')
  await answer(h)
  assert.equal(h.requests[1].body.messages.at(-1).image, undefined)
  assert.equal(h.requests[1].body.messages[0].image, png, 'completed image history is preserved')
  assert.deepEqual(h.effects, []); h.stop()
})

test('inclusive Unicode, message, image and exact UTF-8 serialized byte boundaries', () => {
  const h = harness(), user = content => ({ role: 'user', content }), assistant = content => ({ role: 'assistant', content })
  for (const scalar of ['a', '😀', 'e\u0301']) {
    const count = Array.from(scalar).length
    assert.doesNotThrow(() => h.serialize([user(scalar.repeat(2000 / count))]))
    assert.throws(() => h.serialize([user(scalar.repeat(2000 / count) + 'a')]), /2,000/)
    assert.doesNotThrow(() => h.serialize([assistant(scalar.repeat(20000 / count))]))
    assert.throws(() => h.serialize([assistant(scalar.repeat(20000 / count) + 'a')]), /20,000/)
  }
  assert.throws(() => h.serialize([]), /80/); assert.doesNotThrow(() => h.serialize(Array.from({ length: 80 }, () => user('')))); assert.throws(() => h.serialize(Array.from({ length: 81 }, () => user(''))), /80/)
  for (const prefix of ['data:image/jpeg;base64,', 'data:image/png;base64,', 'data:image/webp;base64,']) {
    assert.doesNotThrow(() => h.serialize([{ ...user(''), image: prefix + 'A'.repeat(4 * Math.ceil(10 * 1024 * 1024 / 3) + 23 - prefix.length) }]))
    assert.throws(() => h.serialize([{ ...user(''), image: prefix + 'A'.repeat(4 * Math.ceil(10 * 1024 * 1024 / 3) + 24 - prefix.length) }]), /10 MiB/)
  }
  for (const prefix of ['blob:x', 'data:image/svg+xml;base64,AAA', 'data:image/PNG;base64,AAA', 'https://example.test/a.png']) assert.throws(() => h.serialize([{ ...user(''), image: prefix }]), /JPEG/)
  const turns = [{ ...user('😀'), image: 'data:image/png;base64,' }, { ...user(''), image: 'data:image/png;base64,' }]
  const overhead = Buffer.byteLength(h.serialize(turns)), filler = 8388608 - overhead
  turns[0].image += 'A'.repeat(4500000); turns[1].image += 'A'.repeat(filler - 4500000)
  assert.equal(Buffer.byteLength(h.serialize(turns)), 8388608)
  turns[1].image += 'A'; assert.equal(Buffer.byteLength(h.serialize(turns)), 8388609); h.stop()
})

for (const status of [400, 401, 413, 415, 502, 503, 504]) test(`safe HTTP ${status} without injected gateway body or automatic retry`, async () => {
  const h = harness(); h.state.draft.value = 'question'; const pending = h.state.send()
  h.responses[0].resolve(new Response('<script>secret gateway body</script>', { status, headers: { 'Content-Type': 'text/html' } })); await pending
  assert.ok(h.state.error.value); assert.doesNotMatch(h.state.error.value, /script|secret/); assert.equal(h.state.history.value.length, 0); assert.equal(h.requests.length, 1); assert.equal(h.state.canRetry.value, true); h.stop()
})
for (const scenario of ['empty', 'malformed', 'network', 'suffix', 'wrong-media', 'encoding']) test(`incomplete ${scenario} retains visible text and requires explicit retry`, async () => {
  const h = harness(); h.state.draft.value = 'real question'; const pending = h.state.send()
  const output = stream(h, 0, scenario === 'wrong-media' ? { 'Content-Type': 'application/json' } : scenario === 'encoding' ? { 'Content-Type': 'text/plain', 'Content-Encoding': 'gzip' } : undefined)
  if (!['wrong-media', 'encoding'].includes(scenario)) {
    if (scenario !== 'empty') { output.write('Visible partial'); await tick() }
    if (scenario === 'network') output.fail()
    else { if (scenario === 'malformed') output.write(new Uint8Array([0xf0, 0x9f])); if (scenario === 'suffix') output.write(h.suffix); output.end() }
  }
  await pending; assert.equal(h.state.history.value.length, 0); assert.equal(h.state.busy.value, false); assert.ok(h.state.error.value)
  if (['network', 'malformed', 'suffix'].includes(scenario)) assert.match(last(h), /Visible partial/)
  assert.equal(h.requests.length, 1)
  const retry = h.state.retry(); const replacement = stream(h); replacement.write('A complete answer'); replacement.end(); await retry
  assert.equal(h.requests[1].body.messages.length, 1); assert.equal(h.state.history.value.length, 2); h.stop()
})

test('long replies remain visible and block resend with an honest new-question explanation', async () => {
  const h = harness(); h.state.draft.value = 'question'; await answer(h, '😀'.repeat(20001))
  assert.equal(Array.from(last(h)).length, 20001); assert.match(h.state.historyProblem.value, /20,000/); h.state.draft.value = 'followup'; assert.equal(h.state.canSend.value, false)
  await h.state.send(); assert.equal(h.requests.length, 1); assert.equal(h.state.messages.value.length, 2); h.stop()
})

for (const stage of ['file', 'headers', 'stream']) for (const action of ['reset', 'student', 'account', 'logout', 'dispose']) test(`${action} during ${stage} aborts owning resources and rejects late completion/finally`, async () => {
  const h = harness(), s = h.state
  let pending, output, oldFileCallback
  if (stage === 'file') { pending = s.selectImages([image]); oldFileCallback = h.files[0].onload }
  else { s.draft.value = 'old'; pending = s.send(); if (stage === 'stream') { output = stream(h); output.write('old partial'); await tick() } }
  if (action === 'reset') s.reset(); else if (action === 'dispose') h.stop(); else h.owner.value = action === 'logout' ? null : action === 'student' ? 'account-a:student-b' : 'account-b:student-a'
  assert.equal(s.messages.value.length, 0); assert.equal(s.busy.value, false)
  if (stage === 'file') { assert.equal(h.files[0].aborted, true); h.files[0].result = png; oldFileCallback() }
  else assert.equal(h.requests[0].init.signal.aborted, true)
  const canReplace = !['logout', 'dispose'].includes(action)
  let replacement
  if (canReplace) { s.draft.value = 'new'; replacement = s.send(); assert.equal(s.busy.value, true) }
  if (stage === 'headers') { output = stream(h, 0); }
  await pending; await tick()
  assert.equal(s.messages.value.length, canReplace ? 2 : 0); assert.equal(s.busy.value, canReplace)
  if (canReplace) { const newStream = stream(h); newStream.write('new answer'); newStream.end(); await replacement; assert.equal(s.history.value.length, 2); assert.equal(last(h), 'new answer') }
  if (output) assert.equal(output.body.locked, false)
  assert.equal(h.created.length, h.revoked.length); assert.deepEqual(h.effects, []); h.stop()
})

test('stop preserves partial display, releases reader and never commits or replays it', async () => {
  const h = harness(); h.state.draft.value = 'question'; const pending = h.state.send(), output = stream(h)
  output.write('partial'); await tick(); h.state.stop(); await pending
  assert.equal(last(h), 'partial'); assert.equal(h.state.messages.value[1].state, 'incomplete'); assert.equal(h.state.history.value.length, 0); assert.equal(output.body.locked, false); assert.equal(output.cancels, 1)
  assert.equal(h.requests.length, 1); h.stop()
})

test('file cancellation, validation, stale preview errors, additions and disposal release URLs', async () => {
  const h = harness(), s = h.state
  await s.selectImages([{ ...image, type: 'image/svg+xml' }])
  assert.equal(s.error.value, '请选择 JPEG、PNG 或 WebP 图片。', 'format rejection names only the format cause')
  await s.selectImages([{ ...image, size: 10 * 1024 * 1024 + 1 }])
  assert.equal(s.error.value, cannotCompress, 'over-budget files without the compression capability keep the plain rejection')
  assert.equal(h.files.length, 0)
  let pending = s.selectImages([image]); h.files[0].finish(); await pending
  pending = s.selectImages([image]); h.files[1].finish(); await pending; assert.equal(h.revoked.length, 0)
  s.previewFailed('blob:stale'); assert.equal(s.previews.value.length, 2)
  s.previewFailed('blob:fixture-1'); assert.equal(s.previews.value.length, 1)
  s.previewFailed('blob:fixture-2'); assert.equal(s.previews.value.length, 0); assert.equal(h.revoked.length, 2)
  pending = s.selectImages([image]); h.files[2].finish(); await pending; h.stop(); assert.equal(h.revoked.length, 3)
  const empty = harness(null); empty.state.draft.value = 'question'; await empty.state.send(); await empty.state.selectImages([image]); assert.equal(empty.requests.length, 0); assert.equal(empty.files.length, 0); empty.stop()
})

test('in-budget files bypass compression entirely and keep the byte-for-byte FileReader staging path', async () => {
  const stubs = compressionStubs(), h = harness('account-a:student-a', stubs.globals), s = h.state
  const pending = s.selectImages([image])
  assert.equal(stubs.evidence.decodes.length, 0, 'no decode is attempted')
  h.files[0].finish(); await pending
  assert.equal(stubs.evidence.draws.length, 0); assert.equal(stubs.evidence.encodes.length, 0, 'no canvas is touched')
  assert.equal(h.files[0].input, image, 'the original file itself is read')
  assert.deepEqual(h.created, ['question.png'], 'the preview URL comes from the original file')
  assert.equal(s.previews.value[0].image, png); assert.equal(s.error.value, ''); assert.equal(s.busy.value, false); assert.equal(s.phase.value, 'idle')
  await answer(h)
  assert.equal(h.requests[0].body.messages[0].image, png, 'the untouched data URL is sent')
  h.stop()
})

test('one over-budget file gets a single EXIF-oriented 2560px JPEG compression before staging', async () => {
  const stubs = compressionStubs(), h = harness('account-a:student-a', stubs.globals), s = h.state
  const big = { name: 'photo.jpg', type: 'image/jpeg', size: 10 * 1024 * 1024 + 1 }
  const pending = s.selectImages([big])
  assert.equal(stubs.evidence.decodes.length, 1, 'the decode starts immediately inside the image phase')
  stubs.resolveDecode(); await tick()
  assert.equal(stubs.evidence.decodes.length, 1)
  assert.equal(stubs.evidence.decodes[0].file, big, 'the original file is what gets decoded')
  assert.equal(stubs.evidence.decodes[0].options.imageOrientation, 'from-image', 'EXIF orientation is applied by the decoder before re-encoding')
  const draw = stubs.evidence.draws[0]
  assert.equal(draw[3], 2560); assert.equal(draw[4], 1920, 'the long edge is capped at 2560 px with the aspect ratio kept, never upscaled')
  assert.deepEqual(stubs.evidence.encodes, [{ type: 'image/jpeg', quality: 0.85 }], 'exactly one JPEG re-encode attempt')
  assert.equal(stubs.evidence.closed, 1, 'the decoded bitmap is released')
  assert.equal(h.files.length, 1); assert.equal(h.files[0].input.name, 'compressed.jpg', 'the compressed blob is what gets read')
  h.files[0].finish(compressed); await pending
  assert.deepEqual(JSON.parse(JSON.stringify(s.previews.value[0])), { url: 'blob:fixture-1', name: 'photo.jpg', image: compressed }, 'the preview stages the compressed bytes under the original name')
  assert.equal(s.error.value, ''); assert.equal(s.busy.value, false); assert.equal(s.phase.value, 'idle')
  await answer(h)
  assert.equal(h.requests[0].body.messages[0].image, compressed, 'the compressed data URL is what reaches the wire')
  h.stop()
})

test('a compression result that still exceeds the budget is rejected by cause and stages nothing', async () => {
  const stubs = compressionStubs(), h = harness('account-a:student-a', stubs.globals), s = h.state
  const prefix = 'data:image/jpeg;base64,'
  const pending = s.selectImages([{ name: 'huge.png', type: 'image/png', size: 11 * 1024 * 1024 }])
  stubs.resolveDecode({ width: 6000, height: 8000 }); await tick()
  h.files[0].finish(prefix + 'A'.repeat(4 * Math.ceil(10 * 1024 * 1024 / 3) + 24 - prefix.length)); await pending
  assert.equal(s.error.value, '图片压缩后仍超过 10 MiB，请选择较小的图片。')
  assert.equal(s.previews.value.length, 0); assert.equal(h.created.length, 0); assert.equal(s.busy.value, false); assert.equal(s.phase.value, 'idle')
  assert.equal(h.requests.length, 0)
  h.stop()
})

test('missing capability, failed decode and a null encoded blob all degrade to the same safe rejection', async () => {
  const plain = harness(), s = plain.state
  await s.selectImages([{ name: 'big.jpg', type: 'image/jpeg', size: 10 * 1024 * 1024 + 1 }])
  assert.equal(s.error.value, cannotCompress); assert.equal(plain.files.length, 0); assert.equal(s.previews.value.length, 0); assert.equal(s.busy.value, false)
  plain.stop()
  const failing = compressionStubs(), fh = harness('account-a:student-a', failing.globals)
  const decode = fh.state.selectImages([{ name: 'big2.jpg', type: 'image/jpeg', size: 10 * 1024 * 1024 + 1 }])
  failing.pendingDecodes[0].reject(new TypeError('The source image could not be decoded.'))
  await decode
  assert.equal(fh.state.error.value, cannotCompress, 'engine decode failures never leak their raw message')
  assert.equal(fh.files.length, 0); assert.equal(fh.state.previews.value.length, 0)
  fh.stop()
  const nullBlob = compressionStubs({ width: 3000, height: 4000 }, null), nh = harness('account-a:student-a', nullBlob.globals)
  const encode = nh.state.selectImages([{ name: 'big3.jpg', type: 'image/jpeg', size: 10 * 1024 * 1024 + 1 }])
  nullBlob.resolveDecode(); await tick(); await encode
  assert.equal(nh.state.error.value, cannotCompress); assert.equal(nh.created.length, 0)
  nh.stop()
})

test('student change or disposal during compression discards the late result without touching the replacement', async () => {
  const stubs = compressionStubs(), h = harness('account-a:student-a', stubs.globals), s = h.state
  const big = { name: 'photo.jpg', type: 'image/jpeg', size: 10 * 1024 * 1024 + 1 }
  const pending = s.selectImages([big])
  h.owner.value = 'account-a:student-b'
  assert.equal(s.busy.value, false); assert.equal(s.previews.value.length, 0)
  stubs.resolveDecode(); await tick()
  assert.equal(h.files.length, 0, 'a replaced session never reads the compressed bytes')
  await pending
  assert.equal(s.error.value, '', 'the late completion cannot write an error into the replacement session')
  assert.equal(s.previews.value.length, 0)
  s.draft.value = 'new session question'; const replacement = s.send(); const output = stream(h)
  output.write('new session answer'); output.end(); await replacement
  assert.equal(last(h), 'new session answer'); assert.equal(s.history.value.length, 2)
  const late = compressionStubs(), lh = harness('account-a:student-a', late.globals)
  const disposed = lh.state.selectImages([big])
  lh.stop()
  late.resolveDecode(); await disposed
  assert.deepEqual(lh.effects, [], 'a disposed conversation performs no observable work after the late result')
  assert.equal(lh.files.length, 0)
})

test('message exhaustion and rejected input keep all visible/history data without sending or truncation', async () => {
  const h = harness(), s = h.state
  s.draft.value = '😀'.repeat(2001); await s.send(); assert.equal(h.requests.length, 0); assert.equal(Array.from(s.draft.value).length, 2001)
  for (let i = 0; i < 40; i++) { s.draft.value = 'Question ' + i; await answer(h, 'Answer ' + i) }
  assert.equal(s.history.value.length, 80); assert.equal(s.messages.value.length, 80); assert.match(s.historyProblem.value, /80/)
  s.draft.value = 'Next'; await s.send(); assert.equal(h.requests.length, 40); assert.equal(s.messages.value.length, 80)
  s.reset(); assert.equal(s.history.value.length, 0); assert.equal(s.draft.value, ''); h.stop()
})
test('network rejection before headers is fixed, retryable and does not replay', async () => {
  const h = harness(); h.state.draft.value = 'question'; const pending = h.state.send(); h.responses[0].reject(new TypeError('synthetic network'))
  await pending; assert.equal(h.state.history.value.length, 0); assert.equal(h.state.canRetry.value, true); assert.equal(h.requests.length, 1); assert.doesNotMatch(h.state.error.value, /synthetic/); h.stop()
})

const ndjson = { 'Content-Type': 'application/x-ndjson; charset=utf-8' }
const line = event => JSON.stringify(event) + '\n'

test('NDJSON thinking streams before the answer, survives split lines/Unicode and stays out of history', async () => {
  const h = harness(), s = h.state
  s.draft.value = '图里两道题'; const pending = s.send()
  const output = stream(h, 0, ndjson), bytes = new TextEncoder().encode(line({ type: 'reasoning', text: '先看第1题😀' }))
  output.write(bytes.slice(0, 20)); await tick(); assert.equal(s.messages.value[1].reasoning, '')
  output.write(bytes.slice(20)); await tick()
  assert.equal(s.messages.value[1].reasoning, '先看第1题😀'); assert.equal(last(h), ''); assert.equal(s.phase.value, 'thinking'); assert.match(s.status.value, /思路摘要/)
  output.write(line({ type: 'future', text: 'ignored' }) + line({ type: 'text', text: '### 第 1 题\n' }) + '{"type":"text","text":"答：x = 2。"}')
  output.end(); await pending
  assert.equal(last(h), '### 第 1 题\n答：x = 2。'); assert.equal(s.messages.value[1].state, 'complete'); assert.equal(s.phase.value, 'complete')
  assert.deepEqual(JSON.parse(JSON.stringify(s.history.value)), [{ role: 'user', content: '图里两道题' }, { role: 'assistant', content: '### 第 1 题\n答：x = 2。' }])
  s.draft.value = '为什么'; await answer(h, '因为等式两边同时减 1。')
  assert.deepEqual(h.requests[1].body.messages[1], { role: 'assistant', content: '### 第 1 题\n答：x = 2。' })
  assert.doesNotMatch(JSON.stringify(h.requests[1].body), /先看第1题/); h.stop()
})

for (const scenario of ['error-event', 'thinking-only', 'malformed-line', 'missing-text']) test(`NDJSON ${scenario} keeps visible output incomplete and retryable`, async () => {
  const h = harness(), s = h.state
  s.draft.value = 'real question'; const pending = s.send(); const output = stream(h, 0, ndjson)
  output.write(line({ type: 'reasoning', text: 'thinking' }))
  if (scenario !== 'thinking-only') output.write(line({ type: 'text', text: 'Visible partial' }))
  if (scenario === 'error-event') output.write(line({ type: 'error', code: 'STREAM_INTERRUPTED', message: '<b>provider</b>' }))
  if (scenario === 'malformed-line') output.write('{"type":"text"\n')
  if (scenario === 'missing-text') output.write(line({ type: 'text' }))
  output.end(); await pending
  assert.equal(s.history.value.length, 0); assert.equal(s.messages.value[1].state, 'incomplete'); assert.equal(s.busy.value, false)
  assert.ok(s.error.value); assert.doesNotMatch(s.error.value, /provider/)
  assert.equal(s.messages.value[1].reasoning, 'thinking')
  if (scenario !== 'thinking-only') assert.equal(last(h), 'Visible partial')
  const retry = s.retry(); const replacement = stream(h, 1, ndjson); replacement.write(line({ type: 'text', text: 'A complete answer' })); replacement.end(); await retry
  assert.equal(h.requests[1].body.messages.length, 1); assert.equal(s.history.value.length, 2); h.stop()
})


test('waiting time covers headers and summaries, stops at the first answer, and resets for the next send', async () => {
  const h = harness(), s = h.state
  s.draft.value = 'Explain the equation'
  const pending = s.send()
  assert.equal(s.elapsedSeconds.value, 0); assert.match(s.status.value, /等待解答/)
  h.advance(5000); assert.equal(s.elapsedSeconds.value, 5)
  const output = stream(h, 0, { 'Content-Type': 'application/x-ndjson' })
  await tick(); h.advance(10000); assert.equal(s.elapsedSeconds.value, 15)
  output.write('{"type":"reasoning","text":"Summary only"}\n'); await tick()
  h.advance(2000); assert.equal(s.elapsedSeconds.value, 17); assert.match(s.status.value, /接收思路摘要/)
  output.write('{"type":"text","text":"The answer"}\n'); await tick()
  assert.equal(h.timers.size, 0); h.advance(8000); assert.equal(s.elapsedSeconds.value, 17)
  output.end(); await pending
  s.draft.value = 'Next question'; const next = s.send()
  assert.equal(s.elapsedSeconds.value, 0); h.advance(1000); assert.equal(s.elapsedSeconds.value, 1)
  h.responses[1].resolve(new Response('', { status: 503 })); await next
  assert.equal(h.timers.size, 0); assert.equal(s.phase.value, 'incomplete'); h.stop()
})

test('stopped and replaced requests cannot tick a new conversation or leave a clock running', async () => {
  const h = harness(), s = h.state
  s.draft.value = 'Old question'; const old = s.send(), lateTick = [...h.timers.values()][0]
  h.advance(4000); s.stop(); assert.equal(h.timers.size, 0)
  s.reset(); s.draft.value = 'New question'; const next = s.send()
  h.advance(2000); lateTick(); assert.equal(s.elapsedSeconds.value, 2)
  h.responses[0].resolve(new Response('late answer', { headers: { 'Content-Type': 'text/plain' } })); await old
  assert.equal(h.timers.size, 1, 'old cleanup cannot stop the replacement clock')
  h.owner.value = 'account-b:student-b'
  assert.equal(s.elapsedSeconds.value, 0); assert.equal(h.timers.size, 0)
  h.responses[1].reject(new TypeError('cancelled')); await next; h.stop()
})


test('verified question attachments survive failed and canceled followups without entering browser-authored wire', async () => {
  for (const cancel of [false, true]) {
    const h = harness('account:student', {}, 'student'), s = h.state
    // Verified metadata arrives with saved history; the browser never authors it.
    const meta = { version: 1, status: 'prepared', problems: [{ id: savedConversation, statement: '2 + 2?', assetIds: [savedExecution], outcome: 'incorrect' }] }
    const loaded = s.loadConversation(savedConversation)
    h.responses[0].resolve(new Response(JSON.stringify({ id: savedConversation, messages: [{ role: 'user', content: 'First question', position: 0, meta },
      { role: 'assistant', content: 'First answer', position: 1 }] }), { headers: { 'Content-Type': 'application/json' } }))
    await loaded
    assert.equal(s.history.value[0].meta.problems[0].assetIds[0], savedExecution)
    s.draft.value = 'Follow up'
    const followup = s.send()
    assert.equal(s.messages.value[0].meta.problems[0].assetIds[0], savedExecution)
    assert.equal(h.requests[1].body.messages.some(message => 'meta' in message), false)
    if (cancel) s.stop()
    h.responses[1].resolve(new Response('', { status: 503 })); await followup
    assert.equal(s.phase.value, 'incomplete')
    assert.equal(s.messages.value[0].meta.problems[0].assetIds[0], savedExecution)
    assert.equal(s.history.value[0].meta.problems[0].assetIds[0], savedExecution)
    h.stop()
  }
})
