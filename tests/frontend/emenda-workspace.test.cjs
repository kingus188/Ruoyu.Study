const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..'), portal = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const ts = portal('typescript'), vue = portal('vue'), compiler = portal('@vue/compiler-sfc'), { renderToString } = portal('@vue/server-renderer')
const flush = async () => { for (let i = 0; i < 12; i++) { await new Promise(resolve => setImmediate(resolve)); await vue.nextTick() } }
const deferred = () => { let resolve; const promise = new Promise(done => { resolve = done }); return { promise, resolve } }
const ok = (data, extra = {}, status = 200) => new Response(JSON.stringify({ success: true, data, ...extra }), { status })
const fail = (status = 502, errorCode = 'DEPENDENCY_ERROR') => new Response(JSON.stringify({ success: false, errorCode }), { status })
const q = (id = 'q1', number = '12', extra = {}) => ({ question: { id, questionNumber: number, subject: 3, statement: 'Choose the answer.', studentAnswer: 'A', referenceAnswer: 'B', explanation: 'Check the tense.', outcome: 'incorrect', evidence: 'A is visible.', regions: [{ sourceId: 's2' }, { sourceId: 's1' }] }, itemId: 'item-' + id, itemDeleted: false, images: [{ sourceId: 's2', path: 'never-navigate-this' }, { sourceId: 's1', path: 'never-navigate-that' }], ...extra })
const job = (extra = {}) => ({ id: 'job1', studentId: 'student-a', grade: 8, status: 'Succeeded', version: 2, attempt: 1, errorCode: null, createdAt: '2026-11-01T08:00:00Z', updatedAt: '2026-11-01T08:00:00Z', sources: [{ id: 's2' }, { id: 's1' }], questions: [q()], versions: [{ version: 1 }, { version: 2 }], ...extra })
function page(handler, extra = {}) {
  const calls = [], lifecycle = [], timers = new Map(), created = [], revoked = []
  const document = Object.assign(new EventTarget(), { visibilityState: 'visible' })
  let timer = 0
  const props = vue.reactive({ studentId: 'student-a', sessionKey: 'account-a:token-a', reviewer: false, fetcher: async (url, options = {}) => { calls.push({ url, options }); return handler(url, options, calls) }, ...extra })
  const context = vm.createContext({ document, AbortController, Response, Blob, File, FormData, Uint8Array, crypto: require('node:crypto').webcrypto, Date, console, URL: { createObjectURL(blob) { const url = 'blob:fixture-' + created.length; created.push({ url, blob }); return url }, revokeObjectURL(url) { revoked.push(url) } }, window: { setTimeout(fn) { timers.set(++timer, fn); return timer } }, clearTimeout(id) { timers.delete(id) } })
  const vueRuntime = { ...vue, onMounted: fn => fn(), onUnmounted: fn => lifecycle.push(fn) }
  function evaluate(source, requireModule) { const exports = {}; vm.runInContext(`(function(require,exports){${ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText}\n})`, context)(requireModule, exports); return exports }
  const composablePath = path.join(root, 'src/ruoyu.common/frontend/shared/composables/useEmendaWorkspace.ts')
  const composable = evaluate(fs.readFileSync(composablePath, 'utf8'), () => vueRuntime)
  const filename = path.join(root, 'src/ruoyu.common/frontend/shared/components/data/EmendaWorkspace.vue')
  const { descriptor } = compiler.parse(fs.readFileSync(filename, 'utf8'))
  const script = compiler.compileScript(descriptor, { id: 'emenda' })
  const template = compiler.compileTemplate({ source: descriptor.template.content, filename, id: 'emenda', compilerOptions: { bindingMetadata: script.bindings } })
  assert.deepEqual(template.errors, [])
  const scope = vue.effectScope()
  function child(name) {
    // The native lightbox and zoom gestures run in emenda-gallery.browser.cjs.
    if (name === './ImagePreview.vue') return { __esModule: true, default: { render: () => null } }
    const childFile = path.resolve(path.dirname(filename), name)
    if (!name.endsWith('.vue')) return evaluate(fs.readFileSync(childFile + '.ts', 'utf8'), () => vueRuntime)
    const parsed = compiler.parse(fs.readFileSync(childFile, 'utf8')).descriptor
    const compiled = compiler.compileScript(parsed, { id: name, inlineTemplate: true })
    return evaluate(compiled.content, dependency => dependency === 'vue' ? vueRuntime : child(dependency))
  }
  const ui = scope.run(() => evaluate(script.content, name => name === 'vue' ? vueRuntime : name.endsWith('.vue') ? child(name) : composable).default.setup(props, { expose() {}, emit() {} }))
  const render = evaluate(template.code, () => vueRuntime).render
  return { props, ui, calls, timers, created, revoked, document, html: () => renderToString(vue.createSSRApp({ props: ['studentId', 'sessionKey', 'reviewer', 'fetcher'], setup: () => ui, render }, props)), dispose() { lifecycle.forEach(fn => fn()); scope.stop() } }
}
function routes(url, options, state = {}) {
  if (url.endsWith('/options')) return ok({ enabled: true, canUpload: true, canReview: true })
  if (/\/extractions\?/.test(url)) return ok([state.job || job()], { hasMore: false })
  if (/\/images\//.test(url) || /\/sources\//.test(url)) return new Response(new Blob(['png'], { type: 'image/png' }))
  if (/\/mistake\?/.test(url)) return ok({ id: 'item-q1', reviewStatus: state.reviewStatus || 1, rootCause: 'Tense' })
  if (/\/practices\?/.test(url)) return ok(state.practices || [])
  return ok(state.job || job())
}

test('disabled extraction shows learner unavailability without offering whole-image fallback', async () => {
  const p = page(() => ok({ enabled: false, canUpload: false, canReview: false }))
  await flush(); assert.equal(p.ui.visible.value, false); assert.equal(p.calls.length, 1)
  assert.match(await p.html(), /错题分析服务暂不可用/)
  assert.doesNotMatch(await p.html(), /type="file"|提交识题/)
  await p.ui.loadJobs(); await p.ui.upload(); assert.equal(p.calls.length, 1); p.dispose()
})

test('staff queue reports a failed list read outside the record dialog and clears it on refresh', async () => {
  let unavailable = true
  const p = page((url, options) => url.includes('/extractions?') && unavailable ? fail() : routes(url, options), { reviewer: true })
  await flush()
  assert.ok(p.ui.listError.value)
  assert.equal(p.ui.error.value, '')
  const queue = (await p.html()).split('<dialog')[0]
  assert.ok(queue.includes(p.ui.listError.value))
  assert.doesNotMatch(queue, /当前学生暂无新识题任务/)
  unavailable = false
  await p.ui.loadJobs()
  assert.equal(p.ui.listError.value, '')
  assert.equal(p.ui.jobs.value.length, 1)
  p.dispose()
})

test('multi-source one-question preserves exact part order and duplicate/HTML-looking numbers as text', async () => {
  const first = deferred(), j = job({ questions: [q('q1', '<img src=x onerror=alert(1)>'), q('q2', '<img src=x onerror=alert(1)>'), q('q3', null)] })
  const p = page((url, options) => url.includes('/q1/images/2/0?') ? first.promise : routes(url, options, { job: j }))
  await flush(); const opening = p.ui.openJob('job1'); await flush()
  assert.equal(p.ui.questions.value[0].images[0].sourceId, 's2')
  // Cards read the small display variant; the full crop is only fetched for the lightbox.
  assert.ok(p.ui.images.value['crop:2:q1:1@small'].url)
  assert.equal(p.ui.images.value['crop:2:q1:1'], undefined)
  assert.ok(p.calls.filter(call => call.url.includes('/images/2/')).every(call => call.url.endsWith('&size=small')))
  first.resolve(new Response(new Blob(['first'], { type: 'image/png' }))); await opening
  const html = await p.html(); assert.match(html, /&lt;img src=x onerror=alert\(1\)&gt;/); assert.doesNotMatch(html, /<img src=x/)
  assert.match(html, /题号 <span[^>]*>未知/); assert.equal((html.match(/class="question-number">&lt;img/g) || []).length, 2)
  assert.ok(html.indexOf(p.ui.images.value['crop:2:q1:0@small'].url) < html.indexOf(p.ui.images.value['crop:2:q1:1@small'].url))
  // The gallery shows the medium variant (strip thumbnails are covered by emenda-gallery.browser.cjs); originals wait for the viewer.
  assert.equal(p.calls.find(call => call.url.includes('/sources/'))?.url, '/api/emenda/extractions/job1/sources/s2?studentId=student-a&size=medium')
  assert.ok(p.calls.filter(call => call.url.includes('/sources/')).every(call => /&size=(medium|thumbnail)$/.test(call.url)))
  await flush()
  assert.ok(p.calls.every(call => !call.url.includes('never-navigate')))
  p.ui.close(); assert.equal(p.revoked.length, p.created.length); p.dispose()
})

test('summary follows visible subjects and only live incorrect questions fetch evidence', async () => {
  const entries = ['incorrect', 'correct', 'unknown', 'incorrect'].map((outcome, i) => {
    const view = q('entry' + i, '12')
    Object.assign(view.question, { outcome, subject: i === 1 ? 2 : 3, statement: 'statement-' + i })
    view.itemDeleted = i === 3
    return view
  })
  const p = page((url, options) => routes(url, options, { job: job({questions:entries}) }))
  await flush()
  await p.ui.openJob('job1')
  assert.deepEqual(Array.from(p.ui.mistakes.value, view => view.question.id), ['entry0'])
  assert.deepEqual([p.ui.correctCount.value, p.ui.unknownCount.value, p.ui.removedCount.value], [1, 1, 1])
  assert(p.calls.every(call => !/questions\/entry[123]\//.test(call.url)))
  p.ui.subjectFilter.value = 2
  assert.equal(p.ui.mistakes.value.length, 0)
  assert.equal(p.ui.visibleQuestions.value.length, 1)
  const html = await p.html()
  assert.doesNotMatch(html, /data-question-id=|statement-1/)
  assert.match(html, /该学科暂无识别出的错题/)
  p.dispose()
})

test('source and crop retries stay keyed to the requested source/version/index', async () => {
  const failed = new Set(['/sources/s2?', '/q1/images/2/0?'])
  const p = page((url, options) => { for (const key of failed) if (url.includes(key)) { failed.delete(key); return fail() } return routes(url, options) })
  await flush(); await p.ui.openJob('job1'); await p.ui.loadSource('s2'); assert.ok(p.ui.images.value['source:s2'].error)
  await p.ui.loadSource('s1'); const existing = p.ui.images.value['source:s1'].url
  await p.ui.loadSource('s2'); await p.ui.loadCrop('q1', 0)
  assert.ok(p.ui.images.value['source:s2'].url); assert.equal(p.ui.images.value['source:s1'].url, existing)
  assert.equal(p.calls.filter(call => call.url.includes('/q1/images/2/0?')).length, 2)
  assert.equal(p.calls.filter(call => call.url.includes('/q1/images/2/1?')).length, 1)
  p.dispose()
})

test('unchanged manual upload retry freezes selected student and ordered image bytes without setting multipart content type', async () => {
  const p = page((url, options) => options.method === 'POST' ? fail(409) : routes(url, options))
  await flush()
  const photos = [new File(['front bytes'], 'second.png', { type: 'image/png' }), new File(['back bytes'], 'first.jpg', { type: 'image/jpeg' })]
  const payload = async body => ({
    fields: Array.from(body.keys()), studentId: body.getAll('studentId'),
    images: await Promise.all(body.getAll('images').map(async file => ({ name: file.name, type: file.type, bytes: Array.from(new Uint8Array(await file.arrayBuffer())) }))),
  })
  p.ui.chooseFiles(photos)
  photos.reverse()
  await p.ui.upload(); await p.ui.upload()
  const writes = p.calls.filter(call => call.options.method === 'POST')
  assert.equal(writes.length, 2)
  const first = await payload(writes[0].options.body)
  assert.deepEqual(first.fields, ['studentId', 'images', 'images'])
  assert.deepEqual(first.studentId, ['student-a'])
  assert.deepEqual(first.images, [
    { name: 'second.png', type: 'image/png', bytes: Array.from(Buffer.from('front bytes')) },
    { name: 'first.jpg', type: 'image/jpeg', bytes: Array.from(Buffer.from('back bytes')) },
  ])
  assert.deepEqual(await payload(writes[1].options.body), first)
  assert.ok(writes.every(write => write.options.headers === undefined)); assert.match(p.ui.uploadError.value, /冲突/)
  p.ui.chooseFiles(photos); await p.ui.upload()
  assert.deepEqual((await payload(p.calls.at(-1).options.body)).images, [...first.images].reverse())
  p.dispose()
})

for (const stage of ['fetch', 'json']) test(`account change rejects stale upload ${stage}, progress and finally while a new upload is pending`, async () => {
  const old = deferred(), current = deferred()
  let writes = 0
  const p = page((url, options) => {
    if (options.method === 'POST') {
      if (++writes === 1) return stage === 'fetch' ? old.promise : { ok: true, status: 202, json: () => old.promise }
      return current.promise
    }
    return routes(url, options)
  })
  await flush()
  p.ui.chooseFiles([new File(['old account'], 'old.png', { type: 'image/png' })])
  const oldUpload = p.ui.upload()
  await flush()
  const oldRequest = p.calls.find(call => call.options.method === 'POST').options
  p.props.sessionKey = 'account-b:token-b'; await flush()
  assert.equal(oldRequest.signal.aborted, true)
  assert.equal(p.ui.files.value.length, 0)
  p.ui.chooseFiles([new File(['new account'], 'current.png', { type: 'image/png' })])
  const currentUpload = p.ui.upload()
  const currentRequest = p.calls.at(-1).options
  currentRequest.onUploadProgress(17)
  oldRequest.onUploadProgress(88)
  const staleJob = job({ id: 'old-account-admission', status: 'Queued' })
  old.resolve(stage === 'fetch' ? ok(staleJob, {}, 202) : { success: true, data: staleJob })
  await oldUpload
  assert.equal(p.ui.uploadPercent.value, 17)
  assert.equal(p.ui.uploading.value, true)
  assert.equal(p.ui.uploadError.value, '')
  assert.equal(p.ui.admission.value, null)
  assert.deepEqual(Array.from(p.ui.files.value, file => file.name), ['current.png'])
  assert.ok(p.ui.jobs.value.every(job => job.id !== staleJob.id))
  assert.equal(oldRequest.body.get('studentId'), 'student-a')
  assert.equal(await oldRequest.body.get('images').text(), 'old account')
  current.resolve(ok(job({ id: 'current-account-admission', status: 'Queued' }), {}, 202))
  await currentUpload
  assert.equal(p.ui.admission.value.id, 'current-account-admission')
  assert.equal(p.ui.admission.value.count, 1)
  assert.equal(p.ui.uploading.value, false)
  p.dispose()
})

test('read-only discovery preserves the workspace without permitting photo upload', async () => {
  const p = page((url, options) => url.endsWith('/options') ? ok({ enabled: true, canUpload: false, canReview: true }) : routes(url, options))
  await flush()
  assert.equal(p.ui.visible.value, true)
  p.ui.chooseFiles([new File(['page'], 'page.png', { type: 'image/png' })])
  await p.ui.upload()
  assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 0)
  assert.equal(p.ui.jobs.value.length, 1)
  p.dispose()
})

test('30 ordered exam photos create one job and an oversized selection preserves the draft', async () => {
  const response = deferred()
  const p = page((url, options) => options.method === 'POST' ? response.promise : routes(url, options))
  await flush()
  const photos = Array.from({ length: 30 }, (_, i) => new File(['page'], String(i + 1) + '.png', { type: 'image/png' }))
  p.ui.chooseFiles(photos)
  p.ui.chooseFiles([...photos, photos[0]])
  assert.match(p.ui.uploadError.value, /30/)
  assert.equal(p.ui.files.value.length, 30)
  const submitting = p.ui.upload()
  const request = p.calls.at(-1).options
  request.onUploadProgress(61)
  assert.equal(p.ui.uploadPercent.value, 61)
  request.onUploadProgress(100)
  assert.equal(p.ui.admission.value, null)
  await p.ui.upload()
  response.resolve(ok(job(), {}, 202))
  await submitting
  assert.equal(p.ui.admission.value.count, 30)
  const writes = p.calls.filter(call => call.options.method === 'POST')
  assert.equal(writes.length, 1)
  assert.equal(writes[0].url, '/api/emenda/extractions')
  assert.deepEqual(writes[0].options.body.getAll('images').map(file => file.name), photos.map(file => file.name))
  p.dispose()
})

test('one accepted set appears immediately, survives stale reads and advances in place without opening details', async () => {
  let records = []
  const firstRefresh = deferred()
  let reads = 0
  const p = page((url, options) => {
    if (options.method === 'POST') return ok(job({ id: 'exam', status: 'Queued' }), {}, 202)
    if (url.includes('/extractions?')) return ++reads === 2 ? firstRefresh.promise : ok(records)
    return routes(url, options)
  })
  await flush()
  p.ui.chooseFiles([new File(['a'], 'a.png', { type: 'image/png' })])
  await p.ui.upload()
  assert.equal(p.ui.jobs.value.length, 1)
  assert.equal(p.ui.jobs.value[0].status, 'Queued')
  assert.equal(p.ui.uploading.value, false)
  assert.equal(p.ui.selected.value, null)
  firstRefresh.resolve(ok([])); await flush()
  assert.equal(p.ui.jobs.value.length, 1)
  for (const status of ['Running', 'Succeeded']) {
    records = [job({ id: 'exam', status })]
    const [timer, callback] = [...p.timers.entries()][0]
    p.timers.delete(timer); callback(); await flush()
    assert.equal(p.ui.jobs.value.length, 1)
    assert.equal(p.ui.jobs.value[0].status, status)
  }
  assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 1)
  assert.equal(p.calls.filter(call => call.url.includes('/exam?')).length, 0)
  assert.equal(p.timers.size, 0); p.dispose()
})

for (const view of ['list', 'detail']) test(`returning to the learner ${view} reads a long-running job once after polling expires`, async () => {
  const running = job({ status: 'Running', questions: [] }), finished = job({ questions: [] })
  const response = deferred()
  let resume = false
  const p = page((url, options) => resume ? response.promise : routes(url, options, { job: running }))
  await flush()
  if (view === 'detail') await p.ui.openJob(running.id)
  for (let round = 0; round < 30; round++) {
    for (const [id, callback] of [...p.timers]) { p.timers.delete(id); callback() }
    await flush()
  }
  assert.equal(p.timers.size, 0)
  const before = p.calls.length
  const changeVisibility = value => { p.document.visibilityState = value; p.document.dispatchEvent(new Event('visibilitychange')) }
  resume = true
  changeVisibility('hidden')
  assert.equal(p.calls.length, before)
  changeVisibility('visible')
  changeVisibility('hidden')
  changeVisibility('visible')
  const reads = p.calls.slice(before)
  assert.equal(reads.length, 1)
  assert.equal(reads[0].url, view === 'detail' ? '/api/emenda/extractions/job1?studentId=student-a' : '/api/emenda/extractions?studentId=student-a&page=1')
  assert.equal(reads[0].options.method ?? 'GET', 'GET')
  response.resolve(ok(view === 'detail' ? finished : [finished]))
  await flush()
  assert.equal(p.ui.jobs.value[0].status, 'Succeeded')
  if (view === 'detail') assert.equal(p.ui.selected.value.status, 'Succeeded')
  assert.equal(p.ui.notice.value, '')
  changeVisibility('hidden')
  changeVisibility('visible')
  assert.equal(p.calls.length, before + 1)
  p.dispose()
  assert.equal(require('node:events').getEventListeners(p.document, 'visibilitychange').length, 0)
})

test('late discovery JSON and finally cannot overwrite a new student/session', async () => {
  const late = deferred(), nextList = deferred(); let discovery = 0
  const p = page((url, options) => {
    if (url.endsWith('/options')) return ++discovery === 1 ? { ok: true, status: 200, json: () => late.promise } : ok({ enabled: true, canUpload: true, canReview: false })
    if (url.includes('student-b')) return nextList.promise
    return routes(url, options)
  })
  await flush(); const oldSignal = p.calls[0].options.signal; p.props.studentId = 'student-b'; p.props.sessionKey = 'account-b:token-b'; await flush()
  assert.equal(oldSignal.aborted, true); late.resolve({ success: true, data: { enabled: false } }); await flush()
  assert.equal(p.ui.visible.value, true); assert.equal(p.ui.listing.value, true)
  nextList.resolve(ok([job({ studentId: 'student-b', id: 'job-b' })])); await flush(); assert.equal(p.ui.jobs.value[0].id, 'job-b')
  p.dispose()
})

test('student/session switch discards pending detail JSON and late blobs, including old finally', async () => {
  const lateDetail = deferred(), lateBlob = deferred(), secondDetail = deferred()
  const p = page((url, options) => {
    if (url.includes('/job-old?')) return { ok: true, status: 200, json: () => lateDetail.promise }
    if (url.includes('/job-next?')) return secondDetail.promise
    if (url.includes('/sources/s2?')) return { ok: true, status: 200, blob: () => lateBlob.promise }
    return routes(url, options)
  })
  await flush(); await p.ui.openJob('job1'); const blobRequest = p.ui.loadSource('s2'); await flush()
  const oldDetail = p.ui.openJob('job-old'); await flush(); const oldSignal = p.calls.find(call => call.url.includes('/job-old?')).options.signal
  p.props.studentId = 'student-b'; p.props.sessionKey = 'account-b'; await flush()
  const newDetail = p.ui.openJob('job-next'); await flush(); assert.equal(p.ui.detailLoading.value, true)
  lateDetail.resolve({ success: true, data: job({ id: 'job-old' }) }); lateBlob.resolve(new Blob(['late'], { type: 'image/png' })); await oldDetail; await blobRequest
  assert.equal(oldSignal.aborted, true); assert.equal(p.ui.selected.value, null); assert.equal(p.ui.detailLoading.value, true)
  secondDetail.resolve(ok(job({ id: 'job-next', studentId: 'student-b', questions: [] }))); await newDetail
  assert.equal(p.ui.selected.value.id, 'job-next'); assert.equal(p.created.length, p.revoked.length); p.dispose()
})

for (const reviewer of [false, true]) test(`history displays records without requesting retired snapshots (staff=${reviewer})`, async () => {
  const historical = { version: 1, requestKey: 'history-request', actor: '<script>actor</script>', reason: 'Reframed question', model: 'analysis-model', createdAt: '2026-11-01T08:00:00Z' }
  const p = page((url, options) => routes(url, options, { job: job({ versions: [historical, { version: 2 }] }) }), { reviewer })
  await flush(); await p.ui.openJob('job1')
  const original = p.ui.questions.value[0], before = p.calls.length
  await p.ui.selectVersion(1)
  assert.equal(p.ui.currentVersion.value, false)
  assert.equal(p.ui.questions.value.length, 0)
  assert.equal(p.ui.error.value, '')
  assert.equal(p.calls.length, before)
  const html = await p.html()
  for (const label of ['版本变更记录', 'Reframed question', 'analysis-model', 'history-request', '返回当前版本']) assert.ok(html.includes(label))
  assert.ok(html.includes('&lt;script&gt;actor&lt;/script&gt;'))
  assert.ok(!html.includes('正在查看历史识别快照'))
  await p.ui.review(original, 2); await p.ui.addPractice(original)
  assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 0)
  await p.ui.selectVersion(99)
  assert.equal(p.ui.version.value, 1)
  await p.ui.selectVersion(2)
  assert.equal(p.ui.currentVersion.value, true)
  assert.equal(p.ui.questions.value[0].question.id, original.question.id)
  assert.ok(!p.calls.some(call => call.url.includes('/versions/')))
  p.ui.close(); assert.equal(p.ui.selected.value, null); p.dispose()
})

