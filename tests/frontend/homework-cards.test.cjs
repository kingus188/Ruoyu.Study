// Homework cards show compact grading badges, deadlines, submission footers, scores, check-in weeks and
// ordinary/check-in homework. Renders the actual HomeworkCard.vue (script + template) and runs the actual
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

test('both homework types show the refreshed assignment date with a fallback for legacy data', async () => {
  for (const homeworkType of ['Normal', 'PeriodicCheckIn']) {
    const item = { ...base, id: 'reassigned', subject: 1, homeworkType, status: 1, createdAt: '2001-01-01T00:00:00Z', assignedAt: new Date().toISOString(), detail: null }
    assert.match(text(await renderCard({ item })), /今天 布置/)
    assert.match(text(await renderCard({ item: { ...item, assignedAt: null, createdAt: base.createdAt } })), /今天 布置/)
  }
})

test('normal pending card shows deadline, grading, its status once and a 去提交 call to action', async () => {
  const deadline = new Date(); deadline.setDate(deadline.getDate() + 1); deadline.setHours(22, 0, 0, 0)
  const raw = await renderCard({ item: { ...base, id: 'n', subject: 2, title: '课后练习', homeworkType: 'Normal', status: 1, deadline: deadline.toISOString(), gradingType: 'Points', maxScore: 120, detail: null } })
  const html = text(raw)
  assert.match(html, /数学/)
  assert.match(html, /120 分制/)
  assert.match(html, /截止 明天 22:00/)
  assert.equal((html.match(/待提交/g) || []).length, 1, 'the status appears once, for screen readers; the group heading shows it')
  assert.match(raw, /class="hw-status status-pending"/)
  assert.match(raw, /class="hw-cta">去提交/)
  assert.doesNotMatch(html, /尚未提交|查看详情|已过截止/)
})

test('normal cards label grading compactly and retain the legacy Points default', async () => {
  for (const [gradingType, expected] of [['Percentage', '正确率'], ['CommentOnly', '不计分'], [undefined, '100 分制']]) {
    const html = await renderCard({ item: { ...base, id: 'grading', subject: 2, homeworkType: 'Normal', status: 1, gradingType } })
    assert.match(html, /class="hw-meta-item grading-badge"/)
    assert(html.includes(`aria-label="批阅方式：${expected}"`))
    assert.doesNotMatch(text(html), /不打分|0–100%/)
  }
})

test('overdue unsubmitted work is marked, reviewed work shows its score, images and review date', async () => {
  const late = await renderCard({ item: { ...base, id: 'l', subject: 2, title: '迟交', homeworkType: 'Normal', status: 1, deadline: new Date(Date.now() - 3600e3).toISOString(), detail: null } })
  assert.match(text(late), /已过截止/)
  assert.match(text(late), /100 分制/, 'a missing grading type defaults to points out of 100')

  const reviewedAt = new Date(); reviewedAt.setDate(reviewedAt.getDate() - 1)
  const item = { ...base, id: 'r', subject: 3, title: '阅读理解', homeworkType: 'Normal', status: 3, gradingType: 'Percentage', deadline: new Date(Date.now() - 86400e3).toISOString(), detail: null }
  let html = text(await renderCard({ item, detail: { imagePaths: ['a', 'b', 'a', 'c'], gradeValue: 86, reviewedAt: reviewedAt.toISOString() } }))
  assert.match(html, /86% 正确率/); assert.match(html, /昨天 批阅/)
  assert.match(html, /已批阅 · 3 张图片/, 'repeated paths count once')
  assert.match(html, /查看详情/); assert.doesNotMatch(html, /已过截止|去提交/, 'reviewed work is never overdue')

  html = text(await renderCard({ item: { ...item, gradingType: 'Points', maxScore: 150 }, detail: { imagePaths: ['a'], gradeValue: 120 } }))
  assert.match(html, /120 \/ 150 分/)
  html = text(await renderCard({ item: { ...item, gradingType: 'CommentOnly' }, detail: { imagePaths: ['a'], gradeValue: 1 } }))
  assert.match(html, /不计分/); assert.doesNotMatch(html, /正确率|不打分/)
  const raw = await renderCard({ item })
  assert.match(text(raw), /已批阅/); assert.doesNotMatch(text(raw), /张图片/); assert.doesNotMatch(raw, /hw-score/, 'no score is invented before the detail arrives')
  const submitted = text(await renderCard({ item: { ...item, status: 2 }, detail: { imagePaths: ['a', 'b'] } }))
  assert.match(submitted, /已提交 · 2 张图片/); assert.match(submitted, /查看详情/)
})

