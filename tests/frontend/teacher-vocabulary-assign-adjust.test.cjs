// IKLY0R: students with an active plan cannot be assigned again; teachers adjust that plan
// in the student's vocabulary drawer. Compiles and runs the real CreateTaskModal script/template
// with useVocabulary and useHomework; only auth, toast, neighboring components and BFF responses are fake.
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

const settle = async () => { for (let i = 0; i < 8; i++) { await new Promise(resolve => setImmediate(resolve)); await vue.nextTick() } }
const json = (data, status = 200) => new Response(JSON.stringify(status === 200 ? { success: true, data } : { success: false, errorCode: 'VOCAB_SERVICE_UNAVAILABLE' }), { status })
const studentList = ['a', 'b', 'c', 'd', 'e', 'f'].map(id => ({ id: `student-${id}`, name: `Student ${id.toUpperCase()}` }))
const activePlan = (studentId, controller = 'Student') => ({ id: `plan-${studentId}`, studentId, bookId: 'book-1', unitIds: ['unit-1'], dailyNewWords: 20, controller, controllerTeacherId: controller === 'Teacher' ? 'teacher-1' : null, status: 'Active', version: 4, totalWords: 30 })
const books = [{ id: 'book-1', bookName: 'fixture-book' }]
const units = [{ id: 'unit-1', number: 1, title: 'unit one' }, { id: 'unit-2', number: 2, title: 'unit two' }]

