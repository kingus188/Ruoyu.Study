// Exam archive upload progress and viewer paging. Saving reports the share of the whole set sent and
// every page's own progress; the page viewer turns pages on a horizontal touch swipe without opening
// the zoom behind it. Executes the real ExamArchive.vue, the real shared worksheet page uploader and
// real Vue refs; only the network, child components and DOM-only APIs are replaced.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')

const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/user_portal/frontend')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')
const file = path.join(frontend, 'src/components/ExamArchive.vue')
const portal = createRequire(path.join(frontend, 'package.json'))
const ts = portal('typescript')
const vue = portal('vue')
const compiler = portal('@vue/compiler-sfc')
const { renderToString } = portal('@vue/server-renderer')
const flush = async () => { for (let i = 0; i < 8; i++) { await new Promise(resolve => setImmediate(resolve)); await vue.nextTick() } }
const ok = (data, status = 200) => new Response(JSON.stringify({ success: true, data }), { status })
const policy = { maxUploadBytes: 15728640, maxInputEdge: 16384, maxInputPixels: 48000000, targetEdge: 8192, targetPixels: 16000000 }
const photo = (name, size) => new File([new Uint8Array(size)], name, { type: 'image/png' })
const exam = (pageCount = 3) => ({ id: 'exam-1', title: null, subject: null, examDate: null, score: null, maxScore: null, pageCount, analysisJob: null })

function evaluate(context, source, requireModule) {
  const exports = {}
  vm.runInContext(`(function(require,exports){${ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText}\n})`, context)(requireModule, exports)
  return exports
}

function archive(handler) {
  const calls = [], lifecycle = [], timers = new Map()
  let timer = 0
  const props = vue.reactive({ studentId: 'student-a', fetcher: async (url, options = {}) => { calls.push({ url, options }); return handler(url, options) } })
  const context = vm.createContext({ console, AbortController, Response, Blob, File, crypto: require('node:crypto').webcrypto,
    setTimeout: fn => { timers.set(++timer, fn); return timer }, clearTimeout: id => { timers.delete(id) },
    createImageBitmap: async () => ({ width: 100, height: 100, close() {} }),
    URL: { createObjectURL: () => 'blob:fixture', revokeObjectURL() {} } })
  const vueRuntime = { ...vue, onBeforeMount: fn => fn(), onBeforeUnmount: fn => lifecycle.push(fn) }
  const uploader = evaluate(context, fs.readFileSync(path.join(shared, 'composables/worksheetPages.ts'), 'utf8'), () => { throw new Error('Unexpected import') })
  const rules = evaluate(context, fs.readFileSync(path.join(frontend, 'src/utils/examArchive.ts'), 'utf8'), () => { throw new Error('Unexpected import') })
  const { descriptor } = compiler.parse(fs.readFileSync(file, 'utf8'))
  const script = compiler.compileScript(descriptor, { id: 'exam-archive' })
  const template = compiler.compileTemplate({ source: descriptor.template.content, filename: file, id: 'exam-archive', compilerOptions: { bindingMetadata: script.bindings } })
  assert.deepEqual(template.errors, [])
  const stub = name => ({ __esModule: true, default: { name, inheritAttrs: false, render: () => null } })
  const resolve = name => {
    if (name === 'vue') return vueRuntime
    if (name === '@shared/composables/worksheetPages') return uploader
    if (name === '@/utils/examArchive') return rules
    if (name === '@shared/utils/imageState') return { vImageState: {} }
    if (name.endsWith('.vue')) return stub(name)
    throw new Error(`Unexpected import ${name}`)
  }
  const scope = vue.effectScope()
  const ui = scope.run(() => evaluate(context, script.content, resolve).default.setup(props, { expose() {}, emit() {} }))
  const render = evaluate(context, template.code, () => vueRuntime).render
  const html = () => renderToString(vue.createSSRApp({ props: ['studentId', 'fetcher'], directives: { 'image-state': {} }, setup: () => ui, render }, props))
  const runTimers = () => { const due = [...timers.values()]; timers.clear(); due.forEach(fn => fn()) }
  return { props, ui, calls, html, timers, runTimers, dispose() { lifecycle.forEach(fn => fn()); scope.stop() } }
}

