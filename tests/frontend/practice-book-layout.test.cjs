// The re-practice mistake book (shared PracticeBook) replaces the plain mistake archive in both portals.
// Mounts the real SFC with a minimal renderer: the toolbar must stick flush with the portal view's top
// edge (useStickyBar is real; the nodes fake just enough layout), and paging must use the shared
// ListPagination like the plain archive. Child components are stubs; practice.ts and dateTime.ts are real.
// The full click-through flow lives in mistake-repractice.test.cjs (needs Playwright).
const { test } = require('node:test')
const { emptyStateModule } = require('./empty-state-fixture.cjs')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')

const root = path.resolve(__dirname, '../..')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')
const req = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const vue = req('vue')
const ts = req('typescript')
const compiler = req('@vue/compiler-sfc')
const practiceDir = path.join(shared, 'components/practice')

const transpile = source =>
  ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText

// A fake page: scroll listeners, animation frames and the view's computed top padding.
function createPage() {
  const listeners = new Set()
  const frames = []
  const page = {
    listeners,
    padding: '28px',
    flush() { while (frames.length) frames.shift()() },
    scroll() { for (const listener of listeners) listener() },
    globals: {
      document: {
        addEventListener: (type, fn) => { if (type === 'scroll') listeners.add(fn) },
        removeEventListener: (type, fn) => { if (type === 'scroll') listeners.delete(fn) },
      },
      requestAnimationFrame: fn => frames.push(fn),
      cancelAnimationFrame: () => {},
      getComputedStyle: () => ({ paddingTop: page.padding }),
    },
  }
  page.globals.window = { addEventListener() {}, removeEventListener() {}, dispatchEvent() {} }
  return page
}

function load(page) {
  const modules = new Map()
  const stub = name => ({
    name,
    props: ['currentPage', 'totalPages', 'totalCount', 'countUnit', 'label'],
    emits: ['change'],
    render() {
      return vue.h('stub', { 'data-stub': name, 'data-props': { ...this.$props }, onChange: p => this.$emit('change', p) })
    },
  })
  const context = vm.createContext({ console, Error, Promise, Date, JSON, Map, Set, Object, Array, String, Number, Boolean, parseFloat, setTimeout, clearTimeout, confirm: () => true, ...page.globals })
  const run = (file, code) => {
    if (modules.has(file)) return modules.get(file)
    const exports = {}
    modules.set(file, exports)
    const resolve = name => {
      if (name === 'vue') return vue
      if (name === '@shared/utils/dateTime') return run('dateTime', transpile(fs.readFileSync(path.join(shared, 'utils/dateTime.ts'), 'utf8')))
      if (name === '@shared/utils/record') return run('record', transpile(fs.readFileSync(path.join(shared, 'utils/record.ts'), 'utf8')))
      if (name === './dateTime') return resolve('@shared/utils/dateTime')
      if (name === '@shared/utils/imageState') return { vImageState: {} }
      if (name === './practice') return run('practice', transpile(fs.readFileSync(path.join(practiceDir, 'practice.ts'), 'utf8')))
      if (name === '../../composables/useStickyBar') return run('sticky', transpile(fs.readFileSync(path.join(shared, 'composables/useStickyBar.ts'), 'utf8')))
      if (name === '../data/EmptyState.vue') return emptyStateModule(vue)
      if (name === '../common/SkeletonCard.vue') return { __esModule: true, default: stub('SkeletonCard') }
      if (name === '../common/ListPagination.vue') return { __esModule: true, default: stub('ListPagination') }
      if (name === '../common/ConfirmDialog.vue' || /^\.\/Practice\w+\.vue$/.test(name)) return { __esModule: true, default: stub(name) }
      throw new Error(`Unexpected import ${name}`)
    }
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(resolve, exports)
    return exports
  }
  const filename = path.join(practiceDir, 'PracticeBook.vue')
  const { descriptor } = compiler.parse(fs.readFileSync(filename, 'utf8'), { filename })
  // defineProps<Context …> resolves its type from practice.ts, which needs file access and TypeScript.
  compiler.registerTS(() => ts)
  const files = { fileExists: file => fs.existsSync(file), readFile: file => fs.readFileSync(file, 'utf8') }
  const script = compiler.compileScript(descriptor, { id: 'practice-book', inlineTemplate: true, fs: files })
  return run('book', transpile(script.content)).default
}

const classOf = node =>
  [node.props?.class].flat(Infinity).map(c => (c && typeof c === 'object' ? Object.keys(c).filter(k => c[k]).join(' ') : c || '')).join(' ')