test('check-in card shows the window, the seven days ending today and the checked-in count', async () => {
  const calendar = { requiredDays: 21, windowStart: day(-17), windowEnd: day(3), submissions: [
    { date: day(-3), status: 'submitted', imageCount: 1, imagePaths: [] },
    { date: day(-1), status: 'submitted', imageCount: 1, imagePaths: [] },
    { date: day(-2), status: 'absent', imageCount: 0, imagePaths: [] },
  ] }
  const item = { ...base, id: 'c', subject: 3, title: '晨读', homeworkType: 'PeriodicCheckIn', status: 1, detail: null }
  let html = await renderCard({ item, calendar })
  assert.match(text(html), /打卡任务/); assert.match(text(html), /今天待打卡/); assert.match(text(html), /每天传一张照片/)
  assert.match(text(html), /已打卡 2 \/ 21 天/); assert.match(text(html), /查看日历/)
  assert.equal((html.match(/class="d /g) || []).length, 7)
  assert.equal((html.match(/class="d ok"/g) || []).length, 2)
  assert.equal((html.match(/class="d today"/g) || []).length, 1)

  html = text(await renderCard({ item, calendar: { ...calendar, submissions: [...calendar.submissions, { date: day(0), status: 'submitted', imageCount: 1, imagePaths: [] }] } }))
  assert.match(html, /今天已打卡/); assert.match(html, /已打卡 3 \/ 21 天/)

  html = text(await renderCard({ item }))
  assert.match(html, /查看日历/); assert.doesNotMatch(html, /已打卡 \d/, 'no counts before the calendar arrives')
})

function listHarness(respond) {
  const requests = [], lifecycle = []
  const auth = { isLoggedIn: vue.ref(true), selectedStudent: vue.ref({ id: 'student-a' }), apiFetch: (url, options = {}) => { requests.push({ url, options }); return respond(url, options) } }
  const load = loader(name => name === 'vue' ? { ...vue, onUnmounted: fn => lifecycle.push(fn) } : name.endsWith('useAuth') ? { useAuth: () => auth } : undefined)
  const module = load(path.join(frontend, 'src/composables/useHomeworkList.ts'))
  const badge = load(path.join(frontend, 'src/composables/useHomeworkBadge.ts')).useHomeworkBadge()
  const scope = vue.effectScope(), state = scope.run(() => module.useHomeworkList())
  return { state, auth, requests, badge, dispose() { lifecycle.forEach(fn => fn()); scope.stop() } }
}
const items = [
  { id: 'pending', homeworkType: 'Normal', status: 1 },
  { id: 'submitted', homeworkType: 'Normal', status: 2 },
  { id: 'reviewed', homeworkType: 'Normal', status: 3 },
  { id: 'checkin', homeworkType: 'PeriodicCheckIn', status: 1 },
]
const listResponse = () => ok({ items, pageMeta: { page: 1, size: 20, totalCount: items.length, totalPages: 1 } })

test('the list toolbar keeps one date range line above underline status tabs', () => {
  const sfc = fs.readFileSync(path.join(frontend, 'src/components/HomeworkList.vue'), 'utf8')
  const template = sfc.slice(0, sfc.indexOf('<script'))
  assert(template.indexOf('class="homework-range"') < template.indexOf('class="ip-tabs"'), 'dates come first, the status tabs sit right above the cards')
  assert.match(template, /aria-label="开始日期"[^>]*aria-describedby="homework-range-help homework-range-error"/)
  assert.match(template, /id="homework-range-help"[^>]*>单次最多查询 90 天</)
  assert.match(template, /class="homework-shortcuts" role="group" aria-label="快捷日期范围"/)
  assert.match(template, /class="ip-tabs" role="group" aria-label="作业状态"/)
  assert.match(template, /class="ip-tabs"[\s\S]*?:aria-pressed="selectedStatus === opt.value"/)
  assert.match(template, /class="range-toggle" :aria-expanded="rangeOpen" aria-controls="homework-range-fields"/, 'a narrow toolbar folds the fields behind the range they hold')
  assert.match(sfc, /watch\(rangeError, message => \{ if \(message\) rangeOpen\.value = true \}\)/, 'a refused range never hides the fields that explain it')
  assert.doesNotMatch(sfc, /homework-filter-row|filter-bar|homework-range-icon/, 'the old two-row layout and duplicate calendar icon are gone')
  assert.match(template, /class="ip-tab-count" :class="\{ 'is-zero': opt.count === 0 \}"/, 'each status tab shows its range total, muted at zero')
  assert.match(template, /<SkeletonCard variant="homework-rows"/, 'the placeholder mirrors the grouped rows')
  assert.match(sfc, /\]\.filter\(group => group\.items\.length \+ group\.practice\.length > 0\)/, 'empty status groups draw no surface')
  assert.doesNotMatch(sfc, /status-progress/, 'the counts carry the distribution; no extra bar sits inside the 全部 tab')
  const css = fs.readFileSync(path.join(shared, 'styles/ink-paper.css'), 'utf8')
  assert.match(css, /\.ip-tabs \{\s*display: flex;/, 'desktop tabs take their content width, like the Daily section tabs')
  assert.match(css, /@media \(max-width: 767px\) \{\s*\.ip-tabs \{ display: grid; grid-auto-flow: column; grid-auto-columns: minmax\(0, 1fr\)/, 'phones split the width into equal tabs')
})

async function renderList(state) {
  const filename = path.join(frontend, 'src/components/HomeworkList.vue')
  const { descriptor } = compiler.parse(fs.readFileSync(filename, 'utf8'), { filename })
  const script = compiler.compileScript(descriptor, { id: 'homework-list', inlineTemplate: true })
  const stub = name => vue.defineComponent({ name, props: ['item'], setup: props => () => vue.h('i', { class: name }, props.item?.id) })
  const list = { studentId: vue.ref('student-a'), calendars: vue.ref({}), details: vue.ref({}), isLoading: vue.ref(false), listError: vue.ref(''),
    currentPage: vue.ref(1), totalPages: vue.ref(2), totalCount: vue.ref(25), loadList() {}, refreshPage() {}, setStatus() {}, goToPage() {},
    appliedRange: vue.ref({ start: day(-13), end: day(0) }), startDate: vue.ref(day(-13)), endDate: vue.ref(day(0)), rangeError: vue.ref(''), applyDates() {}, setRecent() {},
    selectedStatus: vue.ref(state.selectedStatus ?? 0), allItems: vue.ref(state.items), statusCounts: vue.ref(state.statusCounts) }
  const component = loader(name => {
    if (name.endsWith('useHomeworkList')) return { useHomeworkList: () => list }
    if (name.endsWith('practice/feed')) return { usePractice: () => ({
      type: vue.ref(state.type ?? 'all'), only: vue.ref(state.type === 'practice'),
      active: vue.ref(state.type === 'ordinary' ? [] : state.practice ?? []), state: vue.ref(state.feed ?? 'ready'),
    }) }
    if (name.endsWith('useLinkedHomework')) return { useLinkedHomework: () => vue.ref(null) }
    if (name.endsWith('.vue')) return { __esModule: true, default: stub(path.basename(name, '.vue')) }
  })(filename + '.script.ts', script.content).default
  if (state.readHeading) {
    const setup = component.setup
    component.setup = (props, context) => setup(props, { ...context, expose: state.readHeading })
  }
  return renderToString(vue.createSSRApp(component))
}
const page = (status, count, offset = 0) => Array.from({ length: count }, (_, i) => ({ id: `s${status}-${offset + i}`, homeworkType: 'Normal', status }))
const headers = html => [...html.matchAll(/<section class="list-group" aria-label="([^"]+)"[\s\S]*?<\/h2>/g)].map(([block, label]) => ({ label, text: text(block).trim() }))

test('the page heading counts only pending items in the current date and type filters', async () => {
  const practice = ['pending', 'review', 'pending'].map((state, i) => ({
    id: 'practice-' + i, state, assignedAt: day(i === 2 ? -30 : -2) + 'T12:00:00',
  }))
  for (const [type, expected] of [['all', 3], ['practice', 1], ['ordinary', 2]]) {
    let exposed
    await renderList({ items: page(1, 2), statusCounts: { 0: 2, 1: 2 }, type, practice,
      readHeading: bindings => { exposed = bindings } })
    assert.equal(exposed.pendingCount.value, expected, type)
  }
})

test('group headers say when a status group continues on another page', async () => {
  const items = [...page(1, 7), ...page(2, 6), ...page(3, 7)]
  const all = headers(await renderList({ items, statusCounts: { 0: 25, 1: 9, 2: 6, 3: 10 } }))
  assert.deepEqual(all, [
    { label: '待提交 本页 7 份，共 9 份', text: '待提交 本页 7 · 共 9' },
    { label: '已提交 6 份', text: '已提交 6' },
    { label: '已批阅 本页 7 份，共 10 份', text: '已批阅 本页 7 · 共 10' },
  ], 'a group that fits on this page keeps its plain count')
  const filtered = headers(await renderList({ items: page(2, 3, 20), selectedStatus: 2, statusCounts: { 0: 25, 1: 9, 2: 23, 3: 10 } }))
  assert.deepEqual(filtered, [{ label: '已提交 本页 3 份，共 23 份', text: '已提交 本页 3 · 共 23' }], 'a single filtered group compares against its tab total')
  const unknown = headers(await renderList({ items: page(1, 2), statusCounts: null }))
  assert.deepEqual(unknown, [{ label: '待提交 2 份', text: '待提交 2' }], 'without range counts the header keeps the page count only')
})

test('the 错题重练 tabs show a dash until their own feed is read, never a zero or an empty state', async () => {
  const practice = [{ id: 'p', state: 'pending', assignedAt: day(-2) + 'T12:00:00' }]
  const counts = html => [...html.matchAll(/class="ip-tab-count[^"]*"[^>]*>([^<]*)</g)].map(match => match[1])
  const render = (feed, rows = []) => renderList({ items: [], statusCounts: { 0: 0 }, type: 'practice', practice: rows, feed })
  const loading = await render('loading')
  assert.deepEqual(counts(loading), ['–', '–', '–', '–'])
  assert.match(loading, /class="SkeletonCard"/)
  const failed = await render('failed')
  assert.deepEqual(counts(failed), ['–', '–', '–', '–'])
  assert.match(text(failed), /暂时读不到错题重练 重试/)
  assert.doesNotMatch(failed, /class="(EmptyState|SkeletonCard)"/, 'a failed read is not an empty list')
  const ready = await render('ready', practice)
  assert.deepEqual(counts(ready), ['1', '1', '0', '0'])
  assert.match(await render('ready'), /class="EmptyState"/)
})

test('rows keep one meta line: deadlines only while pending, grading only until a score replaces it', async () => {
  const deadline = new Date(Date.now() + 3 * 86400e3).toISOString()
  const item = { ...base, id: 's', subject: 2, title: '周末卷', homeworkType: 'Normal', deadline, gradingType: 'Points', maxScore: 120, detail: null }
  const submitted = text(await renderCard({ item: { ...item, status: 2 }, detail: { imagePaths: ['a'] } }))
  assert.doesNotMatch(submitted, /截止/, 'a submitted row does not repeat its deadline')
  assert.match(submitted, /120 分制/)
  const reviewed = text(await renderCard({ item: { ...item, status: 3 }, detail: { imagePaths: ['a'], gradeValue: 108 } }))
  assert.match(reviewed, /108 \/ 120 分/)
  assert.doesNotMatch(reviewed, /分制/, 'the score already states the scale')
  const raw = await renderCard({ item: { ...item, status: 1 } })
  assert.match(raw, /class="hw-mark" data-subject="math"[^>]*>数学</, 'the subject is set in the row mark')
  assert.doesNotMatch(raw.match(/<span class="hw-mark[^>]*>/)[0], /aria-hidden/, 'screen readers still hear the subject')
  assert.doesNotMatch(raw, /is-soon/, 'three days away is not flagged as due soon')
  const soon = await renderCard({ item: { ...item, status: 1, deadline: new Date(Date.now() + 3600e3).toISOString() } })
  assert.match(soon, /hw-deadline is-soon/)
})

test('a wrapped meta line keeps the assignment date with the fact before it', async () => {
  const tailOf = raw => text(raw.slice(raw.indexOf('class="hw-meta-tail"'), raw.indexOf('</span></span>', raw.indexOf('class="hw-meta-tail"'))))
  const deadline = new Date(Date.now() + 3 * 86400e3).toISOString()
  const pending = await renderCard({ item: { ...base, id: 't', subject: 2, homeworkType: 'Normal', status: 1, deadline, detail: null } })
  assert.match(tailOf(pending), /^[^>]*> 100 分制 今天 布置 ?$/, 'the grading and the date wrap together')
  assert.doesNotMatch(tailOf(pending), /待提交|截止/, 'the deadline stays on the first line')
  const checkin = await renderCard({ item: { ...base, id: 'c', subject: 2, homeworkType: 'PeriodicCheckIn', status: 1, detail: null } })
  assert.match(tailOf(checkin), /每天传一张照片 .*今天 布置/)
  const sfc = fs.readFileSync(path.join(frontend, 'src/components/HomeworkCard.vue'), 'utf8')
  assert.match(sfc, /<span v-if="checkedToday \|\| inWindowToday" class="hw-meta-item">每天传一张照片<\/span>/, 'a today pill takes the date with it, so the photo note stays on the first line')
  assert.match(sfc, /\.hw-meta-tail \{[^}]*flex-wrap: wrap;/, 'a tail wider than the line still breaks rather than overflowing')
})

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

test('homework list loads publish the pending badge count from statusCounts', async () => {
  let counts = { 0: 4, 1: 3, 2: 1 }
  const h = listHarness(url => {
    if (!url.startsWith('/api/homework?')) throw new Error(`Unexpected ${url}`)
    return ok({ items: [{ id: 'n', homeworkType: 'Normal', status: 1 }],
      ...(counts ? { statusCounts: counts } : {}),
      pageMeta: { page: 1, size: 20, totalCount: counts ? counts[0] : 4, totalPages: 1 } })
  })
  try {
    await flush()
    assert.equal(h.badge.pendingCount.value, 3, 'the list response statusCounts feeds the homework tab badge')
    counts = null
    h.state.setStatus(2); await flush()
    assert.equal(h.badge.pendingCount.value, 3, 'a response without statusCounts keeps the last published count')
    counts = { 0: 2, 1: 0, 2: 2 }
    h.state.setStatus(0); await flush()
    assert.equal(h.badge.pendingCount.value, 0, 'a fresh load republishes, so a submitted task clears the badge')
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
