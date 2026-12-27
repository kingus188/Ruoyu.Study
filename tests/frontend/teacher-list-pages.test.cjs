const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/teacher_portal/frontend')
const req = createRequire(path.join(frontend, 'package.json'))
const ts = req('typescript')
const vue = req('vue')
const { parse, compileScript, compileTemplate } = req('@vue/compiler-sfc')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')
const json = data => new Response(JSON.stringify(data))
const settle = async () => { for (let i = 0; i < 6; i++) { await new Promise(r => setImmediate(r)); await vue.nextTick() } }
const token = `e30.${Buffer.from(JSON.stringify({ sub: 'fixture-teacher', exp: 4102444800 })).toString('base64url')}.fixture`
const students = [{ id: 'student-a', name: '陈若愚', grade: 8, isDefault: true }, { id: 'student-b', name: '林知夏', grade: 8 }]
const loginData = { success: true, accessToken: token, refreshToken: 'fixture-refresh', isTeacher: true, hasStudent: true, students,
  userInfo: { userId: 'fixture-teacher', authMethod: 'Password', subjects: [2, 3] } }
const items = [
  { id: 'item-1', studentId: 'student-a', subject: 2, subjectName: '数学', grade: 8, gradeName: '初二', imageCount: 2, createdAt: '2026-10-20T08:00:00Z', description: '移项时没有变号。' },
  { id: 'item-2', studentId: 'student-a', subject: 3, subjectName: '英语' },
  { id: 'item-3', studentId: 'student-a', subject: 2, subjectName: '数学' },
  { id: 'item-4', studentId: 'student-b', subject: 2, subjectName: '数学' },
]

const homework = [
  { id: 'hw-pending', homeworkType: 'Normal', status: 1, subject: 2, title: 'Fractions', gradingType: 'Percentage', deadline: '2020-01-01T10:00:00Z', createdAt: '2026-10-16T08:00:00Z' },
  { id: 'hw-submitted', homeworkType: 'Normal', status: 2, subject: 2, title: 'Equations', gradingType: 'Points', maxScore: 120, createdAt: '2026-10-15T08:00:00Z' },
  { id: 'hw-reviewed', homeworkType: 'Normal', status: 3, subject: 2, title: 'Geometry', gradingType: 'Points', maxScore: 100, createdAt: '2026-10-09T08:00:00Z' },
  { id: 'hw-checkin', homeworkType: 'PeriodicCheckIn', subject: 2, title: 'Daily arithmetic', startDate: '2026-10-05', periodDays: 21, studentCount: 3, createdAt: '2026-10-04T08:00:00Z' },
  { id: 'hw-english', homeworkType: 'Normal', status: 1, subject: 3, title: 'Reading', createdAt: '2026-10-16T08:00:00Z' },
]
const plan = (id, status) => ({ id, studentId: 'student-a', bookId: 'book', unitIds: ['u1', 'u2'], dailyNewWords: 20, controller: 'Teacher', status, totalWords: 360, version: 1 })