for (const reviewer of [true, false]) test(`authorized portal confirms once (staff=${reviewer}) without returning the question`, async () => {
  const state = { reviewStatus: 1 }
  const p = page((url, options) => {
    if (options.method === 'POST') {
      const body = JSON.parse(options.body)
      if (state.reviewStatus !== 1 || body.expectedVersion !== 2) return fail(409, 'CONFLICT')
      state.reviewStatus = body.reviewStatus; return ok({ success: true })
    }
    return routes(url, options, state)
  }, { reviewer })
  await flush(); await p.ui.openJob('job1'); assert.ok(p.calls.every(call => call.url.startsWith(reviewer ? 'api/emenda/' : '/api/emenda/')))
  const view = p.ui.questions.value[0]
  assert.match(await p.html(), /确认错题/)
  assert.doesNotMatch(await p.html(), /退回此题|整组重交/)
  p.ui.roots.value.q1 = 'Tense evidence'; await p.ui.review(view)
  assert.equal(p.ui.items.value.q1.reviewStatus, 2)
  await p.ui.review(view)
  const writes = p.calls.filter(call => call.options.method === 'POST')
  assert.equal(writes.length, 1)
  assert.deepEqual(JSON.parse(writes[0].options.body), { expectedVersion: 2, reviewStatus: 2, rootCause: 'Tense evidence', returnReason: null })
  await p.ui.upload(); await p.ui.retry(); assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 1)
  assert.doesNotMatch(await p.html(), />确认错题<|退回此题/); p.dispose()
})

