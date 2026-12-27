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
const { withImageLinks } = require('./emenda-fixture.cjs')
const job = (extra = {}) => withImageLinks({ id: 'job1', studentId: 'student-a', grade: 8, status: 'Succeeded', version: 2, errorCode: null, createdAt: '2026-11-01T08:00:00Z', updatedAt: '2026-11-01T08:00:00Z', sources: [{ id: 's2' }, { id: 's1' }], questions: [q()], ...extra })
function page(handler, extra = {}) {
  const calls = [], lifecycle = [], timers = new Map(), created = [], revoked = []
  const document = Object.assign(new EventTarget(), { visibilityState: 'visible' })
  let timer = 0
  const props = vue.reactive({ studentId: 'student-a', sessionKey: 'account-a:token-a', reviewer: false, fetcher: async (url, options = {}) => { calls.push({ url, options }); return handler(url, options, calls) }, ...extra })
  const context = vm.createContext({ document, AbortController, Response, Blob, File, FormData, Uint8Array, crypto: require('node:crypto').webcrypto, Date, console, URL: { createObjectURL(blob) { const url = 'blob:fixture-' + created.length; created.push({ url, blob }); return url }, revokeObjectURL(url) { revoked.push(url) } }, window: { setTimeout(fn) { timers.set(++timer, fn); return timer } }, clearTimeout(id) { timers.delete(id) } })
  const vueRuntime = { ...vue, onMounted: fn => fn(), onUnmounted: fn => lifecycle.push(fn) }
  function evaluate(source, requireModule) { const exports = {}; vm.runInContext(`(function(require,exports){${ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText}\n})`, context)(requireModule, exports); return exports }
  const composablePath = path.join(root, 'src/ruoyu.common/frontend/shared/composables/useEmendaWorkspace.ts')
  const uploader = evaluate(fs.readFileSync(path.join(path.dirname(composablePath), 'worksheetPages.ts'), 'utf8'))
  const composable = evaluate(fs.readFileSync(composablePath, 'utf8'), name => name === 'vue' ? vueRuntime : uploader)
  const filename = path.join(root, 'src/ruoyu.common/frontend/shared/components/data/EmendaWorkspace.vue')
  const { descriptor } = compiler.parse(fs.readFileSync(filename, 'utf8'))
  const script = compiler.compileScript(descriptor, { id: 'emenda' })
  const template = compiler.compileTemplate({ source: descriptor.template.content, filename, id: 'emenda', compilerOptions: { bindingMetadata: script.bindings } })
  assert.deepEqual(template.errors, [])
  const scope = vue.effectScope()
  function child(name) {
    // The native lightbox and zoom gestures run in emenda-gallery.browser.cjs.
    if (/\/MistakeImage\.vue$/.test(name)) return { __esModule:true, default:{ inheritAttrs:false, setup:(_, {attrs}) => () => vue.h('img', attrs) } }
    if (name === './ImagePreview.vue') return { __esModule: true, default: { render: () => null } }
    const childFile = name.startsWith('@shared/')
      ? path.resolve(root, 'src/ruoyu.common/frontend/shared', name.slice('@shared/'.length))
      : path.resolve(path.dirname(filename), name)
    if (!name.endsWith('.vue')) return evaluate(fs.readFileSync(childFile + '.ts', 'utf8'), inner => inner === 'vue' ? vueRuntime : evaluate(fs.readFileSync(path.join(path.dirname(childFile), inner + '.ts'), 'utf8'), () => vueRuntime))
    const parsed = compiler.parse(fs.readFileSync(childFile, 'utf8')).descriptor
    const compiled = compiler.compileScript(parsed, { id: name, inlineTemplate: true })
    return evaluate(compiled.content, dependency => dependency === 'vue' ? vueRuntime : child(dependency))
  }
  const ui = scope.run(() => evaluate(script.content, name => name === 'vue' ? vueRuntime : name.endsWith('.vue') || /\/(dateTime|record)$/.test(name) ? child(name) : composable).default.setup(props, { expose() {}, emit() {} }))
  const render = evaluate(template.code, () => vueRuntime).render
  return { props, ui, calls, timers, created, revoked, document, html: () => renderToString(vue.createSSRApp({ props: ['studentId', 'sessionKey', 'reviewer', 'fetcher'], setup: () => ui, render }, props)), dispose() { lifecycle.forEach(fn => fn()); scope.stop() } }
}
function routes(url, options, state = {}) {
  if (url.endsWith('/worksheet-pages/policy')) return ok({ maxUploadBytes: 15728640, maxInputEdge: 16384, maxInputPixels: 48000000, targetEdge: 8192, targetPixels: 16000000 })
  if (url.endsWith('/worksheet-pages')) return ok({ imageId: options.body.name })
  if (url.endsWith('/options')) return ok({ enabled: true, canUpload: true, canReview: true })
  if (/\/extractions\?/.test(url)) return ok([state.job || job()], { hasMore: false })
  if (/\/images\//.test(url) || /\/sources\//.test(url)) return new Response(new Blob(['png'], { type: 'image/png' }))
  if (/\/mistake\?/.test(url)) return ok({ id: 'item-q1', reviewStatus: state.reviewStatus || 1, rootCause: 'Tense' })
  return ok(state.job || job())
}

test('disabled extraction shows learner unavailability without offering whole-image fallback', async () => {
  const p = page(() => ok({ enabled: false, canUpload: false, canReview: false }))
  await flush(); assert.equal(p.ui.visible.value, false); assert.equal(p.calls.length, 1)
  assert.match(await p.html(), /错题资料暂不可用/)
  assert.doesNotMatch(await p.html(), /type="file"|提交识题/)
  await p.ui.loadJobs(); await p.ui.upload(); assert.equal(p.calls.length, 1); p.dispose()
})

test('staff list failures stay separate from detail errors and clear on refresh', async () => {
  let unavailable = true
  const p = page((url, options) => url.includes('/extractions?') && unavailable ? fail() : routes(url, options), { reviewer: true })
  await flush()
  assert.ok(p.ui.listError.value)
  assert.equal(p.ui.error.value, '')
  unavailable = false
  await p.ui.loadJobs()
  assert.equal(p.ui.listError.value, '')
  assert.equal(p.ui.jobs.value.length, 1)
  p.dispose()
})

for (const reviewer of [true, false]) test(`waits for an available detail before exposing questions and reads reviews once (staff=${reviewer})`, async () => {
  const detail = deferred(), reviews = deferred(), listed = job({questions:[q(), q('q2')]})
  const p = page((url, options) => {
    if (url.endsWith('/options')) return ok({ enabled:true, canReview:true, canReadReviewBatch:true })
    if (url.includes('/reviews?')) return reviews.promise
    if (url.includes('/job1?')) return detail.promise
    return routes(url, options, { job:listed })
  }, { reviewer })
  await flush()
  p.ui.showDetail('job1')
  const preview = await p.html()
  assert.doesNotMatch(preview, /Choose the answer|data-question-id="q2"/)
  assert.doesNotMatch(preview, />\s*确认\s*</)
  assert.ok(!p.calls.some(c => /\/(reviews|images|sources|mistake)[/?]/.test(c.url)))
  detail.resolve(ok(job({ questions:[q('q2')] }))); await flush()
  assert.doesNotMatch(await p.html(), /data-question-id="q1"/)
  assert.equal(p.calls.filter(c => c.url.includes('/reviews?studentId=student-a&version=2')).length, 1)
  reviews.resolve(ok({ q2:{id:'item-q2', reviewStatus:2, rootCause:'Fixture'}, foreign:{id:'foreign',reviewStatus:1} }))
  await flush()
  assert.match(await p.html(), /已确认/)
  assert.equal(p.ui.items.value.foreign, undefined)
  assert.ok(!p.calls.some(c => /\/(images|sources|mistake)[/?]/.test(c.url)))
  p.dispose()
})

test('multi-source one-question preserves exact part order and duplicate/HTML-looking numbers as text', async () => {
  const first = deferred(), j = job({ questions: [q('q1', '<img src=x onerror=alert(1)>'), q('q2', '<img src=x onerror=alert(1)>'), q('q3', null)] })
  const p = page((url, options) => url.includes('/q1/images/2/0?') ? first.promise : routes(url, options, { job: j }))
  await flush(); const opening = p.ui.openJob('job1'); await flush()
  assert.equal(p.ui.reviewQuestions.value[0].images[0].sourceId, 's2')
  assert.equal(p.calls.filter(call => call.url.includes('/images/')).length, 0)
  const loading = p.ui.loadCrop('q1', 0)
  await p.ui.loadCrop('q1', 1)
  first.resolve(new Response(new Blob(['first'], { type: 'image/png' })))
  await Promise.all([opening, loading])
  const html = await p.html(); assert.match(html, /&lt;img src=x onerror=alert\(1\)&gt;/); assert.doesNotMatch(html, /<img src=x/)
  assert.match(html, /class="question-number">题号未知</); assert.equal((html.match(/class="question-number">第 &lt;img/g) || []).length, 2)
  assert.ok(html.indexOf(p.ui.images.value['crop:2:q1:0@detailUrl'].url) < html.indexOf(p.ui.images.value['crop:2:q1:1@detailUrl'].url))
  assert.ok(!p.calls.some(call => call.url.includes('/sources/')))
  await flush()
  assert.ok(p.calls.every(call => !call.url.includes('never-navigate')))
  p.ui.close(); assert.equal(p.revoked.length, p.created.length); p.dispose()
})

test('mistakes, including questions the AI could not judge, are listed and the header uses the supplied summary', async () => {
  const entries = ['incorrect', 'correct', 'unknown', 'incorrect'].map((outcome, i) => {
    const view = q('entry' + i, '12')
    Object.assign(view.question, { outcome, subject: i === 1 ? 2 : 3, statement: 'statement-' + i })
    view.itemDeleted = i === 3
    return view
  })
  const p = page((url, options) => routes(url, options, { job: job({questions:entries, summary:{total:20, incorrect:2}}) }))
  await flush()
  await p.ui.openJob('job1')
  // Both questions have the same review actions and distinct judgments.
  assert.deepEqual(Array.from(p.ui.reviewQuestions.value, view => view.question.id), ['entry0', 'entry2'])
  assert(p.calls.every(call => !/questions\/entry[13]\//.test(call.url)))
  const html = await p.html()
  assert.match(html, /data-question-id="entry0"/)
  assert.match(html, /data-question-id="entry2"/)
  assert.doesNotMatch(html, /待判定|待核对|待审核/)
  assert.match(html, /识别 <b>20<\/b> 题 · 收录 <b>2<\/b> 题/)
  assert.match(html, /判错 1/)
  assert.match(html, /待核实 1/)
  assert.doesNotMatch(html, /statement-[13]/)
  p.dispose()
})

test('a question the AI could not judge offers the same removal, adjustment and confirmation as an incorrect one', async () => {
  const uncertain = q()
  Object.assign(uncertain.question, { outcome: 'unknown', studentAnswer: null, evidence: '' })
  const p = page((url, options) => url.endsWith('/options')
    ? ok({ enabled: true, canReview: true, canRemoveMistake: true, canAdjustQuestion: true })
    : routes(url, options, { job: job({ questions: [uncertain] }) }))
  await flush(); await p.ui.openJob('job1')
  const html = await p.html()
  assert.match(html, /class="remove-mistake"/)
  assert.match(html, /class="adjust-trigger"/)
  assert.match(html, />\s*确认\s*</)
  assert.match(html, />移除<\/button>/)
  assert.match(html, /错因：Tense/)
  assert.doesNotMatch(html, /核对错因|<textarea/)
  p.dispose()
})

test('teacher keeps all originals and never renders or fetches a foreign candidate from a mixed response', async () => {
  const math = q('math'), english = q('english')
  math.question.subject = 2
  math.question.grade = 7
  const mixed = job({questions: [math, english]})
  const p = page((url, options) => url.endsWith('/options')
    ? ok({enabled: true, canReview: true, canReadOriginals: true, canRemoveMistake: true, reviewSubjects: [2]})
    : routes(url, options, {job: mixed}), {reviewer: true})
  await flush()
  await p.ui.openJob('job1')
  const html = await p.html()
  assert.match(html, /aria-label="原图"/)
  assert.match(html, /data-subject="math"/); assert.match(html, /class="subject-chip">数学<\/span>\s+<span class="grade">初一</)
  assert.match(html, />\s*确认\s*</)
  assert.doesNotMatch(html, /data-question-id="english"|仅查看/)
  assert(!p.calls.some(call => call.url.includes('/english/images/')))
  assert(!p.calls.some(call => call.url.includes('/english/mistake?')))
  await p.ui.review(english)
  await p.ui.removeMistake('english')
  assert(!p.calls.some(call => call.options.method === 'POST'))
  p.dispose()
})

test('source and crop retries stay keyed to the requested source/version/index', async () => {
  const failed = new Set(['/sources/s2?', '/q1/images/2/0?'])
  const p = page((url, options) => { for (const key of failed) if (url.includes(key)) { failed.delete(key); return fail() } return routes(url, options) })
  await flush(); await p.ui.openJob('job1'); await p.ui.loadSource('s2'); assert.ok(p.ui.images.value['source:s2@detailUrl'].error)
  await p.ui.loadSource('s1'); const existing = p.ui.images.value['source:s1@detailUrl'].url
  await p.ui.loadCrop('q1', 0); assert.ok(p.ui.images.value['crop:2:q1:0@detailUrl'].error)
  await p.ui.loadSource('s2'); await p.ui.loadCrop('q1', 0)
  assert.ok(p.ui.images.value['source:s2@detailUrl'].url); assert.equal(p.ui.images.value['source:s1@detailUrl'].url, existing)
  assert.equal(p.calls.filter(call => call.url.includes('/q1/images/2/0?')).length, 2)
  assert.equal(p.calls.filter(call => call.url.includes('/q1/images/2/1?')).length, 0)
  p.dispose()
})

test('a failed page retries independently and reordered receipts publish one manifest', async () => {
  const photos = ['front.png', 'back.png'].map(name => new File([name], name, { type: 'image/png' }))
  let failSecond = true
  const p = page((url, options) => {
    if (options.body === photos[1] && failSecond) { failSecond = false; return fail(503) }
    if (options.method === 'POST') return fail(409)
    return routes(url, options)
  })
  await flush()
  p.ui.chooseFiles(photos)
  await p.ui.upload()
  assert.equal(p.calls.filter(c => c.options.method === 'POST').length, 0)
  await p.ui.upload()
  assert.deepEqual(p.calls.filter(c => c.options.method === 'PUT').map(c => c.options.body.name),
    ['front.png', 'back.png', 'back.png'])
  assert.deepEqual(JSON.parse(p.calls.at(-1).options.body).pages, photos.map(f => f.name))
  p.ui.chooseFiles([...photos].reverse())
  await p.ui.upload()
  assert.deepEqual(JSON.parse(p.calls.at(-1).options.body).pages, ['back.png', 'front.png'])
  assert.equal(p.calls.filter(c => c.options.method === 'PUT').length, 3)
  p.dispose()
})

test('local decoder failure falls back within bounds and identifies an oversized original', async () => {
  const policy = { maxUploadBytes: 5, maxInputEdge: 100, maxInputPixels: 10000, targetEdge: 50, targetPixels: 2500 }
  const p = page((url, options) => url.endsWith('/policy') ? ok(policy) : routes(url, options))
  await flush()
  const files = ['small', 'excess'].map(name => new File([name], name + '.jpg', { type: 'image/jpeg' }))
  p.ui.chooseFiles(files)
  await p.ui.upload()
  assert.deepEqual(p.calls.filter(c => c.options.method === 'PUT').map(c => c.options.body), [files[0]])
  assert.match(p.ui.uploadError.value, /第 2 张（excess.jpg）.*6 字节.*5 字节/)
  p.dispose()
})

test('a tightened policy refreshes only the rejected page and keeps the earlier receipt', async () => {
  let reads = 0, writes = 0
  const p = page((url, options) => {
    if (url.endsWith('/policy')) return ok({ maxUploadBytes: ++reads === 1 ? 100 : 50,
      maxInputEdge: 100, maxInputPixels: 10000, targetEdge: 80, targetPixels: 6000 })
    if (options.method === 'PUT' && ++writes === 2) return fail(422, 'WORKSHEET_DIMENSIONS_EXCEEDED')
    if (options.method === 'POST') return ok(job(), {}, 202)
    return routes(url, options)
  })
  await flush()
  const photos = ['a', 'b'].map(name => new File([name], name + '.jpg', { type: 'image/jpeg' }))
  p.ui.chooseFiles(photos)
  await p.ui.upload()
  assert.equal(reads, 2)
  assert.deepEqual(p.calls.filter(c => c.options.method === 'PUT').map(c => c.options.body.name), ['a.jpg', 'b.jpg', 'b.jpg'])
  assert.equal(p.ui.admission.value.count, 2)
  p.dispose()
})

for (const stage of ['fetch', 'json']) test(`account change rejects stale upload ${stage}, progress and finally while a new upload is pending`, async () => {
  const old = deferred(), current = deferred()
  let writes = 0
  const p = page((url, options) => {
    if (options.method === 'POST') return ok(job({ id: 'current-account-admission', status: 'AwaitingStart' }), {}, 202)
    if (options.method === 'PUT') {
      if (++writes === 1) return stage === 'fetch' ? old.promise : { ok: true, status: 202, json: () => old.promise }
      return current.promise
    }
    return routes(url, options)
  })
  await flush()
  p.ui.chooseFiles([new File(['old account'], 'old.png', { type: 'image/png' })])
  const oldUpload = p.ui.upload()
  await flush()
  const oldRequest = p.calls.find(call => call.options.method === 'PUT').options
  p.props.sessionKey = 'account-b:token-b'; await flush()
  assert.equal(oldRequest.signal.aborted, true)
  assert.equal(p.ui.files.value.length, 0)
  p.ui.chooseFiles([new File(['new account'], 'current.png', { type: 'image/png' })])
  const currentUpload = p.ui.upload()
  await flush()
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
  assert.equal(await oldRequest.body.text(), 'old account')
  current.resolve(ok({ imageId: 'current-page' }))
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
  const firstPage = deferred()
  let first = true
  const p = page((url, options) => {
    if (options.method === 'PUT' && first) { first = false; return firstPage.promise }
    return options.method === 'POST' ? response.promise : routes(url, options)
  })
  await flush()
  const photos = Array.from({ length: 30 }, (_, i) => new File(['page'], String(i + 1) + '.png', { type: 'image/png' }))
  p.ui.chooseFiles(photos)
  p.ui.chooseFiles([...photos, photos[0]])
  assert.match(p.ui.uploadError.value, /30/)
  assert.equal(p.ui.files.value.length, 30)
  const submitting = p.ui.upload()
  await flush()
  const request = p.calls.at(-1).options
  request.onUploadProgress(61)
  assert.equal(p.ui.uploadPercent.value, 2)
  request.onUploadProgress(100)
  firstPage.resolve(ok({ imageId: photos[0].name }))
  assert.equal(p.ui.admission.value, null)
  await p.ui.upload()
  response.resolve(ok(job(), {}, 202))
  await submitting
  assert.equal(p.ui.admission.value.count, 30)
  const writes = p.calls.filter(call => call.options.method === 'POST')
  assert.equal(writes.length, 1)
  assert.equal(writes[0].url, '/api/emenda/extractions?studentId=student-a')
  assert.deepEqual(JSON.parse(writes[0].options.body).pages, photos.map(file => file.name))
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

for (const reviewer of [false, true]) test('a long-running upload stays locked and reopens after list polling observes completion', async () => {
  let record = job({ status:'Running', questions:[] })
  const p = page((url, opts) => routes(url, opts, { job:record }), {reviewer})
  await flush()
  for (let round = 0; round < 32; round++) {
    for (const [id, callback] of [...p.timers]) { p.timers.delete(id); callback() }
    await flush()
  }
  p.ui.showDetail(record.id); await flush()
  assert.equal(p.ui.selected.value, null)
  assert.equal(p.calls.filter(c => c.url.includes('/job1?')).length, 0)
  record = job({ questions:[] })
  for (const [id, callback] of [...p.timers]) { p.timers.delete(id); callback() }
  await flush()
  p.ui.showDetail(record.id); await flush()
  assert.equal(p.ui.selected.value?.id, record.id)
  p.dispose()
})

test('an open upload returns to the list when a different session queues a correction', async () => {
  const record = job()
  const p = page((url, opts) => routes(url, opts, {job:record}))
  await flush(); await p.ui.openJob(record.id)
  record.reanalysisStatus = 'Running'
  for (const [id, callback] of [...p.timers]) { p.timers.delete(id); callback() }
  await flush()
  assert.equal(p.ui.selected.value, null)
  assert.equal(p.ui.jobs.value[0].reanalysisStatus, 'Running')
  p.dispose()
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

for (const reviewer of [false, true]) test(`upload details open directly on current questions (staff=${reviewer})`, async () => {
  const p = page((url, options) => routes(url, options), { reviewer })
  await flush(); await p.ui.openJob('job1')
  const html = await p.html()
  assert.match(html, /data-question-id="q1"/)
  assert.doesNotMatch(html, /记录选项|版本|识题历史|重新读取详情|按学科查看|尝试 \d+ 次/)
  assert.ok(!p.calls.some(call => call.url.includes('/versions/')))
  p.dispose()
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
  const view = p.ui.reviewQuestions.value[0]
  assert.match(await p.html(), />\s*确认\s*</)
  assert.doesNotMatch(await p.html(), /退回此题|整组重交/)
  await p.ui.review(view)
  assert.equal(p.ui.items.value.q1.reviewStatus, 2)
  await p.ui.review(view)
  const writes = p.calls.filter(call => call.options.method === 'POST')
  assert.equal(writes.length, 1)
  assert.deepEqual(JSON.parse(writes[0].options.body), { expectedVersion: 2, reviewStatus: 2 })
  await p.ui.upload(); await p.ui.retry(); assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 1)
  assert.doesNotMatch(await p.html(), />\s*确认\s*<|退回此题/); p.dispose()
})

test('an unreadable worksheet review stays visible for retry and cannot imply completion', async () => {
  const data = job({ questions: [q(), q('q2')] })
  const p = page((url, options) => {
    if (url.endsWith('/options')) return ok({ enabled:true, worksheetArchives:true, canReadReviewBatch:true })
    if (url.includes('/reviews?')) return ok({ q1: { id:'item-q1', reviewStatus:2 } })
    if (url.includes('/q2/mistake?')) return ok({ id:'item-q2', reviewStatus:1 })
    return routes(url, options, { job:data })
  })
  await flush()
  await p.ui.openJob('job1')
  const html = await p.html()
  assert.match(html, /重新读取审核结果/)
  assert.doesNotMatch(html, /已完成|data-question-id="q1"/)
  await p.ui.loadItem(p.ui.displayedQuestions.value[0])
  assert.equal(p.ui.pendingCount.value, 1)
  p.dispose()
})

test('a worksheet conflict preserves the paper and a failed refresh cannot imply completion', async () => {
  const refresh = deferred()
  let conflict = false
  const p = page((url, options) => {
    if (url.endsWith('/options')) return ok({ enabled:true, worksheetArchives:true, canReview:true })
    if (url.includes('/review?')) { conflict = true; return fail(409, 'EMENDA_CONFLICT') }
    if (conflict && url.includes('/extractions/job1?')) return refresh.promise
    return routes(url, options)
  })
  await flush()
  const sheet = { id:'paper', reviewJob:'job1', status:'pending', pageCount:2, createdAt:job().createdAt }
  p.ui.openWorksheet(sheet, () => {})
  await flush()
  assert.equal(p.ui.pendingCount.value, 1)
  const write = p.ui.review(p.ui.displayedQuestions.value[0])
  await flush()
  assert.equal(p.ui.worksheet.value.id, sheet.id)
  assert.equal(p.ui.reviewStatus.value, '正在读取审核状态…')
  refresh.resolve(fail(503))
  await write
  assert.equal(p.ui.worksheet.value.id, sheet.id)
  assert.equal(p.ui.reviewStatus.value, '审核状态暂未完整加载')
  assert.equal(p.ui.displayedQuestions.value.length, 0)
  assert.ok(p.ui.error.value)
  p.dispose()
})

test('a successful confirmation collapses the card before the detail read finishes', async () => {
  const readback = deferred()
  let saved = false
  const p = page((url, options) => {
    if (options.method === 'POST') {
      saved = true
      return ok({success: true})
    }
    if (saved && url.includes('/mistake?')) return readback.promise
    return routes(url, options)
  })
  await flush()
  await p.ui.openJob('job1')
  const review = p.ui.review(p.ui.reviewQuestions.value[0])
  await flush()
  assert.equal(p.ui.items.value.q1.reviewStatus, 2)
  assert.equal(p.ui.items.value.q1.rootCause, 'Tense')
  assert.doesNotMatch(await p.html(), />\s*确认\s*</)
  readback.resolve(fail(503))
  await review
  assert.match(await p.html(), /已收录到错题本，题目详情暂未刷新/)
  p.props.fetcher = async () => ok(null)
  await p.ui.loadItem(p.ui.reviewQuestions.value[0])
  assert.equal(p.ui.items.value.q1.reviewStatus, 2)
  assert.match(await p.html(), /已收录到错题本，题目详情暂未刷新/)
  p.dispose()
})

test('legacy options never submit unimplemented adjustment APIs or learner confirmation', async () => {
  const p = page((url, options) => url.endsWith('/options') ? ok({ enabled:true, canUpload:true, canReview:false }) : routes(url, options))
  await flush(); await p.ui.openJob('job1')
  assert.doesNotMatch(await p.html(), /修改裁图|添加裁图|>调整这道题</)
  await p.ui.review(p.ui.reviewQuestions.value[0])
  assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 0)
  assert.match(await p.html(), /当前门户尚未开放确认操作/); p.dispose()
})

test('pending questions show an inline adjustment form and a multi-image selector', async () => {
  const p = page(routes)
  await flush(); await p.ui.openJob('job1')
  const html = await p.html()
  assert.doesNotMatch(html, /希望怎样调整/)
  await p.ui.togglePanel('adjust-q1')
  assert.match(await p.html(), /希望怎样调整第 12 题/)
  assert.match(await p.html(), /调整题目.*?即将开放/s)
  assert.match(html, /显示第 2 张题图/)
  assert.doesNotMatch(html, /修改裁图|添加裁图|>调整这道题<|>待确认</)
  p.dispose()
})

test('a lost adjustment receipt can be retried without reapplying an edit to a confirmed item', async () => {
  const requests = []
  let saved = false
  const p = page((url, options) => {
    if (url.endsWith('/options')) return ok({enabled:true, canReview:true, canAdjustQuestion:true})
    if (url.includes('/adjust?')) {
      requests.push(JSON.parse(options.body))
      saved = true
      return requests.length === 1 ? fail(503) : fail(409, 'EMENDA_ADJUST_SUPERSEDED')
    }
    return routes(url, options, {job:job({version:saved ? 4 : 2}), reviewStatus:saved ? 2 : 1})
  })
  await flush()
  await p.ui.openJob('job1')
  const adjust = () => p.ui.adjustQuestion(p.ui.reviewQuestions.value[0], ' Include the last line. ')
  await adjust()
  await adjust()
  assert.equal(requests.length, 2)
  assert.deepEqual(requests[0], requests[1])
  assert.equal(requests[0].instruction, 'Include the last line.')
  assert.equal(requests[0].expectedVersion, 2)
  assert.equal(p.ui.items.value.q1.reviewStatus, 2)
  assert.match(p.ui.questionFeedback.value.q1, /已保存/)
  await adjust()
  assert.equal(requests.length, 2)
  p.dispose()
})

test('removal requires a known pending status even when called directly', async () => {
  const p = page((url, options) => url.endsWith('/options') ? ok({enabled:true, canRemoveMistake:true}) : routes(url, options))
  await flush(); await p.ui.openJob('job1')
  assert.match(await p.html(), /class="remove-mistake"/)
  for (const item of [undefined, {id:'item-q1',reviewStatus:2}, {id:'item-q1',reviewStatus:3}, {id:'another',reviewStatus:1}]) {
    p.ui.items.value = item ? {q1:item} : {}
    assert.doesNotMatch(await p.html(), /class="remove-mistake"/)
    await p.ui.removeMistake('q1')
  }
  p.ui.items.value = {q1:{id:'item-q1',reviewStatus:1}}
  p.ui.itemErrors.value = {q1:'Status unavailable'}
  assert.doesNotMatch(await p.html(), /class="remove-mistake"/)
  await p.ui.removeMistake('q1')
  assert.equal(p.calls.filter(call => call.url.includes('/remove-mistake?')).length,0)
  p.dispose()
})

test('withdrawal refreshes a requested correct answer when another reviewer confirms first', async () => {
  const data = job()
  data.questions[0].question.outcome = 'correct'
  data.questions[0].includedByRequest = true
  let reviewStatus = 1
  const p = page((url, options) => {
    if (url.endsWith('/options')) return ok({ enabled:true, canRemoveMistake:true, canReview:true })
    if (url.includes('/remove-mistake?')) {
      reviewStatus = 2
      return fail(409, 'EMENDA_REVIEW_REJECTED')
    }
    return routes(url, options, { job:data, reviewStatus })
  })
  await flush(); await p.ui.openJob('job1')
  assert.match(await p.html(), />移除<\/button>/)
  await p.ui.removeMistake('q1')
  assert.equal(p.ui.items.value.q1.reviewStatus, 2)
  assert.match(await p.html(), /这道题已确认收录。/)
  assert.doesNotMatch(await p.html(), /class="remove-mistake"/)
  await p.ui.removeMistake('q1')
  assert.equal(p.calls.filter(call => call.url.includes('/remove-mistake?')).length, 1)
  p.dispose()
})

for (const flag of ['jobArchived', 'jobDeleted'])
for (const reviewer of [false, true]) test(`final removal drops only the finished upload (${flag}, staff=${reviewer})`, async () => {
  const data = job()
  const p = page((url, options) => {
    if (url.endsWith('/options')) return ok({ enabled:true, canRemoveMistake:true })
    if (url.includes('/extractions?')) return ok([data, job({ id:'other' })])
    if (url.includes('/remove-mistake?')) return ok({ questionId:'q1', version:data.version + 1, [flag]:true })
    return routes(url, options, { job:data })
  }, { reviewer })
  await flush(); await p.ui.openJob('job1')
  let closed = false
  p.ui.container.value = { close() { closed = true } }
  const before = p.calls.length
  await p.ui.removeMistake('q1')
  assert.equal(p.calls.length, before + 1)
  assert.equal(p.ui.jobs.value.map(j => j.id).join(','), 'other')
  assert.equal(closed, true)
  p.dispose()
})

test('removal preserves the card on failure and releases crop URLs only after successful removal', async () => {
  const data = job(), writes = []
  const p = page((url, options) => {
    if (url.endsWith('/options')) return ok({ enabled:true, canRemoveMistake:true })
    if (url.includes('/remove-mistake?')) {
      writes.push(JSON.parse(options.body))
      if (writes.length === 1) return fail(503, 'EMENDA_REMOVE_UNAVAILABLE')
      data.questions = []; data.version++
      return ok({ questionId:'q1', version:data.version })
    }
    return routes(url, options, { job:data })
  })
  await flush(); await p.ui.openJob('job1')
  assert.match(await p.html(), />移除<\/button>/)
  await p.ui.removeMistake('q1')
  assert.match(await p.html(), /识题服务暂未开放移除错题/); assert.equal(p.ui.reviewQuestions.value.length, 1)
  await p.ui.loadCrop('q1', 0)
  const cropUrls = p.created.map(image => image.url)
  await p.ui.removeMistake('q1')
  assert.deepEqual(writes, [{expectedVersion:2},{expectedVersion:2}])
  assert.equal(p.ui.reviewQuestions.value.length, 0); assert.equal(p.ui.selected.value.sources.length, 2)
  assert.ok(cropUrls.length && cropUrls.every(url => p.revoked.includes(url)))
  assert.doesNotMatch(await p.html(), /class="remove-mistake"/); p.dispose()
})

for (const command of ['remove-mistake', 'reanalyze']) {
  test(command + ' keeps detail open when the readback or admission receipt is invalid', async () => {
    for (const refresh of ['unavailable', 'stale']) {
      let committed = false
      const p = page((url, options) => {
        if (url.endsWith('/options')) return ok({enabled:true, canRemoveMistake:true, canReanalyze:true})
        if (options.method === 'POST') {
          committed = true
          return ok({jobId:'job1', questionId:'q1', version:3})
        }
        if (committed && url.includes('/job1?') && refresh === 'unavailable') return fail()
        return routes(url, options)
      })
      await flush()
      await p.ui.openJob('job1')
      if (command === 'remove-mistake') await p.ui.removeMistake('q1')
      else await p.ui.reanalyze('Read the continuation on page two.')
      assert.ok(committed)
      assert.ok(p.ui.error.value)
      assert.equal(p.ui.notice.value, '')
      p.dispose()
    }
  })
}

for (const instruction of ['', '虽然第6题做对了，但是我依然想加入错题本'])
test('task reanalysis retries the same request and accepts optional hint: ' + instruction, async () => {
  const data = job({ questions: [] }), requests = []
  const p = page((url, options) => {
    if (url.endsWith('/options')) return ok({enabled:true, canReanalyze:true})
    if (url.includes('/reanalyze?')) {
      requests.push(JSON.parse(options.body))
      if (requests.length === 1) return fail(503, 'EMENDA_REANALYSIS_UNAVAILABLE')
      data.reanalysisStatus = 'Queued'
      return ok({ jobId:data.id, requestKey:requests[1].requestKey, status:'Queued' }, {}, 202)
    }
    return routes(url, options, {job:data})
  })
  await flush(); await p.ui.openJob('job1')
  assert.match(await p.html(), /重新分析/)
  await p.ui.reanalyze(instruction); assert.ok(p.ui.error.value)
  await p.ui.reanalyze(instruction)
  assert.equal(requests.length, 2)
  assert.deepEqual(requests[0], requests[1])
  assert.deepEqual(Object.keys(requests[0]).sort(), ['expectedVersion','instruction','requestKey'])
  assert.equal(requests[0].instruction, instruction)
  assert.equal(p.ui.selected.value, null)
  assert.equal(p.ui.jobs.value[0].reanalysisStatus, 'Queued')
  assert.equal(p.ui.active(p.ui.jobs.value[0]), true)
  p.dispose()
})

test('review requires a positive current revision and sends it without refreshing', async () => {
  const p = page((url, options) => options.method === 'POST' ? fail(409, 'CONFLICT') : routes(url, options), { reviewer: true })
  await flush(); await p.ui.openJob('job1'); const view = p.ui.reviewQuestions.value[0]
  p.ui.selected.value.version = 0
  await p.ui.review(view, 2); assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 0)
  p.ui.selected.value.version = 2
  await p.ui.review(view, 2)
  assert.equal(JSON.parse(p.calls.find(call => call.options.method === 'POST').options.body).expectedVersion, 2)
  assert.equal(p.ui.notice.value, ''); assert.equal(p.ui.items.value.q1.reviewStatus, 1); assert.notEqual(p.ui.error.value, '')
  p.dispose()
})

for (const timing of ['during', 'after']) test(`late same-detail item reload ${timing} a review cannot overwrite its state`, async () => {
  const late = deferred(), write = deferred(); let delaying = false, saved = false
  const p = page((url, options) => {
    if (options.method === 'POST') return write.promise.then(() => { saved = true; return ok({ success: true }) })
    if (url.includes('/mistake?')) {
      if (delaying) { delaying = false; return late.promise }
      return ok({ id: 'item-q1', reviewStatus: saved ? 2 : 1, rootCause: saved ? 'Saved root' : 'Old root' })
    }
    return routes(url, options)
  }, { reviewer: true })
  await flush(); await p.ui.openJob('job1'); const view = p.ui.reviewQuestions.value[0]
  delaying = true; const reload = p.ui.loadItem(view); await flush()
  const reviewing = p.ui.review(view, 2); await flush()
  if (timing === 'after') {
    write.resolve(); await reviewing
  }
  late.resolve(ok({ id: 'item-q1', reviewStatus: 3, rootCause: 'Obsolete root' }))
  await reload
  if (timing === 'during') {
    assert.equal(p.ui.items.value.q1.reviewStatus, 1); assert.equal(p.ui.items.value.q1.rootCause, 'Old root')
    write.resolve(); await reviewing
  }
  assert.equal(p.ui.items.value.q1.reviewStatus, 2)
  assert.equal(p.ui.items.value.q1.rootCause, 'Saved root')
  p.dispose()
})

test('confirmed question opens for inspection without a practice request or form', async () => {
  const p = page((url, options) => routes(url, options, { reviewStatus: 2 }))
  await flush(); await p.ui.openJob('job1')
  p.ui.toggleConfirmed(p.ui.reviewQuestions.value[0].question.id)
  const html = await p.html()
  assert.match(html, /Check the tense/)
  assert.match(html, /<details class="analysis-details"><summary class="ip-disclosure">查看答案与解题过程<\/summary>/)
  assert.doesNotMatch(html, /写订正|本次文字订正|本次自评|订正记录/)
  assert.equal(p.calls.some(call => call.url.includes('/practices')), false)
  p.dispose()
})

for (const receipt of [{success:false}, {}]) test(`review requires explicit success in receipt ${JSON.stringify(receipt)}`, async () => {
  const p = page((url, options) => options.method === 'POST' ? ok(receipt) : routes(url, options), { reviewer: true })
  await flush(); await p.ui.openJob('job1'); await p.ui.review(p.ui.reviewQuestions.value[0], 2)
  assert.equal(p.ui.items.value.q1.reviewStatus, 1)
  assert.equal(p.ui.notice.value, ''); assert.match(p.ui.error.value, /暂不可用/); assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 1); p.dispose()
})

test('an upload waiting for analysis is not polled and starts once on explicit request', async () => {
  let record = job({ status: 'AwaitingStart', version: 0, questions: [] })
  const admission = deferred()
  const p = page((url, options) => {
    if (url.endsWith('/options')) return ok({ enabled: true, canUpload: true, canReview: true, canStart: true })
    if (options.method === 'POST') return admission.promise
    return routes(url, options, { job: record })
  })
  await flush()
  assert.equal(p.ui.jobs.value[0].status, 'AwaitingStart')
  assert.equal(p.timers.size, 0, 'a task waiting for the learner is not polled')
  assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 0)
  const first = p.ui.start('job1'); await flush()
  assert.deepEqual([...p.ui.startingIds.value], ['job1'])
  await p.ui.start('job1')
  const writes = p.calls.filter(call => call.options.method === 'POST')
  assert.equal(writes.length, 1)
  assert.equal(writes[0].url, '/api/emenda/extractions/job1/start?studentId=student-a')
  assert.equal(writes[0].options.body, undefined)
  record = job({ status: 'Queued', version: 0, questions: [] })
  admission.resolve(ok(record)); await first; await flush()
  assert.deepEqual([...p.ui.startingIds.value], [])
  assert.equal(p.ui.jobs.value[0].status, 'Queued')
  assert.equal(p.ui.selected.value, null)
  assert.equal(p.timers.size, 1, 'a started task is polled until it finishes')
  p.dispose()
})

test('starting reports failures in the list and never runs without the capability or for staff', async () => {
  const waiting = job({ status: 'AwaitingStart', version: 0, questions: [] })
  const p = page((url, options) => {
    if (url.endsWith('/options')) return ok({ enabled: true, canUpload: true, canReview: true, canStart: true })
    if (options.method === 'POST') return fail(409, 'EMENDA_PROCESSING')
    return routes(url, options, { job: waiting })
  })
  await flush()
  await p.ui.start('job1'); await flush()
  assert.match(p.ui.startError.value, /未能开始分析/)
  assert.deepEqual([...p.ui.startingIds.value], [])
  assert.equal(p.ui.jobs.value[0].status, 'AwaitingStart')
  assert.equal(p.ui.selected.value, null)
  await p.ui.start('missing')
  assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 1)
  p.dispose()
  for (const [options, extra] of [[{ enabled: true, canUpload: true, canReview: true }, {}], [{ enabled: true, canReview: true, canStart: true }, { reviewer: true }]]) {
    const q = page((url, opts) => url.endsWith('/options') ? ok(options) : routes(url, opts, { job: waiting }), extra)
    await flush(); await q.ui.start('job1')
    assert.equal(q.calls.filter(call => call.options.method === 'POST').length, 0)
    q.dispose()
  }
})

test('separate uploads start concurrently and a canonical student ID in another case is accepted', async () => {
  const waiting = id => job({ id, status: 'AwaitingStart', version: 0, questions: [] })
  const pending = new Map()
  const p = page((url, options) => {
    if (url.endsWith('/options')) return ok({ enabled: true, canUpload: true, canReview: true, canStart: true })
    if (/\/extractions\?/.test(url)) return ok([waiting('a'), waiting('b')], { hasMore: false })
    if (options.method === 'POST') { const d = deferred(); pending.set(url.split('/')[4], d); return d.promise }
    return routes(url, options)
  })
  await flush()
  const first = p.ui.start('a'), second = p.ui.start('b'); await flush()
  assert.deepEqual([...p.ui.startingIds.value].sort(), ['a', 'b'])
  assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 2)
  pending.get('a').resolve(ok(job({ id: 'a', studentId: 'STUDENT-A', status: 'Queued', version: 0, questions: [] })))
  pending.get('b').resolve(ok(job({ id: 'b', status: 'Queued', version: 0, questions: [] })))
  await first; await second; await flush()
  assert.equal(p.ui.startError.value, '')
  assert.deepEqual([...p.ui.startingIds.value], [])
  p.dispose()
})

