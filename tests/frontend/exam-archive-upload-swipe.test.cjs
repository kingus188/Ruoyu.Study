// Exam archive upload progress and viewer paging. Saving reports the share of the whole set sent and
// every page's own progress; the page in the viewer follows a horizontal touch swipe without opening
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
const galleryFile = path.join(shared, 'components/data/RecordPhotoGallery.vue')
const uploadFile = path.join(frontend, 'src/components/WorksheetPhotoUpload.vue')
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

function archive(handler, gallery = false) {
  const calls = [], lifecycle = [], timers = new Map()
  let timer = 0
  const props = vue.reactive(gallery ? { paper: true, images: ['1','2','3'], thumbnails: [] } : { studentId: 'student-a', fetcher: async (url, options = {}) => { calls.push({ url, options }); return handler(url, options) } })
  const context = vm.createContext({ console, AbortController, Response, Blob, File, crypto: require('node:crypto').webcrypto,
    setTimeout: fn => { timers.set(++timer, fn); return timer }, clearTimeout: id => { timers.delete(id) },
    requestAnimationFrame: fn => { timers.set(++timer, fn); return timer }, cancelAnimationFrame: id => { timers.delete(id) },
    getComputedStyle: () => ({ transform: '' }), DOMMatrixReadOnly: class { m41 = 0 },
    createImageBitmap: async () => ({ width: 100, height: 100, close() {} }),
    URL: { createObjectURL: () => 'blob:fixture', revokeObjectURL() {} } })
  const vueRuntime = { ...vue, useModel: () => vue.ref(0), onBeforeMount: fn => fn(), onBeforeUnmount: fn => lifecycle.push(fn) }
  const uploader = evaluate(context, fs.readFileSync(path.join(shared, 'composables/worksheetPages.ts'), 'utf8'), () => { throw new Error('Unexpected import') })
  const rules = evaluate(context, fs.readFileSync(path.join(shared, 'utils/examArchive.ts'), 'utf8'), () => { throw new Error('Unexpected import') })
  function compile(filename) {
    const { descriptor } = compiler.parse(fs.readFileSync(filename, 'utf8'))
    const script = compiler.compileScript(descriptor, { id: 'exam-archive' })
    const template = compiler.compileTemplate({ source: descriptor.template.content, filename, id: 'exam-archive', compilerOptions: { bindingMetadata: script.bindings } })
    assert.deepEqual(template.errors, [])
    const component = evaluate(context, script.content, resolve).default
    component.render = evaluate(context, template.code, () => vueRuntime).render
    return component
  }
  const stub = name => ({ __esModule: true, default: { name, inheritAttrs: false, render: () => null } })
  const resolve = name => {
    if (name === 'vue') return vueRuntime
    if (name === '@shared/composables/worksheetPages') return uploader
    if (name === '@shared/utils/examArchive') return rules
    if (name === '../../utils/imageState') return { vImageState: {} }
    if (name === '../../composables/useLazyImage') return {}
    if (name === '../../composables/useSwipeTrack') return evaluate(context, fs.readFileSync(path.join(shared, 'composables/useSwipeTrack.ts'), 'utf8'),
      inner => inner === 'vue' ? vueRuntime : evaluate(context, fs.readFileSync(path.join(shared, 'composables/useFrameTransform.ts'), 'utf8'), () => vueRuntime))
    if (name === './WorksheetPhotoUpload.vue') return { __esModule: true, default: compile(uploadFile) }
    if (name.endsWith('/ExamBrowser.vue')) return { __esModule: true, default: { inheritAttrs: false, render() { return vue.h('section', this.$slots.upload()) } } }
    if (name === '@shared/composables/useLeaveGuard') return { useLeaveGuard() {} }
    if (name.endsWith('.vue')) return stub(name)
    throw new Error(`Unexpected import ${name}`)
  }
  const scope = vue.effectScope()
  const component = compile(gallery ? galleryFile : file)
  const ui = scope.run(() => component.setup(props, { expose() {}, emit() {} }))
  if (!gallery) ui.browser.value = { open(item) { ui.selected.value = item } }
  const html = () => renderToString(vue.createSSRApp({ ...component, setup: () => ui }, props))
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
    p.ui.changePhotos([photo('a.png', 100), photo('b.png', 300)])
    assert.doesNotMatch(await p.html(), /transfer|photo-sending|photo-sent/, 'nothing shows before saving starts')
    await p.ui.save()
    await flush()
    assert.deepEqual(p.calls.filter(call => call.url.endsWith('/worksheet-pages')).map(call => call.options.body.name), ['a.png', 'b.png'])

    // The first page is half sent: 50 of 400 bytes is 12% of the set, and the page itself is at 50%.
    assert.deepEqual(during[0].upload, { percent: 12, page: 0, pagePercent: 50 })
    assert.match(during[0].html, /正在上传第 1 \/ 2 张 · 12%/)
    assert.match(during[0].html, /<progress value="12" max="100" aria-label="照片传输进度">/)
    assert.ok(during[0].html.indexOf('class="transfer"') < during[0].html.indexOf('class="submit"'), 'the progress sits with the save button, where the save started')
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

    assert.equal(p.ui.selected.value?.id, 'exam-1', 'the saved exam opens')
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
    p.ui.changePhotos([photo('a.png', 100)])
    await p.ui.save()
    await flush()
    assert.equal(p.ui.selected.value, null)
    assert.equal(p.ui.photos.value.length, 1, 'the page stays selected for a retry')
    assert.equal(p.ui.busy.value, false)
    assert.match(p.ui.error.value, /第 1 张（a\.png）未收到保存凭据，请重试。/)
    assert.doesNotMatch(await p.html(), /class="transfer"/)
  } finally { p.dispose() }
})