test('legacy options never submit unimplemented adjustment APIs or learner confirmation', async () => {
  const p = page((url, options) => url.endsWith('/options') ? ok({ enabled:true, canUpload:true, canReview:false }) : routes(url, options))
  await flush(); await p.ui.openJob('job1')
  for (const kind of ['suggest', 'apply', 'recrop', 'not-mistake', 'request-images', 'append-images']) await p.ui.adjust('q1', { kind })
  await p.ui.review(p.ui.questions.value[0])
  assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 0)
  assert.match(await p.html(), /当前门户尚未开放确认操作/); p.dispose()
})

test('staff crop entries require original access and revision capability, with at most 32 saved parts', async () => {
  const view = q()
  view.question.regions = Array.from({ length:32 }, () => ({sourceId:'s2',x0:0,y0:0,x1:1,y1:1}))
  view.images = view.question.regions.map(() => ({sourceId:'s2'}))
  const data = job({ questions:[view] })
  const p = page((url, options) => url.endsWith('/options')
    ? ok({enabled:true,canReadOriginals:false,canReviseQuestion:true})
    : routes(url, options, {job:data}), {reviewer:true})
  await flush(); await p.ui.openJob('job1')
  assert.doesNotMatch(await p.html(), /class="crop-link"|class="add-crop"/)
  p.ui.options.value.canReadOriginals = true
  p.ui.options.value.canReviseQuestion = false
  assert.doesNotMatch(await p.html(), /class="crop-link"|class="add-crop"/)
  p.ui.options.value.canReviseQuestion = true
  const html = await p.html()
  assert.match(html, /修改第 32 张裁图/)
  assert.match(html, /class="add-crop" disabled[^>]*>已达 32 张裁图上限/)
  p.dispose()
})

