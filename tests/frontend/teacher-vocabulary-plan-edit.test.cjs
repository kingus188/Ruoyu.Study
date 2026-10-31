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

const books = [{ id: 'book-1', bookName: 'fixture-book' }, { id: 'book-2', bookName: 'fixture-book-two' }, { id: 'book-3', bookName: 'fixture-book-three' }]
const catalogUnits = {
  'book-1': [{ id: 'unit-1', number: 1, title: 'unit one', wordCount: 5, meaningCount: 5 }, { id: 'unit-2', number: 2, title: 'unit two', wordCount: 7, meaningCount: 7 }, { id: 'unit-3', number: 3, title: 'unit three', wordCount: 9, meaningCount: 9 }],
  'book-2': [{ id: 'unit-b1', number: 1, title: 'book two unit' }],
  'book-3': [{ id: 'unit-c1', number: 1, title: 'book three unit' }],
}
// Non-sorted unit order: the plan keeps the order the teacher originally chose.
const basePlan = { id: 'plan-1', studentId: 'student-1', bookId: 'book-1', unitIds: ['unit-2', 'unit-1'], dailyNewWords: 20, controller: 'Teacher', status: 'Active', version: 3, totalWords: 12 }
const settle = async () => { for (let i = 0; i < 6; i++) { await new Promise(resolve => setImmediate(resolve)); await vue.nextTick() } }
const plain = value => JSON.parse(JSON.stringify(value))
const json = (body, status = 200) => new Response(JSON.stringify(body), { status })

// Compile and run the real VocabPlanDetailModal script/template and useVocabulary.
// Only auth, toast, neighboring components and BFF responses are replaced.
function harness({ plan = basePlan } = {}) {
  const requests = []
  const toasts = []
  const held = []
  let unitsHandler = bookId => json({ success: true, data: { units: catalogUnits[bookId] ?? [] } })
  let putHandler = body => json({ success: true, data: { ...plan, ...body, version: plan.version + 1 } })
  const context = vm.createContext({ console, Response, AbortController, crypto: require('node:crypto').webcrypto })
  const auth = {
    isLoggedIn: vue.ref(true),
    selectedStudent: vue.ref({ id: 'student-1' }),
    apiFetch: async (url, init = {}) => {
      const body = init.body ? JSON.parse(init.body) : undefined
      requests.push({ url, method: init.method || 'GET', body })
      const units = url.match(/\/catalog\/books\/([^/]+)\/units$/)
      if (units) return unitsHandler(decodeURIComponent(units[1]))
      if (url.endsWith('/catalog/books')) return json({ success: true, data: { books } })
      if (url.endsWith('/batch-get')) return json({ success: true, data: { plans: [plan] } })
      if (url.includes('/plans/stats?')) return json({ success: true, data: [{ planId: plan.id, missing: true }] })
      if (init.method === 'PUT') return putHandler(body)
      return json({ success: true, data: null })
    },
  }
  const cache = new Map()
  function load(filename, source = fs.readFileSync(filename, 'utf8')) {
    const exports = {}
    const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    const resolve = name => {
      if (name === 'vue') return { ...vue, onUnmounted: fn => vue.onScopeDispose(fn) }
      if (name === '@/composables/useAuth') return { useAuth: () => auth }
      if (name === '@/composables/useVocabularyPlanStats' || name === '@/composables/useVocabulary' || name === '@/composables/useVocabularyPlanCatalog') {
        if (!cache.has(name)) cache.set(name, load(path.join(frontend, 'src', name.slice(2) + '.ts')))
        return cache.get(name)
      }
      if (name === '@shared/composables/useToast') return { useToast: () => ({ showToast: (...args) => toasts.push(args) }) }
      if (name.endsWith('.vue')) return { default: { name, render: () => null } }
      throw new Error(`Unexpected import: ${name}`)
    }
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(resolve, exports)
    return exports
  }
  const filename = path.join(frontend, 'src/components/VocabPlanDetailModal.vue')
  const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
  const script = compileScript(descriptor, { id: 'plan-edit' })
  const template = compileTemplate({ source: descriptor.template.content, filename, id: 'plan-edit', compilerOptions: { bindingMetadata: script.bindings } })
  assert.deepEqual(template.errors, [])
  const props = vue.reactive({ visible: false, planId: plan.id, studentId: plan.studentId })
  const scope = vue.effectScope()
  const ui = scope.run(() => load(filename, script.content).default.setup(props, { expose: () => {}, emit: () => {} }))
  const renderFn = load(filename + '.render', template.code).render
  return {
    ui, props, requests, toasts, held,
    puts: () => requests.filter(x => x.method === 'PUT'),
    unitRequests: () => requests.filter(x => x.url.endsWith('/units')),
    setUnits: fn => { unitsHandler = fn },
    setPut: fn => { putHandler = fn },
    // Hold unit responses until the test releases them, to model late responses.
    holdUnits: () => { unitsHandler = bookId => new Promise(resolve => held.push({ bookId, release: (units = catalogUnits[bookId] ?? []) => resolve(json({ success: true, data: { units } })) })) },
    render: () => rendered(() => renderFn({}, [], props, vue.proxyRefs(ui), {}, {})),
    stop: () => scope.stop(),
  }
}
function collect(vnode, output = []) {
  if (vnode == null) return output
  if (Array.isArray(vnode)) { vnode.forEach(item => collect(item, output)); return output }
  if (typeof vnode !== 'object') { output.push(vnode); return output }
  output.push(vnode)
  if (Array.isArray(vnode.children) || typeof vnode.children === 'string') collect(vnode.children, output)
  else if (vnode.children && typeof vnode.children === 'object') {
    for (const [name, slot] of Object.entries(vnode.children)) if (name !== '_' && typeof slot === 'function') collect(slot(), output)
  }
  return output
}
function rendered(render) {
  let nodes
  const renderer = vue.createRenderer({ createComment: () => ({}), insert: () => {}, remove: () => {}, parentNode: () => null, nextSibling: () => null })
  const app = renderer.createApp({ render() { nodes = collect(render()); return null } })
  app.mount({}); app.unmount()
  const checkboxes = nodes.filter(x => x?.type === 'input' && x.props?.type === 'checkbox')
  return {
    text: nodes.filter(x => typeof x === 'string').join(' '),
    button: name => nodes.find(node => node?.type === 'button' && collect(node).filter(x => typeof x === 'string').join(' ').includes(name)),
    select: nodes.find(x => x?.type === 'select'),
    units: checkboxes.map(x => x.props.value),
    checked: checkboxes.filter(x => x.props.checked).map(x => x.props.value),
  }
}
async function openEditor(h) {
  h.props.visible = true; await settle()
  assert.ok(h.ui.plan.value, 'plan loaded')
  h.ui.startEdit(); await settle()
}