const hasClass = (node, name) => classOf(node).split(/\s+/).includes(name)
const all = (node, match, found = []) => {
  if (match(node)) found.push(node)
  node.children?.forEach(child => all(child, match, found))
  return found
}
const byClass = (host, name) => all(host, node => hasClass(node, name))
const text = node => (node.text ?? '') + (node.children || []).map(text).join('')

function element(type) {
  const node = {
    type, props: {}, children: [], parent: null, top: 0, scrollTop: 0, scrolledIntoView: 0,
    addEventListener() {}, removeEventListener() {},
    querySelector: selector => all(node, n => n !== node && hasClass(n, selector.slice(1)))[0] || null,
    closest(selector) {
      for (let n = node; n; n = n.parent) if (hasClass(n, selector.slice(1))) return n
      return null
    },
    getBoundingClientRect: () => ({ top: node.top }),
    scrollIntoView() { node.scrolledIntoView++ },
  }
  return node
}
const ops = {
  createElement: element,
  createText: text => ({ type: '#text', text }),
  createComment: text => ({ type: '#comment', text }),
  setText: (node, text) => { node.text = text },
  setElementText: (node, text) => { node.text = text; node.children = [] },
  insert: (node, parent, anchor) => {
    node.parent = parent
    const at = anchor ? parent.children.indexOf(anchor) : -1
    if (at < 0) parent.children.push(node)
    else parent.children.splice(at, 0, node)
  },
  remove: node => { if (node.parent) node.parent.children = node.parent.children.filter(child => child !== node) },
  parentNode: node => node.parent,
  nextSibling: node => {
    const siblings = node.parent?.children || []
    return siblings[siblings.indexOf(node) + 1] || null
  },
  patchProp: (node, key, previous, next) => { node.props[key] = next },
}
const settle = async () => { for (let i = 0; i < 6; i++) { await new Promise(r => setImmediate(r)); await vue.nextTick() } }

const days = n => new Date(Date.now() - n * 86400000).toISOString()
const records = Array.from({ length: 12 }, (_, i) => ({
  id: 'r' + i, questionId: 'q' + i, subject: 2, grade: 7, statement: 'Example ' + i,
  linked: true, added: false, collectedAt: days(i + 1),
}))
const book = { records, questions: [], lists: [] }

async function mount(data = book) {
  const page = createPage()
  // The host plays the portal view: the scroll container whose top padding the toolbar must cover.
  const view = element('main')
  view.props.class = 'portal-view'
  const app = vue.createRenderer(ops).createApp(load(page), { studentId: 'student-a', fetcher: async () => new Response(JSON.stringify(data)) })
  app.mount(view)
  await settle()
  page.flush()
  await settle()
  return { page, view, app }
}

test('the toolbar sticks flush with the portal view and casts its shadow only while stuck', async () => {
  const { page, view, app } = await mount()
  const section = byClass(view, 'rp-book')[0]
  const toolbar = byClass(view, 'rp-toolbar')[0]
  assert.equal(section.props.style['--stick-gap'], '28px', 'the view padding becomes the stick gap')
  assert.equal(hasClass(toolbar, 'is-stuck'), false, 'at rest the toolbar is part of the page')

  view.scrollTop = 400
  toolbar.top = 0
  page.scroll()
  page.flush()
  await settle()
  assert.equal(hasClass(toolbar, 'is-stuck'), true)

  // A skin or breakpoint with another padding moves the stick point with it.
  page.padding = '8px'
  view.scrollTop = 0
  toolbar.top = 60
  page.scroll()
  page.flush()
  await settle()
  assert.equal(section.props.style['--stick-gap'], '8px')
  assert.equal(hasClass(toolbar, 'is-stuck'), false)

  app.unmount()
  assert.equal(page.listeners.size, 0, 'the scroll listener goes with the book')
})

test('the book pages with the shared ListPagination and returns to its top on a page change', async () => {
  const { view, app } = await mount()
  const pagers = all(view, node => node.props?.['data-stub'] === 'ListPagination')
  assert.equal(pagers.length, 1)
  assert.deepEqual(pagers[0].props['data-props'], { currentPage: 1, totalPages: 2, totalCount: 12, countUnit: '道', label: '错题分页' })
  assert.equal(byClass(view, 'rp-pager').length, 0, 'the hand-rolled pager is gone')
  assert.equal(byClass(view, 'rp-card').length, 10)

  const section = byClass(view, 'rp-book')[0]
  pagers[0].props.onChange(2)
  await settle()
  assert.equal(byClass(view, 'rp-card').length, 2)
  assert.deepEqual(byClass(view, 'rp-card').map(card => text(card).includes('Example 10') || text(card).includes('Example 11')), [true, true])
  assert.equal(all(view, node => node.props?.['data-stub'] === 'ListPagination')[0].props['data-props'].currentPage, 2)
  assert.equal(section.scrolledIntoView, 1)
  app.unmount()
})