test('zero-item upload can propose without committing, but not from history', async () => {
  const empty = job({ questions: [] })
  const p = page((url, options) => url.endsWith('/options') ? ok({ enabled:true, canSuggest:true })
    : options.method === 'POST' ? ok({ id:'draft', expectedVersion:2, changes:[] }) : routes(url, options, { job:empty }))
  await flush(); await p.ui.openJob('job1')
  assert.match(await p.html(), /本次没有可展示的错题/)
  const suggestion = await p.ui.adjust(null, { kind:'suggest', scope:'location', instruction:'原图右下角漏题' })
  assert.equal(suggestion.id, 'draft'); assert.equal(p.ui.selected.value.version, 2)
  await p.ui.selectVersion(1); await p.ui.adjust(null, { kind:'apply', suggestionId:'draft', regions:[] })
  assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 1); p.dispose()
})

test('single-question proposal cannot include an edit to another question', async () => {
  const p = page((url, options) => url.endsWith('/options') ? ok({ enabled:true, canSuggest:true })
    : options.method === 'POST' ? ok({ id:'draft', expectedVersion:2, changes:[{ questionId:'other', summary:'unrelated change', regions:[] }] })
      : routes(url, options))
  await flush(); await p.ui.openJob('job1')
  assert.equal(await p.ui.adjust('q1', { kind:'suggest', scope:'question', instruction:'Adjust the first crop' }), undefined)
  assert.ok(p.ui.error.value); assert.equal(p.ui.selected.value.version, 2); p.dispose()
})

