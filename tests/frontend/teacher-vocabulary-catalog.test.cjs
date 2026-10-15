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
const books = [{ id: 'book-1', bookName: 'fixture-book' }, { id: 'book-2', bookName: 'fixture-other-book' }]
const units = [
  { id: 'unit-1', number: 1, title: 'fixture-unit', wordCount: 5, meaningCount: 6 },
  { id: 'unit-2', number: 2, title: null, wordCount: 7, meaningCount: 8 },
  { id: 'unit-3', number: 3, title: '', wordCount: 9, meaningCount: 10 },
  { id: 'unit-4', number: 4, title: '  ', wordCount: 11, meaningCount: 12 },
]
const plan = { id: 'plan-1', studentId: 'student-1', bookId: 'book-1', unitIds: [], dailyNewWords: 20, controller: 'Teacher', status: 'Active', version: 7 }
const settle = async () => { for (let i = 0; i < 12; i++) { await Promise.resolve(); await vue.nextTick() } }

// Compile and execute the actual script and template. Only neighboring components,
// auth and BFF responses are replaced; catalog parsing and request bodies stay real.
function harness({ catalog = books, catalogSuccess = true, catalogUnits = units } = {}) {
  const requests = []
  const events = []
  const context = vm.createContext({ console, Response, AbortController, crypto: require('node:crypto').webcrypto })
  const auth = { isLoggedIn: vue.ref(true), selectedStudent: vue.ref({ id: 'student-1' }), students: vue.ref([{ id: 'student-1', name: 'Fixture student' }]), teacherSubjects: vue.ref([3]), apiFetch: async (url, init = {}) => {
    const body = init.body ? JSON.parse(init.body) : undefined
    requests.push({ url, method: init.method || 'GET', body })
    let data
    if (url.endsWith('/units')) data = { units: catalogUnits }
    else if (url.endsWith('/catalog/books')) return new Response(JSON.stringify({ success: catalogSuccess, data: { books: catalog }, message: 'Fixture unavailable' }))
    else if (url.endsWith('/batch-get')) data = { plans: [plan] }
    else if (url.includes('/plans/stats?')) data = [{ planId: 'plan-1', missing: true }]
    else if (url.endsWith('/plan')) data = { active: null, latestFinished: null }
    else if (url.endsWith('/assign')) data = { operationId: body.operationId, results: [{ studentId: 'student-1', studentName: 'Fixture student', status: 'created' }] }
    else data = { ...plan, ...body }
    return new Response(JSON.stringify({ success: true, data }))
  } }
  const cache = new Map()
  function load(filename, source = fs.readFileSync(filename, 'utf8')) {
    const exports = {}
    const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    const resolve = name => {
      if (name === 'vue') return { ...vue, onUnmounted: fn => vue.onScopeDispose(fn) }
      if (name === '@/composables/useAuth') return { useAuth: () => auth }
      if (name === '@/composables/useVocabularyPlanStats' || name === '@/composables/useVocabularyPlanCatalog') {
        if (!cache.has(name)) cache.set(name, load(path.join(frontend, 'src', name.slice(2) + '.ts')))
        return cache.get(name)
      }
      if (name === '@/composables/useVocabulary') {
        if (!cache.has(name)) cache.set(name, load(path.join(frontend, 'src/composables/useVocabulary.ts')))
        return cache.get(name)
      }
      if (name === '@/composables/useEnumOptions') return { useEnumOptions: () => ({ enumOptions: vue.ref({ subjects: [] }) }) }
      if (name === '@/composables/useHomework') return { useHomework: () => ({}) }
      if (name === '@shared/composables/useToast') return { useToast: () => ({ showToast: () => {} }) }
      if (name.endsWith('.vue')) return { default: { name, render: () => null } }
      throw new Error(`Unexpected import: ${name}`)
    }
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(resolve, exports)
    return exports
  }
  function component(name, props) {
    const filename = path.join(frontend, 'src/components', name + '.vue')
    const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
    const script = compileScript(descriptor, { id: name })
    const render = compileTemplate({ source: descriptor.template.content, filename, id: name, compilerOptions: { bindingMetadata: script.bindings } })
    assert.deepEqual(render.errors, [])
    const scope = vue.effectScope()
    const ui = scope.run(() => load(filename, script.content).default.setup(props, { expose: () => {}, emit: (...args) => events.push(args) }))
    const renderFn = load(filename + '.render', render.code).render
    return { ui, render: () => renderFn({}, [], props, vue.proxyRefs(ui), {}, {}), stop: () => scope.stop() }
  }
  return { component, requests, events }
}
function nodes(vnode, output = []) {
  if (vnode == null) return output
  if (Array.isArray(vnode)) { vnode.forEach(item => nodes(item, output)); return output }
  if (typeof vnode !== 'object') { output.push(vnode); return output }
  output.push(vnode)
  if (Array.isArray(vnode.children) || typeof vnode.children === 'string') nodes(vnode.children, output)
  else if (vnode.children && typeof vnode.children === 'object') {
    for (const [name, slot] of Object.entries(vnode.children)) if (name !== '_' && typeof slot === 'function') nodes(slot(), output)
  }
  return output
}
function labels(component) {
  let rendered
  // Keep Vue's render context active while evaluating directives and slot bodies.
  const renderer = vue.createRenderer({
    createComment: () => ({}), insert: () => {}, remove: () => {},
    parentNode: () => null, nextSibling: () => null,
  })
  const app = renderer.createApp({ render() { rendered = nodes(component.render()); return null } })
  app.mount({}); app.unmount()
  return { text: rendered.filter(x => typeof x === 'string').join(' '), options: rendered.filter(x => x?.type === 'option'), checkboxes: rendered.filter(x => x?.type === 'input' && x.props?.type === 'checkbox') }
}
function checkCatalog(component) {
  const rendered = labels(component)
  for (const label of ['fixture-book', 'fixture-unit', '第2单元', '第3单元', '第4单元']) assert.ok(rendered.text.includes(label), label)
  assert.ok(rendered.options.some(x => x.props.value === 'book-1' && x.children.includes('fixture-book')))
  for (const unit of units) assert.ok(rendered.checkboxes.some(x => x.props.value === unit.id))
}