test('a horizontal touch swipe on the viewer turns one page and stops at either end', async () => {
  const p = archive(null, true)
  try {
    await flush()
    const at = (x, y) => ({ pointerId: 7, pointerType: 'touch', isPrimary: true, clientX: x, clientY: y, timeStamp: 0, currentTarget: {} })
    const swipe = (dx, dy = 0, from = 200) => { p.ui.swipeStart(at(from, 300)); p.ui.swipeEnd(at(from + dx, 300 + dy)) }

    swipe(30); assert.equal(p.ui.index.value + 1, 1, 'a short drag does not turn the page')
    swipe(-80, 120); assert.equal(p.ui.index.value + 1, 1, 'a mostly vertical drag leaves the page to the scroller')
    p.ui.swipeStart(at(200, 300)); p.ui.swipeCancel(); p.ui.swipeEnd(at(100, 300))
    assert.equal(p.ui.index.value + 1, 1, 'a cancelled touch, such as a vertical pan, never turns the page')
    p.ui.swipeStart({ ...at(200, 300), isPrimary: false }); p.ui.swipeEnd(at(100, 300))
    assert.equal(p.ui.index.value + 1, 1, 'a second finger is not a swipe')

    assert.deepEqual(Array.from(p.ui.slides.value, slide => slide.index), [0, 1], 'a touch brings in the page beside this one')
    const row = p.ui.trackRef.value = { style: {}, clientWidth: 300 }
    p.ui.swipeStart(at(200, 300)); p.ui.swipeMove(at(120, 304)); p.runTimers()
    assert.equal(row.style.transform, 'translate3d(calc(0 * (100% + 12px) + -80px), 0, 0)', 'the page follows the finger')
    p.ui.swipeCancel()
    assert.equal(row.style.transform, 'translate3d(calc(0 * (100% + 12px) + 0px), 0, 0)')

    swipe(-100); assert.equal(p.ui.index.value + 1, 2)
    swipe(-100); assert.equal(p.ui.index.value + 1, 3)
    swipe(-100); assert.equal(p.ui.index.value + 1, 3, 'the last page stays')
    swipe(100); assert.equal(p.ui.index.value + 1, 2)
    swipe(100); assert.equal(p.ui.index.value + 1, 1)
    swipe(100); assert.equal(p.ui.index.value + 1, 1, 'the first page stays')

    p.ui.turn(-1); assert.equal(p.ui.index.value + 1, 1, 'and so it does for the button')
    p.ui.turn(1); p.ui.turn(1); p.ui.turn(1); assert.equal(p.ui.index.value + 1, 3, 'which stops at the last page too')
    p.ui.turn(-1); p.ui.turn(-1)

    p.ui.swipeStart({ ...at(200, 300), pointerType: 'mouse' }); p.ui.swipeEnd({ ...at(100, 300), pointerType: 'mouse' })
    assert.equal(p.ui.index.value + 1, 1, 'a mouse drag keeps its own behaviour')
  } finally { p.dispose() }
})