test('supplement attaches files to the selected question and version, not to a new extraction', async () => {
  const p = page((url, options) => url.endsWith('/options') ? ok({ enabled:true, canSupplement:true })
    : options.method === 'POST' ? ok({ success:true }) : routes(url, options))
  await flush(); await p.ui.openJob('job1')
  await p.ui.adjust('q1', { kind:'append-images', files:[new File(['x'], 'extra.png', { type:'image/png' })] })
  const writes = p.calls.filter(call => call.options.method === 'POST')
  assert.equal(writes.length, 1); assert.match(writes[0].url, /questions\/q1\/append-images\?studentId=student-a/)
  assert.equal(writes[0].options.body.get('expectedVersion'), '2'); assert.equal(writes[0].options.body.get('images').name, 'extra.png')
  assert.equal(p.ui.items.value.q1.reviewStatus, 1); p.dispose()
})

test('mixed-subject job sends only the selected question crop; stale save does not confirm or replace the upload', async () => {
  const mixed = job({ questions: [q(), { ...q('q2'), question: { ...q('q2').question, subject: 2 } }] })
  const p = page((url, options) => url.endsWith('/options') ? ok({ enabled:true, canReviseQuestion:true })
    : options.method === 'POST' ? fail(409, 'CONFLICT') : routes(url, options, { job:mixed }))
  await flush(); await p.ui.openJob('job1')
  p.ui.subjectFilter.value = 2
  assert.equal(p.ui.visibleQuestions.value.length, 1); assert.equal(p.ui.visibleQuestions.value[0].question.id, 'q2')
  const regions = [{sourceId:'s2', x0:.1, y0:0, x1:1, y1:.9}]
  await p.ui.adjust('q2', { kind:'recrop', regions })
  const writes = p.calls.filter(call => call.options.method === 'POST')
  assert.equal(writes.length, 1); assert.ok(writes[0].url.includes('/job1/questions/q2/recrop?'))
  const { requestKey, ...change } = JSON.parse(writes[0].options.body)
  assert.match(requestKey, /^[0-9a-f-]{36}$/)
  assert.deepEqual(change, { kind:'recrop', regions, expectedVersion:2 })
  assert.match(p.ui.error.value, /冲突/); assert.equal(p.ui.items.value.q1.reviewStatus, 1)
  assert.equal(p.ui.selected.value.questions.length, 2); p.dispose()
})

