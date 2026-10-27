// 作业 cards follow the v2 prototype: deadline/grading line, submission footer, score, check-in week and
// vocabulary progress. Renders the actual HomeworkCard.vue (script + template) and runs the actual
// useHomeworkList/useHomework with controlled responses; only network and auth are replaced.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/user_portal/frontend')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')
const req = createRequire(path.join(frontend, 'package.json'))
const vue = req('vue'), ts = req('typescript'), compiler = req('@vue/compiler-sfc'), { renderToString } = req('@vue/server-renderer')
const flush = async () => { for (let i = 0; i < 12; i++) { await new Promise(r => setImmediate(r)); await vue.nextTick() } }
const ok = data => new Response(JSON.stringify({ success: true, data }))
const pad = n => String(n).padStart(2, '0')
const day = offset => { const d = new Date(); d.setDate(d.getDate() + offset); return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}` }

function loader(resolveExtra = () => undefined) {
  const cache = new Map()
  const load = (filename, source = fs.readFileSync(filename, 'utf8')) => {
    if (cache.has(filename)) return cache.get(filename)
    const exports = {}; cache.set(filename, exports)
    const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    const context = vm.createContext({ console, AbortController, URLSearchParams, Date, Intl, Response, Set, Promise })
    const dir = path.dirname(filename)
    const resolve = name => {
      const extra = resolveExtra(name); if (extra) return extra
      if (name === 'vue') return vue
      if (name.startsWith('@shared/')) return load(path.join(shared, name.slice(8) + '.ts'))
      if (name.startsWith('@/')) return load(path.join(frontend, 'src', name.slice(2) + '.ts'))
      if (name.startsWith('.')) return load(path.join(dir, name + '.ts'))
      throw new Error(`Unexpected import ${name}`)
    }
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(resolve, exports)
    return exports
  }
  return load
}

async function renderCard(props) {
  const filename = path.join(frontend, 'src/components/HomeworkCard.vue')
  const { descriptor } = compiler.parse(fs.readFileSync(filename, 'utf8'), { filename })
  const script = compiler.compileScript(descriptor, { id: 'homework-card', inlineTemplate: true })
  const component = loader()(filename + '.script.ts', script.content).default
  return renderToString(vue.createSSRApp(component, props))
}
const text = html => html.replace(/<!--.*?-->/g, '').replace(/<[^>]+>/g, ' ').replace(/\s+/g, ' ')

const base = { studentId: 'student-a', createdAt: new Date().toISOString() }

test('normal pending card shows deadline, grading, 尚未提交 and 去提交', async () => {
  const deadline = new Date(); deadline.setDate(deadline.getDate() + 1); deadline.setHours(22, 0, 0, 0)
  const html = text(await renderCard({ item: { ...base, id: 'n', subject: 2, title: '课后练习', homeworkType: 'Normal', status: 1, deadline: deadline.toISOString(), gradingType: 'Points', maxScore: 120, detail: null } }))
  assert.match(html, /数学/); assert.match(html, /待提交/)
  assert.match(html, /截止 明天 22:00 · 分数制 · 满分 120 分/)
  assert.match(html, /尚未提交/); assert.match(html, /去提交/)
  assert.doesNotMatch(html, /已过截止/)
})

test('overdue unsubmitted work is marked, reviewed work shows its score, images and review date', async () => {
  const late = await renderCard({ item: { ...base, id: 'l', subject: 2, title: '迟交', homeworkType: 'Normal', status: 1, deadline: new Date(Date.now() - 3600e3).toISOString(), detail: null } })
  assert.match(text(late), /已过截止/)
  assert.match(text(late), /分数制 · 满分 100 分/, 'a missing grading type defaults to points out of 100')

  const reviewedAt = new Date(); reviewedAt.setDate(reviewedAt.getDate() - 1)
  const item = { ...base, id: 'r', subject: 3, title: '阅读理解', homeworkType: 'Normal', status: 3, gradingType: 'Percentage', deadline: new Date(Date.now() - 86400e3).toISOString(), detail: null }
  let html = text(await renderCard({ item, detail: { imagePaths: ['a', 'b', 'a', 'c'], gradeValue: 86, reviewedAt: reviewedAt.toISOString() } }))
  assert.match(html, /86% 正确率/); assert.match(html, /昨天 批阅/)
  assert.match(html, /已提交 3 张图片/, 'repeated paths count once')
  assert.match(html, /查看详情/); assert.doesNotMatch(html, /已过截止/, 'reviewed work is never overdue')

  html = text(await renderCard({ item: { ...item, gradingType: 'Points', maxScore: 150 }, detail: { imagePaths: ['a'], gradeValue: 120 } }))
  assert.match(html, /120 \/ 150 分/)
  html = text(await renderCard({ item: { ...item, gradingType: 'CommentOnly' }, detail: { imagePaths: ['a'], gradeValue: 1 } }))
  assert.match(html, /仅评语，不打分/); assert.doesNotMatch(html, /正确率/)
  const raw = await renderCard({ item })
  assert.match(text(raw), /已提交/); assert.doesNotMatch(raw, /hw-score/, 'no score is invented before the detail arrives')
})

test('check-in card shows the window, the seven days ending today and the checked-in count', async () => {
  const calendar = { requiredDays: 21, windowStart: day(-17), windowEnd: day(3), submissions: [
    { date: day(-3), status: 'submitted', imageCount: 1, imagePaths: [] },
    { date: day(-1), status: 'submitted', imageCount: 1, imagePaths: [] },
    { date: day(-2), status: 'absent', imageCount: 0, imagePaths: [] },
  ] }
  const item = { ...base, id: 'c', subject: 3, title: '晨读', homeworkType: 'PeriodicCheckIn', status: 1, detail: null }
  let html = await renderCard({ item, calendar })
  assert.match(text(html), /打卡任务/); assert.match(text(html), /今天待打卡/)
  assert.match(text(html), /已打卡 2 \/ 21 天/); assert.match(text(html), /查看日历/)
  assert.equal((html.match(/class="d /g) || []).length, 7)
  assert.equal((html.match(/class="d ok"/g) || []).length, 2)
  assert.equal((html.match(/class="d today"/g) || []).length, 1)

  html = text(await renderCard({ item, calendar: { ...calendar, submissions: [...calendar.submissions, { date: day(0), status: 'submitted', imageCount: 1, imagePaths: [] }] } }))
  assert.match(html, /今天已打卡/); assert.match(html, /已打卡 3 \/ 21 天/)

  html = text(await renderCard({ item }))
  assert.match(html, /查看日历/); assert.doesNotMatch(html, /已打卡 \d/, 'no counts before the calendar arrives')
})

test('vocabulary card shows a progress bar, check-in days and the learning link', async () => {
  const item = { ...base, id: 'v', subject: 3, title: '核心词汇', homeworkType: 'VocabularyPlan', planId: 'plan', status: 1, detail: null }
  const stats = { planId: 'plan', missing: false, status: 'Ended', learningProgress: 1.2, learnedWords: 12, totalWords: 10, checkInDays: 2, elapsedDays: 3, checkInRate: 2 / 3, previouslyLearnedWords: 4 }
  let html = await renderCard({ item, planStats: stats })
  assert.match(text(html), /背单词/); assert.match(text(html), /已结束/)
  assert.match(text(html), /12 \/ 10 词 · 120%/); assert.match(html, /width:100%/, 'the bar never overflows')
  assert.match(text(html), /打卡 2 \/ 3 天 · 66\.7%/); assert.match(text(html), /此前计划已学 4 词/); assert.match(text(html), /进入每日学习/)
  html = text(await renderCard({ item, planStats: { planId: 'plan', missing: true } }))
  assert.match(html, /计划不存在/); assert.doesNotMatch(html, /0%/)
  // ADR-0019 continuous plans: a learned scope on an Active plan keeps reviewing instead of completing.
  html = text(await renderCard({ item, planStats: { ...stats, status: 'Active', learningProgress: 1 } }))
  assert.match(html, /新词已学完 · 复习中/); assert.doesNotMatch(html, /已完成/)
  html = text(await renderCard({ item, planStats: { ...stats, status: 'Active', learningProgress: 0.4 } }))
  assert.match(html, /进行中/)
})

function listHarness(respond) {
  const requests = [], lifecycle = []
  const auth = { isLoggedIn: vue.ref(true), selectedStudent: vue.ref({ id: 'student-a' }), apiFetch: (url, options = {}) => { requests.push({ url, options }); return respond(url, options) } }
  const load = loader(name => name === 'vue' ? { ...vue, onUnmounted: fn => lifecycle.push(fn) } : name.endsWith('useAuth') ? { useAuth: () => auth } : undefined)
  const module = load(path.join(frontend, 'src/composables/useHomeworkList.ts'))
  const scope = vue.effectScope(), state = scope.run(() => module.useHomeworkList())
  return { state, auth, requests, dispose() { lifecycle.forEach(fn => fn()); scope.stop() } }
}
const items = [
  { id: 'pending', homeworkType: 'Normal', status: 1 },
  { id: 'submitted', homeworkType: 'Normal', status: 2 },
  { id: 'reviewed', homeworkType: 'Normal', status: 3 },
  { id: 'checkin', homeworkType: 'PeriodicCheckIn', status: 1 },
]
const listResponse = () => ok({ items, pageMeta: { page: 1, size: 20, totalCount: items.length, totalPages: 1 } })

test('date helpers use local calendar days and individual offsets across DST', () => {
  const previous = process.env.TZ
  try {
    process.env.TZ = 'America/New_York'
    const dates = loader()(path.join(frontend, 'src/utils/homeworkDates.ts'))
    const spring = dates.homeworkDateBounds({ start: '2026-03-08', end: '2026-03-08' })
    assert.equal(spring.createdFrom, '2026-03-08T00:00:00-05:00')
    assert.equal(spring.createdBefore, '2026-03-09T00:00:00-04:00')
    assert.equal(new Date(spring.createdBefore) - new Date(spring.createdFrom), 23 * 3600e3)
    process.env.TZ = 'Asia/Singapore'
    assert.equal(dates.homeworkDateBounds({ start: '2026-01-01', end: '2026-01-01' }).createdFrom, '2026-01-01T00:00:00+08:00')
    for (const range of [{ start: '', end: day(0) }, { start: '2026-02-30', end: day(0) },
      { start: day(0), end: day(-1) }, { start: day(0), end: day(1) }, { start: day(-90), end: day(0) }])
      assert.notEqual(dates.homeworkRangeError(range), '')
    assert.equal(dates.homeworkRangeError({ start: day(-89), end: day(0) }), '')
    assert.equal(dates.recentHomeworkRange().start, day(-13))
  } finally { if (previous === undefined) delete process.env.TZ; else process.env.TZ = previous }
})

test('homework queries combine dates, status and paging across all subjects with global counts', async () => {
  const h = listHarness(url => {
    if (!url.startsWith('/api/homework?')) throw new Error(`Unexpected ${url}`)
    return ok({ items: [{ id: 'n', homeworkType: 'Normal', status: 1 }],
      statusCounts: { 0: 61, 1: 41, 2: 13, 3: 7 }, pageMeta: { page: 1, size: 20, totalCount: 61, totalPages: 4 } })
  })
  const lists = () => h.requests.filter(r => r.url.startsWith('/api/homework?'))
  try {
    await flush()
    let query = new URL(lists().at(-1).url, 'http://fixture').searchParams
    assert.equal(query.has('subject'), false, 'all subjects is the initial selection')
    assert.equal(query.get('studentId'), 'student-a')
    assert.equal(query.get('size'), '20')
    assert.equal(new Date(query.get('createdFrom')).getDate(), new Date(day(-13) + 'T00:00:00').getDate())
    assert.equal(h.state.statusCounts.value[1], 41, 'counts represent the filtered range, not this single card')
    h.state.goToPage(3); await flush()
    assert.equal(new URL(lists().at(-1).url, 'http://fixture').searchParams.get('page'), '3')
    h.state.setStatus(1); await flush()
    query = new URL(lists().at(-1).url, 'http://fixture').searchParams
    assert.equal(query.has('subject'), false); assert.equal(query.get('page'), '1')
    h.state.setStatus(1); await flush()
    h.state.setRecent(30); await flush()
    query = new URL(lists().at(-1).url, 'http://fixture').searchParams
    assert.equal(query.get('status'), '1'); assert.equal(query.has('subject'), false)
    assert.equal(h.state.appliedRange.value.start, day(-29))
    const before = lists().length
    h.state.startDate.value = day(-90); h.state.applyDates(); await flush()
    assert.equal(lists().length, before, 'an invalid draft never makes an unbounded request')
    assert.match(h.state.rangeError.value, /90/)
    assert.equal(h.state.allItems.value.length, 1, 'invalid dates retain the previous results')
    h.state.startDate.value = day(-3); h.state.endDate.value = day(-2); h.state.applyDates(); await flush()
    assert.equal(h.state.rangeError.value, '')
    assert.equal(h.state.appliedRange.value.end, day(-2))
    h.state.loadList(); await flush()
    assert.equal(h.state.appliedRange.value.start, day(-3), 'refresh keeps the applied range')
    assert.equal(h.state.appliedRange.value.end, day(-2))
    h.auth.selectedStudent.value = { id: 'student-b' }; await flush()
    assert.equal(h.state.selectedStatus.value, 0)
    assert.equal(h.state.appliedRange.value.start, day(-13))
  } finally { h.dispose() }
})

test('filter changes cancel obsolete pages and late data cannot replace current counts or cards', async () => {
  const pending = []
  const h = listHarness((url, options) => new Promise(resolve => pending.push({ url, resolve, signal: options.signal })))
  try {
    await flush()
    h.state.setStatus(1); await flush()
    assert.equal(pending[0].signal.aborted, true)
    pending[1].resolve(ok({ items: [{ id: 'current', homeworkType: 'Normal', status: 1 }],
      statusCounts: { 0: 1, 1: 1 }, pageMeta: { page: 1, size: 20, totalCount: 1, totalPages: 1 } }))
    await flush()
    pending[0].resolve(ok({ items: [{ id: 'old' }], statusCounts: { 0: 99 }, pageMeta: { page: 1, size: 20, totalCount: 99, totalPages: 5 } }))
    await flush()
    assert.equal(h.state.allItems.value[0].id, 'current')
    assert.equal(h.state.totalCount.value, 1)
    assert.equal(h.state.statusCounts.value[0], 1)
    h.auth.isLoggedIn.value = false; await flush()
    assert.equal(h.state.totalCount.value, 0)
    assert.equal(h.state.statusCounts.value, null)
  } finally { h.dispose() }
})

test('the list loads check-in calendars and submitted/reviewed details in the background, best effort', async () => {
  const h = listHarness(url => {
    if (url.startsWith('/api/homework?')) return listResponse()
    if (url.includes('/calendar?')) return new Response(JSON.stringify({ requiredDays: 7, windowStart: day(-3), windowEnd: day(3), submissions: [] }))
    if (url.startsWith('/api/homework/submitted?')) return new Response(JSON.stringify({ success: false }), { status: 502 })
    if (url.startsWith('/api/homework/reviewed?')) return ok({ id: 'reviewed', detail: { imagePaths: ['a'], gradeValue: 90 } })
    throw new Error(`Unexpected ${url}`)
  })
  try {
    await flush()
    const detailUrls = h.requests.map(r => r.url).filter(u => !u.startsWith('/api/homework?')).sort()
    assert.deepEqual(detailUrls, ['/api/homework/reviewed?studentId=student-a', '/api/homework/submitted?studentId=student-a', '/api/student/homework/checkin/calendar?studentId=student-a'], 'pending work and vocabulary plans need no extra request')
    assert.equal(h.state.calendars.value.checkin.requiredDays, 7)
    assert.equal(h.state.details.value.reviewed.gradeValue, 90)
    assert.equal(h.state.details.value.submitted, undefined, 'a failed detail leaves only that card without extras')
    assert.equal(h.state.listError.value, '')
    assert.equal(h.state.allItems.value.length, 4)
  } finally { h.dispose() }
})

for (const action of ['switch', 'logout', 'dispose']) {
  test(`${action} cancels background card extras and late answers cannot return`, async () => {
    const late = []
    const h = listHarness((url, options) => {
      if (url.startsWith('/api/homework?')) return listResponse()
      return new Promise(resolve => late.push({ url, resolve, signal: options.signal }))
    })
    try {
      await flush()
      assert.equal(late.length, 3)
      const old = late.slice()
      if (action === 'switch') h.auth.selectedStudent.value = { id: 'student-b' }
      else if (action === 'logout') h.auth.isLoggedIn.value = false
      else h.dispose()
      await flush()
      assert.ok(old.every(r => r.signal.aborted), 'old requests are aborted')
      for (const r of old) r.resolve(r.url.includes('/calendar?')
        ? new Response(JSON.stringify({ requiredDays: 99, windowStart: day(0), windowEnd: day(0), submissions: [] }))
        : ok({ detail: { imagePaths: ['old'], gradeValue: 1 } }))
      await flush()
      assert.equal(h.state.calendars.value.checkin?.requiredDays === 99, false)
      assert.equal(h.state.details.value.reviewed?.gradeValue === 1, false)
    } finally { h.dispose() }
  })
}