test('a mistake card names its grade the way the backend does, high school included', async () => {
  const grades = [6, 8, 10, 12, 0]
  const { view, app } = await mount({ ...book, records: grades.map((grade, i) => ({ ...records[i], grade })) })
  const heads = byClass(view, 'rp-card').map(text)
  for (const [i, name] of ['六年级', '初二', '高一', '高三', '年级未设置'].entries()) assert.ok(heads[i].includes(name), `${name}: ${heads[i]}`)
  app.unmount()
})

test('the first read holds the host back with a skeleton, but not for longer than the limit', async () => {
  const start = async () => {
    const page = createPage()
    const timers = []
    page.globals = { ...page.globals, setTimeout: (run, ms) => { timers.push({ run, ms }); return timers.length }, clearTimeout: id => { if (id) timers[id - 1].run = () => {} } }
    const events = []
    let answer
    const reply = new Promise(resolve => { answer = resolve })
    const view = element('main')
    view.props.class = 'portal-view'
    const app = vue.createRenderer(ops).createApp(load(page), { studentId: 'student-a', fetcher: () => reply,
      onProbing: on => events.push('probing ' + on), onReady: on => events.push('ready ' + on) })
    app.mount(view)
    await settle()
    return { view, app, events, timers, answer: async response => { answer(response); await settle() } }
  }
  const quick = await start()
  assert.deepEqual(quick.events, ['probing true'])
  assert.equal(byClass(quick.view, 'rp-book').length, 0)
  await quick.answer(new Response(JSON.stringify(book)))
  assert.deepEqual(quick.events, ['probing true', 'ready true', 'probing false'], 'the book is ready before the host is released, so the plain archive never flashes')
  quick.app.unmount()

  const missing = await start()
  await missing.answer(new Response('', { status: 503 }))
  assert.deepEqual(missing.events, ['probing true', 'probing false'], 'without a book the plain archive takes over')
  missing.app.unmount()

  const slow = await start()
  assert.equal(slow.timers[0].ms, 3000)
  slow.timers[0].run()
  assert.deepEqual(slow.events, ['probing true', 'probing false'])
  await slow.answer(new Response(JSON.stringify(book)))
  assert.deepEqual(slow.events, ['probing true', 'probing false', 'ready true'], 'a late book still replaces the archive')
  slow.app.unmount()
})

test('the practice styles leave the shared pagination its own controls and pin the toolbar by the gap', () => {
  const css = fs.readFileSync(path.join(practiceDir, 'practice.css'), 'utf8')
  const excluded = ':not(:where(.list-pagination *))'
  // Each generic control rule would otherwise outrank ListPagination's scoped rules.
  for (const rule of [
    '.rp :is(input:not([type=checkbox],[type=file]),select,textarea,button:not(.rp-plain))',
    '.rp :is(button,.rp-picker)',
    '.rp button:not(.rp-plain)',
    '.rp :is(button:disabled,.is-busy)',
    '.rp :is(button,select,input,textarea,summary):focus-visible',
    '.rp button:enabled:not(.rp-plain):hover',
  ]) {
    assert.ok(css.includes(rule + excluded), rule)
    assert.ok(!css.includes(rule + ' {') && !css.includes(rule + ','), rule + ' has no unexcluded copy')
  }
  assert.match(css, /\.rp-toolbar \{\r?\n\s*position:sticky;top:calc\(-1 \* var\(--stick-gap, 0px\)\)/)
  assert.match(css, /\.rp-toolbar\.is-stuck \{box-shadow:/)
  assert.match(css, /\.rp-book > \.ip-alert \{top:calc\(58px - var\(--stick-gap, 0px\)\)\}/)
})

test('the analysis archive shares the same sticky-bar measurement', () => {
  const source = fs.readFileSync(path.join(shared, 'components/data/AnalysisReports.vue'), 'utf8')
  assert.match(source, /useStickyBar\(\(\) => root\.value\?\.querySelector\('\.topline'\)\)/)
  assert.doesNotMatch(source, /getComputedStyle\(scroller\)/, 'no second copy of the measurement')
})
