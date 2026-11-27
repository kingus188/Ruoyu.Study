// Teacher list pages: 审核 leads with a queue summary, counted subject filters and queue cards
// that put the student first; the 错题本 keeps compact cards under counted filters and a subject
// heading; 作业 groups the student's tasks by status under counted status filters; its review dialog
// uses compact context tags and submission thumbnails, and the check-in dialog shows per-student
// progress rows over whole-month calendars. Executes the actual RecordList.vue, ReviewQueueCard.vue and
// useAuth with real Vue refs; only network, storage, lifecycle registration and child
// components are replaced.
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
const students = [{ id: 'student-a', name: '陈若愚', isDefault: true }, { id: 'student-b', name: '林知夏' }]
const loginData = { success: true, accessToken: token, refreshToken: 'fixture-refresh', isTeacher: true, hasStudent: true, students,
  userInfo: { userId: 'fixture-teacher', authMethod: 'Password', subjects: [2, 3] } }
const items = [
  { id: 'item-1', studentId: 'student-a', subject: 2, subjectName: '数学', grade: 8, gradeName: '初二', imageCount: 2, createdAt: '2026-10-20T08:00:00Z', description: '移项时没有变号。' },
  { id: 'item-2', studentId: 'student-b', studentName: '林知夏', subject: 3, subjectName: '英语', grade: 7, gradeName: '初一', imageCount: 1, createdAt: '2026-10-19T08:00:00Z' },
]

const mistakeCounts = { all: 6, 2: 4, 3: 2 }
const homework = [
  { id: 'hw-pending', homeworkType: 'Normal', status: 1, subject: 3, title: 'Reading', gradingType: 'Percentage', deadline: '2020-01-01T10:00:00Z', createdAt: '2026-10-16T08:00:00Z' },
  { id: 'hw-submitted', homeworkType: 'Normal', status: 2, subject: 2, title: 'Equations', gradingType: 'Points', maxScore: 120, createdAt: '2026-10-15T08:00:00Z' },
  { id: 'hw-reviewed', homeworkType: 'Normal', status: 3, subject: 2, title: 'Geometry', gradingType: 'Points', maxScore: 100, createdAt: '2026-10-09T08:00:00Z' },
  { id: 'hw-checkin', homeworkType: 'PeriodicCheckIn', subject: 3, title: 'Morning reading', startDate: '2026-10-05', periodDays: 21, studentCount: 3, createdAt: '2026-10-04T08:00:00Z' },
]
const plan = (id, status) => ({ id, studentId: 'student-a', bookId: 'book', unitIds: ['u1', 'u2'], dailyNewWords: 20, controller: 'Teacher', status, totalWords: 360, version: 1 })