test('review requires a positive displayed current version and sends it without refreshing', async () => {
  const p = page((url, options) => options.method === 'POST' ? fail(409, 'CONFLICT') : routes(url, options), { reviewer: true })
  await flush(); await p.ui.openJob('job1'); const view = p.ui.questions.value[0]
  p.ui.version.value = 0; p.ui.selected.value.version = 0
  await p.ui.review(view, 2); assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 0)
  p.ui.version.value = 1; p.ui.selected.value.version = 2
  await p.ui.review(view, 2); assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 0)
  p.ui.version.value = 2
  await p.ui.review(view, 2)
  assert.equal(JSON.parse(p.calls.find(call => call.options.method === 'POST').options.body).expectedVersion, 2)
  assert.equal(p.ui.notice.value, ''); assert.equal(p.ui.items.value.q1.reviewStatus, 1); assert.notEqual(p.ui.error.value, '')
  p.dispose()
})

for (const pending of ['item', 'history']) for (const timing of ['during', 'after']) test(`late same-detail ${pending} reload ${timing} a review cannot overwrite its state`, async () => {
  const late = deferred(), write = deferred(); let delaying = false, saved = false
  const p = page((url, options) => {
    if (options.method === 'POST') return write.promise.then(() => { saved = true; return ok({ success: true }) })
    if (url.includes('/mistake?')) {
      if (delaying && pending === 'item') { delaying = false; return late.promise }
      return ok({ id: 'item-q1', reviewStatus: saved ? 2 : 1, rootCause: saved ? 'Saved root' : 'Old root' })
    }
    if (url.includes('/practices?')) {
      if (delaying && pending === 'history') { delaying = false; return late.promise }
      return ok(saved ? [{ id: 'saved-practice', studentAnswer: 'B', isCorrect: false }] : [])
    }
    return routes(url, options)
  }, { reviewer: true })
  await flush(); await p.ui.openJob('job1'); const view = p.ui.questions.value[0]
  delaying = true; const reload = p.ui.loadItem(view); await flush()
  const reviewing = p.ui.review(view, 2); await flush()
  if (timing === 'after') {
    write.resolve(); await reviewing
    p.ui.roots.value.q1 = 'New unsaved draft'
  }
  late.resolve(pending === 'item' ? ok({ id: 'item-q1', reviewStatus: 3, rootCause: 'Obsolete root' }) : ok([{ id: 'obsolete-practice' }]))
  await reload
  if (timing === 'during') {
    assert.equal(p.ui.items.value.q1.reviewStatus, 1); assert.equal(p.ui.roots.value.q1, 'Old root'); assert.deepEqual(Array.from(p.ui.practices.value.q1), [])
    write.resolve(); await reviewing
  }
  assert.equal(p.ui.items.value.q1.reviewStatus, 2)
  assert.equal(p.ui.roots.value.q1, timing === 'after' ? 'New unsaved draft' : 'Saved root')
  assert.equal(p.ui.practices.value.q1[0].id, 'saved-practice')
  p.dispose()
})

