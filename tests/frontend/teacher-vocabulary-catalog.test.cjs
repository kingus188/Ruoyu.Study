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
      if (name === '@/utils/vocabularyTabs') return load(path.join(frontend, 'src/utils/vocabularyTabs.ts'))
      if (name === '@/composables/useVocabulary') {
        if (!cache.has(name)) cache.set(name, load(path.join(frontend, 'src/composables/useVocabulary.ts')))
        return cache.get(name)
      }
      if (name === '@/composables/useEnumOptions') return { useEnumOptions: () => ({ enumOptions: vue.ref({ subjects: [] }) }) }
      if (name === '@/composables/useHomework') return { useHomework: () => ({}) }
      if (name === '@shared/composables/useToast') return { useToast: () => ({ showToast: () => {} }) }
      if (name.endsWith('.vue')) return { default: { name, render: () => null } }
      // The setup under test never renders the template, so the gliding-marker directive is inert here.
      if (name === '@shared/utils/glide') return { vGlide: {} }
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

test('CreateTaskModal passes the real catalog DTOs to the form and assigns original book/unit ids in selection order', async () => {
  const h = harness()
  const props = vue.reactive({ visible: false, initialTaskType: 'vocabulary', initialStudentIds: ['student-1'] })
  const c = h.component('CreateTaskModal', props)
  try {
    props.visible = true; await settle()
    assert.deepEqual(c.ui.vocabBooks.value.map(book => [book.id, book.bookName]), [['book-1', 'fixture-book'], ['book-2', 'fixture-other-book']])
    // The form (VocabScopeEditor) reports book and unit ids in the teacher's order.
    c.ui.vocabScope.value = { segments: [{ bookId: 'book-1', unitIds: ['unit-2', 'unit-1'] }], dailyNewWords: 20, ready: true, scopeChanged: true }; await settle()
    await c.ui.handleSubmit()
    const request = h.requests.find(x => x.url.endsWith('/assign'))
    assert.deepEqual(request.body.segments, [{ bookId: 'book-1', unitIds: ['unit-2', 'unit-1'] }])
    assert.deepEqual(request.body.studentIds, ['student-1'])
    assert.equal(request.body.dailyNewWords, 20)
    assert.equal(typeof request.body.operationId, 'string')
    assert.ok(!Object.hasOwn(request.body, 'teacherId'))
  } finally { c.stop() }
})