// The unit and book interaction lives in VocabScopeEditor (teacher-vocabulary-scope-editor.test.cjs);
// these tests cover what the detail drawer sends for each form value.
const scope = (segments, dailyNewWords = 20, extra = {}) => ({ segments, dailyNewWords, ready: true, scopeChanged: true, ...extra })
const original = [{ bookId: 'book-1', unitIds: ['unit-2', 'unit-1'] }]

test('the editor starts from the saved plan and changing only daily words keeps the scope', async () => {
  const h = harness()
  try {
    await openEditor(h)
    assert.deepEqual(plain(h.ui.originalSegments.value), original)
    h.ui.editScope.value = scope(original, 35, { scopeChanged: false })
    await h.ui.saveEdit()
    assert.equal(h.puts().length, 1)
    assert.deepEqual(h.puts()[0].body, { version: 3, dailyNewWords: 35 })
    assert.equal(h.ui.editing.value, false)
  } finally { h.stop() }
})

test('changing units on the same book sends the teacher-ordered unitIds without bookId', async () => {
  const h = harness()
  try {
    await openEditor(h)
    h.ui.editScope.value = scope([{ bookId: 'book-1', unitIds: ['unit-1', 'unit-3'] }])
    await h.ui.saveEdit()
    assert.deepEqual(h.puts()[0].body, { version: 3, dailyNewWords: 20, unitIds: ['unit-1', 'unit-3'] })
  } finally { h.stop() }
})

test('clearing every unit on the same book is an explicit whole-book choice', async () => {
  const h = harness()
  try {
    await openEditor(h)
    h.ui.editScope.value = scope([{ bookId: 'book-1', unitIds: null }])
    await h.ui.saveEdit()
    assert.deepEqual(h.puts()[0].body, { version: 3, dailyNewWords: 20, unitIds: [] })
  } finally { h.stop() }
})

test('choosing another single book sends the new book with its units', async () => {
  const h = harness()
  try {
    await openEditor(h)
    h.ui.editScope.value = scope([{ bookId: 'book-2', unitIds: ['unit-b1'] }], 25)
    await h.ui.saveEdit()
    assert.deepEqual(h.puts()[0].body, { version: 3, dailyNewWords: 25, bookId: 'book-2', unitIds: ['unit-b1'] })
  } finally { h.stop() }
})