function harness({ withPlan = ['student-b'], failing = [], hold = false, assignResults = null, detailPlan = null, catalogBooks = books, planController = 'Student', homeworkReply = null } = {}) {
  const requests = [], toasts = [], events = [], held = []
  let inFlight = 0, maxInFlight = 0
  const context = vm.createContext({ console, Response, AbortController, crypto: require('node:crypto').webcrypto })
  const auth = {
    isLoggedIn: vue.ref(true),
    selectedStudent: vue.ref({ id: 'student-b', name: 'Student B' }),
    students: vue.ref(studentList.map(s => ({ ...s }))),
    teacherSubjects: vue.ref([3]),
    apiFetch: async (url, init = {}) => {
      const body = init.body ? JSON.parse(init.body) : undefined
      const request = { url, method: init.method || 'GET', body, signal: init.signal }
      requests.push(request)
      if (url === '/api/homework' || url === '/api/admin/homework/periodic') {
        if (homeworkReply) return homeworkReply(request)
        return url === '/api/homework'
          ? json({ homework_id: 'homework-1' })
          : new Response(JSON.stringify({ homework_ids: ['homework-1'] }))
      }
      const planRead = url.match(/\/students\/([^/]+)\/plan$/)
      if (planRead) {
        const studentId = decodeURIComponent(planRead[1])
        const respond = () => failing.includes(studentId)
          ? json(null, 503)
          : json({ active: withPlan.includes(studentId) ? activePlan(studentId, planController) : null, latestFinished: null })
        if (!hold) return respond()
        inFlight++; maxInFlight = Math.max(maxInFlight, inFlight)
        return new Promise(resolve => held.push({ studentId, request, release: () => { inFlight--; resolve(respond()) } }))
      }
      if (url.endsWith('/catalog/books')) return json({ books: catalogBooks })
      if (url.endsWith('/units')) return json({ units })
      if (url.endsWith('/assign')) {
        const results = assignResults ?? body.studentIds.map(studentId => ({ studentId, studentName: studentId, status: 'created', planId: `plan-${studentId}`, homeworkId: `hw-${studentId}` }))
        return json({ operationId: body.operationId, results })
      }
      if (init.method === 'PUT') return json({ ...detailPlan, ...body, version: detailPlan.version + 1 })
      return json(null)
    },
  }
  const cache = new Map()
  function load(filename, source = fs.readFileSync(filename, 'utf8')) {
    const exports = {}
    const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    const resolve = name => {
      if (name === 'vue') return { ...vue, onUnmounted: fn => vue.onScopeDispose(fn) }
      if (name === '@/composables/useAuth') return { useAuth: () => auth }
      if (name === '@/composables/useVocabulary' || name === '@/composables/useHomework' || name === '@/utils/vocabularyTabs') {
        if (!cache.has(name)) cache.set(name, load(path.join(frontend, 'src', name.slice(2) + '.ts')))
        return cache.get(name)
      }
      if (name === '@/composables/useEnumOptions') return { useEnumOptions: () => ({ enumOptions: vue.ref({ subjects: [] }) }) }
      if (name === '@shared/composables/useToast') return { useToast: () => ({ showToast: (...args) => toasts.push(args) }) }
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
    const compiled = compileTemplate({ source: descriptor.template.content, filename, id: name, compilerOptions: { bindingMetadata: script.bindings } })
    assert.deepEqual(compiled.errors, [])
    const emit = (...args) => events.push(args)
    const scope = vue.effectScope()
    const ui = scope.run(() => load(filename, script.content).default.setup(props, { expose: () => {}, emit }))
    const renderFn = load(filename + '.render', compiled.code).render
    const ctx = vue.proxyRefs({ ...ui, $emit: emit })
    return { ui, render: () => rendered(() => renderFn(ctx, [], props, ctx, {}, {})), stop: () => scope.stop() }
  }
  return {
    auth, requests, toasts, events, held, component,
    planReads: () => requests.filter(r => /\/students\/[^/]+\/plan$/.test(r.url)),
    maxInFlight: () => maxInFlight,
    releaseAll: async () => { while (held.length) { held.shift().release(); await settle() } },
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
  const text = nodes.filter(x => typeof x === 'string').join(' ')
  const buttonText = node => collect(node.children).filter(x => typeof x === 'string').join('').trim()
  return {
    text,
    nodes,
    checkbox: value => nodes.find(x => x?.type === 'input' && x.props?.type === 'checkbox' && x.props.value === value),
    button: label => nodes.find(x => x?.type === 'button' && buttonText(x).includes(label)),
  }
}

// Homework and check-in creation always use the current page student.
for (const taskType of ['normal', 'periodic']) {
  test(`${taskType} has no student picker and submits exactly one assignment for the page student`, async () => {
    const h = harness()
    const props = vue.reactive({ visible: false, initialTaskType: taskType, initialStudentIds: ['student-a', 'student-c'] })
    const c = h.component('CreateTaskModal', props)
    try {
      props.visible = true; await settle()
      assert.equal(c.ui.homeworkStudentId.value, 'student-b')
      const view = c.render()
      assert.equal(view.nodes.some(node => node?.props?.name === 'homework-student'), false)
      assert.match(view.text, /布置给 +Student B/)
      for (const other of ['Student A', 'Student C', 'Student D']) assert.ok(!view.text.includes(other))
      c.ui.title.value = 'Practice'
      c.ui.assignmentInstructions.value = '  Upload a practice photo  '
      c.ui.attachmentDraft.value = { images: [{ partId: 'a'.repeat(32) }, { partId: 'b'.repeat(32) }], links: ['https://example.org/a', 'https://example.org/b'] }
      // A vocabulary draft must never become homework targets.
      c.ui.selectedStudentIds.value = ['student-b', 'student-c']
      await c.ui.handleSubmit()
      assert.equal(h.requests.length, 1)
      const request = h.requests[0]
      assert.equal(request.url, taskType === 'normal' ? '/api/homework' : '/api/admin/homework/periodic')
      if (taskType === 'normal') assert.equal(request.body.studentId, 'student-b')
      else assert.deepEqual(request.body.studentIds, ['student-b'], 'legacy wire array contains exactly the page student')
      assert.equal(request.body.assignmentInstructions, 'Upload a practice photo')
      assert.deepEqual(request.body.assignmentImagePartIds, ['a'.repeat(32), 'b'.repeat(32)])
      assert.deepEqual(request.body.assignmentLinks, ['https://example.org/a', 'https://example.org/b'])
      assert.equal(h.events.filter(([name]) => name === 'created').length, 1)
      assert.equal(h.events.filter(([name]) => name === 'close').length, 1)
      assert.equal(c.ui.title.value, '')
      assert.equal(c.ui.homeworkStudentId.value, 'student-b')
      await c.ui.handleSubmit()
      assert.equal(h.requests.length, 1, 'cleared draft cannot be resubmitted')
    } finally { c.stop() }
  })

  test(`${taskType} keeps the single-student draft on failure and prevents duplicate pending submissions`, async () => {
    let release
    let fail = true
    const h = harness({ homeworkReply: () => new Promise(resolve => {
      release = () => resolve(fail
        ? new Response(JSON.stringify({ success: false, errorCode: 'HOMEWORK_SINGLE_STUDENT_REQUIRED' }), { status: 400 })
        : taskType === 'normal' ? json({ homework_id: 'homework-1' }) : new Response(JSON.stringify({ homework_ids: ['homework-1'] })))
    }) })
    const props = vue.reactive({ visible: false, initialTaskType: taskType })
    const c = h.component('CreateTaskModal', props)
    try {
      props.visible = true; await settle()
      c.ui.title.value = 'Practice'
      const pending = c.ui.handleSubmit()
      await c.ui.handleSubmit()
      assert.equal(h.requests.length, 1)
      assert.equal(c.ui.isSubmitting.value, true)
      release(); await pending
      assert.equal(c.ui.homeworkStudentId.value, 'student-b')
      assert.equal(c.ui.title.value, 'Practice')
      assert.match(c.render().text, /每次只能为一名学生布置作业/)
      assert.equal(h.events.length, 0)
      fail = false
      const retry = c.ui.handleSubmit()
      release(); await retry
      assert.equal(h.requests.length, 2)
      assert.deepEqual(h.requests[0].body, h.requests[1].body)
      assert.ok(h.events.some(([name]) => name === 'created'))
    } finally { c.stop() }
  })
}

test('homework cannot submit without a current managed student, even with preset targets', async () => {
  const h = harness()
  h.auth.selectedStudent.value = null
  const props = vue.reactive({ visible: false, initialStudentIds: ['student-a', 'student-b'] })
  const c = h.component('CreateTaskModal', props)
  try {
    props.visible = true; await settle()
    c.ui.title.value = 'Practice'
    assert.equal(c.ui.homeworkStudentId.value, '')
    assert.equal(c.ui.canSubmit.value, false)
    await c.ui.handleSubmit()
    assert.equal(h.requests.length, 0)
    assert.match(c.render().text, /请先在页面顶部选择学生/)
    h.auth.selectedStudent.value = studentList[0]
    c.ui.title.value = 'Practice'
    assert.equal(c.ui.canSubmit.value, true)
    h.auth.students.value = []
    assert.equal(c.ui.canSubmit.value, false)
    await c.ui.handleSubmit()
    assert.equal(h.requests.length, 0)
  } finally { c.stop() }
})

test('changing the page student clears the old homework draft and reopens for the current student', async () => {
  const h = harness()
  const props = vue.reactive({ visible: false })
  const c = h.component('CreateTaskModal', props)
  try {
    props.visible = true; await settle()
    const attachmentKey = stub(c.render(), 'AssignmentAttachmentEditor').key
    c.ui.title.value = 'Only for Student B'
    c.ui.attachmentDraft.value = { images: [{ partId: 'old-upload' }], links: ['https://example.org'], busy: true }
    h.auth.selectedStudent.value = studentList[0]; await settle()
    assert.equal(c.ui.homeworkStudentId.value, 'student-a')
    assert.equal(c.ui.title.value, '')
    assert.deepEqual(JSON.parse(JSON.stringify(c.ui.attachmentDraft.value)), { images: [], links: [] })
    assert.notEqual(stub(c.render(), 'AssignmentAttachmentEditor').key, attachmentKey)
    assert.equal(c.ui.canSubmit.value, false)
    c.ui.title.value = 'Only for Student A'
    props.visible = false; await settle()
    h.auth.selectedStudent.value = studentList[2]
    props.visible = true; await settle()
    assert.equal(c.ui.homeworkStudentId.value, 'student-c')
    assert.equal(c.ui.title.value, '')
  } finally { c.stop() }
})

for (const outcome of ['success', 'failure', 'rejection']) {
  test(`a late homework ${outcome} cannot reset or close another student's pending draft`, async () => {
    const pending = []
    const h = harness({ homeworkReply: () => new Promise((resolve, reject) => pending.push({ resolve, reject })) })
    const props = vue.reactive({ visible: false })
    const c = h.component('CreateTaskModal', props)
    try {
      props.visible = true; await settle()
      c.ui.title.value = 'For B'
      const first = c.ui.handleSubmit()
      h.auth.selectedStudent.value = studentList[0]
      c.ui.title.value = 'For A'
      const second = c.ui.handleSubmit()
      assert.deepEqual(h.requests.map(r => r.body.studentId), ['student-b', 'student-a'])
      if (outcome === 'rejection') pending[0].reject(new Error('Connection failed'))
      else pending[0].resolve(outcome === 'success' ? json({ homework_id: 'homework-b' }) : json(null, 503))
      await first
      assert.equal(c.ui.title.value, 'For A')
      assert.equal(c.ui.isSubmitting.value, true)
      assert.equal(c.ui.resultPanel.value, null)
      assert.equal(h.events.length, 0)
      assert.equal(h.toasts.length, 0)
      pending[1].resolve(json({ homework_id: 'homework-a' })); await second
      assert.equal(h.events.filter(([name]) => name === 'created').length, 1)
    } finally { c.stop() }
  })
}

// ===== 背单词：只针对打开时给定的学生，已有计划的学生不再指派 =====

const ids = studentList.map(s => s.id)
// What the shared settings form (VocabScopeEditor, stubbed here) reports to the drawer.
const formValue = (segments = [{ bookId: 'book-1', unitIds: null }], dailyNewWords = 20, extra = {}) => ({ segments, dailyNewWords, ready: true, scopeChanged: true, ...extra })
const vocabProps = (initialStudentIds, extra = {}) => vue.reactive({ visible: false, initialTaskType: 'vocabulary', initialStudentIds, ...extra })

test('vocabulary reads only the given students with at most 4 concurrent requests and drops those with a plan', async () => {
  const h = harness({ hold: true, withPlan: ['student-b', 'student-f'] })
  const props = vocabProps(ids)
  const c = h.component('CreateTaskModal', props)
  try {
    props.visible = true; await settle()
    assert.equal(h.planReads().length, 4, 'first wave capped at 4')
    assert.match(c.render().text, /查询中/)
    await h.releaseAll()
    assert.equal(h.planReads().length, 6)
    assert.ok(h.maxInFlight() <= 4, `max in flight ${h.maxInFlight()}`)
    assert.deepEqual([...c.ui.selectedStudentIds.value], ['student-a', 'student-c', 'student-d', 'student-e'])
    const view = c.render()
    assert.match(view.text, /Student B、Student F 已有进行中的背单词计划，不能再指派。可在背单词概览中直接调整/)
    assert.equal(view.nodes.some(node => node?.props?.name === 'homework-student'), false)
    assert.deepEqual([...c.ui.selectedStudentIds.value], ['student-a', 'student-c', 'student-d', 'student-e'], 'the drawer cannot change who is set')
  } finally { c.stop() }
})

test('a row entry shows only that student, without a student picker or subject selector', async () => {
  const h = harness({ withPlan: [] })
  h.auth.teacherSubjects.value = [1, 3]
  const props = vocabProps(['student-c'], { updateExisting: true })
  const c = h.component('CreateTaskModal', props)
  try {
    props.visible = true; await settle()
    assert.deepEqual(h.planReads().map(r => r.url.match(/students\/([^/]+)\/plan$/)[1]), ['student-c'])
    const view = c.render()
    assert.match(view.text, /Student C/)
    for (const other of ['Student A', 'Student B', 'Student D']) assert.ok(!view.text.includes(other), other)
    assert.equal(ids.some(id => view.checkbox(id)), false, 'no student checkboxes')
    assert.doesNotMatch(view.text, /选择学生|请选择学科/)
    c.ui.vocabScope.value = formValue(); await settle()
    await c.ui.handleSubmit()
    assert.deepEqual(h.requests.find(r => r.url.endsWith('/assign')).body.studentIds, ['student-c'])
  } finally { c.stop() }
})

test('the overview entry targets the current student and ignores a kept homework draft', async () => {
  const h = harness({ withPlan: [] })
  const props = vue.reactive({ visible: false })
  const c = h.component('CreateTaskModal', props)
  try {
    props.visible = true; await settle()
    assert.equal(c.ui.homeworkStudentId.value, 'student-b', 'the student in the top bar is selected')
    c.ui.title.value = 'Kept homework draft'
    props.visible = false; await settle(); props.visible = true; await settle()
    assert.equal(c.ui.homeworkStudentId.value, 'student-b', 'homework stays with the current page student')
    assert.equal(c.ui.title.value, 'Kept homework draft', 'same-student drafts remain available')
    props.visible = false; await settle()
    props.initialTaskType = 'vocabulary'; props.visible = true; await settle()
    assert.deepEqual([...c.ui.selectedStudentIds.value], ['student-b'], 'vocabulary only sets the student being viewed')
    props.visible = false; await settle()
    props.initialTaskType = undefined; props.visible = true; await settle()
    assert.equal(c.ui.taskType.value, 'normal', 'a homework open never resumes vocabulary')
  } finally { c.stop() }

  const withPlan = harness({ withPlan: ['student-b'] })
  const reopened = vue.reactive({ visible: false, initialTaskType: 'vocabulary' })
  const v = withPlan.component('CreateTaskModal', reopened)
  try {
    reopened.visible = true; await settle()
    assert.deepEqual([...v.ui.selectedStudentIds.value], [], 'a student with an active plan is dropped')
    assert.match(withPlan.toasts.at(-1)[0], /Student B 已有进行中的计划，已取消选择/)
  } finally { v.stop() }
})

test('a student whose plan status cannot be read stays and is sent to the BFF', async () => {
  const h = harness({ withPlan: [], failing: ['student-d'] })
  const props = vocabProps(['student-d'])
  const c = h.component('CreateTaskModal', props)
  try {
    props.visible = true; await settle()
    assert.match(c.render().text, /计划状态未获取/)
    c.ui.vocabScope.value = formValue(); await settle()
    await c.ui.handleSubmit()
    assert.deepEqual(h.requests.find(r => r.url.endsWith('/assign')).body.studentIds, ['student-d'])
  } finally { c.stop() }
})

for (const action of ['switch-type', 'close', 'students-change', 'unmount']) {
  test(`late plan status after ${action} is aborted and never written back`, async () => {
    const h = harness({ hold: true, withPlan: ids })
    const props = vocabProps(ids)
    const c = h.component('CreateTaskModal', props)
    try {
      props.visible = true; await settle()
      const firstWave = h.held.slice()
      assert.equal(firstWave.length, 4)
      if (action === 'switch-type') c.ui.switchTaskType('normal')
      else if (action === 'close') props.visible = false
      else if (action === 'students-change') h.auth.students.value = [{ id: 'student-z', name: 'Student Z' }]
      else c.stop()
      await settle()
      assert.ok(firstWave.every(item => item.request.signal.aborted), 'old requests aborted')
      for (const item of firstWave) { h.held.splice(h.held.indexOf(item), 1); item.release() }
      await settle()
      for (const studentId of ['student-a', 'student-b', 'student-c', 'student-d']) {
        assert.notEqual(c.ui.vocabPlanStates.value[studentId], 'hasPlan', `${studentId} not written back`)
      }
      assert.deepEqual([...c.ui.selectedStudentIds.value], ids, 'selection untouched by late results')
      assert.equal(h.toasts.length, 0)
    } finally { c.stop() }
  })
}

// ===== 结果面板 =====

test('hasActivePlan result shows "已有计划，未指派", keeps the drawer open and marks the student', async () => {
  const h = harness({ withPlan: [], assignResults: [{ studentId: 'student-a', studentName: 'Student A', status: 'hasActivePlan', planId: 'plan-student-a' }] })
  const props = vocabProps(['student-a'])
  const c = h.component('CreateTaskModal', props)
  try {
    props.visible = true; await settle()
    c.ui.vocabScope.value = formValue(); await settle()
    await c.ui.handleSubmit(); await settle()
    const view = c.render()
    assert.match(view.text, /已有计划，未指派/)
    assert.doesNotMatch(view.text, /已接管计划|创建失败/)
    assert.equal(c.ui.resultPanel.value.notice, '已有计划，未指派')
    assert.ok(!h.events.some(([name]) => name === 'close'), 'drawer stays open')
    assert.ok(!h.events.some(([name]) => name === 'created'))
    assert.deepEqual([...c.ui.selectedStudentIds.value], [])
    assert.equal(c.ui.vocabPlanStates.value['student-a'], 'hasPlan')
    assert.match(h.toasts.at(-1)[0], /已有进行中的计划，未指派/)
  } finally { c.stop() }
})

test('mixed created and hasActivePlan results list both labels and report the assigned count', async () => {
  const h = harness({ withPlan: [], assignResults: [
    { studentId: 'student-a', studentName: 'Student A', status: 'created', planId: 'plan-a', homeworkId: 'hw-a' },
    { studentId: 'student-c', studentName: 'Student C', status: 'hasActivePlan', planId: 'plan-c' },
  ] })
  const props = vocabProps(['student-a', 'student-c'])
  const c = h.component('CreateTaskModal', props)
  try {
    props.visible = true; await settle()
    c.ui.vocabScope.value = formValue(); await settle()
    await c.ui.handleSubmit(); await settle()
    const view = c.render()
    assert.match(view.text, /已给 1 名学生创建任务/)
    assert.match(view.text, /已新建计划/)
    assert.match(view.text, /已有计划，未指派/)
    assert.ok(h.events.some(([name]) => name === 'created'))
    assert.match(h.toasts.at(-1)[0], /已指派 1 名学生，1 名已有计划未指派/)
  } finally { c.stop() }
})

test('the assign status type no longer contains adopted and the forbidden hint no longer asks to adopt first', () => {
  const source = fs.readFileSync(path.join(frontend, 'src/composables/useVocabulary.ts'), 'utf8')
  assert.match(source, /export type VocabAssignStatus = 'created' \| 'hasActivePlan' \| 'alreadyAssigned' \| 'failed'/)
  assert.doesNotMatch(source, /adopted|需先接管/)
  assert.doesNotMatch(fs.readFileSync(path.join(frontend, 'src/components/CreateTaskModal.vue'), 'utf8'), /已接管计划|将接管/)
})

// ===== Daily roster: one student's vocabulary drawer (notebook / settings / learning status) =====

const studentDrawer = (initialView, extra = {}) => vocabProps(['student-b'], { updateExisting: true, initialView, ...extra })
// Neighboring components are stubs named by their import path (wrapped once by the CommonJS default interop).
const stub = (view, name) => view.nodes.find(node => [node?.type?.name, node?.type?.default?.name].some(n => n === `./${name}.vue` || n === `@shared/components/data/${name}.vue`))

test('the plan tab offers notebook and scope actions for the same student; scope saves leave it open', async () => {
  const h = harness({ detailPlan: activePlan('student-b') })
  const props = studentDrawer('settings')
  const c = h.component('CreateTaskModal', props)
  try {
    props.visible = true; await settle()
    let view = c.render()
    for (const label of ['学习计划', '学习情况']) assert.ok(view.button(label))
    assert.equal(view.button('生词本'), undefined)
    const notebook = stub(view, 'VocabularyNotebook')
    assert.equal(notebook.props['student-id'], 'student-b'); assert.ok('teacher' in notebook.props)
    const count = stub(view, 'VocabularyPlanCount')
    assert.ok(await count.props.save(24))
    assert.deepEqual(Object.keys(h.requests.find(r => r.method === 'PUT').body).sort(), ['dailyNewWords', 'version'])
    const scope = stub(view, 'VocabularyPlanScope')
    assert.equal(scope.props.action, '调整范围')
    scope.props.onToggle(); await settle()
    view = c.render()
    assert.ok(view.button('保存教材'))
    c.ui.vocabScope.value = formValue([{ bookId: 'book-1', unitIds: ['unit-1'] }], 25)
    await c.ui.handleSubmit(); await settle()
    assert.deepEqual(Object.keys(h.requests.filter(r => r.method === 'PUT').at(-1).body).sort(), ['segments', 'version'])
    assert.equal(c.ui.editingScope.value, false)
    assert.ok(stub(c.render(), 'VocabularyNotebook'))
    assert.ok(h.events.some(([name]) => name === 'created'))
    assert.ok(!h.events.some(([name]) => name === 'close'))
  } finally { c.stop() }
})

test('opening reads the requested tab and list even when visible arrives before them in the same update', async () => {
  const h = harness()
  const props = studentDrawer(undefined)
  const c = h.component('CreateTaskModal', props)
  try {
    // The roster sets visible, initialView and the status list in one update; visible may be applied first.
    props.visible = true; props.initialView = 'status'; props.initialStatusView = 'due'
    props.statusCounts = { mastered: 210, due: 96, errorProne: 7 }
    await settle()
    assert.equal(c.ui.studentView.value, 'status')
    const status = stub(c.render(), 'VocabularyLearningStatus')
    assert.equal(status.props['student-id'], 'student-b')
    assert.equal(status.props['initial-view'], 'due')
    assert.deepEqual({ ...status.props['initial-counts'] }, { mastered: 210, due: 96, errorProne: 7 })
    assert.equal(c.render().button('保存教材'), undefined, 'no save button on the learning-status tab')
    props.visible = false; props.initialView = undefined; await settle()
    props.visible = true; props.initialView = 'settings'; await settle()
    assert.equal(c.ui.studentView.value, 'settings', 'a reopen takes the new tab, not the last one')
  } finally { c.stop() }
})

test('reopening for another student reads only that student\'s plan', async () => {
  const h = harness()
  const props = studentDrawer('settings')
  const c = h.component('CreateTaskModal', props)
  try {
    props.visible = true; await settle()
    assert.deepEqual(h.planReads().map(r => r.url.match(/students\/([^/]+)\/plan/)[1]), ['student-b'])
    props.visible = false; await settle()
    // The roster changes the student and opens in one update; the previous student must not be read again.
    props.visible = true; props.initialStudentIds = ['student-c']; await settle()
    assert.deepEqual(h.planReads().slice(1).map(r => r.url.match(/students\/([^/]+)\/plan/)[1]), ['student-c'])
    assert.deepEqual([...c.ui.vocabTargets.value], ['student-c'])
  } finally { c.stop() }
})

test('student-controlled settings warn about the transfer and offer no revoke', async () => {
  const h = harness()
  const props = studentDrawer('settings')
  const c = h.component('CreateTaskModal', props)
  try {
    props.visible = true; await settle()
    stub(c.render(), 'VocabularyPlanScope').props.onToggle(); await settle()
    const view = c.render()
    assert.match(view.text, /原本由学生自己管理，保存后转为由你管理/)
    assert.equal(view.button('撤销指派'), undefined)
  } finally { c.stop() }
})

test('teacher-controlled settings hand control back after confirmation and close the drawer', async () => {
  const h = harness({ planController: 'Teacher' })
  const props = studentDrawer('settings')
  const c = h.component('CreateTaskModal', props)
  try {
    props.visible = true; await settle()
    stub(c.render(), 'VocabularyPlanScope').props.onToggle(); await settle()
    const view = c.render()
    const revoke = view.button('撤销指派')
    assert.match(revoke.props.class, /task-button--danger/, 'revoke stays visually separate from saving')
    revoke.props.onClick(); await settle()
    assert.equal(c.ui.showHandBack.value, true, 'revoking still asks for confirmation')
    assert.equal(h.requests.filter(r => r.url.endsWith('/revoke')).length, 0)
    await c.ui.executeHandBack(); await settle()
    const revokeCall = h.requests.find(r => r.url.endsWith('/revoke'))
    assert.equal(revokeCall.url, '/api/admin/vocabulary/plans/plan-student-b/revoke'); assert.equal(revokeCall.method, 'POST')
    assert.ok(h.events.some(([name]) => name === 'created') && h.events.some(([name]) => name === 'close'))
    assert.match(h.toasts.at(-1)[0], /撤销指派/)
  } finally { c.stop() }
})

test('creation needs a ready form with a book and sends the ordered book list', async () => {
  const h = harness({ withPlan: [] })
  const props = vue.reactive({ visible: false, initialTaskType: 'vocabulary' })
  const c = h.component('CreateTaskModal', props)
  try {
    props.visible = true; await settle()
    assert.equal(c.ui.reviewOnly, undefined)
    assert.doesNotMatch(c.render().text, /暂不学习新词|只复习已学词/)
    assert.equal(c.ui.vocabTitle.value, '开启背单词')
    assert.equal(c.ui.canSubmit.value, false, 'no form value yet')
    c.ui.vocabScope.value = formValue([{ bookId: 'book-1', unitIds: null }], 12, { ready: false })
    assert.equal(c.ui.canSubmit.value, false, 'the form is not ready')
    const segments = [{ bookId: 'book-1', unitIds: ['unit-2', 'unit-1'] }, { bookId: 'book-2', unitIds: null }]
    c.ui.vocabScope.value = formValue(segments, 12); await settle()
    assert.equal(c.ui.canSubmit.value, true)
    await c.ui.handleSubmit()
    const request = h.requests.find(request => request.url.endsWith('/assign'))
    assert.deepEqual(Object.keys(request.body).sort(), ['dailyNewWords', 'operationId', 'segments', 'studentIds'])
    assert.deepEqual(request.body.segments, segments)
    assert.equal(request.body.dailyNewWords, 12)
  } finally { c.stop() }
})

test('the catalog is passed to the form, and an empty catalog cannot be submitted', async () => {
  const h = harness({ withPlan: [], catalogBooks: [] })
  const props = vue.reactive({ visible: false, initialTaskType: 'vocabulary' })
  const c = h.component('CreateTaskModal', props)
  try {
    props.visible = true; await settle()
    assert.equal(c.ui.vocabBooksLoaded.value, true)
    assert.deepEqual([...c.ui.vocabBooks.value], [])
    assert.equal(c.ui.canSubmit.value, false)
  } finally { c.stop() }
})

test('adjusting one student starts the form from that student settings and saves them with the read version', async () => {
  const h = harness({ withPlan: ['student-b'], detailPlan: activePlan('student-b') })
  const props = vocabProps(['student-b'], { updateExisting: true })
  const c = h.component('CreateTaskModal', props)
  try {
    props.visible = true
    await vue.nextTick()
    assert.equal(c.ui.vocabEditorReady.value, false, 'the form waits for the current settings')
    await settle()
    assert.equal(c.ui.vocabEditorReady.value, true)
    assert.equal(c.ui.vocabTitle.value, '调整背单词设置')
    assert.deepEqual(JSON.parse(JSON.stringify(c.ui.vocabPrefill.value)), { id: 'plan-student-b', version: 4, controller: 'Student', segments: [{ bookId: 'book-1', unitIds: ['unit-1'] }], dailyNewWords: 20 })
    assert.match(c.render().text, /Student B 的设置原本由学生自己管理，保存后转为由你管理/)
    assert.doesNotMatch(c.render().text, /已有计划/)
    c.ui.vocabScope.value = formValue([{ bookId: 'book-1', unitIds: ['unit-2'] }], 25); await settle()
    await c.ui.handleSubmit(); await settle()
    const put = h.requests.find(request => request.method === 'PUT')
    assert.ok(put.url.endsWith('/plans/plan-student-b'))
    assert.deepEqual(put.body, { version: 4, segments: [{ bookId: 'book-1', unitIds: ['unit-2'] }], dailyNewWords: 25 })
    assert.equal(h.requests.some(request => request.url.endsWith('/assign')), false)
  } finally { c.stop() }
})

test('adjusting only the group size of one student sends no book list', async () => {
  const h = harness({ withPlan: ['student-b'], detailPlan: activePlan('student-b') })
  const props = vocabProps(['student-b'], { updateExisting: true })
  const c = h.component('CreateTaskModal', props)
  try {
    props.visible = true; await settle()
    c.ui.vocabScope.value = formValue([{ bookId: 'book-1', unitIds: ['unit-1'] }], 30, { scopeChanged: false }); await settle()
    await c.ui.handleSubmit(); await settle()
    const put = h.requests.find(request => request.method === 'PUT')
    assert.deepEqual(put.body, { version: 4, dailyNewWords: 30 })
  } finally { c.stop() }
})

test('homework readiness names what blocks creation and the quick picks fill dates', async () => {
  const h = harness()
  const props = vue.reactive({ visible: false })
  const c = h.component('CreateTaskModal', props)
  const labels = () => [...c.ui.missingItems.value.map(item => item.label)]
  try {
    props.visible = true; await settle()
    assert.deepEqual(labels(), ['填写作业标题'])
    assert.equal(c.ui.missingItems.value[0].field, '#new-homework-title')
    assert.equal(c.ui.footerHint.value, '还需填写作业标题')

    c.ui.title.value = 'Practice'
    c.ui.maxScore.value = 0
    c.ui.attachmentDraft.value = { images: [], links: ['https://example.org/a', 'example.org'] }
    assert.deepEqual(labels(), ['修正参考链接，需以 http(s):// 开头', '填写有效的满分'])
    assert.equal(c.ui.missingItems.value[0].field, '[aria-label="参考链接 2"]')
    assert.equal(c.ui.canSubmit.value, false)
    assert.equal(c.ui.footerHint.value, '还需修正参考链接，需以 http(s):// 开头等 2 项')
    assert.deepEqual([...c.ui.previewMaterials.value], ['1 个链接'])

    c.ui.attachmentDraft.value = { images: [], links: ['https://example.org/a'] }
    c.ui.maxScore.value = 100
    assert.deepEqual(labels(), [])
    assert.equal(c.ui.canSubmit.value, true)
    assert.equal(c.ui.footerHint.value, '将布置给 Student B')

    // Quick picks never repeat a day, end with 不限 and start from tomorrow.
    const presets = c.ui.deadlinePresets.value
    const values = presets.map(preset => preset.value)
    assert.equal(new Set(values).size, values.length)
    assert.deepEqual({ ...presets.at(-1) }, { label: '不限', value: '' })
    assert.equal(c.ui.daysBetween(c.ui.today.value, presets[0].value), 1)
    c.ui.deadline.value = presets[0].value
    assert.match(c.ui.deadlineHint.value, /23:59 截止 · 明天截止$/)
    c.ui.deadline.value = c.ui.addDays(c.ui.today.value, -1)
    assert.equal(c.ui.deadlinePast.value, true)

    c.ui.switchTaskType('periodic')
    c.ui.periodDays.value = ''
    assert.ok(labels().includes('填写打卡天数（整数）'))
    c.ui.periodDays.value = 2.5
    assert.equal(c.ui.canSubmit.value, false)
    assert.ok(labels().includes('填写打卡天数（整数）'))
    assert.equal(c.ui.periodRange.value, null)
    c.ui.stepDays(-1)
    assert.equal(c.ui.periodDays.value, 1)
    c.ui.stepDays(1)
    assert.equal(c.ui.periodDays.value, 2)
    c.ui.startDate.value = '2027-01-30'
    c.ui.periodDays.value = 3
    assert.deepEqual({ ...c.ui.periodRange.value }, { from: '1月30日', to: '2月1日', days: 3 })
    assert.deepEqual(labels(), [])
  } finally { c.stop() }
})