test('CreateTaskModal renders real DTOs and assigns original book/unit ids in selection order', async () => {
  const h = harness()
  const c = h.component('CreateTaskModal', vue.reactive({ visible: false }))
  try {
    c.ui.switchTaskType('vocabulary'); await settle()
    c.ui.selectedBookId.value = 'book-1'; await settle()
    checkCatalog(c)
    c.ui.toggleStudent('student-1'); c.ui.title.value = 'Fixture assignment'
    c.ui.toggleUnit('unit-2'); c.ui.toggleUnit('unit-1'); await settle()
    await c.ui.handleSubmit()
    const request = h.requests.find(x => x.url.endsWith('/assign'))
    assert.equal(request.body.bookId, 'book-1')
    assert.deepEqual(request.body.unitIds, ['unit-2', 'unit-1'])
    assert.deepEqual(request.body.studentIds, ['student-1'])
    assert.equal(request.body.dailyNewWords, 20)
    assert.equal(typeof request.body.operationId, 'string')
    assert.ok(!Object.hasOwn(request.body, 'teacherId'))
  } finally { c.stop() }
})

test('Detail loads bookName and real unit labels before editing and saves original ids', async () => {
  const h = harness()
  const props = vue.reactive({ visible: false, planId: 'plan-1' })
  const c = h.component('VocabPlanDetailModal', props)
  try {
    props.visible = true; await settle()
    assert.equal(c.ui.bookDisplayName.value, 'fixture-book')
    c.ui.startEdit(); await settle(); checkCatalog(c)
    assert.equal(c.ui.bookDisplayName.value, 'fixture-book')
    c.ui.changeEditBook('book-2'); await settle()
    c.ui.toggleEditUnit('unit-4'); c.ui.toggleEditUnit('unit-1')
    await c.ui.saveEdit()
    const request = h.requests.find(x => x.method === 'PUT')
    assert.deepEqual(request.body, { version: 7, dailyNewWords: 20, bookId: 'book-2', unitIds: ['unit-4', 'unit-1'] })
    assert.equal(c.ui.bookDisplayName.value, 'fixture-other-book')
  } finally { c.stop() }
})

for (const catalogSuccess of [true, false]) {
  test(`Detail empty/unavailable catalog keeps bookId fallback (${catalogSuccess})`, async () => {
    const h = harness({ catalog: [], catalogSuccess, catalogUnits: [] })
    const props = vue.reactive({ visible: false, planId: 'plan-1' })
    const c = h.component('VocabPlanDetailModal', props)
    try {
      props.visible = true; await settle(); c.ui.startEdit(); await settle()
      assert.equal(c.ui.bookDisplayName.value, 'book-1')
      assert.ok(labels(c).text.includes('book-1'))
      assert.equal(labels(c).checkboxes.length, 0)
    } finally { c.stop() }
  })
}