test('a start error clears once the upload starts elsewhere, and only a missing job drops the card', async () => {
  let record = job({ status: 'AwaitingStart', version: 0, questions: [] })
  let response = () => fail(503, 'EMENDA_START_UNAVAILABLE')
  const p = page((url, options) => {
    if (url.endsWith('/options')) return ok({ enabled: true, canUpload: true, canReview: true, canStart: true })
    if (options.method === 'POST') return response()
    return routes(url, options, { job: record })
  })
  await flush()
  await p.ui.start('job1'); await flush()
  assert.match(p.ui.startError.value, /暂未开放手动开始/)
  assert.equal(p.ui.jobs.value.length, 1)
  record = job({ status: 'Running', version: 0, questions: [] })
  await p.ui.loadJobs(); await flush()
  assert.equal(p.ui.startError.value, '', 'a started upload no longer shows the old error')

  record = job({ status: 'AwaitingStart', version: 0, questions: [] })
  await p.ui.loadJobs(); await flush()
  response = () => fail(404, 'EMENDA_NOT_FOUND')
  await p.ui.start('job1'); await flush()
  assert.equal(p.ui.startError.value, '')
  p.dispose()
})

test('a detail refresh that finds the upload waiting returns to the list without a conflict message', async () => {
  let waiting = false
  const p = page((url, options) => waiting && /\/job1\?/.test(url) ? fail(409, 'EMENDA_NOT_STARTED') : routes(url, options))
  await flush(); await p.ui.openJob('job1'); await flush()
  assert.equal(p.ui.selected.value?.id, 'job1')
  waiting = true
  await p.ui.openJob('job1', true); await flush()
  assert.equal(p.ui.selected.value, null)
  assert.doesNotMatch(p.ui.error.value, /冲突/)
  p.dispose()
})

