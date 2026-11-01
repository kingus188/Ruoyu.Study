// The shared plan book list (VocabularyScopeBooks) used by the student settings page and the teacher
// settings form. Compiles and runs the real SFC script and template; the owner is played by props and
// the recorded emits.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const portal = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const ts = portal('typescript')
const vue = portal('vue')
const compiler = portal('@vue/compiler-sfc')
const { renderToString } = portal('@vue/server-renderer')

const books = [
  { id: 'book-a', bookName: 'Fixture A', category: '教材同步', educationLevel: '初中', grade: '八年级' },
  { id: 'book-b', bookName: 'Fixture B', category: '拓展', educationLevel: '初中', grade: '通用' },
  { id: 'book-c', bookName: 'Other C' },
]
const units = [
  { id: 'unit-1', number: 1, title: 'First', wordCount: 20 },
  { id: 'unit-2', number: 2, title: '', wordCount: 30 },
  { id: 'unit-3', number: 3, title: 'Third', wordCount: 10 },
]

function mount(initial) {
  const emitted = []
  const props = vue.reactive({ books, rows: [], current: 0, units: [], unitsLoading: false, unitsReady: false, unitsError: '', booksLoading: false, booksError: '', disabled: false, ...initial })
  const filename = path.join(root, 'src/ruoyu.common/frontend/shared/components/data/VocabularyScopeBooks.vue')
  const { descriptor } = compiler.parse(fs.readFileSync(filename, 'utf8'), { filename })
  const script = compiler.compileScript(descriptor, { id: 'scope-books' })
  const template = compiler.compileTemplate({ source: descriptor.template.content, filename, id: 'scope-books', compilerOptions: { bindingMetadata: script.bindings } })
  assert.deepEqual(template.errors, [])
  const context = vm.createContext({})
  const evaluate = source => {
    const exports = {}
    const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(name => { if (name === 'vue') return vue; throw Error(`Unexpected import ${name}`) }, exports)
    return exports
  }
  const scope = vue.effectScope()
  const ui = scope.run(() => evaluate(script.content).default.setup(props, { expose() {}, emit: (...args) => emitted.push(args) }))
  const render = evaluate(template.code).render
  return {
    props, ui, emitted,
    names: () => emitted.map(([name]) => name),
    html: () => renderToString(vue.createSSRApp({ setup: () => ui, render: () => render(vue.proxyRefs(ui), [], props, vue.proxyRefs(ui), {}, {}) })),
    stop: () => scope.stop(),
  }
}
const plan = { rows: [{ bookId: 'book-a', unitIds: ['unit-2', 'unit-1'] }, { bookId: 'book-b', unitIds: [] }], current: 0, units, unitsReady: true }

test('a new plan opens the catalog for its empty row and cannot be cancelled', async () => {
  const c = mount({ rows: [{ bookId: '', unitIds: [] }] })
  try {
    const html = await c.html()
    assert.match(html, /选择词书/)
    assert.match(html, /搜索词书名称/)
    for (const name of ['Fixture A', 'Fixture B', 'Other C']) assert.ok(html.includes(name), name)
    assert.doesNotMatch(html, /取消|添加词书|调整单元/)
    c.ui.pick('book-b')
    assert.deepEqual(c.emitted, [['select-book', 'book-b']], 'the empty current row takes the book')
  } finally { c.stop() }
})

test('by default only the plan books show: no catalog, tags or units', async () => {
  const c = mount(plan)
  try {
    const html = await c.html()
    assert.match(html, /Fixture A/)
    assert.match(html, /2 个单元/)
    assert.match(html, /整本书/)
    assert.match(html, /按顺序学完一本再学下一本/)
    assert.match(html, /＋ 添加词书/)
    assert.doesNotMatch(html, /Other C|教材同步|搜索词书名称|First|已选/)
    assert.equal((html.match(/调整单元/g) ?? []).length, 2)
    assert.equal((html.match(/>移除</g) ?? []).length, 2)
  } finally { c.stop() }
})

test('adjusting a book shows its units in click order; another book is selected first', async () => {
  const c = mount(plan)
  try {
    c.ui.toggleAdjust(0)
    assert.deepEqual(c.emitted, [], 'the current row needs no reload')
    let html = await c.html()
    assert.match(html, /First/)
    assert.match(html, /第2单元/, 'an untitled unit falls back to its number')
    assert.match(html, /已选 2 个单元 · 约 50 词/)
    assert.match(html, /清空，学整本书/)
    assert.match(html, /收起/)
    c.ui.toggleAdjust(0)
    assert.doesNotMatch(await c.html(), /First/)
    c.ui.toggleAdjust(1)
    assert.deepEqual(c.emitted, [['select-row', 1]])
    c.props.current = 1; c.props.units = []; c.props.unitsReady = false; c.props.unitsLoading = true
    html = await c.html()
    assert.match(html, /正在读取单元/)
    c.props.unitsLoading = false; c.props.unitsReady = true
    assert.match(await c.html(), /该书没有可选单元，将按整本书学习/)
  } finally { c.stop() }
})