test('the shared uploader reports every page: its start, the bytes sent and the receipt that stores it', async () => {
  const context = vm.createContext({ console })
  const { worksheetPageUploader } = evaluate(context, fs.readFileSync(path.join(shared, 'composables/worksheetPages.ts'), 'utf8'), () => { throw new Error('Unexpected import') })
  const upload = worksheetPageUploader()
  const files = [photo('a.png', 100), photo('b.png', 300)]
  const sent = [], events = []
  const send = async (url, options = {}) => {
    if (url.endsWith('/policy')) return ok(policy)
    sent.push(options.body.name)
    options.onUploadProgress?.(50)
    return ok({ imageId: 'page-' + sent.length })
  }
  // Only the per-page report is requested: the transport still has to expose byte progress for it.
  assert.deepEqual(Array.from(await upload('student-a', files, send, undefined, undefined, (...event) => events.push(event))), ['page-1', 'page-2'])
  assert.deepEqual(sent, ['a.png', 'b.png'])
  assert.deepEqual(events, [[0, 0, false], [0, 50, false], [0, 100, true], [1, 0, false], [1, 50, false], [1, 100, true]])
  // The receipts are kept, so a repeated upload of the same files stores every page at once.
  assert.deepEqual(Array.from(await upload('student-a', files, send, undefined, undefined, (...event) => events.push(event))), ['page-1', 'page-2'])
  assert.deepEqual(sent, ['a.png', 'b.png'], 'nothing is sent again')
  assert.deepEqual(events.slice(6), [[0, 100, true], [1, 100, true]])
})

test('saving an exam shows the whole set and each page as its photo is sent', async () => {
  const pages = [], during = {}, receipts = []
  let saved = null
  const p = archive(async (url, options = {}) => {
    if (url.endsWith('/policy')) return ok(policy)
    if (url.endsWith('/worksheet-pages')) {
      const index = receipts.length
      options.onUploadProgress?.(50)
      during[index] = { upload: { ...p.ui.upload.value }, html: await p.html() }
      receipts.push('page-' + index)
      return ok({ imageId: 'page-' + index })
    }
    if (url.includes('/exams?')) return ok({ items: [], subjects: [], hasMore: false })
    if (options.method === 'PUT') { saved = { manifest: JSON.parse(options.body), html: await p.html() }; return ok({}) }
    return ok(exam(2))
  })
  try {
    p.ui.begin()
    p.ui.addPhotos([photo('a.png', 100), photo('b.png', 300)])
    assert.doesNotMatch(await p.html(), /transfer|photo-sending|photo-sent/, 'nothing shows before saving starts')
    await p.ui.save()
    await flush()
    assert.deepEqual(p.calls.filter(call => call.url.endsWith('/worksheet-pages')).map(call => call.options.body.name), ['a.png', 'b.png'])

    // The first page is half sent: 100 of 400 bytes is 12% of the set, and the page itself is at 50%.
    assert.deepEqual(during[0].upload, { percent: 12, page: 0, pagePercent: 50 })
    assert.match(during[0].html, /正在上传第 1 \/ 2 张 · 12%/)
    assert.match(during[0].html, /<progress value="12" max="100" aria-label="照片传输进度">/)
    assert.ok(during[0].html.indexOf('class="transfer"') < during[0].html.indexOf('class="primary"'), 'the progress sits with the save button, where the save started')
    assert.equal((during[0].html.match(/class="photo-sending"/g) || []).length, 1, 'only the page being sent is covered')
    assert.match(during[0].html, /<b>50%<\/b>/)
    assert.doesNotMatch(during[0].html, /photo-sent/)

    // The second page is half sent: 100 stored plus 150 of the remaining 300 bytes is 62% of the set.
    assert.deepEqual(during[1].upload, { percent: 62, page: 1, pagePercent: 50 })
    assert.match(during[1].html, /正在上传第 2 \/ 2 张 · 62%/)
    assert.equal((during[1].html.match(/class="photo-sending"/g) || []).length, 1)
    assert.equal((during[1].html.match(/class="photo-sent"/g) || []).length, 1, 'the stored page keeps its check')

    // Both pages are stored and the exam itself is being saved.
    assert.match(saved.html, /照片已传完，正在保存…/)
    assert.equal((saved.html.match(/class="photo-sent"/g) || []).length, 2)
    assert.doesNotMatch(saved.html, /photo-sending/)
    assert.deepEqual(saved.manifest.pages, ['page-0', 'page-1'])

    assert.equal(p.ui.screen.value, 'detail', 'the saved exam opens')
    assert.deepEqual({ ...p.ui.upload.value }, { percent: 0, page: 0, pagePercent: 0 }, 'the progress starts over for the next exam')
  } finally { p.dispose() }
})