test('practice requires teacher confirmation and explicit self-report, then lists actual saved history', async () => {
  const state = { reviewStatus: 1, practices: [] }
  const p = page((url, options) => {
    if (options.method === 'POST') { const body = JSON.parse(options.body); const practice = { id: 'practice1', ...body, practiceDate: '2026-11-01T09:00:00Z' }; state.practices = [practice]; return ok(practice) }
    return routes(url, options, state)
  })
  await flush(); await p.ui.openJob('job1'); const view = p.ui.questions.value[0]
  p.ui.answers.value.q1 = 'B'; p.ui.correctness.value.q1 = 'true'; await p.ui.addPractice(view)
  assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 0)
  state.reviewStatus = 2; await p.ui.loadItem(view)
  assert.doesNotMatch(await p.html(), /本次文字订正|调整这道题/)
  p.ui.toggleConfirmed(view.question.id)
  p.ui.correctness.value.q1 = ''; await p.ui.addPractice(view)
  assert.match(p.ui.error.value, /明确选择/); p.ui.correctness.value.q1 = 'false'; await p.ui.addPractice(view)
  const write = p.calls.find(call => call.options.method === 'POST'); assert.deepEqual(JSON.parse(write.options.body), { studentAnswer: 'B', isCorrect: false, comments: null })
  assert.equal(p.ui.practices.value.q1[0].isCorrect, false); assert.match(await p.html(), /自评仍未订正正确/); assert.equal(p.ui.correctness.value.q1, '')
  p.dispose()
})