test('a form that is not ready cannot be saved', async () => {
  const h = harness()
  try {
    await openEditor(h)
    h.ui.editScope.value = scope([{ bookId: 'book-2', unitIds: null }], 20, { ready: false })
    assert.equal(h.ui.canSaveEdit.value, false)
    await h.ui.saveEdit()
    assert.equal(h.puts().length, 0)
  } finally { h.stop() }
})

for (const [status, errorCode, message] of [
  [403, 'VOCAB_PLAN_FORBIDDEN', '当前无权修改该计划'],
  [503, 'VOCAB_SERVICE_UNAVAILABLE', '词汇学习服务暂时不可用，请稍后重试'],
])
  test(`save failure ${status} keeps the existing warning and stays in the editor`, async () => {
    const h = harness()
    h.setPut(() => json({ success: false, errorCode }, status))
    try {
      await openEditor(h)
      h.ui.editScope.value = scope(original, 40, { scopeChanged: false })
      await h.ui.saveEdit()
      assert.deepEqual(h.puts()[0].body, { version: 3, dailyNewWords: 40 })
      assert.deepEqual(h.toasts.at(-1), [message, 'warning'])
      assert.equal(h.ui.editing.value, true)
      assert.equal(h.ui.saving.value, false)
    } finally { h.stop() }
  })

test('each edit session restarts the form from the saved plan', async () => {
  const h = harness()
  try {
    await openEditor(h)
    const first = h.ui.editEpoch.value
    h.ui.editScope.value = scope([{ bookId: 'book-2', unitIds: null }])
    h.ui.cancelEdit()
    h.ui.startEdit(); await settle()
    assert.equal(h.ui.editEpoch.value, first + 1)
    assert.equal(h.ui.editScope.value, null)
  } finally { h.stop() }
})

// ===== ADR-0019 continuous plans: ordered multi-book scope =====

const twoBookPlan = { ...basePlan, segments: [{ bookId: 'book-1', unitIds: ['unit-2', 'unit-1'] }, { bookId: 'book-2', unitIds: null }] }

test('a multi-book plan lists its books in order and saving sends the complete book list', async () => {
  const h = harness({ plan: twoBookPlan })
  try {
    h.props.visible = true; await settle()
    assert.ok(h.render().text.includes('fixture-book-two · 整本书'), 'detail lists every book')
    h.ui.startEdit(); await settle()
    assert.deepEqual(plain(h.ui.originalSegments.value), twoBookPlan.segments)
    h.ui.editScope.value = scope([{ bookId: 'book-2', unitIds: null }, { bookId: 'book-1', unitIds: ['unit-2', 'unit-1'] }, { bookId: 'book-3', unitIds: ['unit-c1'] }])
    await h.ui.saveEdit()
    assert.deepEqual(h.puts()[0].body, { version: 3, dailyNewWords: 20, segments: [{ bookId: 'book-2', unitIds: null }, { bookId: 'book-1', unitIds: ['unit-2', 'unit-1'] }, { bookId: 'book-3', unitIds: ['unit-c1'] }] })
  } finally { h.stop() }
})

test('removing a book from a multi-book plan sends the shorter list', async () => {
  const h = harness({ plan: twoBookPlan })
  try {
    await openEditor(h)
    h.ui.editScope.value = scope([{ bookId: 'book-2', unitIds: null }])
    await h.ui.saveEdit()
    assert.deepEqual(h.puts()[0].body, { version: 3, dailyNewWords: 20, segments: [{ bookId: 'book-2', unitIds: null }] })
  } finally { h.stop() }
})

test('a student-controlled plan warns that saving transfers control to the teacher', async () => {
  const h = harness({ plan: { ...basePlan, controller: 'Student' } })
  try {
    await openEditor(h)
    assert.ok(h.render().text.includes('保存后计划转为由你控制，不会新建作业。'))
  } finally { h.stop() }
})

test('teacher edit uses the shared settings form and offers no review-only switch', async () => {
  const h = harness()
  try {
    await openEditor(h)
    const source = fs.readFileSync(path.join(frontend, 'src/components/VocabPlanDetailModal.vue'), 'utf8')
    assert.match(source, /<VocabScopeEditor/)
    assert.equal(h.ui.editReviewOnly, undefined)
    assert.doesNotMatch(h.render().text, /只复习已学词|学习新词与复习/)
    assert.equal(h.requests.some(request => request.url.includes('/end')), false)
  } finally { h.stop() }
})