test('a tap opens the zoom, a click that follows a swipe never acts on the viewer', async () => {
  const p = archive(null, true)
  try {
    await flush()
    const at = (x, y) => ({ pointerId: 7, pointerType: 'touch', isPrimary: true, clientX: x, clientY: y, timeStamp: 0, currentTarget: {} })
    // The viewer sees every click first; a swallowed click never reaches the picture or the pager.
    const click = () => { let swallowed = false; p.ui.swallowSwipeClick({ stopPropagation: () => { swallowed = true } }); return swallowed }

    p.ui.swipeStart(at(200, 300)); p.ui.swipeEnd(at(100, 300))
    assert.equal(p.ui.index.value + 1, 2)
    assert.equal(click(), true, 'the click that follows the swipe is swallowed')
    assert.equal(click(), false, 'and only that one')

    p.ui.swipeStart(at(200, 300)); p.ui.swipeEnd(at(202, 301))
    assert.equal(click(), false, 'a tap lets its click through')
  } finally { p.dispose() }
})

test('the swipe guard ends with its gesture and never outlives the archive', async () => {
  const p = archive(null, true)
  let closed = false
  try {
    await flush()
    const at = (x, y) => ({ pointerId: 7, pointerType: 'touch', isPrimary: true, clientX: x, clientY: y, timeStamp: 0, currentTarget: {} })
    const click = () => { let swallowed = false; p.ui.swallowSwipeClick({ stopPropagation: () => { swallowed = true } }); return swallowed }
    const swipe = () => { p.ui.swipeStart(at(200, 300)); p.ui.swipeEnd(at(100, 300)) }

    swipe()
    assert.equal(click(), true)
    // An activation without a pointer press, such as a keyboard or screen reader one, comes later.
    swipe()
    p.runTimers()
    assert.equal(click(), false, 'a later activation is never swallowed')

    swipe()
    p.dispose(); closed = true
    assert.equal(p.timers.size, 0, 'closing the archive clears the pending guard')
  } finally { if (!closed) p.dispose() }
})

test('a page that cannot be shown leaves the small one in its place, and says which of them failed', async () => {
  const p = archive(null, true)
  try {
    p.props.thumbnails = ['small-1', '', 'small-3']
    await flush()
    p.ui.failPaper(0)
    await flush()
    assert.equal(p.ui.shown(0), 'small-1')
    assert.match(await p.html(), /over-photo[^>]*><span>大图没有加载出来/)
    p.ui.failPaper(0)
    await flush()
    assert.match(await p.html(), /<span>本页没有加载出来/, 'the small one failed as well')
    assert.equal(p.ui.shown(0), 'small-1', 'the failed page is not asked for over and over')
    p.ui.reload(0)
    await flush()
    assert.doesNotMatch(await p.html(), /没有加载出来/)
    p.ui.failPaper(1)
    assert.equal(p.ui.shown(1), '2')
    assert.equal(p.ui.broken.get('2'), false, 'without a small one the frame is empty')
    p.props.thumbnails = ['small-1', 'small-2', 'small-3']
    await flush()
    assert.equal(p.ui.shown(1), 'small-2')
    p.ui.fitPaper({ target: { naturalWidth: 3, naturalHeight: 4 } }, 1)
    assert.equal(p.ui.broken.get('2'), true, 'the small one may arrive later')
  } finally { p.dispose() }
})

test('a failed tile of the strip is asked for again with its picture or when the viewer closes', async () => {
  const p = archive(null, true)
  try {
    p.ui.lostTiles.add(1)
    p.ui.renewTile(0)
    assert.equal(p.ui.tileAttempts[0], undefined, 'a tile that is there is left alone')
    p.ui.resume()
    assert.equal(p.ui.tileAttempts[1], 1)
    p.ui.resume()
    assert.equal(p.ui.tileAttempts[1], 1, 'one more try, not one each time')
  } finally { p.dispose() }
})