test('Create empty unit catalog retains the existing whole-book hint', async () => {
  const h = harness({ catalogUnits: [] })
  const c = h.component('CreateTaskModal', { visible: false })
  try {
    c.ui.switchTaskType('vocabulary'); await settle(); c.ui.selectedBookId.value = 'book-1'; await settle()
    assert.ok(labels(c).text.includes('该书没有可选单元，将按整本书学习'))
    assert.equal(labels(c).checkboxes.filter(x => String(x.props.value).startsWith('unit-')).length, 0)
  } finally { c.stop() }
})

function catalogHarness() {
  const requests = [], cache = new Map(), context = vm.createContext({ console, Response, AbortController })
  let handler = url => new Response(JSON.stringify({ success: true, data: url.endsWith('/units') ? { units } : { books } }))
  const auth = { apiFetch: (url, init) => { requests.push({ url, signal: init.signal }); return handler(url, init) } }
  function load(name) {
    if (cache.has(name)) return cache.get(name)
    const exports = {}, code = ts.transpileModule(fs.readFileSync(path.join(frontend, 'src/composables', name + '.ts'), 'utf8'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(id => id === 'vue' ? { ...vue, onUnmounted: fn => vue.onScopeDispose(fn) } : id.endsWith('useAuth') ? { useAuth: () => auth } : load(id.split('/').at(-1)), exports)
    cache.set(name, exports); return exports
  }
  const scope = vue.effectScope(), owner = vue.ref('student-1'), plans = vue.ref([{ ...plan, unitIds: ['unit-2', 'unit-1'] }])
  const ui = scope.run(() => load('useVocabularyPlanCatalog').useVocabularyPlanCatalog(plans, owner))
  return { ui, plans, owner, requests, setHandler(fn) { handler = fn }, stop() { scope.stop() } }
}
test('plan label catalog retains unit order and real names, supports independent failure/retry without changing identifiers', async () => {
  const h = catalogHarness()
  try {
    await settle()
    assert.equal(h.ui.bookName(h.plans.value[0]), 'fixture-book')
    assert.deepEqual([...h.ui.unitNames(h.plans.value[0])], ['第2单元', 'fixture-unit'])
    assert.equal(h.ui.bookNameMissing(h.plans.value[0]), false)
    h.setHandler(() => new Response(JSON.stringify({ success: false }), { status: 503 }))
    await h.ui.refreshCatalog()
    assert.match(h.ui.catalogError.value, /未刷新/)
    assert.equal(h.ui.bookName(h.plans.value[0]), 'fixture-book')
    assert.deepEqual([...h.plans.value[0].unitIds], ['unit-2', 'unit-1'])
    h.setHandler(url => new Response(JSON.stringify({ success: true, data: url.endsWith('/units') ? { units } : { books } })))
    await h.ui.refreshCatalog()
    assert.equal(h.ui.catalogError.value, '')
  } finally { h.stop() }
})
for (const action of ['switch', 'close', 'clear-plan', 'unmount', 'retry']) test(`catalog ${action} aborts and discards a late response`, async () => {
  const h = catalogHarness()
  try {
    await settle()
    const held = []
    h.setHandler(() => new Promise(resolve => held.push(resolve)))
    const pending = h.ui.refreshCatalog(); const old = h.requests.slice(-2)
    h.setHandler(url => new Response(JSON.stringify({ success: true, data: url.endsWith('/units') ? { units: [] } : { books: [] } })))
    if (action === 'switch') h.owner.value = 'student-2'
    else if (action === 'close') h.owner.value = null
    else if (action === 'clear-plan') h.plans.value = []
    else if (action === 'retry') await h.ui.refreshCatalog()
    else h.stop()
    await settle()
    assert.ok(old.every(request => request.signal.aborted))
    held.forEach(resolve => resolve(new Response(JSON.stringify({ success: true, data: { books: [{ id: 'book-1', bookName: 'LATE' }], units } }))))
    await pending; await settle()
    assert.ok(!h.ui.books.value.some(book => book.bookName === 'LATE'))
  } finally { if (action !== 'unmount') h.stop() }
})