test('inner review failure is not reported as saved and writes are not automatically replayed', async () => {
  const p = page((url, options) => options.method === 'POST' ? ok({ success: false }) : routes(url, options), { reviewer: true })
  await flush(); await p.ui.openJob('job1'); await p.ui.review(p.ui.questions.value[0], 2)
  assert.equal(p.ui.notice.value, ''); assert.match(p.ui.error.value, /暂不可用/); assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 1); p.dispose()
})

test('failed job retry is explicit and retains requestKey after uncertain failure', async () => {
  const p = page((url, options) => options.method === 'POST' ? fail() : routes(url, options, { job: job({ status: 'Failed' }) }))
  await flush(); await p.ui.openJob('job1'); assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 0)
  await p.ui.retry(); await p.ui.retry(); const writes = p.calls.filter(call => call.options.method === 'POST')
  assert.equal(writes.length, 2); assert.deepEqual(JSON.parse(writes[0].options.body), JSON.parse(writes[1].options.body)); p.dispose()
})

test('closing upload or logout aborts admission and discards its late response', async () => {
  const admission = deferred()
  const p = page((url, options) => options.method === 'POST' ? admission.promise : routes(url, options))
  await flush(); p.ui.chooseFiles([new File(['a'], 'a.png', { type: 'image/png' })]); const request = p.ui.upload(); await flush()
  const signal = p.calls.find(call => call.options.method === 'POST').options.signal
  p.ui.close(); p.props.sessionKey = ''; await flush(); assert.equal(signal.aborted, true)
  admission.resolve(ok(job(), {}, 202)); await request
  assert.equal(p.ui.selected.value, null); assert.equal(p.ui.notice.value, ''); assert.equal(p.ui.uploading.value, false); assert.equal(p.ui.visible.value, false); p.dispose()
})

test('browser fixture rejects stale versions and repeated reviews of either terminal status', async () => {
  const { server, state } = require('./emenda-fixture.cjs').createFixture()
  const previousStatus = state.reviewStatus
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const url = `http://127.0.0.1:${server.address().port}/teacher/api/emenda/extractions/sample-job/questions/q1/review`
  try {
    for (const reviewStatus of [2, 3]) {
      state.reviewStatus = 1
      const stale = await fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ expectedVersion: 1, reviewStatus }) })
      assert.equal(stale.status, 409); assert.equal(state.reviewStatus, 1)
      const accepted = await fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ expectedVersion: 2, reviewStatus }) })
      assert.equal(accepted.status, 200); assert.equal(state.reviewStatus, reviewStatus)
      const repeated = await fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ expectedVersion: 2, reviewStatus: reviewStatus === 2 ? 3 : 2 }) })
      assert.equal(repeated.status, 409); assert.equal(state.reviewStatus, reviewStatus)
    }
  } finally {
    state.reviewStatus = previousStatus
    await new Promise(resolve => server.close(resolve))
  }
})