test('a failed upload keeps the selected pages and hides the progress', async () => {
  const p = archive(async (url, options = {}) => {
    if (url.endsWith('/policy')) return ok(policy)
    if (url.endsWith('/worksheet-pages')) { options.onUploadProgress?.(100); return new Response(JSON.stringify({ success: false }), { status: 500 }) }
    if (url.includes('/exams?')) return ok({ items: [], subjects: [], hasMore: false })
    return ok(exam(2))
  })
  try {
    p.ui.begin()
    p.ui.addPhotos([photo('a.png', 100)])
    await p.ui.save()
    await flush()
    assert.equal(p.ui.screen.value, 'create')
    assert.equal(p.ui.photos.value.length, 1, 'the page stays selected for a retry')
    assert.equal(p.ui.busy.value, false)
    assert.match(p.ui.error.value, /第 1 张（a\.png）未收到保存凭据，请重试。/)
    assert.doesNotMatch(await p.html(), /class="transfer"/)
  } finally { p.dispose() }
})

test('a horizontal touch swipe on the viewer turns one page and stops at either end', async () => {
  const p = archive(url => url.includes('/exams?') ? ok({ items: [], subjects: [], hasMore: false }) : new Response(new Blob(['png'], { type: 'image/png' })))
  try {
    p.ui.open(exam(3))
    await flush()
    const at = (x, y) => ({ pointerId: 7, pointerType: 'touch', isPrimary: true, clientX: x, clientY: y })
    const swipe = (dx, dy = 0, from = 200) => { p.ui.swipeStart(at(from, 300)); p.ui.swipeEnd(at(from + dx, 300 + dy)) }

    swipe(30); assert.equal(p.ui.position.value, 1, 'a short drag does not turn the page')
    swipe(-80, 120); assert.equal(p.ui.position.value, 1, 'a mostly vertical drag leaves the page to the scroller')
    p.ui.swipeStart(at(200, 300)); p.ui.swipeCancel(); p.ui.swipeEnd(at(100, 300))
    assert.equal(p.ui.position.value, 1, 'a cancelled touch, such as a vertical pan, never turns the page')
    p.ui.swipeStart({ ...at(200, 300), isPrimary: false }); p.ui.swipeEnd(at(100, 300))
    assert.equal(p.ui.position.value, 1, 'a second finger is not a swipe')

    swipe(-100); assert.equal(p.ui.position.value, 2)
    swipe(-100); assert.equal(p.ui.position.value, 3)
    swipe(-100); assert.equal(p.ui.position.value, 3, 'the last page stays')
    swipe(100); assert.equal(p.ui.position.value, 2)
    swipe(100); assert.equal(p.ui.position.value, 1)
    swipe(100); assert.equal(p.ui.position.value, 1, 'the first page stays')
    assert.equal(p.ui.zoom.value, false, 'swiping never opens the zoom')

    p.ui.swipeStart({ ...at(200, 300), pointerType: 'mouse' }); p.ui.swipeEnd({ ...at(100, 300), pointerType: 'mouse' })
    assert.equal(p.ui.position.value, 1, 'a mouse drag keeps its own behaviour')
  } finally { p.dispose() }
})