test('failed job retry is explicit and retains requestKey after uncertain failure', async () => {
  const p = page((url, options) => options.method === 'POST' ? fail() : routes(url, options, { job: job({ status: 'Failed', errorCode: 'analysis_provider_unavailable' }) }))
  await flush(); await p.ui.openJob('job1'); assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 0)
  const failed = await p.html()
  assert.match(failed, /处理服务暂时不可用/)
  assert.match(failed, /用原图重试/)
  assert.match(failed, /更换照片/)
  await p.ui.retry(); await p.ui.retry(); const writes = p.calls.filter(call => call.options.method === 'POST')
  assert.equal(writes.length, 2); assert.deepEqual(JSON.parse(writes[0].options.body), JSON.parse(writes[1].options.body)); p.dispose()
})

test('failed upload retries the originals immediately and closes only after acceptance', async () => {
  const pending = deferred()
  const failed = job({ status:'Failed', version:0, questions:[] })
  const p = page((url, opts) => opts.method === 'POST' ? pending.promise : routes(url, opts, {job:failed}))
  await flush(); await p.ui.openJob(failed.id)
  const submission = p.ui.retry()
  assert.equal(p.ui.selected.value.id, failed.id)
  assert.deepEqual(Object.keys(JSON.parse(p.calls.at(-1).options.body)), ['requestKey'])
  pending.resolve(ok({...failed, status:'Queued'}))
  await submission
  assert.equal(p.ui.selected.value, null)
  assert.equal(p.ui.jobs.value[0].status, 'Queued')
  p.dispose()
})

test('a stale retry refreshes the exhausted task and disables further writes', async () => {
  let attempt = 4
  const p = page((url, options) => {
    if (options.method === 'POST') { attempt = 5; return fail(409, 'EMENDA_CONFLICT') }
    return routes(url, options, { job: job({ status: 'Failed', version: 0, attempt, errorCode: 'analysis_provider_unavailable' }) })
  })
  await flush(); await p.ui.openJob('job1')
  await p.ui.retry()
  const failed = await p.html()
  assert.match(failed, /自助分析次数已用完（5\/5）/)
  assert.match(failed, /<button[^>]*disabled[^>]*>用原图重试/)
  assert.doesNotMatch(failed, /请稍后用原图重试|数据已变化/)
  await p.ui.retry()
  assert.equal(p.calls.filter(call => call.options.method === 'POST').length, 1)
  p.dispose()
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