function harness({ readMistakeCount, summaries = false } = {}) {
  const session = new Map()
  const storage = new Map(), cache = new Map(), requests = [], held = []
  let holdExtras = false, manage = true, calendar = null, failList = false, reply = null
  const scope = vue.effectScope()
  const context = vm.createContext({ Response, Headers, FormData, AbortController, DOMException, Error, URLSearchParams, URL, atob, btoa, console, Promise,
    // Only the list's short minimum-loading delay runs; longer timers (request timeouts) never fire.
    setTimeout: (fn, ms = 0) => (ms <= 1000 ? setImmediate(fn) : 0), clearTimeout: () => {},
    setInterval: () => 0, clearInterval: () => {},
    window: { innerHeight: 844, location: { search: '', href: 'http://fixture/teacher/' }, addEventListener: () => {}, removeEventListener: () => {} },
    document: { addEventListener: () => {}, removeEventListener: () => {} }, navigator: {},
    localStorage: { getItem: k => storage.get(k) ?? null, setItem: (k, v) => storage.set(k, String(v)), removeItem: k => storage.delete(k) },
    sessionStorage: { getItem: k => session.get(k) ?? null, setItem: (k, v) => session.set(k, String(v)), removeItem: k => session.delete(k) },
    fetch: async (url, options = {}) => {
      url = String(url); requests.push(url)
      const special = await reply?.(url, options)
      if (special) return special
      if (/\/api\/homework\?/.test(url)) {
        if (failList) return json({ success: false, message: 'fixture list failure' })
        const params = new URL(url, 'http://fixture').searchParams
        const status = params.get('status')
        const scoped = homework.filter(item => item.subject === Number(params.get('subject')))
        const rows = scoped.filter(item => !status || String(item.status) === status)
        const statusCounts = scoped
          .filter(item => item.homeworkType === 'Normal')
          .reduce((counts, item) => ({ ...counts, [item.status]: (counts[item.status] ?? 0) + 1 }), {})
        return json({ success: true, data: { items: rows.map(item => ({ ...item, studentId: params.get('studentId'),
          ...(summaries ? { submittedDays: 0, submissionSummary: { imageCount: 2, gradeValue: 92 } } : {}) })), statusCounts, pageMeta: { totalCount: rows.length, totalPages: 1 } } })
      }
      const extra = () => {
        const detail = url.match(/\/api\/homework\/([^/?]+)$/)
        if (detail) return json({ success: true, data: { ...homework.find(item => item.id === detail[1]), id: detail[1], canManage: manage, canReview: true, assignmentInstructions: 'Pages 1-8', detail: { annotations: summaries ? [{ id: 'mark' }] : undefined, imagePaths: ['a.jpg', 'b.jpg', 'a.jpg'], submissionComments: detail[1] === 'hw-submitted' ? 'Question 6?' : '', gradeValue: 92, reviewedAt: '2026-10-13T09:00:00Z' } } })
        if (url.includes('students-progress')) return json([{ studentId: 'student-a', studentName: '陈若愚', actualDays: 10, requiredDays: 21, completionRate: 0.48 }, { studentId: 'student-b', studentName: '林知夏', actualDays: 4, requiredDays: 21, completionRate: 0.19 }])
      }
      if (/\/api\/homework\/[^/?]+$/.test(url) || url.includes('students-progress')) {
        if (!holdExtras) return extra()
        return new Promise(resolve => held.push(() => resolve(extra())))
      }
      if (url.includes('/student-calendar')) return json(calendar)
      if (url.endsWith('/plans/batch-get')) return json({ success: true, data: { plans: [plan('plan-1', 'Active'), plan('plan-2', 'Ended')] } })
      if (url.includes('/plans/stats')) return json({ success: true, data: [
        { planId: 'plan-1', missing: false, studentId: 'student-a', status: 'Active', totalWords: 360, learnedWords: 214, learningProgress: 214 / 360, checkInDays: 15, elapsedDays: 17, checkInRate: 15 / 17, previouslyLearnedWords: 12 },
        { planId: 'plan-2', missing: false, studentId: 'student-a', status: 'Ended', totalWords: 100, learnedWords: 100, learningProgress: 1, checkInDays: 9, elapsedDays: 10, checkInRate: 0.9, previouslyLearnedWords: 0 }] })
      if (url.includes('/api/mistake/list')) {
        if (failList) return json({ success: false, message: 'fixture list failure' })
        const params = new URL(url, 'http://fixture').searchParams
        const scoped = items.filter(item => item.studentId === params.get('studentId') && item.subject === Number(params.get('subject')))
        const total = scoped.length
        if (params.get('pageSize') === '1' && readMistakeCount) return readMistakeCount(params, total)
        const size = Number(params.get('pageSize')), offset = (Number(params.get('page')) - 1) * size
        return json({ success: true, data: scoped.slice(offset, offset + size).map(item => ({ ...item, status: 2 })), total, totalPages: Math.ceil(total / size) })
      }
      if (url.includes('enum-options')) return json({ subjects: [{ value: 2, displayName: '数学' }, { value: 3, displayName: '英语' }], grades: [], uploadStatuses: [], reviewStatuses: [] })
      return json(loginData)
    },
  })
  const module = base => fs.existsSync(base + '.ts') ? base + '.ts' : path.join(base, 'index.ts')
  function load(filename, source = fs.readFileSync(filename, 'utf8')) {
    if (cache.has(filename)) return cache.get(filename)
    const exports = {}; cache.set(filename, exports)
    const code = ts.transpileModule(source.replaceAll('import.meta.env.BASE_URL', '"/teacher/"'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    const resolve = name => {
      if (name === 'vue') return { ...vue, provide: () => {}, onBeforeMount: () => {}, onMounted: () => {}, onUnmounted: fn => vue.onScopeDispose(fn) }
      if (name === '@shared/components/practice/feed') return {
        providePractice: () => vue.ref(0),
        usePractice: () => ({ type: vue.ref('all'), only: vue.ref(false), active: vue.ref([]), state: vue.ref('ready') }),
      }
      if (name === '@shared/components/practice/practice') return {}
      if (name === '@shared/composables/useToast') return { useToast: () => ({ showToast: () => {} }) }
      if (name === '@shared/composables/useStudentContext') return { STUDENT_CONTEXT_KEY: Symbol('student') }
      if (name === '@shared/composables/useLazyImage') return { useLazyImage: () => ({ state: { shouldLoad: vue.ref(true), loading: vue.ref(false) }, onLoad: () => {}, onError: () => {} }) }
      if (name.endsWith('.vue')) return { __esModule: true, default: { name, render: () => null } }
      if (name.startsWith('@shared/')) return load(module(path.join(shared, name.slice(8))))
      if (name.startsWith('@/')) return load(module(path.join(frontend, 'src', name.slice(2))))
      if (name.startsWith('.')) return load(module(path.resolve(path.dirname(filename), name)))
      throw new Error(`Unexpected import ${name}`)
    }
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(resolve, exports)
    return exports
  }
  const authModule = load(path.join(frontend, 'src/composables/useAuth.ts'))
  const auth = authModule.useAuth()
  authModule.useAuth = () => auth
  function component(filename, props, emitted = []) {
    const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
    const script = compileScript(descriptor, { id: 'review-queue' })
    const template = compileTemplate({ source: descriptor.template.content, filename, id: 'review-queue', compilerOptions: { bindingMetadata: script.bindings } })
    assert.deepEqual(template.errors, [])
    const ui = scope.run(() => load(filename + '.script', script.content).default.setup(props, { expose: () => {}, emit: name => { emitted.push(name) } }))
    const render = load(filename + '.render', template.code).render
    return { ui, emitted, render: () => rendered(() => render({ $slots: {} }, [], props, vue.proxyRefs(ui), {}, {})) }
  }
  return { auth, requests, stop: () => scope.stop(),
    book: () => component(path.join(frontend, 'src/components/RecordList.vue'), vue.reactive({ category: 'mistake', embedded: true, viewMode: 'list' })),
    app: () => component(path.join(frontend, 'src/App.vue'), vue.reactive({})),
    shell: props => component(path.join(shared, 'components/layout/PortalShell.vue'), vue.reactive(props)),
    board: () => component(path.join(frontend, 'src/components/RecordList.vue'), vue.reactive({ category: 'homework', embedded: true, viewMode: 'list' })),
    homeworkCard: props => component(path.join(frontend, 'src/components/HomeworkCard.vue'), vue.reactive(props)),
    hold: () => { holdExtras = true }, held: () => held.length, failList: () => { failList = true },
    setManage: value => { manage = value }, reply: handler => { reply = handler }, setCalendar: value => { calendar = value },
    review: props => component(path.join(frontend, 'src/components/NormalHomeworkReviewModal.vue'), vue.reactive(props)),
    contextTags: props => component(path.join(frontend, 'src/components/HomeworkContextTags.vue'), vue.reactive(props)),
    calendar: props => component(path.join(frontend, 'src/components/StudentCheckInCalendar.vue'), vue.reactive(props)),
    release: (count = held.length) => held.splice(0, count).forEach(resolve => resolve()),
    // App.vue loads the enum options on mount; the subject filter reads its names from them.
    enums: () => load(path.join(frontend, 'src/composables/useEnumOptions.ts')).useEnumOptions().loadEnumOptions(),
    login: () => auth.login({ method: 'password', username: 'fixture', password: 'fictional-login' }) }
}
function collect(node, out = []) {
  if (node == null || node?.type === vue.Comment) return out
  if (Array.isArray(node)) { node.forEach(x => collect(x, out)); return out }
  out.push(node)
  if (typeof node !== 'object') return out
  if (Array.isArray(node.children) || typeof node.children === 'string') collect(node.children, out)
  else if (node.children && typeof node.children === 'object') for (const [k, slot] of Object.entries(node.children)) if (k !== '_' && k !== 'overlay' && typeof slot === 'function') collect(slot(), out)
  return out
}
function rendered(render) {
  let nodes
  const renderer = vue.createRenderer({ createComment: () => ({}), createText: () => ({}), createElement: () => ({}), setElementText: () => {}, patchProp: () => {}, insert: () => {}, remove: () => {}, parentNode: () => null, nextSibling: () => null })
  const app = renderer.createApp({ render: () => { nodes = collect(render()); return null } })
  app.mount({}); app.unmount()
  const named = suffix => nodes.filter(x => x?.type?.name?.endsWith(suffix))
  const classed = cls => nodes.filter(x => typeof x?.props?.class === 'string' && x.props.class.split(' ').includes(cls))
  return { nodes, named, classed, text: nodes.filter(x => typeof x === 'string').join(' ') }
}
const textOf = node => collect(node).filter(x => typeof x === 'string').map(x => x.trim()).filter(Boolean).join(' ')

test('confirmed cards are visible while subject counts are pending, then the filter totals appear', async () => {
  let releaseCount
  const h = harness({ readMistakeCount: (params, total) => {
    const response = json({ success: true, total })
    if (params.get('subject') === '3') return new Promise(resolve => { releaseCount = () => resolve(response) })
    return response
  } })
  try {
    await h.login(); await h.enums()
    const book = h.book()
    const loading = book.ui.loadRecords()
    await settle()
    assert.equal(typeof releaseCount, 'function')
    const view = book.render()
    assert.equal(view.named('/RecordCard.vue').length, 2)
    assert.equal(textOf(view.classed('section-count')[0]), '共 2 道 · 陈若愚')
    assert.equal(view.classed('subject-tag-count').length, 0)
    releaseCount()
    await loading; await settle()
    assert.deepEqual(book.render().classed('subject-tag-count').map(textOf), ['2', '1'])
  } finally { h.stop() }
})

test('a late count failure from the previous student preserves the current cards and counts', async () => {
  let failOldCount
  const h = harness({ readMistakeCount: (params, total) => {
    if (params.get('studentId') === 'student-a' && params.get('subject') === '3') {
      return new Promise(resolve => { failOldCount = () => resolve(json({ success: false })) })
    }
    return json({ success: true, total })
  } })
  try {
    await h.login(); await h.enums()
    const book = h.book()
    void book.ui.loadRecords()
    await settle()
    h.auth.selectStudent(h.auth.students.value[1]); await settle()
    failOldCount(); await settle()
    const view = book.render()
    assert.equal(textOf(view.classed('section-count')[0]), '共 1 道 · 林知夏')
    assert.deepEqual(view.named('/RecordCard.vue').map(card => card.props.record.id), ['item-4'])
    assert.deepEqual(view.classed('subject-tag-count').map(textOf), ['1', '0'])
  } finally { h.stop() }
})

test('the 错题本 shows counted filters, a subject heading and compact cards without the deletion note', async () => {
  const h = harness()
  try {
    await h.login(); await h.enums()
    const book = h.book(); await book.ui.loadRecords(); await settle()
    let view = book.render()
    assert.deepEqual(view.classed('subject-tag-btn').map(textOf), ['数学 2', '英语 1'])
    assert.equal(textOf(view.classed('section-title')[0]), '数学')
    assert.equal(textOf(view.classed('section-count')[0]), '共 2 道 · 陈若愚')
    assert.equal(view.named('/RecordCard.vue').length, 2, 'confirmed mistakes keep the compact card')
    assert.equal(view.named('/ReviewQueueCard.vue').length, 0)
    assert.equal(view.classed('queue-summary').length, 0)
    assert.equal(view.classed('list-stats').length, 0, 'no repeated 共 N 条记录 row')
    assert.equal(view.classed('list-note').length, 0)

    const counts = h.requests.filter(url => url.includes('/api/mistake/list') && new URL(url, 'http://fixture').searchParams.get('pageSize') === '1').map(url => new URL(url, 'http://fixture').searchParams)
    assert.ok(counts.every(params => params.get('studentId') === 'student-a'), 'counts follow the current student')
    assert.deepEqual(counts.map(params => params.get('subject')).sort(), ['3'])

    view.classed('subject-tag-btn')[1].props.onClick(); await settle()
    view = book.render()
    assert.equal(textOf(view.classed('section-title')[0]), '英语')
    assert.equal(textOf(view.classed('section-count')[0]), '共 1 道 · 陈若愚')
    assert.deepEqual(view.named('/RecordCard.vue').map(card => card.props.record.id), ['item-2'])
  } finally { h.stop() }
})

test('while a first page is on its way, the totals read as unknown instead of zero', async () => {
  const h = harness()
  try {
    await h.login(); await h.enums()
    h.auth.setSelectedSubject(2); await settle()
    const book = h.book()
    const reading = book.ui.loadRecords()
    assert.equal(textOf(book.render().classed('section-count')[0]), '共 – 道 · 陈若愚')
    await reading; await settle()
    assert.equal(textOf(book.render().classed('section-count')[0]), '共 2 道 · 陈若愚')

    const board = h.board()
    const boardReading = board.ui.loadRecords()
    let view = board.render()
    assert.deepEqual(view.classed('status-filter-btn').map(textOf), ['全部', '待批阅', '进行中', '已批阅'], 'the count pills stay blank')
    assert.equal(view.classed('ip-tab-count').length, 4, 'the pills keep their place')
    await boardReading; await settle()
    view = board.render()
    assert.deepEqual(view.classed('status-filter-btn').map(textOf), ['全部 4', '待批阅 1', '进行中 2', '已批阅 1'])
  } finally { h.stop() }
})

test('summaries and zero check-in days need only the pending image annotation lookup', async () => {
  const h = harness({ summaries: true })
  try {
    await h.login(); await h.enums()
    const board = h.board()
    await board.ui.loadRecords(); await settle()
    assert.equal(board.ui.homeworkDetails.value['hw-reviewed'].gradeValue, 92)
    assert.equal(board.ui.homeworkDetails.value['hw-submitted'].imageCount, 2)
    assert.equal(board.ui.homeworkDetails.value['hw-submitted'].annotations[0].id, 'mark')
    assert.equal(board.ui.homeworkProgress.value['hw-checkin'].actualDays, 0)
    const extras = h.requests.filter(url => /\/api\/homework\/[^/?]+$/.test(url) || url.includes('students-progress'))
    assert.deepEqual(extras.map(url => url.split('/').pop()), ['hw-submitted'])
  } finally { h.stop() }
})

test('homework groups tasks by status within the selected teaching subject', async () => {
  const h = harness()
  try {
    await h.login(); await h.enums()
    h.auth.setSelectedSubject(2); await settle()
    const board = h.board(); await board.ui.loadRecords(); await settle()
    let view = board.render()
    assert.deepEqual(view.classed('subject-tag-btn').map(textOf), ['数学', '英语'])
    assert.deepEqual(view.classed('status-filter-btn').map(textOf), ['全部 4', '待批阅 1', '进行中 2', '已批阅 1'])
    assert.equal(textOf(view.classed('section-title')[0]), '陈若愚的作业')
    assert.equal(textOf(view.classed('board-summary')[0]), '1 份待批阅 · 1 份已过截止未提交')
    assert.deepEqual(view.classed('ip-group-title').map(textOf), ['待批阅 1', '进行中 2', '已批阅 1'])
    const groups = view.classed('homework-group').map(group => collect(group).filter(x => x?.type?.name?.endsWith('/HomeworkCard.vue')).map(card => card.props.item.id))
    assert.deepEqual(groups, [['hw-submitted'], ['hw-pending', 'hw-checkin'], ['hw-reviewed']])
    assert.equal(view.classed('list-stats').length, 0)
    assert.equal(view.classed('list-note').length, 0, 'homework does not show retired vocabulary instructions')

    const list = h.requests.find(url => /\/api\/homework\?/.test(url))
    assert.equal(new URL(list, 'http://fixture').searchParams.get('subject'), '2')

    // Background reads: details only for submitted and reviewed work, progress for the check-in.
    const extras = h.requests.filter(url => /\/api\/homework\/[^/?]+$/.test(url) || url.includes('students-progress')).map(url => url.replace(/^.*\/api\//, ''))
    assert.deepEqual(extras.sort(), ['admin/homework/hw-checkin/students-progress?studentId=student-a', 'homework/hw-reviewed', 'homework/hw-submitted'])
    const card = id => view.named('/HomeworkCard.vue').find(x => x.props.item.id === id).props
    assert.equal(card('hw-submitted').detail.submissionComments, 'Question 6?')
    assert.equal(card('hw-checkin').progress.actualDays, 10)
    assert.equal(card('hw-pending').detail, undefined)

    board.ui.homeworkFilter.value = 'reviewed'; await settle()
    view = board.render()
    assert.deepEqual(view.classed('ip-group-title').map(textOf), ['已批阅 1'])
    view.classed('status-filter-btn').find(button => textOf(button) === '全部 4').props.onClick()
    view.classed('subject-tag-btn').find(button => textOf(button) === '英语').props.onClick()
    await settle()
    assert.deepEqual(board.render().named('/HomeworkCard.vue').map(card => card.props.item.id), ['hw-english'])
  } finally { h.stop() }
})

test('late background reads are dropped after switching student', async () => {
  const h = harness()
  try {
    await h.login(); await h.enums()
    h.hold()
    const board = h.board(); await board.ui.loadRecords(); await settle()
    const studentA = h.held()
    assert.equal(studentA, 3)
    h.auth.selectStudent(h.auth.students.value[1]); await settle()
    // Only the first student's reads answer; the second student's reads stay pending.
    h.release(studentA); await settle()
    assert.deepEqual({ ...board.ui.homeworkDetails.value }, {})
    assert.deepEqual({ ...board.ui.homeworkProgress.value }, {})
    assert.ok(h.requests.some(url => url.includes('students-progress?studentId=student-b')), 'the new student reads its own progress')
  } finally { h.stop() }
})

test('homework cards show the deadline, grading, score, submission and progress', async () => {
  const h = harness()
  const base = { type: 'homework', subjectName: '数学', imageCount: 0 }
  try {
    const submitted = h.homeworkCard({ item: { ...base, id: 'a', taskType: 'Normal', status: '2', title: 'Equations', gradingType: 'Points', maxScore: 120, createdAt: '2026-10-15T08:00:00Z' }, detail: { imagePaths: ['a.jpg', 'b.jpg', 'a.jpg'], submissionComments: ' Question 6? ', submittedAt: '2026-10-15T12:00:00Z' } }).render()
    assert.equal(submitted.classed('hw-pill').length, 0, 'the group heading already says 待批阅')
    assert.match(submitted.text, /不限截止/); assert.match(submitted.text, /分数制 · 满分 120 分/)
    assert.equal(textOf(submitted.classed('meta')[0]), '已提交 2 张图片')
    assert.match(textOf(submitted.classed('meta-time')[0]), /^10月15日 \d\d:\d\d 提交$/, 'the submission time has its own line under the count')
    assert.equal(textOf(submitted.classed('hw-meta-tail')[0]), '分数制 · 满分 120 分 10月15日 布置', 'a wrapped meta line takes the grading with the date')
    assert.equal(textOf(submitted.classed('hw-note')[0]), 'Question 6?', 'a waiting submission quotes the student note')
    assert.equal(textOf(submitted.classed('hw-link')[0]), '去批阅')
    assert.equal(submitted.classed('is-primary').length, 1, 'reviewing is the card’s primary action')

    const reviewed = h.homeworkCard({ item: { ...base, id: 'b', taskType: 'Normal', status: '3', title: 'Geometry', gradingType: 'Percentage', createdAt: '2026-10-09T08:00:00Z' }, detail: { imagePaths: ['a.jpg'], gradeValue: 86, reviewedAt: '2026-10-13T09:00:00Z' } }).render()
    assert.equal(textOf(reviewed.classed('hw-score')[0]).split(' ').slice(0, 2).join(' '), '86% 正确率')
    assert.equal(textOf(reviewed.classed('hw-link')[0]), '查看批阅')
    assert.equal(reviewed.classed('hw-note').length, 0)
    assert.equal(reviewed.classed('is-primary').length, 0)
    assert.doesNotMatch(reviewed.text, /截止|正确率（/, 'a reviewed row drops its deadline and the scheme its score already states')
    assert.match(reviewed.text, /已提交 1 张图片/); assert.doesNotMatch(reviewed.text, /提交$|\d\d:\d\d 提交/, 'the review date replaces the submission time')
    assert.match(reviewed.text, /10月13日 批阅/)

    const overdue = h.homeworkCard({ item: { ...base, id: 'c', taskType: 'Normal', status: '1', title: 'Reading', gradingType: 'CommentOnly', deadline: '2020-01-01T10:00:00Z', createdAt: '2026-10-16T08:00:00Z' } }).render()
    assert.deepEqual(overdue.classed('hw-pill').map(textOf), ['已过截止'], 'one pill: late work is by definition not handed in')
    assert.match(overdue.text, /不计分/)
    assert.equal(overdue.classed('meta').length, 0, 'nothing was submitted, so the row shows no submission facts')
    const waiting = h.homeworkCard({ item: { ...base, id: 'f', taskType: 'Normal', status: '1', title: 'Reading' } }).render()
    assert.deepEqual(waiting.classed('hw-pill').map(textOf), ['待学生提交'], '进行中 also holds check-ins, so the row says what it waits for')
    assert.equal(overdue.classed('is-overdue').length, 1, 'an overdue deadline is marked')

    const commented = h.homeworkCard({ item: { ...base, id: 'e', taskType: 'Normal', status: '3', title: 'Essay', gradingType: 'CommentOnly', createdAt: '2026-10-09T08:00:00Z' }, detail: { imagePaths: ['a.jpg'], reviewComments: 'Clear structure', reviewedAt: '2026-10-13T09:00:00Z' } }).render()
    assert.equal(commented.classed('hw-score').length, 0)
    assert.equal(textOf(commented.classed('hw-note')[0]), '评语：Clear structure', 'comment-only work shows the comment as its result')
    assert.equal(overdue.classed('hw-score').length, 0)

    const checkin = h.homeworkCard({ item: { ...base, id: 'd', taskType: 'PeriodicCheckIn', title: 'Morning reading', startDate: '2026-10-05', periodDays: 21, studentCount: 3, createdAt: '2026-10-04T08:00:00Z' }, progress: { studentId: 's', studentName: '陈若愚', actualDays: 10, requiredDays: 21, completionRate: 0.48, lastSubmittedOn: null }, studentName: '陈若愚' }).render()
    assert.equal(textOf(checkin.classed('hw-time')[0]), '10月4日 布置')
    assert.match(checkin.text, /10月5日开始/)
    assert.match(checkin.text, /3 名学生 · 每人每天一次/); assert.match(checkin.text, /陈若愚 10 \/ 21 天/)
    assert.equal(textOf(checkin.classed('hw-meta-tail')[0]), '3 名学生 · 每人每天一次 10月4日 布置')
    assert.equal(textOf(checkin.classed('hw-progress')[0]), '48%')

  } finally { h.stop() }
})

test('teacher cards use the latest assignment time for ordinary and check-in homework', () => {
  const h = harness()
  try {
    for (const taskType of ['Normal', 'PeriodicCheckIn']) {
      const item = { id: 'updated', type: 'homework', taskType, subjectName: '数学', imageCount: 0, createdAt: '2001-01-01T00:00:00Z', assignedAt: new Date().toISOString() }
      const card = h.homeworkCard({ item }).render()
      assert.equal(textOf(card.classed('hw-time')[0]), '今天 布置')
    }
  } finally { h.stop() }
})

test('the review dialog uses compact context, meaningful submission details and fixed review actions', async () => {
  const h = harness()
  try {
    await h.login(); await h.enums()
    const dialog = h.review({ visible: true, homeworkId: 'hw-submitted', studentName: '陈若愚' }); await settle()
    let view = dialog.render()
    assert.equal(view.classed('summary-row').length, 0)
    const context = view.named('/HomeworkContextTags.vue')[0].props
    assert.equal(context['student-name'], '陈若愚')
    assert.equal(context['subject-name'], '数学')
    assert.equal(context.homework.maxScore, 120)
    assert.equal(view.named('/HomeworkAssignmentActions.vue')[0].props['student-name'], '陈若愚')
    assert.equal(view.named('/HomeworkAnnotationThumbnail.vue').length, 3, 'every submitted picture is a thumbnail')
    assert.equal(textOf(view.classed('student-note')[0]), 'Question 6?')
    assert.deepEqual(view.classed('task-button').map(textOf), ['完成批阅'], 'clicking a picture is the annotation entry; no separate footer button')

    // A managing teacher taps a submitted picture and lands in that picture's annotation editor.
    view.named('/HomeworkAnnotationThumbnail.vue')[1].props.onClick()
    assert.equal(dialog.ui.showAnnotationEditor.value, true)
    assert.equal(dialog.ui.annotationSourcePath.value, 'b.jpg', 'the editor opens the tapped picture')
    assert.equal(dialog.ui.showImagePreview.value, false)

    // Without manage rights a thumbnail opens the picture full size instead of the annotation editor.
    h.setManage(false)
    const viewer = h.review({ visible: true, homeworkId: 'hw-submitted', studentName: '陈若愚' }); await settle()
    view = viewer.render()
    assert.deepEqual(view.classed('task-button').map(textOf), ['完成批阅'])
    view.named('/HomeworkAnnotationThumbnail.vue')[1].props.onClick()
    assert.equal(viewer.ui.showImagePreview.value, true)
    assert.equal(viewer.ui.currentImageIndex.value, 1)
    assert.equal(viewer.ui.showAnnotationEditor.value, false)

    const pending = h.review({ visible: true, homeworkId: 'hw-pending', studentName: '陈若愚' }); await settle()
    pending.ui.homework.value.detail = { imagePaths: [], submittedAt: '2026-10-13T09:00:00Z' }
    pending.ui.homework.value.deadline = null
    view = pending.render()
    assert.equal(view.classed('task-button').length, 0)
    assert.equal(view.classed('submission').length, 0, 'a pending task never displays a submission timestamp')
    assert.equal(view.classed('review-section').length, 0)
    assert.equal(view.classed('heading-sub').length, 0)
    assert.doesNotMatch(view.text, /0 张|学生尚未提交|尚无|不限截止/)

    pending.ui.homework.value.status = 2
    pending.ui.homework.value.detail = { imagePaths: [], comments: 'Legacy text-only submission', submittedAt: '2026-10-13T09:00:00Z' }
    view = pending.render()
    assert.equal(textOf(view.classed('student-note')[0]), 'Legacy text-only submission')
    assert.equal(view.classed('submission-time').length, 1)
    assert.equal(view.classed('section-count').length, 0, 'text-only submission does not show zero images')
    pending.ui.homework.value.detail.submittedAt = 'invalid'
    assert.equal(pending.render().classed('submission-time').length, 0)

    pending.ui.homework.value.status = 3
    pending.ui.homework.value.canReview = false
    pending.ui.homework.value.gradingType = 'Points'
    pending.ui.homework.value.detail.gradeValue = 0
    assert.match(pending.render().text, /得分：0 \/ 100 分/)
    assert.doesNotMatch(pending.render().text, /无评语/)
    pending.ui.homework.value.gradingType = 'CommentOnly'
    assert.equal(pending.render().classed('review-section').length, 0, 'a read-only empty comment result has no empty section')
  } finally { h.stop() }
})

test('the review footer keeps the grade beside the submit button; pages and the note say what they are', async () => {
  const h = harness()
  try {
    await h.login(); await h.enums()
    const dialog = h.review({ visible: true, homeworkId: 'hw-submitted', studentName: '陈若愚' }); await settle()
    const ui = dialog.ui, work = ui.homework.value
    let view = dialog.render()

    // The grade sits in the footer dock with the submit button, so it stays in view while the pages scroll.
    assert.equal(view.classed('grade-dock').length, 1)
    assert.equal(view.classed('grade-row').length, 0, 'no second grade field in the body')
    assert.equal(textOf(view.classed('grade-unit')[0]), '/ 120')
    assert.equal(textOf(view.classed('grade-dock-copy')[0]), '得分 满分 120 分')
    assert.equal(ui.gradeValue.value, 92)
    view.classed('grade-step')[1].props.onClick()
    assert.equal(ui.gradeValue.value, 93, 'plus adds a whole point')
    ui.gradeValue.value = 119.5
    dialog.render().classed('grade-step')[1].props.onClick()
    assert.equal(ui.gradeValue.value, 120, 'stepping stops at full marks')
    assert.equal(dialog.render().classed('grade-step')[1].props['aria-disabled'], true)
    ui.gradeValue.value = 0.4
    dialog.render().classed('grade-step')[0].props.onClick()
    assert.equal(ui.gradeValue.value, 0, 'stepping stops at zero')
    assert.equal(dialog.render().classed('grade-step')[0].props['aria-disabled'], true)

    ui.gradeValue.value = 130
    view = dialog.render()
    assert.equal(view.classed('is-invalid').length, 1, 'an out-of-range grade is flagged in the dock')
    assert.match(textOf(view.classed('grade-dock-copy')[0]), /请填 0–120/)
    assert.equal(view.classed('task-button')[0].props.disabled, true)
    dialog.render().classed('grade-step')[0].props.onClick()
    assert.equal(ui.gradeValue.value, 120, 'minus pulls an out-of-range grade back to full marks')

    work.gradingType = 'Percentage'; ui.gradeValue.value = 100
    view = dialog.render()
    assert.equal(textOf(view.classed('grade-unit')[0]), '%')
    view.classed('grade-step')[0].props.onClick()
    assert.equal(ui.gradeValue.value, 95, 'a percentage steps by 5%')
    work.gradingType = 'CommentOnly'
    view = dialog.render()
    assert.equal(view.classed('grade-dock').length, 0, 'comment-only work has no grade')
    assert.deepEqual(view.classed('task-button').map(textOf), ['完成批阅'])
    work.gradingType = 'Points'

    // How the hand-in compares with the deadline sits beside the submission time.
    const timing = () => dialog.render().classed('submission-timing').map(textOf)
    work.detail.submittedAt = '2026-10-15T10:30:00Z'
    assert.deepEqual(timing(), [], 'no deadline, no timing')
    work.deadline = '2026-10-15T12:00:00Z'
    assert.deepEqual(timing(), ['按时提交'])
    work.deadline = '2026-10-15T10:25:00Z'
    assert.deepEqual(timing(), ['逾期 5 分钟'])
    work.deadline = '2026-10-15T08:00:00Z'
    assert.deepEqual(timing(), ['逾期 2 小时'])
    work.deadline = '2026-10-13T08:00:00Z'
    assert.deepEqual(timing(), ['逾期 2 天'])
    assert.equal(dialog.render().classed('is-late').length, 1)

    // Each page says what a tap does; annotated pages say so.
    assert.deepEqual(dialog.render().classed('thumb-action').map(textOf), ['批改', '批改', '批改'])
    work.detail.annotations = [{ id: 'n', sourceImagePath: 'b.jpg', editToken: 't', documentJson: '{"version":1,"marks":[]}', updatedAt: '2026-10-15T11:00:00Z' }]
    assert.deepEqual(dialog.render().classed('thumb-action').map(textOf), ['批改', '批改', '批改'], 'a record whose marks were all undone is not an annotated picture')
    work.detail.annotations = [{ ...work.detail.annotations[0], documentJson: '{"version":1,"marks":[{"id":"m","type":"check","x":0.2,"y":0.2,"width":0.01,"color":"#d00"}]}' }]
    view = dialog.render()
    assert.deepEqual(view.classed('thumb-action').map(textOf), ['批改', '已批注', '批改'])
    assert.equal(view.classed('is-annotated').length, 1)
    assert.equal(textOf(view.classed('student-message-label')[0]), '学生留言')
    assert.equal(textOf(view.classed('student-note')[0]), 'Question 6?')

    h.setManage(false)
    const viewer = h.review({ visible: true, homeworkId: 'hw-submitted', studentName: '陈若愚' }); await settle()
    assert.deepEqual(viewer.render().classed('thumb-action').map(textOf), ['查看', '查看', '查看'])
    viewer.ui.homework.value.detail.annotations = work.detail.annotations
    const preview = viewer.render().named('/ImagePreview.vue')[0]
    const overlayAt = index => collect(preview.children.overlay({ index, scale: 2 }))
      .find(node => node?.type?.name?.endsWith('/HomeworkAnnotationOverlay.vue'))
    assert.equal(overlayAt(0), undefined)
    assert.equal(overlayAt(1).props['document-json'], work.detail.annotations[0].documentJson)
    assert.equal(overlayAt(1).props.scale, 2)
    preview.props['onUpdate:index'](1)
    assert.equal(viewer.render().named('/HomeworkPageNotes.vue')[0].props['document-json'], work.detail.annotations[0].documentJson)
  } finally { h.stop() }
})

/** The write a review sends; everything else falls through to the fixture. */
const onReview = handler => (url, options) => /\/api\/homework\/[^/]+\/review$/.test(url) ? handler(JSON.parse(options.body)) : undefined

test('a homework that cannot be read says so and can be read again', async () => {
  const h = harness()
  try {
    await h.login(); await h.enums()
    h.reply(url => { if (/\/api\/homework\/[^/?]+$/.test(url)) throw new TypeError('fetch failed') })
    const dialog = h.review({ visible: true, homeworkId: 'hw-submitted', studentName: '陈若愚', title: 'Equations' }); await settle()
    let view = dialog.render()
    assert.equal(textOf(view.classed('dialog-title')[0]), 'Equations', 'the name is known from the list')
    assert.match(textOf(view.classed('load-error')[0]), /暂时读不到这份作业.*重试$/)
    assert.equal(view.classed('task-button').length, 0)
    h.reply(null)
    collect(view.classed('load-error')[0]).find(node => node?.type === 'button').props.onClick(); await settle()
    view = dialog.render()
    assert.equal(view.classed('load-error').length, 0)
    assert.deepEqual(view.classed('task-button').map(textOf), ['完成批阅'])
  } finally { h.stop() }
})

test('a review that does not reach the server keeps the grade and comment, and a changed homework is read again under them', async () => {
  const h = harness()
  try {
    await h.login(); await h.enums()
    const dialog = h.review({ visible: true, homeworkId: 'hw-submitted', studentName: '陈若愚' }); await settle()
    const { ui } = dialog, error = () => textOf(dialog.render().classed('submit-error')[0])
    ui.gradeValue.value = 88; ui.reviewComments.value = 'Mind the signs.'
    const kept = () => assert.deepEqual([ui.gradeValue.value, ui.reviewComments.value, ui.submitting.value], [88, 'Mind the signs.', false])

    h.reply(onReview(() => { throw new TypeError('fetch failed') }))
    await ui.submitReview(); kept()
    assert.match(error(), /没连上服务器.*还在/)

    h.reply(onReview(() => json({ success: false, errorCode: 'HOMEWORK_CONFLICT' })))
    await ui.submitReview(); kept()
    assert.match(error(), /刚刚有变动.*读取最新内容$/)
    let sent = null
    h.reply((url, options) => /\/api\/homework\/hw-submitted$/.test(url)
      ? json({ success: true, data: { ...homework[1], assignmentVersion: 9, canReview: true, canManage: true, detail: { imagePaths: ['a.jpg'] } } })
      : onReview(body => { sent = body; return json({ success: true }) })(url, options))
    collect(dialog.render().classed('submit-error')[0]).find(node => node?.type === 'button').props.onClick(); await settle()
    kept()
    assert.equal(dialog.render().classed('submit-error').length, 0)
    await ui.submitReview()
    assert.equal(sent.expectedVersion, 9, 'the retry carries the version just read')
    assert.deepEqual(dialog.emitted, ['reviewed', 'close'], 'nothing else waits, so the drawer closes')
  } finally { h.stop() }
})

test('closing asks first when a grade or comment has not been submitted', async () => {
  const h = harness()
  try {
    await h.login(); await h.enums()
    const dialog = h.review({ visible: true, homeworkId: 'hw-submitted', studentName: '陈若愚' }); await settle()
    const confirm = () => dialog.render().named('/ConfirmDialog.vue')[0].props
    dialog.ui.requestClose()
    assert.deepEqual(dialog.emitted, ['close'], 'an untouched review closes at once')
    dialog.emitted.length = 0
    dialog.ui.reviewComments.value = 'Mind the signs.'
    dialog.ui.requestClose()
    assert.deepEqual(dialog.emitted, [])
    assert.equal(confirm().visible, true)
    assert.match(confirm().description, /^改过的评语还没提交/)
    confirm().onCancel()
    assert.equal(confirm().visible, false)
    assert.equal(dialog.ui.reviewComments.value, 'Mind the signs.')
    dialog.ui.gradeValue.value = 60
    dialog.ui.requestClose()
    assert.match(confirm().description, /^改过的得分和评语还没提交/)
    confirm().onConfirm()
    assert.deepEqual(dialog.emitted, ['close'])
  } finally { h.stop() }
})

test('after a review the drawer says what was recorded and offers the next submission', async () => {
  const h = harness()
  try {
    await h.login(); await h.enums()
    const dialog = h.review({ visible: true, homeworkId: 'hw-submitted', studentName: '陈若愚', next: { title: 'Decimals', remaining: 2 } }); await settle()
    dialog.ui.gradeValue.value = 88; dialog.ui.reviewComments.value = 'Mind the signs.'
    h.reply(onReview(() => json({ success: true })))
    await dialog.ui.submitReview()
    let view = dialog.render()
    assert.deepEqual(dialog.emitted, ['reviewed'], 'the drawer stays')
    assert.equal(textOf(view.classed('finished-grade')[0]), '得分 88 / 120 分')
    assert.equal(textOf(view.classed('finished-comments')[0]), '评语：Mind the signs.')
    assert.equal(textOf(view.classed('next-note')[0]), '还有 2 份待批阅 下一份：Decimals')
    assert.deepEqual(view.classed('task-button').map(textOf), ['返回列表', '批下一份'])
    view.classed('task-button')[1].props.onClick()
    dialog.ui.requestClose(); await dialog.ui.submitReview()
    assert.deepEqual(dialog.emitted, ['reviewed'], 'a second tap on 完成批阅 lands on the new panel and does nothing')
    await settle()
    view.classed('task-button')[1].props.onClick()
    dialog.ui.requestClose()
    assert.deepEqual(dialog.emitted, ['reviewed', 'next', 'close'], 'a submitted review is not a draft')
    view.classed('finished-edit')[0].props.onClick(); await settle()
    view = dialog.render()
    assert.equal(view.classed('finished').length, 0)
    assert.equal(view.classed('grade-dock').length, 1, 'the recorded review opens for a correction')
  } finally { h.stop() }
})

test('full marks nobody chose are named on the button, and a changed scheme asks for the grade again', async () => {
  const h = harness()
  try {
    await h.login(); await h.enums()
    let maxScore = 100
    h.reply(url => /\/api\/homework\/hw-submitted$/.test(url) ? json({ success: true, data: { ...homework[1], maxScore, canReview: true, canManage: true, detail: { imagePaths: ['a.jpg'] } } }) : undefined)
    const dialog = h.review({ visible: true, homeworkId: 'hw-submitted' }); await settle()
    const submit = () => dialog.render().classed('task-button').at(-1)
    assert.equal(textOf(submit()), '按满分完成')
    dialog.ui.gradeValue.value = 88
    assert.equal(textOf(submit()), '完成批阅')
    maxScore = 120
    await dialog.ui.handleAssignmentSaved()
    assert.equal(dialog.ui.gradeValue.value, null, 'neither 88 of 100 nor 120 of 120')
    assert.equal(submit().props.disabled, true)
    assert.match(textOf(dialog.render().classed('grade-dock-copy')[0]), /请打分/)
  } finally { h.stop() }
})

test('an empty status tab never says the student has no homework', async () => {
  const h = harness()
  try {
    await h.login(); await h.enums()
    h.auth.setSelectedSubject(2); await settle()
    h.reply(url => /\/api\/homework\?/.test(url) ? json({ success: true, data: { items: [homework[2]], statusCounts: { 3: 1 }, pageMeta: { totalCount: 1, totalPages: 1 } } }) : undefined)
    const board = h.board(); await board.ui.loadRecords(); await settle()
    const empty = () => board.render().named('/EmptyState.vue').map(node => node.props.title)
    assert.deepEqual(empty(), [])
    board.ui.homeworkFilter.value = 'submitted'; assert.deepEqual(empty(), ['都批完了'])
    board.ui.homeworkFilter.value = 'ongoing'; assert.deepEqual(empty(), ['当前筛选下没有任务'])
  } finally { h.stop() }
})

test('a board of several pages counts every page and asks the server for 待批阅 and 已批阅', async () => {
  const h = harness()
  try {
    await h.login(); await h.enums()
    h.auth.setSelectedSubject(2); await settle()
    const all = Array.from({ length: 45 }, (_, i) => ({ id: `w${i}`, homeworkType: 'Normal', status: i < 5 || i > 41 ? 2 : i < 12 ? 1 : 3, subject: 2, title: `Work ${i}`, gradingType: 'Points', maxScore: 100, createdAt: '2026-10-15T08:00:00Z' }))
    let left = all
    h.reply(url => {
      if (!/\/api\/homework\?/.test(url)) return
      const q = new URL(url, 'http://fixture').searchParams, size = Number(q.get('size')), from = (Number(q.get('page')) - 1) * size
      const rows = left.filter(item => !q.get('status') || String(item.status) === q.get('status'))
      const statusCounts = left.reduce((counts, item) => ({ ...counts, [item.status]: (counts[item.status] ?? 0) + 1 }), {})
      return json({ success: true, data: { items: rows.slice(from, from + size), statusCounts, pageMeta: { totalCount: rows.length, totalPages: Math.ceil(rows.length / size) } } })
    })
    const board = h.board(); await board.ui.loadRecords(); await settle()
    let view = board.render()
    assert.deepEqual(view.classed('status-filter-btn').map(textOf), ['全部 45', '待批阅 8', '进行中 7', '已批阅 30'])
    assert.equal(textOf(view.classed('board-summary')[0]), '8 份待批阅')
    assert.deepEqual(view.classed('ip-group-title').map(textOf), ['待批阅 本页 5，共 8', '进行中 7', '已批阅 本页 8，共 30'])

    view.classed('status-filter-btn')[1].props.onClick(); await settle()
    view = board.render()
    assert.deepEqual(view.named('/HomeworkCard.vue').map(card => card.props.item.id), ['w0', 'w1', 'w2', 'w3', 'w4', 'w42', 'w43', 'w44'], 'submissions of later pages are here too')
    assert.deepEqual(view.classed('status-filter-btn').map(textOf), ['全部 45', '待批阅 8', '进行中 7', '已批阅 30'])

    // The next submission is the row after the open one, and the list is read again without its skeleton.
    board.ui.openReview('w3', 'Work 3')
    const next = () => board.render().named('/NormalHomeworkReviewModal.vue')[0].props.next
    assert.deepEqual({ ...next() }, { id: 'w4', title: 'Work 4', remaining: 7 })
    left = all.map(item => item.id === 'w3' ? { ...item, status: 3 } : item)
    board.ui.handleHomeworkReviewed()
    assert.equal(board.ui.isLoading.value, false)
    await settle()
    assert.deepEqual({ ...next() }, { id: 'w4', title: 'Work 4', remaining: 7 }, 'reloading the list does not change what comes next')
    assert.equal(textOf(board.render().classed('status-filter-btn')[1]), '待批阅 7')
  } finally { h.stop() }
})

test('homework tags show the student and compact grading scheme without inventing check-in scores', () => {
  const h = harness()
  try {
    const props = vue.reactive({ homework: { homeworkType: 'Normal', status: 1 }, studentName: '陈若愚', subjectName: '数学' })
    const tags = h.contextTags(props)
    assert.match(tags.render().text, /陈若愚.*数学.*待学生提交.*100 分制/, 'the status reads as on the homework card')
    for (const [gradingType, maxScore, label] of [['Points',120,'120 分制'],['Points',75.5,'75.5 分制'],['Percentage',null,'正确率'],['CommentOnly',null,'不计分']]) {
      Object.assign(props.homework, { gradingType, maxScore, status: 2 })
      assert.equal(textOf(tags.render().classed('grading-tag')[0]), label)
      assert.equal(textOf(tags.render().classed('status-tag')[0]), '待批阅')
    }
    props.homework.homeworkType = 'PeriodicCheckIn'
    assert.equal(tags.render().classed('grading-tag').length, 0)
    assert.equal(tags.render().classed('status-tag').length, 0)
    assert.equal(textOf(tags.render().classed('type-tag')[0]), '打卡任务')
    props.studentName = ''; props.subjectName = ''
    assert.equal(tags.render().classed('student-tag').length, 0)
    assert.equal(tags.render().classed('subject-tag').length, 0)
  } finally { h.stop() }
})

test('the teacher check-in calendar reads one student, reports today for 催一下 and opens a day\'s photos', async () => {
  const h = harness()
  const iso = d => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
  const day = n => { const d = new Date(); d.setDate(d.getDate() + n); return iso(d) }
  try {
    await h.login()
    h.setCalendar({ requiredDays: 5, windowStart: day(-2), windowEnd: day(2), submissions: [
      { date: day(-2), status: 'submitted', imageCount: 2, imagePaths: ['a.jpg', 'b.jpg'] },
      { date: day(-1), status: 'absent', imageCount: 0, imagePaths: [] }] })
    let cal = h.calendar({ homeworkId: 'hw-checkin', studentId: 'student-a' })
    await cal.ui.loadCalendar(); await settle()
    assert(h.requests.some(url => url.includes('/api/admin/homework/hw-checkin/student-calendar?studentId=student-a')))
    assert.equal(cal.ui.todayState.value, 'absent', 'a day the read leaves out is not checked in, so 催一下 can show')
    assert.equal(cal.ui.today.value, day(0))
    cal.ui.onDayClick({ date: day(-2), status: 'submitted', imageCount: 2, imagePaths: ['a.jpg', 'b.jpg'] })
    assert.equal(cal.ui.showImagePreview.value, true)
    assert.match(cal.ui.previewImageUrls.value[1], /\/api\/image\?path=b\.jpg&size=full$/)
    assert.match(cal.ui.previewThumbUrls.value[0], /\/api\/image\?path=a\.jpg&size=medium$/)

    h.setCalendar({ requiredDays: 2, windowStart: day(-1), windowEnd: day(0), submissions: [{ date: day(0), status: 'submitted', imageCount: 1, imagePaths: ['t.jpg'] }] })
    await cal.ui.loadCalendar(); await settle()
    assert.equal(cal.ui.todayState.value, 'submitted')
    h.setCalendar({ requiredDays: 2, windowStart: day(1), windowEnd: day(2), submissions: [] })
    await cal.ui.loadCalendar(); await settle()
    assert.equal(cal.ui.todayState.value, 'future')
    h.setCalendar({ requiredDays: 2, windowStart: day(-3), windowEnd: day(-2), submissions: [] })
    await cal.ui.loadCalendar(); await settle()
    assert.equal(cal.ui.todayState.value, 'out')
    cal = h.calendar({ homeworkId: 'hw-checkin', studentId: 'student-b' })
    assert.equal(cal.ui.todayState.value, null, 'no 催一下 while the calendar is unread')
  } finally { h.stop() }
})

test('navigation badges ride along with the page lists instead of duplicate count queries', async () => {
  const h = harness()
  try {
    const app = h.app()
    await h.login(); await settle()
    const badges = () => Object.fromEntries(app.ui.tabs.value.map(tab => [tab.id, tab.badge]))
    assert.deepEqual(badges(), { mistakes: undefined, homework: 1, vocabulary: undefined, me: undefined })
    assert.equal(h.requests.some(url => url.includes('pending-items') && new URL(url, 'http://fixture').searchParams.get('pageSize') === '1'), false)
    const homeworkCount = h.requests.filter(url => /\/api\/homework\?/.test(url)).map(url => new URL(url, 'http://fixture').searchParams).at(-1)
    assert.equal(homeworkCount.get('status'), '2'); assert.equal(homeworkCount.get('studentId'), 'student-a')

    const board = h.board(); await board.ui.loadRecords(); await settle()
    assert.equal(badges().homework, 1, 'the task list statusCounts publishes the homework badge')

  } finally { h.stop() }
})

test('student changes only query the badges of pages that are not mounted', async () => {
  const h = harness()
  try {
    const app = h.app()
    await h.login(); await settle()
    const homeworkQueriesBefore = h.requests.filter(url => /\/api\/homework\?/.test(url) && new URL(url, 'http://fixture').searchParams.get('status') === '2').length
    app.ui.activeTab.value = 'homework'
    h.auth.selectStudent(h.auth.students.value[1]); await settle()
    assert.equal(h.requests.some(url => url.includes('pending-items')), false)
    assert.equal(h.requests.filter(url => /\/api\/homework\?/.test(url) && new URL(url, 'http://fixture').searchParams.get('status') === '2').length, homeworkQueriesBefore,
      'the mounted homework page does not re-query its badge count')
  } finally { h.stop() }
})

test('the shell shows a badge only for a positive count and caps it at 99+', async () => {
  const h = harness()
  try {
    const tabs = [{ id: 'review', label: '审核', icon: 'review', badge: 7 }, { id: 'homework', label: '作业', icon: 'homework', badge: 120 }, { id: 'me', label: '我的', icon: 'me', badge: 0 }]
    const view = h.shell({ role: 'teacher', roleName: '教师', roleEn: 'TEACHER', userName: '王老师', teachingSubjects: ['数学', '英语'], tabs, activeTab: 'review', isAuthenticated: true }).render()
    assert.deepEqual(view.classed('rail-badge').map(textOf), ['7', '99+'])
    assert.deepEqual(view.classed('tabbar-badge').map(textOf), ['7', '99+'])
  } finally { h.stop() }
})

test('the desktop rail collapses to icons with tooltips and remembers the choice in this browser', async () => {
  const h = harness()
  try {
    const tabs = [{ id: 'review', label: '审核', icon: 'review', badge: 3 }, { id: 'me', label: '我的', icon: 'me' }]
    const props = { role: 'teacher', roleName: '教师', roleEn: 'TEACHER', userName: '王老师', teachingSubjects: ['英语'], tabs, activeTab: 'review', isAuthenticated: true }
    const shell = h.shell(props)
    let view = shell.render()
    const rail = () => view.classed('portal-rail')[0]
    const toggle = () => view.classed('rail-toggle')[0]
    assert.equal(rail().props.class.includes('is-collapsed'), false, 'the rail starts expanded')
    assert.equal(toggle().props['aria-label'], '收起侧栏')
    assert.equal(toggle().props['aria-expanded'], true)
    assert.equal(view.classed('rail-tip').length, 0, 'expanded labels are plain text, not tooltips')

    toggle().props.onClick(); await settle(); view = shell.render()
    assert.equal(rail().props.class.includes('is-collapsed'), true)
    assert.equal(toggle().props['aria-label'], '展开侧栏')
    assert.equal(toggle().props['aria-expanded'], false)
    assert.deepEqual(view.classed('rail-tip').map(textOf), ['审核', '我的'], 'each label becomes its icon tooltip and stays the accessible name')
    assert.deepEqual(view.classed('rail-badge').map(textOf), ['3'], 'the pending badge stays visible')

    view = h.shell(props).render()
    assert.equal(rail().props.class.includes('is-collapsed'), true, 'a new page starts collapsed')
    toggle().props.onClick(); await settle()
    view = h.shell(props).render()
    assert.equal(rail().props.class.includes('is-collapsed'), false, 'expanding again is remembered too')
  } finally { h.stop() }
})


test('a failed list read shows the retry line without the empty state', async () => {
  const h = harness()
  try {
    await h.login(); await h.enums()
    h.failList()
    const book = h.book(); await book.ui.loadRecords(); await settle()
    let view = book.render()
    assert.match(view.text, /列表暂不可用，请重试/)
    assert.match(view.text, /请重试\s+重试/)
    assert.equal(view.named('/EmptyState.vue').length, 0, 'a failed read is not an empty archive')
    assert.match(textOf(view.classed('section-count')[0]), /^共 – 道/, 'a failed read leaves the total unknown, not zero')

    h.auth.setSelectedSubject(2); await settle()
    const board = h.board(); await board.ui.loadRecords(); await settle()
    view = board.render()
    assert.match(view.text, /列表暂不可用，请重试/)
    assert.equal(view.named('/EmptyState.vue').length, 0, 'a failed read is not an empty homework board')
    assert.doesNotMatch(view.text, /当前筛选下没有任务/, 'a failed read does not claim the filter has no tasks')
    assert.deepEqual(view.classed('status-filter-btn').map(textOf), ['全部 –', '待批阅 –', '进行中 –', '已批阅 –'], 'a failed read leaves a dash, not a zero or an unfinished blank')

    // A later failed refresh keeps the loaded page, so an empty filter on that page still explains itself.
    const stale = harness()
    try {
      await stale.login(); await stale.enums()
      stale.auth.setSelectedSubject(3); await settle()
      const kept = stale.board(); await kept.ui.loadRecords(); await settle()
      assert.equal(kept.render().named('/HomeworkCard.vue').length, 1)
      stale.failList()
      await kept.ui.loadRecords(); await settle()
      kept.ui.homeworkFilter.value = 'submitted'; await settle()
      const staleView = kept.render()
      assert.match(staleView.text, /列表没有刷新，请重试/, 'rows that stay are not called unavailable')
      assert.equal(staleView.named('/HomeworkCard.vue').length, 0, 'the kept page has no submitted task')
      assert.deepEqual(staleView.named('/EmptyState.vue').map(node => node.props.title), ['当前筛选下没有任务'], 'a kept page still explains an empty filter')
    } finally { stale.stop() }
  } finally { h.stop() }
})

// The row lays itself out by its own width: a tablet in portrait (a row of about 740px) keeps the one-line
// desktop row like the student list, and only a phone-width row drops its actions under the title.
test('homework rows stack by their own width, not by the viewport', () => {
  const sfc = fs.readFileSync(path.join(frontend, 'src/components/HomeworkCard.vue'), 'utf8')
  assert.match(sfc, /\.homework-card-shell \{[^}]*container: homework-row \/ inline-size;/, 'each row is a size container')
  const stacked = sfc.match(/@container homework-row \(max-width: (\d+)px\) \{[\s\S]*?grid-template-areas: "mark main" "mark trail";/)
  assert.ok(stacked, 'a narrow row puts the trail under the title')
  assert.ok(Number(stacked[1]) < 700, 'a 768px tablet row stays on one line')
  assert.ok(Number(stacked[1]) >= 400, 'a phone row still stacks')
  assert.doesNotMatch(sfc, /@media \(max-width: 1023px\)/, 'the viewport no longer decides the row layout')
})

// A wrapped meta line breaks between whole facts, never before a lone date, and the submission column keeps
// one width so scores and actions line up down the list.
test('screen-reader text in a list is positioned by its own row or board, so it scrolls with it', () => {
  const read = file => fs.readFileSync(path.resolve(__dirname, '../../src', file), 'utf8')
  const board = read('teacher_portal/frontend/src/components/RecordList.vue')
  assert.match(board, /\.board-name \{ position: absolute;/)
  assert.match(board, /^<template>\s+<div class="record-list-wrapper"/, 'the board heading sits in the root')
  assert.match(board, /\.record-list-wrapper \{\s+position: relative;/)
  const row = read('ruoyu.common/frontend/shared/components/practice/PracticeCard.vue')
  assert.match(row, /\.row-status\.is-heard \{ position: absolute;/)
  assert.match(row, /\.practice-row \{ position: relative;/)
})

test('homework rows wrap the meta line before its last fact and keep the submission column one width', () => {
  const sfc = fs.readFileSync(path.join(frontend, 'src/components/HomeworkCard.vue'), 'utf8')
  const tails = sfc.match(/<span class="hw-meta-tail">[\s\S]*?<\/span>\r?\n\s*<\/span>/g) ?? []
  assert.equal(tails.length, 2, 'both row kinds group their last fact with the date')
  for (const tail of tails) assert.match(tail, /hw-time/)
  assert.match(sfc, /\.hw-meta-tail \{[^}]*flex-wrap: wrap;/, 'a tail wider than the line still breaks rather than overflowing')
  assert.match(sfc, /\.hw-submission \{[^}]*min-width: (1[2-9]\d)px;/, 'the submission column is wide enough for a dated line')
})