test('a tap opens the zoom, a click that follows a swipe never acts on the viewer', async () => {
  const p = archive(url => url.includes('/exams?') ? ok({ items: [], subjects: [], hasMore: false }) : new Response(new Blob(['png'], { type: 'image/png' })))
  try {
    p.ui.open(exam(3))
    await flush()
    const at = (x, y) => ({ pointerId: 7, pointerType: 'touch', isPrimary: true, clientX: x, clientY: y })
    // The viewer sees every click first; a swallowed click never reaches the picture or the pager.
    const click = () => { let swallowed = false; p.ui.swallowSwipeClick({ stopPropagation: () => { swallowed = true } }); return swallowed }

    p.ui.swipeStart(at(200, 300)); p.ui.swipeEnd(at(100, 300))
    assert.equal(p.ui.position.value, 2)
    assert.equal(click(), true, 'the click that follows the swipe is swallowed')
    assert.equal(p.timers.size, 0, 'and leaves no guard behind')
    assert.equal(p.ui.zoom.value, false, 'the swipe itself does not zoom')

    p.ui.swipeStart(at(200, 300)); p.ui.swipeEnd(at(202, 301))
    assert.equal(click(), false, 'a tap lets its click through')
    p.ui.openZoom()
    assert.equal(p.ui.zoom.value, true, 'the next tap zooms the page in view')
    assert.equal(p.ui.zoomIndex.value, 1)
  } finally { p.dispose() }
})

test('the swipe guard ends with its gesture and never outlives the archive', async () => {
  const p = archive(url => url.includes('/exams?') ? ok({ items: [], subjects: [], hasMore: false }) : new Response(new Blob(['png'], { type: 'image/png' })))
  let closed = false
  try {
    p.ui.open(exam(3))
    await flush()
    const at = (x, y) => ({ pointerId: 7, pointerType: 'touch', isPrimary: true, clientX: x, clientY: y })
    const click = () => { let swallowed = false; p.ui.swallowSwipeClick({ stopPropagation: () => { swallowed = true } }); return swallowed }
    const swipe = () => { p.ui.swipeStart(at(200, 300)); p.ui.swipeEnd(at(100, 300)) }

    swipe()
    assert.equal(click(), true)
    // An activation without a pointer press, such as a keyboard or screen reader one, comes later.
    swipe()
    assert.equal(p.timers.size, 1, 'each swipe keeps its own short guard')
    p.runTimers()
    assert.equal(click(), false, 'a later activation is never swallowed')

    swipe()
    p.dispose(); closed = true
    assert.equal(p.timers.size, 0, 'closing the archive clears the pending guard')
  } finally { if (!closed) p.dispose() }
})

test('the viewer takes touch swipes for paging and leaves vertical scrolling and pinch zoom to the browser', () => {
  const component = fs.readFileSync(file, 'utf8')
  const template = component.split('<script')[0]
  const style = component.split('<style')[1]
  assert.match(template, /<div class="viewer" @pointerdown="swipeStart" @pointerup="swipeEnd" @pointercancel="swipeCancel" @click\.capture="swallowSwipeClick">/)
  assert.match(template, /aria-label="放大原卷" @click="openZoom"/)
  assert.match(style, /\.viewer \{[^}]*touch-action: pan-y pinch-zoom;/)
  assert.match(style, /\.photo-sending \{[^}]*position: absolute;/)
})