function harness(counts = { all: 5, 2: 3, 3: 2 }) {
  const storage = new Map(), cache = new Map(), requests = [], held = []
  let holdExtras = false, manage = true, calendar = null
  const scope = vue.effectScope()
  const context = vm.createContext({ Response, Headers, FormData, AbortController, DOMException, Error, URLSearchParams, URL, atob, btoa, console, Promise,
    // Only the list's short minimum-loading delay runs; longer timers (request timeouts) never fire.
    setTimeout: (fn, ms = 0) => (ms <= 250 ? setImmediate(fn) : 0), clearTimeout: () => {},
    setInterval: () => 0, clearInterval: () => {},
    window: { innerHeight: 844, location: { search: '', href: 'http://fixture/teacher/' }, addEventListener: () => {}, removeEventListener: () => {} },
    document: { addEventListener: () => {}, removeEventListener: () => {} }, navigator: {},
    localStorage: { getItem: k => storage.get(k) ?? null, setItem: (k, v) => storage.set(k, String(v)), removeItem: k => storage.delete(k) },
    fetch: async url => {
      url = String(url); requests.push(url)
      if (url.includes('pending-items')) {
        const params = new URL(url, 'http://fixture').searchParams
        if (params.get('pageSize') === '1') {
          if (counts === 'failure') return json({ success: false })
          return json({ success: true, data: [], total: counts[params.get('subjects') ?? 'all'], totalPages: 1 })
        }
        return json({ success: true, data: items, total: items.length, totalPages: 1, ...(counts === 'failure' ? {} : { allSubjectsTotal: counts.all, subjectCounts: { 2: counts[2], 3: counts[3] } }) })
      }
      if (/\/api\/homework\?/.test(url)) {
        const params = new URL(url, 'http://fixture').searchParams
        const status = params.get('status')
        const rows = homework.filter(item => !status || String(item.status) === status)
        const statusCounts = homework
          .filter(item => item.homeworkType === 'Normal')
          .reduce((counts, item) => ({ ...counts, [item.status]: (counts[item.status] ?? 0) + 1 }), {})
        return json({ success: true, data: { items: rows.map(item => ({ ...item, studentId: 'student-a' })), statusCounts, pageMeta: { totalCount: rows.length, totalPages: 1 } } })
      }
      const extra = () => {
        const detail = url.match(/\/api\/homework\/([^/?]+)$/)
        if (detail) return json({ success: true, data: { ...homework.find(item => item.id === detail[1]), id: detail[1], canManage: manage, canReview: true, assignmentInstructions: 'Pages 1-8', detail: { imagePaths: ['a.jpg', 'b.jpg', 'a.jpg'], submissionComments: detail[1] === 'hw-submitted' ? 'Question 6?' : '', gradeValue: 92, reviewedAt: '2026-10-13T09:00:00Z' } } })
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
        const params = new URL(url, 'http://fixture').searchParams
        const total = mistakeCounts[params.get('subject') ?? 'all']
        return json({ success: true, data: params.get('pageSize') === '1' ? [] : items.map(item => ({ ...item, status: 2 })), total, totalPages: 1 })
      }
      if (url.includes('enum-options')) return json({ subjects: [{ value: 2, displayName: '数学' }, { value: 3, displayName: '英语' }], grades: [], uploadStatuses: [], reviewStatuses: [] })
      if (url.includes('reanalyze')) return json({ success: true, data: [] })
      return json(loginData)
    },
  })
  const module = base => fs.existsSync(base + '.ts') ? base + '.ts' : path.join(base, 'index.ts')
  function load(filename, source = fs.readFileSync(filename, 'utf8')) {
    if (cache.has(filename)) return cache.get(filename)
    const exports = {}; cache.set(filename, exports)
    const code = ts.transpileModule(source.replaceAll('import.meta.env.BASE_URL', '"/teacher/"'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    const resolve = name => {
      if (name === 'vue') return { ...vue, provide: () => {}, onMounted: () => {}, onUnmounted: fn => vue.onScopeDispose(fn) }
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
  function component(filename, props) {
    const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
    const script = compileScript(descriptor, { id: 'review-queue' })
    const template = compileTemplate({ source: descriptor.template.content, filename, id: 'review-queue', compilerOptions: { bindingMetadata: script.bindings } })
    assert.deepEqual(template.errors, [])
    const ui = scope.run(() => load(filename + '.script', script.content).default.setup(props, { expose: () => {}, emit: () => {} }))
    const render = load(filename + '.render', template.code).render
    return { ui, render: () => rendered(() => render({ $slots: {} }, [], props, vue.proxyRefs(ui), {}, {})) }
  }
  return { auth, requests, stop: () => scope.stop(),
    queue: () => component(path.join(frontend, 'src/components/RecordList.vue'), vue.reactive({ category: 'pending', embedded: true, viewMode: 'list' })),
    book: () => component(path.join(frontend, 'src/components/RecordList.vue'), vue.reactive({ category: 'mistake', embedded: true, viewMode: 'list' })),
    app: () => component(path.join(frontend, 'src/App.vue'), vue.reactive({})),
    shell: props => component(path.join(shared, 'components/layout/PortalShell.vue'), vue.reactive(props)),
    setCounts: value => { counts = value },
    board: () => component(path.join(frontend, 'src/components/RecordList.vue'), vue.reactive({ category: 'homework', embedded: true, viewMode: 'list' })),
    homeworkCard: props => component(path.join(frontend, 'src/components/HomeworkCard.vue'), vue.reactive(props)),
    hold: () => { holdExtras = true }, held: () => held.length,
    setManage: value => { manage = value }, setCalendar: value => { calendar = value },
    review: props => component(path.join(frontend, 'src/components/NormalHomeworkReviewModal.vue'), vue.reactive(props)),
    contextTags: props => component(path.join(frontend, 'src/components/HomeworkContextTags.vue'), vue.reactive(props)),
    calendar: props => component(path.join(frontend, 'src/components/StudentCheckInCalendar.vue'), vue.reactive(props)),
    release: (count = held.length) => held.splice(0, count).forEach(resolve => resolve()),
    // App.vue loads the enum options on mount; the subject filter reads its names from them.
    enums: () => load(path.join(frontend, 'src/composables/useEnumOptions.ts')).useEnumOptions().loadEnumOptions(),
    card: record => component(path.join(frontend, 'src/components/ReviewQueueCard.vue'), vue.reactive({ record })),
    login: () => auth.login({ method: 'password', username: 'fixture', password: 'fictional-login' }) }
}
function collect(node, out = []) {
  if (node == null || node?.type === vue.Comment) return out
  if (Array.isArray(node)) { node.forEach(x => collect(x, out)); return out }
  out.push(node)
  if (typeof node !== 'object') return out
  if (Array.isArray(node.children) || typeof node.children === 'string') collect(node.children, out)
  else if (node.children && typeof node.children === 'object') for (const [k, slot] of Object.entries(node.children)) if (k !== '_' && typeof slot === 'function') collect(slot(), out)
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

test('the review queue shows the summary, counted subject filters and queue cards', async () => {
  const h = harness()
  try {
    await h.login(); await h.enums()
    const list = h.queue(); await list.ui.loadRecords(); await settle()
    const view = list.render()
    assert.match(textOf(view.classed('queue-summary')[0]), /^5 道待审核 逐条确认，不批量处理/)
    assert.deepEqual(view.classed('subject-tag-btn').map(textOf), ['全部 5', '数学 3', '英语 2'])
    assert.deepEqual(view.named('/ReviewQueueCard.vue').map(card => card.props.record.id), ['item-1', 'item-2'])
    assert.equal(view.named('/RecordCard.vue').length, 0)
    assert.equal(view.classed('list-stats').length, 0, 'no repeated 共 N 条记录 row')
    // A student missing from the list response is named from the teacher's linked students.
    assert.equal(view.named('/ReviewQueueCard.vue')[0].props.record.studentName, '陈若愚')

    const counts = h.requests.filter(url => url.includes('pending-items') && new URL(url, 'http://fixture').searchParams.get('pageSize') === '1')
    assert.equal(counts.length, 0, 'the list returns all authorized subject counts without extra requests')
  } finally { h.stop() }
})

test('the summary keeps the whole queue total while a subject is selected', async () => {
  const h = harness()
  try {
    await h.login(); await h.enums()
    const list = h.queue(); await list.ui.loadRecords(); await settle()
    h.auth.setSelectedSubject(3); await settle()
    await list.ui.loadRecords(); await settle()
    const view = list.render()
    assert.match(textOf(view.classed('queue-summary')[0]), /^5 道待审核/)
    assert.deepEqual(view.classed('subject-tag-btn').map(textOf), ['全部 5', '数学 3', '英语 2'])
  } finally { h.stop() }
})

test('a failed count only hides the numbers and leaves the queue usable', async () => {
  const h = harness('failure')
  try {
    await h.login(); await h.enums()
    h.auth.setSelectedSubject(2); await settle()
    const list = h.queue(); await list.ui.loadRecords(); await settle()
    const view = list.render()
    assert.deepEqual(view.classed('subject-tag-btn').map(textOf), ['全部', '数学', '英语'])
    assert.match(textOf(view.classed('queue-summary')[0]), /^— 道待审核/, 'a filtered page total is not shown as the queue size')
    assert.equal(view.named('/ReviewQueueCard.vue').length, 2)
    assert.doesNotMatch(view.text, /列表暂不可用/)
  } finally { h.stop() }
})

test('a queue card leads with the student, then the AI cause and the review entry', async () => {
  const h = harness()
  try {
    const card = h.card({ ...items[0], studentName: '陈若愚', thumbnailUrl: '/thumb.png' }).render()
    assert.equal(textOf(card.classed('queue-student-name')[0]), '陈若愚')
    assert.equal(textOf(card.classed('subject-pill')[0]), '数学')
    assert.equal(textOf(card.classed('queue-grade')[0]), '初二')
    assert.equal(textOf(card.classed('queue-imgcount')[0]), '2')
    assert.equal(textOf(card.classed('queue-cause')[0]), 'AI 移项时没有变号。')
    assert.equal(textOf(card.classed('queue-time')[0]), '10月20日', 'older items show the date only')
    assert.match(textOf(card.classed('queue-open')[0]), /^审核/)
    assert.doesNotMatch(card.text, /待审核/, 'no repeated status label')

    const bare = h.card({ ...items[1], description: '' }).render()
    assert.equal(textOf(bare.classed('queue-cause')[0]), '逐条核对原图与 AI 错因')
  } finally { h.stop() }
})

test('the 错题本 shows counted filters, a subject heading and the read-only note over compact cards', async () => {
  const h = harness()
  try {
    await h.login(); await h.enums()
    const book = h.book(); await book.ui.loadRecords(); await settle()
    let view = book.render()
    assert.deepEqual(view.classed('subject-tag-btn').map(textOf), ['全部 6', '数学 4', '英语 2'])
    assert.equal(textOf(view.classed('section-title')[0]), '全部学科')
    assert.equal(textOf(view.classed('section-count')[0]), '共 6 道 · 陈若愚')
    assert.equal(view.named('/RecordCard.vue').length, 2, 'confirmed mistakes keep the compact card')
    assert.equal(view.named('/ReviewQueueCard.vue').length, 0)
    assert.equal(view.classed('queue-summary').length, 0)
    assert.equal(view.classed('list-stats').length, 0, 'no repeated 共 N 条记录 row')
    assert.match(textOf(view.classed('list-note')[0]), /教师不能在这里删除/)

    const counts = h.requests.filter(url => url.includes('/api/mistake/list') && new URL(url, 'http://fixture').searchParams.get('pageSize') === '1').map(url => new URL(url, 'http://fixture').searchParams)
    assert.ok(counts.every(params => params.get('studentId') === 'student-a'), 'counts follow the current student')
    assert.deepEqual(counts.map(params => params.get('subject')).sort(), ['2', '3', null].sort())

    h.auth.setSelectedSubject(2); await settle()
    await book.ui.loadRecords(); await settle()
    view = book.render()
    assert.equal(textOf(view.classed('section-title')[0]), '数学')
    assert.equal(textOf(view.classed('section-count')[0]), '共 4 道 · 陈若愚')
  } finally { h.stop() }
})

test('作业 groups tasks by status under counted status filters, without a subject filter', async () => {
  const h = harness()
  try {
    await h.login(); await h.enums()
    h.auth.setSelectedSubject(2); await settle()
    const board = h.board(); await board.ui.loadRecords(); await settle()
    let view = board.render()
    assert.deepEqual(view.classed('subject-tag-btn').map(textOf), ['全部 4', '待批阅 1', '进行中 2', '已批阅 1'], 'status filters replace the subject filter')
    assert.deepEqual(view.classed('group-header').map(textOf), ['待批阅 1', '进行中 2', '已批阅 1'])
    const groups = view.classed('homework-group').map(group => collect(group).filter(x => x?.type?.name?.endsWith('/HomeworkCard.vue')).map(card => card.props.item.id))
    assert.deepEqual(groups, [['hw-submitted'], ['hw-pending', 'hw-checkin'], ['hw-reviewed']])
    assert.equal(view.classed('list-stats').length, 0)
    assert.equal(view.classed('list-note').length, 0, 'homework does not show retired vocabulary instructions')

    const list = h.requests.find(url => /\/api\/homework\?/.test(url))
    assert.equal(new URL(list, 'http://fixture').searchParams.get('subject'), null, 'the review page subject does not filter homework')

    // Background reads: details only for submitted and reviewed work, progress for the check-in.
    const extras = h.requests.filter(url => /\/api\/homework\/[^/?]+$/.test(url) || url.includes('students-progress')).map(url => url.replace(/^.*\/api\//, ''))
    assert.deepEqual(extras.sort(), ['admin/homework/hw-checkin/students-progress?studentId=student-a', 'homework/hw-reviewed', 'homework/hw-submitted'])
    const card = id => view.named('/HomeworkCard.vue').find(x => x.props.item.id === id).props
    assert.equal(card('hw-submitted').detail.submissionComments, 'Question 6?')
    assert.equal(card('hw-checkin').progress.actualDays, 10)
    assert.equal(card('hw-pending').detail, undefined)

    board.ui.homeworkFilter.value = 'reviewed'; await settle()
    view = board.render()
    assert.deepEqual(view.classed('group-header').map(textOf), ['已批阅 1'])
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
    const submitted = h.homeworkCard({ item: { ...base, id: 'a', taskType: 'Normal', status: '2', title: 'Equations', gradingType: 'Points', maxScore: 120, createdAt: '2026-10-15T08:00:00Z' }, detail: { imagePaths: ['a.jpg', 'b.jpg', 'a.jpg'], submissionComments: 'Question 6?' } }).render()
    assert.equal(textOf(submitted.classed('hw-pill')[0]), '待批阅')
    assert.match(submitted.text, /不限截止/); assert.match(submitted.text, /分数制 · 满分 120 分/)
    assert.equal(textOf(submitted.classed('meta')[0]), '已提交 2 张图片 · 有学生备注')
    assert.equal(textOf(submitted.classed('hw-link')[0]), '去批阅')

    const reviewed = h.homeworkCard({ item: { ...base, id: 'b', taskType: 'Normal', status: '3', title: 'Geometry', gradingType: 'Percentage', createdAt: '2026-10-09T08:00:00Z' }, detail: { imagePaths: ['a.jpg'], gradeValue: 86, reviewedAt: '2026-10-13T09:00:00Z' } }).render()
    assert.equal(textOf(reviewed.classed('hw-score')[0]).split(' ').slice(0, 2).join(' '), '86% 正确率')
    assert.equal(textOf(reviewed.classed('hw-link')[0]), '查看批阅')

    const overdue = h.homeworkCard({ item: { ...base, id: 'c', taskType: 'Normal', status: '1', title: 'Reading', gradingType: 'CommentOnly', deadline: '2020-01-01T10:00:00Z', createdAt: '2026-10-16T08:00:00Z' } }).render()
    assert.equal(textOf(overdue.classed('hw-pill')[0]), '待学生提交')
    assert.match(overdue.text, /已过截止/); assert.match(overdue.text, /仅评语，不打分/)
    assert.equal(textOf(overdue.classed('meta')[0]), '尚未提交')
    assert.equal(overdue.classed('hw-score').length, 0)

    const checkin = h.homeworkCard({ item: { ...base, id: 'd', taskType: 'PeriodicCheckIn', title: 'Morning reading', startDate: '2026-10-05', periodDays: 21, studentCount: 3, createdAt: '2026-10-04T08:00:00Z' }, progress: { studentId: 's', studentName: '陈若愚', actualDays: 10, requiredDays: 21, completionRate: 0.48, lastSubmittedOn: null }, studentName: '陈若愚' }).render()
    assert.equal(textOf(checkin.classed('hw-time')[0]), '10月4日 布置')
    assert.match(checkin.text, /2026-10-05 开始/)
    assert.match(checkin.text, /3 名学生 · 每人每天一次/); assert.match(checkin.text, /陈若愚 10 \/ 21 天/)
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

test('homework tags show the student and compact grading scheme without inventing check-in scores', () => {
  const h = harness()
  try {
    const props = vue.reactive({ homework: { homeworkType: 'Normal', status: 1 }, studentName: '陈若愚', subjectName: '数学' })
    const tags = h.contextTags(props)
    assert.match(tags.render().text, /陈若愚.*数学.*未提交.*100 分制/)
    for (const [gradingType, maxScore, label] of [['Points',120,'120 分制'],['Points',75.5,'75.5 分制'],['Percentage',null,'正确率'],['CommentOnly',null,'仅评语']]) {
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

test('the check-in calendar shows whole months, fading days outside the window and marking the future', async () => {
  const h = harness()
  const iso = d => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
  try {
    await h.login()
    h.setCalendar({ requiredDays: 5, windowStart: '2026-09-28', windowEnd: '2026-10-02', submissions: [
      { date: '2026-09-28', status: 'submitted', imageCount: 2, imagePaths: ['a.jpg', 'b.jpg'] },
      { date: '2026-09-29', status: 'absent', imageCount: 0, imagePaths: [] },
      { date: '2026-09-30', status: 'submitted', imageCount: 0, imagePaths: [] }] })
    let cal = h.calendar({ homeworkId: 'hw-checkin', studentId: 'student-a' })
    await cal.ui.loadCalendar(); await settle()
    const months = cal.ui.months.value
    assert.deepEqual([...months.map(month => month.title)], ['2026 年 9 月', '2026 年 10 月'], 'a window across months shows each month')
    const cell = date => months.flatMap(month => month.cells).find(day => day?.date === date)
    assert.equal(months[0].cells.filter(day => day === null).length, 1, 'September 2026 starts on a Tuesday')
    assert.equal(cell('2026-09-01').state, 'out')
    assert.equal(cell('2026-09-28').state, 'submitted'); assert.equal(cell('2026-09-28').isClickable, true)
    assert.equal(cell('2026-09-29').state, 'absent'); assert.equal(cell('2026-09-29').isClickable, false)
    assert.equal(cell('2026-09-30').isClickable, false, 'a check-in without pictures has nothing to open')
    assert.equal(cell('2026-10-02').state, 'absent', 'a past day with no record is absent')
    assert.equal(cell('2026-10-03').state, 'out')

    const today = new Date(), tomorrow = new Date(today.getFullYear(), today.getMonth(), today.getDate() + 1)
    h.setCalendar({ requiredDays: 2, windowStart: iso(today), windowEnd: iso(tomorrow), submissions: [] })
    cal = h.calendar({ homeworkId: 'hw-checkin', studentId: 'student-a' })
    await cal.ui.loadCalendar(); await settle()
    const days = cal.ui.months.value.flatMap(month => month.cells)
    assert.equal(days.find(day => day?.date === iso(today)).isToday, true)
    assert.equal(days.find(day => day?.date === iso(tomorrow)).state, 'future')
  } finally { h.stop() }
})

test('navigation badges ride along with the page lists instead of duplicate count queries', async () => {
  const h = harness()
  try {
    const app = h.app()
    await h.login(); await settle()
    const badges = () => Object.fromEntries(app.ui.tabs.value.map(tab => [tab.id, tab.badge]))
    // The mounted mistake book publishes the global total from its pending rows.
    assert.deepEqual(badges(), { mistakes: 0, homework: 1, vocabulary: undefined, me: undefined })
    assert.equal(h.requests.some(url => url.includes('pending-items') && new URL(url, 'http://fixture').searchParams.get('pageSize') === '1'), false)
    const homeworkCount = h.requests.filter(url => /\/api\/homework\?/.test(url)).map(url => new URL(url, 'http://fixture').searchParams).at(-1)
    assert.equal(homeworkCount.get('status'), '2'); assert.equal(homeworkCount.get('studentId'), 'student-a')

    const queue = h.queue(); await queue.ui.loadRecords(); await settle()
    assert.equal(badges().mistakes, 5, 'the queue response allSubjectsTotal publishes the review badge')
    const board = h.board(); await board.ui.loadRecords(); await settle()
    assert.equal(badges().homework, 1, 'the task list statusCounts publishes the homework badge')

    // A failed explicit read hides that badge instead of keeping a stale or invented number.
    h.setCounts('failure')
    await app.ui.refreshBadges({ review: true, homework: false }); await settle()
    assert.equal(badges().mistakes, 0)
    assert.equal(badges().homework, 1)
  } finally { h.stop() }
})

test('student changes only query the badges of pages that are not mounted', async () => {
  const h = harness()
  try {
    const app = h.app()
    await h.login(); await settle()
    const queue = h.queue(); await queue.ui.loadRecords(); await settle()
    assert.equal(app.ui.tabs.value.find(tab => tab.id === 'mistakes').badge, 5)

    // On the homework page a student switch re-reads the review total only; the mounted
    // homework board reloads its list and publishes the homework badge itself.
    const reviewQueriesBefore = h.requests.filter(url => url.includes('pending-items') && new URL(url, 'http://fixture').searchParams.get('pageSize') === '1').length
    const homeworkQueriesBefore = h.requests.filter(url => /\/api\/homework\?/.test(url) && new URL(url, 'http://fixture').searchParams.get('status') === '2').length
    app.ui.activeTab.value = 'homework'
    h.auth.selectStudent(h.auth.students.value[1]); await settle()
    const badgeQueries = h.requests.filter(url => url.includes('pending-items') && new URL(url, 'http://fixture').searchParams.get('pageSize') === '1')
    assert.equal(badgeQueries.length, reviewQueriesBefore + 1, 'the unmounted review page queries its own count')
    assert.equal(h.requests.filter(url => /\/api\/homework\?/.test(url) && new URL(url, 'http://fixture').searchParams.get('status') === '2').length, homeworkQueriesBefore,
      'the mounted homework page does not re-query its badge count')
  } finally { h.stop() }
})

test('the shell shows a badge only for a positive count and caps it at 99+', async () => {
  const h = harness()
  try {
    const tabs = [{ id: 'review', label: '审核', icon: 'review', badge: 7 }, { id: 'homework', label: '作业', icon: 'homework', badge: 120 }, { id: 'me', label: '我的', icon: 'me', badge: 0 }]
    const view = h.shell({ role: 'teacher', roleName: '教师', roleEn: 'TEACHER', tabs, activeTab: 'review', isAuthenticated: true }).render()
    assert.deepEqual(view.classed('rail-badge').map(textOf), ['7', '99+'])
    assert.deepEqual(view.classed('tabbar-badge').map(textOf), ['7', '99+'])
  } finally { h.stop() }
})
