// The teacher's vocabulary settings form (开启 / 调整). Compiles and runs the real VocabScopeEditor
// script/template with useVocabulary and the shared VocabularyScopeBooks list; only auth and BFF
// responses are fake. The list's own panels are covered by vocabulary-scope-books.test.cjs.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/teacher_portal/frontend')
const requirePortal = createRequire(path.join(frontend, 'package.json'))
const ts = requirePortal('typescript')
const vue = requirePortal('vue')
const { parse, compileScript, compileTemplate } = requirePortal('@vue/compiler-sfc')
const { renderToString } = requirePortal('vue/server-renderer')

const books = [
  { id: 'book-1', bookName: 'fixture-book', category: '教材同步', educationLevel: '初中', grade: '八年级', description: 'core words' },
  { id: 'book-2', bookName: 'fixture-book-two', category: '拓展', educationLevel: '初中', grade: '通用' },
  { id: 'book-3', bookName: 'fixture-book-three' },
]
const catalogUnits = {
  'book-1': [{ id: 'unit-1', number: 1, title: 'unit one', wordCount: 5, meaningCount: 5 }, { id: 'unit-2', number: 2, title: 'unit two', wordCount: 7, meaningCount: 7 }, { id: 'unit-3', number: 3, title: '', wordCount: 9, meaningCount: 9 }],
  'book-2': [{ id: 'unit-b1', number: 1, title: 'book two unit', wordCount: 30, meaningCount: 30 }],
  'book-3': [],
}
const settle = async () => { for (let i = 0; i < 6; i++) { await new Promise(resolve => setImmediate(resolve)); await vue.nextTick() } }
const plain = value => JSON.parse(JSON.stringify(value))
const json = (body, status = 200) => new Response(JSON.stringify(body), { status })

function harness(initial = {}, { units: firstUnits, hold = false } = {}) {
  const requests = [], emitted = [], held = []
  const holding = bookId => new Promise(resolve => held.push({ bookId, release: (units = catalogUnits[bookId] ?? []) => resolve(json({ success: true, data: { units } })) }))
  let unitsHandler = hold ? holding : firstUnits ?? (bookId => json({ success: true, data: { units: catalogUnits[bookId] ?? [] } }))
  const context = vm.createContext({ console, Response, AbortController })
  const auth = {
    isLoggedIn: vue.ref(true),
    apiFetch: async (url, init = {}) => {
      requests.push({ url, signal: init.signal })
      const units = url.match(/\/catalog\/books\/([^/]+)\/units$/)
      if (units) return unitsHandler(decodeURIComponent(units[1]))
      return json({ success: true, data: null })
    },
  }
  function load(filename, source = fs.readFileSync(filename, 'utf8')) {
    const exports = {}
    const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    const resolve = name => {
      if (name === 'vue') return { ...vue, onUnmounted: fn => vue.onScopeDispose(fn) }
      if (name === '@/composables/useAuth') return { useAuth: () => auth }
      if (name === '@/composables/useVocabulary') return load(path.join(frontend, 'src/composables/useVocabulary.ts'))
      if (name === '@shared/components/data/VocabularyScopeBooks.vue') return { __esModule: true, default: sharedList() }
      throw new Error(`Unexpected import: ${name}`)
    }
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(resolve, exports)
    return exports
  }
  function sharedList() {
    const file = path.join(root, 'src/ruoyu.common/frontend/shared/components/data/VocabularyScopeBooks.vue')
    const { descriptor } = parse(fs.readFileSync(file, 'utf8'), { filename: file })
    return load(file, compileScript(descriptor, { id: 'scope-books', inlineTemplate: true }).content).default
  }
  const filename = path.join(frontend, 'src/components/VocabScopeEditor.vue')
  const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
  const script = compileScript(descriptor, { id: 'scope-editor' })
  const template = compileTemplate({ source: descriptor.template.content, filename, id: 'scope-editor', compilerOptions: { bindingMetadata: script.bindings } })
  assert.deepEqual(template.errors, [])
  const props = vue.reactive({ books, booksLoading: false, booksError: '', initialSegments: null, initialDaily: null, disabled: false, ...initial })
  const scope = vue.effectScope()
  const ui = scope.run(() => load(filename, script.content).default.setup(props, { expose: () => {}, emit: (...args) => emitted.push(args) }))
  const renderFn = load(filename + '.render', template.code).render
  return {
    ui, props, requests, emitted, held,
    value: () => plain(emitted.filter(([name]) => name === 'change').at(-1)[1]),
    unitRequests: () => requests.filter(x => x.url.endsWith('/units')),
    setUnits: fn => { unitsHandler = fn },
    holdUnits: () => { unitsHandler = holding },
    html: () => renderToString(vue.createSSRApp({ setup: () => ui, render: () => renderFn(vue.proxyRefs(ui), [], props, vue.proxyRefs(ui), {}, {}) })),
    stop: () => scope.stop(),
  }
}
const oneBook = { initialSegments: [{ bookId: 'book-1', unitIds: ['unit-2', 'unit-1'] }], initialDaily: 15 }