test('the viewer takes touch swipes for paging and leaves vertical scrolling and pinch zoom to the browser', () => {
  const component = fs.readFileSync(galleryFile, 'utf8')
  assert.match(component, /@pointerdown="swipeStart" @pointermove="swipeMove"\s+@pointerup="swipeEnd" @pointercancel="swipeCancel" @click\.capture="swallowSwipeClick"/)
  assert.match(component, /@click="emit\('preview', slide\.index\)"/)
  assert.match(component, /\.detail-image-wrapper\.swipes \{[^}]*touch-action: pan-y pinch-zoom;/)
  assert.match(fs.readFileSync(uploadFile, 'utf8'), /\.photo-sending \{[^}]*position: absolute;/)
})

test('renamed identical files stop locally and history matches avoid page uploads', async () => {
  const p = archive(async url => {
    if (url.endsWith('/check')) return ok([{ kind: 'existing', position: 2, sourcePosition: 3, archiveId: 'original' }])
    throw new Error('unexpected transfer')
  })
  try {
    const a = new File(['first'], 'a.jpg', { type: 'image/jpeg' })
    p.ui.changePhotos([a, new File(['first'], 'renamed.jpg', { type: 'image/jpeg' })])
    await p.ui.draft.value.scanning
    assert.match(await p.html(), /与本次第 1 页相同/)
    await p.ui.save()
    assert.equal(p.calls.length, 0)
    p.ui.changePhotos([a, new File(['second'], 'b.jpg', { type: 'image/jpeg' })])
    await p.ui.save()
    assert.equal(p.calls.length, 1)
    const check = JSON.parse(p.calls[0].options.body)
    assert.equal(check.destination, 'exam')
    assert.equal(check.hashes[0].length, 64)
    assert.match(await p.html(), /第 3 页/)
    assert.match(await p.html(), /查看原试卷/)
    assert.equal(p.ui.photos.value.length, 2)
  } finally { p.dispose() }
})

test('explicit reuse skips the known page and lost responses replay the same manifest and UUID', async () => {
  const commits = []
  const p = archive(async (url, init) => {
    if (url.endsWith('/check')) return ok([{ kind: 'reuse', position: 1, sourcePosition: 1, archiveId: 'source', imageId: 'known' }])
    if (url.endsWith('/policy')) return ok(policy)
    if (url.endsWith('/worksheet-pages')) return ok({ imageId: 'fresh' })
    if (init.method === 'PUT') {
      commits.push({ url, body: JSON.parse(init.body) })
      if (commits.length === 1) throw new Error('lost response')
      return ok({})
    }
    return ok(exam(2))
  })
  try {
    p.ui.changePhotos([photo('a.png', 32), photo('b.png', 42)])
    await p.ui.save()
    assert.match(await p.html(), /确认复用 1 张照片/)
    assert.equal(commits.length, 0)
    p.ui.draft.value.confirm()
    await p.ui.save()
    await p.ui.save()
    assert.equal(p.calls.filter(c => c.url.endsWith('/check')).length, 1)
    assert.equal(p.calls.filter(c => c.url.endsWith('/worksheet-pages')).length, 1)
    assert.deepEqual(commits[0], commits[1])
    assert.deepEqual(commits[0].body.pages, ['known', 'fresh'])
    assert.deepEqual(commits[0].body.reuse, [{ imageId: 'known', archiveId: 'source' }])
  } finally { p.dispose() }
})

test('a late duplicate after failed preflight keeps the draft and changing order clears conflicts', async () => {
  const p = archive(async (url, init) => {
    if (url.endsWith('/check')) throw new Error('offline')
    if (url.endsWith('/policy')) return ok(policy)
    if (url.endsWith('/worksheet-pages')) return ok({ imageId: init.body.name })
    return new Response(JSON.stringify({ errorCode: 'DUPLICATE_PAGES', matches: [
      { kind: 'existing', position: 2, sourcePosition: 4, archiveId: 'winner' },
    ] }), { status: 409 })
  })
  try {
    p.ui.changePhotos([photo('a.png', 32), photo('b.png', 42)])
    const id = p.ui.admissionId.value
    await p.ui.save()
    assert.equal(p.ui.photos.value.length, 2)
    assert.match(await p.html(), /第 4 页/)
    p.ui.changePhotos([...p.ui.photos.value].reverse())
    assert.notEqual(p.ui.admissionId.value, id)
    assert.equal(p.ui.draft.value.matches.length, 0)
  } finally { p.dispose() }
})