test('adding a book opens the catalog with search and filters; picking appends it', async () => {
  const c = mount(plan)
  try {
    c.ui.openPicker('add')
    let html = await c.html()
    assert.match(html, /添加词书/)
    assert.match(html, /取消/)
    assert.match(html, /<option value>分类<\/option>/)
    assert.match(html, /已在计划中/)
    c.ui.keyword.value = 'other'
    html = await c.html()
    assert.match(html, /Other C/)
    assert.doesNotMatch(html, /已在计划中/)
    c.ui.keyword.value = ''
    c.ui.category.value = '拓展'
    assert.doesNotMatch(await c.html(), /Other C/)
    c.ui.pick('book-a')
    assert.deepEqual(c.emitted, [], 'a book already in the plan cannot be picked')
    c.ui.pick('book-c')
    assert.deepEqual(c.emitted, [['add-row'], ['select-book', 'book-c']])
    assert.equal(c.ui.picking.value, null)
  } finally { c.stop() }
})

test('replacing a book selects that row first and keeps its place', async () => {
  const c = mount(plan)
  try {
    c.ui.openPicker(1)
    assert.match(await c.html(), /换掉「Fixture B」/)
    c.ui.pick('book-c')
    assert.deepEqual(c.emitted, [['select-row', 1], ['select-book', 'book-c']])
  } finally { c.stop() }
})

test('removing a book reports its index; the last book cannot be removed', async () => {
  const c = mount(plan)
  try {
    c.ui.toggleAdjust(0)
    c.ui.remove(0)
    assert.deepEqual(c.emitted, [['remove-row', 0]])
    assert.equal(c.ui.adjusting.value, null)
    c.props.rows = [{ bookId: 'book-b', unitIds: [] }]
    const html = await c.html()
    assert.doesNotMatch(html, />移除</)
    assert.match(html, /换书/)
  } finally { c.stop() }
})

test('teacher books on a student page keep their book and units; a whole book cannot be adjusted', async () => {
  const c = mount({ rows: [{ bookId: 'book-a', unitIds: ['unit-2'], locked: true, lockedUnitIds: ['unit-2'] }, { bookId: 'book-b', unitIds: [], locked: true, lockedUnitIds: [] }], units, unitsReady: true })
  try {
    let html = await c.html()
    assert.equal((html.match(/老师安排/g) ?? []).length, 2)
    assert.doesNotMatch(html, /换书|>移除</)
    assert.equal((html.match(/调整单元/g) ?? []).length, 1, 'only the book with units can be extended')
    c.ui.toggleAdjust(0)
    html = await c.html()
    assert.match(html, /可以在老师安排的单元后追加单元，或改为整本书/)
    assert.match(html, /改为整本书/)
    assert.match(html, /value="unit-2"[^>]*disabled|disabled[^>]*value="unit-2"/, 'the teacher unit cannot be unticked')
  } finally { c.stop() }
})

test('a unit failure shows on the row with a retry, and an empty or failed catalog explains itself', async () => {
  const c = mount({ ...plan, unitsReady: false, unitsError: '单元列表加载失败，加载成功后才能保存' })
  try {
    assert.match(await c.html(), /单元列表加载失败，加载成功后才能保存/)
    c.ui.toggleAdjust(0)
    assert.match(await c.html(), /重试单元/)
  } finally { c.stop() }
  const empty = mount({ books: [], rows: [{ bookId: '', unitIds: [] }] })
  try { assert.match(await empty.html(), /词库暂时没有可用的词书，暂时无法设置背单词计划/) } finally { empty.stop() }
  const failed = mount({ books: [], booksError: '词书列表加载失败', rows: [{ bookId: '', unitIds: [] }] })
  try {
    const html = await failed.html()
    assert.match(html, /词书列表加载失败/)
    assert.doesNotMatch(html, /暂时无法设置背单词计划/)
  } finally { failed.stop() }
})

test('a disabled list ignores every action', async () => {
  const c = mount({ ...plan, disabled: true })
  try {
    c.ui.toggleAdjust(1); c.ui.openPicker('add'); c.ui.pick('book-c'); c.ui.remove(1)
    assert.deepEqual(c.emitted, [])
    assert.equal(c.ui.adjusting.value, null)
    assert.equal(c.ui.picking.value, null)
  } finally { c.stop() }
})