const ids = list => plain(list).map(item => item.id)

test('a new form starts with one empty book, 20 per group and cannot be saved until a book is chosen', async () => {
  const h = harness()
  try {
    await settle()
    assert.deepEqual(h.value(), { segments: [{ bookId: '', unitIds: null }], dailyNewWords: 20, ready: false, scopeChanged: true })
    const html = await h.html()
    assert.match(html, /选择词书/)
    for (const book of books) assert.ok(html.includes(book.bookName), book.bookName)
    assert.equal(h.unitRequests().length, 0)
    h.ui.selectBook('book-1'); await settle()
    assert.deepEqual(h.value(), { segments: [{ bookId: 'book-1', unitIds: null }], dailyNewWords: 20, ready: true, scopeChanged: true })
    const chosen = await h.html()
    assert.match(chosen, /整本书/)
    assert.doesNotMatch(chosen, /搜索词书名称/, 'the catalog closes once the book is chosen')
    assert.match(chosen, /按每组 20 个，约 2 天学完所选范围的新词/)
  } finally { h.stop() }
})

test('an existing plan starts with its books listed and units hidden; only the daily count is not a scope change', async () => {
  const h = harness(oneBook)
  try {
    await settle()
    const html = await h.html()
    assert.match(html, /fixture-book/)
    assert.match(html, /2 个单元/)
    assert.doesNotMatch(html, /unit one|搜索词书名称|教材同步|core words/, 'units, the catalog and book tags stay hidden')
    assert.deepEqual(ids(h.ui.units.value), ['unit-1', 'unit-2', 'unit-3'], 'the current book units are loaded for adjusting')
    assert.deepEqual(h.value(), { segments: [{ bookId: 'book-1', unitIds: ['unit-2', 'unit-1'] }], dailyNewWords: 15, ready: true, scopeChanged: false })
    h.ui.setDaily(30); await settle()
    assert.deepEqual(h.value(), { segments: [{ bookId: 'book-1', unitIds: ['unit-2', 'unit-1'] }], dailyNewWords: 30, ready: true, scopeChanged: false })
  } finally { h.stop() }
})

test('units keep the teacher click order and clearing them is an explicit whole-book choice', async () => {
  const h = harness(oneBook)
  try {
    await settle()
    h.ui.toggleUnit('unit-3'); h.ui.toggleUnit('unit-2'); await settle()
    assert.deepEqual(h.value().segments, [{ bookId: 'book-1', unitIds: ['unit-1', 'unit-3'] }])
    assert.equal(h.value().scopeChanged, true)
    h.ui.wholeBook(); await settle()
    assert.deepEqual(h.value().segments, [{ bookId: 'book-1', unitIds: null }])
    assert.match(await h.html(), /整本书/)
  } finally { h.stop() }
})

test('choosing another book clears its units and is not ready until that book units load', async () => {
  const h = harness(oneBook)
  try {
    await settle()
    h.holdUnits()
    h.ui.selectBook('book-2'); await settle()
    assert.deepEqual(h.value(), { segments: [{ bookId: 'book-2', unitIds: null }], dailyNewWords: 15, ready: false, scopeChanged: true })
    assert.equal(h.ui.unitsLoading.value, true)
    h.held.shift().release(); await settle()
    assert.equal(h.value().ready, true)
    assert.deepEqual(ids(h.ui.units.value), ['unit-b1'])
    h.ui.selectBook('book-2'); await settle()
    assert.equal(h.unitRequests().length, 2, 'choosing the current book again does nothing')
  } finally { h.stop() }
})

test('rapid book switches ignore the late unit response of an earlier book', async () => {
  const h = harness(oneBook)
  try {
    await settle()
    h.holdUnits()
    h.ui.selectBook('book-2'); await settle()
    h.ui.selectBook('book-3'); await settle()
    const [first, second] = h.held
    assert.equal(first.bookId, 'book-2')
    second.release(); await settle()
    first.release(); await settle()
    assert.deepEqual(plain(h.ui.units.value), [])
    assert.equal(h.ui.unitsReady.value, true)
    assert.equal(h.value().segments[0].bookId, 'book-3')
    assert.equal(h.value().ready, true)
  } finally { h.stop() }
})

