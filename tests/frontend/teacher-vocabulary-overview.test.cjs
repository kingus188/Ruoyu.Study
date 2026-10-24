const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const portal = createRequire(path.join(root, 'src/teacher_portal/frontend/package.json'))
const vue = portal('vue'), ts = portal('typescript'), compiler = portal('@vue/compiler-sfc')
const { renderToString } = portal('@vue/server-renderer')
const flush = async () => { for (let i = 0; i < 8; i++) { await new Promise(resolve => setImmediate(resolve)); await vue.nextTick() } }
const plan = (studentId = 'student-a', status = 'Active') => ({ id: 'plan', studentId, status, bookId: 'book-1', unitIds: ['unit'], dailyNewWords: 20, totalWords: 10, version: 2, controller: 'Teacher' })
const overview = (studentId = 'student-a', active = true) => ({ studentId, vocabularySize: 3, dueReviews: 8, stages: { new: active ? 7 : 0, learning: 2, familiar: 1, mastered: 3 }, plan: active ? plan(studentId) : null, localDate: '2026-10-11', requestNow: '2026-10-11T00:00:00Z' })
const response = (data, status = 200) => new Response(JSON.stringify({ success: status === 200, data }), { status })
function load(source, imports) {
  const exports = {}, context = vm.createContext({ console, AbortController, Date, Promise })
  const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext(`(function(require,exports){${code}\n})`, context)(imports, exports)
  return exports
}
function harness(fetcher, { english = true, selected = true } = {}) {
  const requests = [], lifecycle = []
  const auth = { isLoggedIn: vue.ref(true), selectedStudent: vue.ref(selected ? { id: 'student-a', name: 'Alice' } : null), teacherSubjects: vue.ref(english ? [3] : [1]), apiFetch(url, options) { requests.push({ url, options }); return fetcher(url, options) } }
  const source = fs.readFileSync(path.join(root, 'src/teacher_portal/frontend/src/composables/useVocabularyOverview.ts'), 'utf8')
  const module = load(source, name => name === 'vue' ? { ...vue, onUnmounted: fn => lifecycle.push(fn) } : { useAuth: () => auth })
  const scope = vue.effectScope(), state = scope.run(() => module.useVocabularyOverview())
  return { requests, auth, state, dispose() { lifecycle.forEach(fn => fn()); scope.stop() } }
}
function basic(url) {
  const student = url.match(/students\/([^/]+)\//)[1]
  return response(url.includes('/overview?') ? overview(student) : { active: plan(student), latestFinished: null })
}
async function render(state, extra = {}) {
  const filename = path.join(root, 'src/teacher_portal/frontend/src/components/VocabularyOverview.vue')
  const descriptor = compiler.parse(fs.readFileSync(filename, 'utf8')).descriptor
  const template = compiler.compileTemplate({ source: descriptor.template.content, filename, id: 'overview' })
  assert.deepEqual(template.errors, [])
  const module = load(template.code, () => vue)
  // This overview-only suite isolates the independently tested error-prone child.
  return renderToString(vue.createSSRApp({ components: { VocabularyErrorProne: { render: () => null }, VocabularyPlanStatistics: { render: () => null } }, setup: () => ({ ...state, stageSegments: [], bookName: plan => plan.bookId, bookNameMissing: () => true, unitNames: plan => plan.unitIds, coverLabel: title => title, planScopeNames: plan => plan.unitIds?.length ? plan.unitIds.join(' · ') : '整本书', planSegments: plan => plan.segments?.length ? plan.segments : [{ bookId: plan.bookId, unitIds: plan.unitIds }], segmentLabels: plan => (plan.segments ?? []).map(segment => `${segment.bookId} · ${segment.unitIds?.length ? segment.unitIds.join('、') : '整本书'}`), planBooksLabel: plan => plan.segments?.length > 1 ? plan.segments.map(segment => segment.bookId).join('；') : `${plan.bookId} · ${plan.unitIds?.length ? plan.unitIds.join(' · ') : '整本书'}`, planScopeSummary: plan => plan.segments?.length > 1 ? `${plan.segments.length} 本书` : plan.unitIds?.length ? `${plan.unitIds.length} 个单元` : '整本书', vocabPlanStatusLabel: (status, progress) => status === 'Active' ? (progress >= 1 ? '新词已学完 · 复习中' : '进行中') : ({ Completed: '已完成', Ended: '已结束' })[status] ?? '', dayLabel: value => value, percent: value => `${value * 100}%`, InfoIcon: { render: () => null }, catalogError: '', catalogLoading: false, refreshCatalog() {}, localDate: value => new Date(`${value}T00:00:00`).toLocaleDateString(), localTime: value => new Date(value).toLocaleString(), stats: null, error: '', loading: false, refresh: () => {}, ...extra }), render: module.render }))
}
test('real template shows scope, active parameters and true snapshot counts without progress placeholders', async () => {
  const h = harness(basic); await flush()
  const html = await render(h.state)
  for (const text of ['Alice', '系统内词汇量', '全部到期复习', '当前计划', '进行中', 'book-1', 'unit', '20', '10', '教师', '其他阶段来自全部学习历史', '四阶段相加不代表计划总词数', '不是真实词汇量估算']) assert.ok(html.includes(text), text)
  assert.doesNotMatch(html, /打卡率|学习进度|0%/)
  assert.equal(h.requests.length, 2)
  assert.ok(h.requests.every(r => r.options.signal instanceof AbortSignal))
  assert.ok(h.requests.find(r => r.url.includes('/overview?')).url.includes('tzOffsetMinutes='))
  h.dispose()
})
for (const status of ['Completed', 'Ended', 'None']) test(`no active plan displays ${status} without inventing a plan`, async () => {
  const h = harness(url => response(url.includes('/overview?') ? overview('student-a', false) : { active: null, latestFinished: status === 'None' ? null : plan('student-a', status) }))
  await flush(); const html = await render(h.state)
  assert.match(html, /没有进行中的计划/)
  assert.match(html, status === 'Completed' ? /已完成/ : status === 'Ended' ? /已结束/ : /没有历史计划/)
  assert.equal(h.state.overview.value.plan, null); h.dispose()
})
test('zero historical cards remains true empty state and never hides current new-word scope', async () => {
  const value = overview(); value.stages = { new: 7, learning: 0, familiar: 0, mastered: 0 }; value.vocabularySize = 0
  const h = harness(url => url.includes('/overview?') ? response(value) : basic(url)); await flush()
  const html = await render(h.state); assert.match(html, /暂无历史记忆卡/); assert.match(html, /7/); h.dispose()
})
for (const kind of ['overview', 'plan']) test(`${kind} initial failure and same-student stale refresh preserve independent snapshots`, async () => {
  let failed = true
  const h = harness(url => failed && url.includes('/' + kind) ? response(null, 503) : basic(url)); await flush()
  assert.ok(h.state[kind === 'overview' ? 'overviewError' : 'planError'].value)
  assert.equal(h.state[kind === 'overview' ? 'overview' : 'plans'].value, null)
  assert.ok(h.state[kind === 'overview' ? 'plans' : 'overview'].value)
  failed = false; await h.state.refresh(); assert.ok(h.state.overview.value); assert.ok(h.state.plans.value)
  failed = true; await h.state.refresh(); assert.ok(h.state.overview.value); assert.ok(h.state.plans.value)
  assert.match(await render(h.state), /未刷新/)
  failed = false; await h.state[kind === 'overview' ? 'loadOverview' : 'loadPlan'](); assert.equal(h.state[kind === 'overview' ? 'overviewError' : 'planError'].value, '')
  h.dispose()
})
for (const action of ['switch', 'logout', 'close', 'unmount', 'permission']) for (const kind of ['overview', 'plan']) test(`${action} cancels ${kind}, clears snapshot immediately and rejects late result`, async () => {
  let delayed = false, resolve
  const h = harness((url, init) => delayed && url.includes('/' + kind) ? new Promise(r => { resolve = r }) : basic(url)); await flush()
  delayed = true; const pending = h.state[kind === 'overview' ? 'loadOverview' : 'loadPlan'](); await flush()
  const request = h.requests.at(-1)
  delayed = false
  if (action === 'switch') h.auth.selectedStudent.value = { id: 'student-b', name: 'Bob' }
  else if (action === 'logout') h.auth.isLoggedIn.value = false
  else if (action === 'permission') h.auth.teacherSubjects.value = [1]
  else h.dispose()
  assert.equal(h.state.overview.value, null); assert.equal(h.state.plans.value, null)
  assert.equal(request.options.signal.aborted, true)
  delayed = false
  resolve(response(kind === 'overview' ? { ...overview(), vocabularySize: 999 } : { active: plan(), latestFinished: plan() }))
  await pending; await flush()
  assert.notEqual(h.state.overview.value?.vocabularySize, 999)
  assert.notEqual(h.state.plans.value?.active?.studentId, 'student-a')
  if (!['close', 'unmount'].includes(action)) h.dispose()
})
test('newer same-student retry wins over late older response', async () => {
  let resolve, delayed = false
  const h = harness(url => delayed && url.includes('/overview?') ? new Promise(r => resolve = r) : basic(url)); await flush()
  delayed = true; const old = h.state.loadOverview(); await flush(); delayed = false; await h.state.loadOverview()
  resolve(response({ ...overview(), vocabularySize: 999 })); await old
  assert.equal(h.state.overview.value.vocabularySize, 3); h.dispose()
})
for (const options of [{ english: false }, { selected: false }]) test(`missing selection/English authorization makes no requests: ${JSON.stringify(options)}`, async () => {
  const h = harness(basic, options); await flush(); assert.equal(h.requests.length, 0)
  const html = await render(h.state); assert.match(html, options.english === false ? /需英语学科授权/ : /请选择学生/); h.dispose()
})
for (const status of [403, 404]) test(`HTTP ${status} uses explicit fixed display and no invented zero`, async () => {
  const h = harness(() => response(null, status)); await flush(); const html = await render(h.state)
  assert.match(html, status === 403 ? /无权查看/ : /学生不存在/); assert.equal(h.state.overview.value, null); h.dispose()
})

test('two-column layout: plan card with progress and one adjust action, recent plan and tip aside, no snapshot timestamps', async () => {
  const h = harness(url => response(url.includes('/overview?') ? overview('student-a') : { active: plan(), latestFinished: plan('student-a', 'Completed') })); await flush()
  const stats = { planId: 'plan', missing: false, studentId: 'student-a', status: 'Active', totalWords: 10, learnedWords: 4, learningProgress: 0.4, checkInDays: 3, elapsedDays: 5, checkInRate: 0.6, previouslyLearnedWords: 2 }
  const html = await render(h.state, { stats })
  const main = html.slice(html.indexOf('class="overview-main"'), html.indexOf('class="overview-aside"'))
  const aside = html.slice(html.indexOf('class="overview-aside"'))
  assert.match(main, /学习进度/); assert.match(main, /4 \/ 10 词 · 40%/); assert.match(main, /打卡 3 \/ 5 天 · 打卡率 60%/)
  assert.equal((main.match(/查看 \/ 调整计划/g) || []).length, 1)
  assert.match(aside, /最近结束的计划 · 已完成/); assert.match(aside, /教学提示/)
  assert.doesNotMatch(html, /概览日期|更新于|刷新概览/)
  h.dispose()
})
test('continuous plan: a learned multi-book scope stays in progress and lists every book', async () => {
  const h = harness(url => {
    const value = overview()
    value.plan.segments = [{ bookId: 'book-1', unitIds: ['unit'] }, { bookId: 'book-2', unitIds: null }]
    return response(url.includes('/overview?') ? value : { active: value.plan, latestFinished: null })
  })
  await flush()
  const html = await render(h.state, { stats: { planId: 'plan', missing: false, studentId: 'student-a', status: 'Active', totalWords: 10, learnedWords: 10, learningProgress: 1, checkInDays: 1, elapsedDays: 1, checkInRate: 1, previouslyLearnedWords: 0 } })
  for (const text of ['新词已学完 · 复习中', '2 本书', 'book-2 · 整本书', '计划不会因新词学完而结束']) assert.ok(html.includes(text), text)
  assert.doesNotMatch(html, /已完成/)
  h.dispose()
})