for (const failure of ['503', 'network']) {
  test(`unit load failure (${failure}) on an untouched book keeps the original units and stays saveable`, async () => {
    const h = harness(oneBook, { units: () => failure === '503' ? json({ success: false, errorCode: 'VOCAB_SERVICE_UNAVAILABLE' }, 503) : Promise.reject(new Error('offline')) })
    try {
      await settle()
      assert.match(await h.html(), /单元列表加载失败，已保留原单元范围/)
      assert.deepEqual(h.value(), { segments: [{ bookId: 'book-1', unitIds: ['unit-2', 'unit-1'] }], dailyNewWords: 15, ready: true, scopeChanged: false })
    } finally { h.stop() }
  })
}

test('unit load failure after changing book blocks saving until a retry succeeds', async () => {
  const h = harness(oneBook)
  try {
    await settle()
    h.setUnits(() => json({ success: false, errorCode: 'VOCAB_SERVICE_UNAVAILABLE' }, 503))
    h.ui.selectBook('book-2'); await settle()
    const html = await h.html()
    assert.match(html, /单元列表加载失败，加载成功后才能保存/)
    assert.match(html, /重试单元/)
    assert.equal(h.value().ready, false)
    h.setUnits(bookId => json({ success: true, data: { units: catalogUnits[bookId] } }))
    h.ui.retryUnits(); await settle()
    assert.equal(h.value().ready, true)
  } finally { h.stop() }
})

test('books are appended in order, one book cannot appear twice, and removing a book keeps the rest', async () => {
  const h = harness(oneBook)
  try {
    await settle()
    h.ui.addRow(); await settle()
    assert.equal(h.value().ready, false, 'a new book row needs a book')
    assert.match(await h.html(), /已在计划中/, 'the catalog opens for the new row')
    h.ui.selectBook('book-1'); await settle()
    assert.equal(h.value().segments[1].bookId, '', 'a book already in the list cannot be chosen again')
    h.ui.selectBook('book-2'); await settle()
    h.ui.toggleUnit('unit-b1'); await settle()
    assert.deepEqual(h.value().segments, [{ bookId: 'book-1', unitIds: ['unit-2', 'unit-1'] }, { bookId: 'book-2', unitIds: ['unit-b1'] }])
    assert.equal(h.value().ready, true)
    const html = await h.html()
    assert.match(html, /fixture-book-two/)
    assert.match(html, /1 个单元/)
    assert.match(html, /按顺序学完一本再学下一本/)
    h.ui.selectRow(0); await settle()
    assert.deepEqual(ids(h.ui.units.value), ['unit-1', 'unit-2', 'unit-3'], 'returning to the first book loads its own units')
    h.ui.removeRow(0); await settle()
    assert.deepEqual(h.value().segments, [{ bookId: 'book-2', unitIds: ['unit-b1'] }])
    assert.deepEqual(ids(h.ui.units.value), ['unit-b1'])
  } finally { h.stop() }
})

test('the per-group count is clamped by the stepper and presets, and an invalid typed value is not ready', async () => {
  const h = harness(oneBook)
  try {
    await settle()
    h.ui.setDaily(0); await settle(); assert.equal(h.value().dailyNewWords, 1)
    h.ui.setDaily(201); await settle(); assert.equal(h.value().dailyNewWords, 200)
    h.ui.setDaily(50); await settle()
    assert.equal(h.value().dailyNewWords, 50)
    h.ui.daily.value = 2.5; await settle()
    assert.equal(h.value().ready, false)
    h.ui.daily.value = 6; await settle()
    assert.match(await h.html(), /按每组 6 个，约 2 天学完所选范围的新词/)
  } finally { h.stop() }
})

test('an empty catalog explains that no plan can be set; a failed catalog shows its message', async () => {
  const empty = harness({ books: [] })
  try {
    await settle()
    assert.match(await empty.html(), /词库暂时没有可用的词书，暂时无法设置背单词计划/)
    assert.equal(empty.value().ready, false)
  } finally { empty.stop() }
  const failed = harness({ books: [], booksError: '词书列表加载失败' })
  try {
    await settle()
    const html = await failed.html()
    assert.match(html, /词书列表加载失败/)
    assert.match(html, /重试/)
    assert.doesNotMatch(html, /暂时无法设置背单词计划/)
  } finally { failed.stop() }
})

test('a late unit response after unmount is aborted and never written back', async () => {
  const h = harness(oneBook, { hold: true })
  try {
    await settle()
    const [pending] = h.held
    h.stop()
    assert.ok(h.unitRequests()[0].signal.aborted)
    pending.release(); await settle()
    assert.deepEqual(plain(h.ui.units.value), [])
  } finally { h.stop() }
})
