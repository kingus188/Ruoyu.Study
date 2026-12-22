const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const requirePortal = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const ts = requirePortal('typescript')
const vue = requirePortal('vue')
const { parse, compileScript, compileTemplate } = requirePortal('@vue/compiler-sfc')
const { renderToString } = requirePortal('@vue/server-renderer')
const deferred = () => { let resolve; const promise = new Promise(done => { resolve = done }); return { promise, resolve } }
const reply = (data, status = 200) => new Response(JSON.stringify({ success: status === 200, data }), { status })
const studentA = { id: 'student-a' }, studentB = { id: 'student-b' }
const plan = overrides => ({ id: 'plan-a', studentId: 'student-a', bookId: 'book-a', unitIds: ['unit-b', 'unit-a'], dailyNewWords: 20, controller: 'Student', version: 1, status: 'Active', ...overrides })
const books = [{ id: 'book-a', bookName: 'Fixture A', category: 'Original Category', educationLevel: '小学', grade: 'Grade IV' }, { id: 'book-b', bookName: 'Fixture B', category: 'another', educationLevel: 'unknown', grade: '4' }]
const units = [{ id: 'unit-a', number: 1, title: 'First', wordCount: 20 }, { id: 'unit-b', number: 2, title: 'Second', wordCount: 30 }]
const flush = async () => { for (let i = 0; i < 15; i++) { await new Promise(resolve => setImmediate(resolve)); await vue.nextTick() } }

function harness(fetchImpl) {
  const lifecycle = [], requests = []
  const auth = { isLoggedIn: vue.ref(true), selectedStudent: vue.ref(studentA), apiFetch: async (url, options) => { requests.push({ url, options }); return fetchImpl(url, options) }, showLogin() {}, openStudentSelector() {} }
  const context = vm.createContext({ exports: {}, console, AbortController, Response })
  const cache = new Map()
  function load(filename, source = fs.readFileSync(filename, 'utf8')) {
    if (cache.has(filename)) return cache.get(filename)
    const exports = {}; cache.set(filename, exports)
    const compiled = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    vm.runInContext(`(function(require,exports){${compiled}\n})`, context)(name => {
      if (name === 'vue') return { ...vue, onUnmounted: fn => lifecycle.push(fn) }
      if (name.endsWith('useAuth')) return { useAuth: () => auth }
      if (name.endsWith('useVocabularyPlans')) return load(path.join(root, 'src/user_portal/frontend/src/composables/useVocabularyPlans.ts'))
      if (name.endsWith('/types/vocabulary')) return load(path.join(root, 'src/user_portal/frontend/src/types/vocabulary.ts'))
      if (['@shared/components/data/VocabularyPlanCount.vue', '@shared/components/data/VocabularyScopeBooks.vue', '@shared/components/data/VocabularyPlanScope.vue'].includes(name)) {
        const file = path.join(root, 'src/ruoyu.common/frontend/shared', name.slice('@shared/'.length))
        const { descriptor } = parse(fs.readFileSync(file, 'utf8'), { filename: file })
        return { __esModule: true, default: load(file, compileScript(descriptor, { id: 'scope-books', inlineTemplate: true }).content).default }
      }
      if (name.endsWith('.vue')) return { __esModule: true, default: { render: () => null } }
      throw Error(`Unexpected import ${name}`)
    }, exports)
    return exports
  }
  const scope = vue.effectScope()
  const state = scope.run(() => load(path.join(root, 'src/user_portal/frontend/src/composables/useVocabularyPlans.ts')).useVocabularyPlans())
  return { state, auth, requests, lifecycle, load, dispose() { lifecycle.forEach(fn => fn()); scope.stop() } }
}
function backend(state = { active: null, latestFinished: null }, failure) {
  return (url, options) => failure?.(url, options) ?? reply(url.endsWith('/plan') ? state : url.includes('/units?') ? { units } : { books })
}

test('create uses only selected parameters and double click sends once', async () => {
  const pending = deferred()
  let active = null
  const h = harness((url, options) => options.method === 'POST' ? pending.promise : backend({ active, latestFinished: null })(url, options))
  await flush()
  assert.equal(h.state.ready.value, true)
  assert.equal(h.state.values, undefined, 'catalog filters live in the shared book list')
  await h.state.selectBook('book-a')
  h.state.unitIds.value = ['unit-b', 'unit-a']; h.state.dailyNewWords.value = 30
  const first = h.state.save(); const second = h.state.save()
  const posts = h.requests.filter(r => r.options.method === 'POST')
  assert.equal(posts.length, 1)
  assert.deepEqual(JSON.parse(posts[0].options.body), { bookId: 'book-a', unitIds: ['unit-b', 'unit-a'], dailyNewWords: 30 })
  active = plan({ dailyNewWords: 30 })
  pending.resolve(reply(active)); await Promise.all([first, second]); await flush()
  assert.equal(h.state.plans.value.active.dailyNewWords, 30)
  assert.match(h.state.notice.value, /已创建/)
  h.dispose()
})

test('active settings ignore retired response data and update scope without an end action', async () => {
  let state = { active: plan(), latestFinished: plan({ id: 'old', status: 'Completed' }) }
  const h = harness((url, options) => {
    if (options.method === 'PUT') { state.active = plan({ unitIds: [], version: 2 }); return reply(state.active) }
    if (url.includes('/end?')) { state = { active: null, latestFinished: plan({ status: 'Ended' }) }; return reply(state.latestFinished) }
    return backend(state)(url, options)
  })
  await flush()
  assert.equal(h.state.plans.value.latestFinished, undefined)
  assert.deepEqual([...h.state.unitIds.value], ['unit-b', 'unit-a'])
  h.state.unitIds.value = []; await h.state.save()
  const put = h.requests.find(r => r.options.method === 'PUT')
  assert.deepEqual(JSON.parse(put.options.body), { version: 1, bookId: 'book-a', unitIds: [], dailyNewWords: 20 })
  assert.equal(h.state.end, undefined)
  assert.equal(h.requests.some(r => r.url.includes('/end?')), false)
  h.dispose()
})

test('teacher plans only increase daily quantity, fields and end are read-only', async () => {
  const h = harness(backend({ active: plan({ controller: 'Teacher' }), latestFinished: null }))
  await flush()
  await h.state.selectBook('book-b')
  assert.equal(h.state.bookId.value, 'book-a')
  for (const count of [10, 20]) { h.state.dailyNewWords.value = count; await h.state.save() }
  assert.equal(h.state.end, undefined)
  assert.equal(h.requests.filter(r => r.options.method !== 'GET').length, 0)
  h.state.dailyNewWords.value = 30; await h.state.save()
  assert.deepEqual(JSON.parse(h.requests.find(r => r.options.method === 'PUT').options.body), { version: 1, dailyNewWords: 30 })
  h.dispose()
})

test('conflict rereads plan and changes permissions/version before another operation', async () => {
  let state = { active: plan(), latestFinished: null }, first = true
  const h = harness((url, options) => {
    if (options.method === 'PUT') {
      if (first) { first = false; state.active = plan({ controller: 'Teacher', version: 5 }); return reply(null, 409) }
      return reply(plan({ version: 6 }))
    }
    return backend(state)(url, options)
  })
  await flush(); h.state.dailyNewWords.value = 30; await h.state.save()
  assert.equal(h.state.plans.value.active.version, 5)
  assert.equal(h.state.teacherControlled.value, true)
  assert.match(h.state.notice.value, /已重新读取/)
  h.state.dailyNewWords.value = 40; await h.state.save()
  assert.equal(JSON.parse(h.requests.filter(r => r.options.method === 'PUT')[1].options.body).version, 5)
  h.dispose()
})

for (const status of [400, 403, 404, 422, 503]) test(`HTTP ${status}: failure is safe and retry can restore`, async () => {
  let failing = true
  const h = harness((url, options) => failing ? new Response('private raw body', { status }) : backend()(url, options))
  await flush()
  assert.equal(h.state.ready.value, false)
  assert.ok(h.state.error.value); assert.ok(!h.state.error.value.includes('private'))
  failing = false; await h.state.reload()
  assert.equal(h.state.ready.value, true); assert.equal(h.state.error.value, '')
  h.dispose()
})

test('empty catalog/units and failed mutation leave recoverable state', async () => {
  let failure = true
  const h = harness((url, options) => options.method === 'POST' ? reply(null, failure ? 503 : 200) : reply(url.endsWith('/plan') ? { active: null, latestFinished: null } : url.includes('/units?') ? { units: [] } : { books: [] }))
  await flush()
  assert.equal(h.state.books.value.length, 0)
  await h.state.selectBook('book-a')
  assert.equal(h.state.units.value.length, 0)
  await h.state.save(); assert.equal(h.state.saving.value, false); assert.ok(h.state.error.value)
  failure = false; await h.state.save(); assert.match(h.state.notice.value, /已创建/)
  h.dispose()
})

test('switch student cancels old loads, units and mutations and late responses never replace new state', async () => {
  for (const operation of ['load', 'units', 'save']) {
    const late = deferred(); let delay = operation === 'load'
    const h = harness((url, options) => {
      if (delay && (operation === 'load' || operation === 'units' && url.includes('/units?') || operation === 'save' && options.method === 'POST')) return late.promise
      return backend({ active: null, latestFinished: null })(url, options)
    })
    if (operation !== 'load') await flush()
    delay = true
    const inflight = operation === 'units' ? h.state.selectBook('book-a') : operation === 'save' ? (await h.state.selectBook('book-a'), h.state.save()) : Promise.resolve()
    await flush(); delay = false; h.auth.selectedStudent.value = studentB; await flush()
    assert.ok(h.requests.some(r => r.options.signal.aborted))
    late.resolve(reply(operation === 'units' ? { units: [{ id: 'old' }] } : operation === 'save' ? plan() : { books: [{ id: 'old' }], active: plan(), latestFinished: null }))
    await inflight; await flush()
    assert.equal(h.state.studentId.value, 'student-b'); assert.equal(h.state.plans.value.active, null)
    assert.equal(h.state.units.value.length, 0)
    assert.ok(!h.state.books.value.some(b => b.id === 'old'))
    h.dispose()
  }
})

test('unmount/logout aborts and late responses cannot resurrect data', async () => {
  for (const action of ['logout', 'dispose']) {
    const late = deferred(); const h = harness(() => late.promise)
    if (action === 'logout') h.auth.isLoggedIn.value = false; else h.dispose()
    late.resolve(reply({ books, active: plan(), latestFinished: null })); await flush()
    assert.equal(h.state.books.value.length, 0); assert.equal(h.state.plans.value.active, null)
    assert.equal(h.state.loading.value, false); assert.ok(h.requests.every(r => r.options.signal.aborted))
    h.dispose()
  }
})

// Teacher adjustment line (IKLY0V): render the real VocabularyPlans script and template with the actual composable.
function page(fetchImpl) {
  const h = harness(fetchImpl)
  const filename = path.join(root, 'src/user_portal/frontend/src/components/VocabularyPlans.vue')
  const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
  const script = compileScript(descriptor, { id: 'plans' })
  const template = compileTemplate({ source: descriptor.template.content, filename, id: 'plans', compilerOptions: { bindingMetadata: script.bindings } })
  assert.deepEqual(template.errors, [])
  const scope = vue.effectScope()
  const ui = scope.run(() => h.load(filename, script.content).default.setup({}, { expose() {}, emit() {} }))
  const render = h.load(filename + '.render', template.code).render
  return { ...h, ui, html: () => renderToString(vue.createSSRApp({ setup: () => ui, render })), dispose() { scope.stop(); h.dispose() } }
}
const localDay = value => { const d = new Date(value); return `${d.getMonth() + 1} 月 ${d.getDate()} 日` }
for (const [label, value, shown] of [['missing', undefined, false], ['null', null, false], ['UTC instant', '2026-10-15T06:00:00Z', true], ['.NET offset', '2026-09-01T23:30:00.1234567+00:00', true], ['old adjustment', '2025-01-02T03:04:05Z', true], ['invalid text', 'yesterday', false], ['impossible month', '2026-13-01T00:00:00Z', false], ['impossible day', '2026-02-30T08:00:00Z', false], ['date only', '2026-10-15', false]]) test(`active plan teacher line with ${label} teacherAdjustedAt`, async () => {
  const active = plan({ controller: 'Teacher', totalWords: 50, startDate: '2026-10-01', ...(value === undefined ? {} : { teacherAdjustedAt: value }) })
  const p = page(backend({ active, latestFinished: plan({ id: 'old', status: 'Ended', teacherAdjustedAt: '2026-10-15T06:00:00Z' }) }))
  await flush()
  const html = await p.html()
  assert.match(html, /进行中/); assert.match(html, /老师管理计划/); assert.match(html, /2026-10-01/); assert.doesNotMatch(html, /最近已结束计划/)
  if (shown) assert.ok(html.includes(`老师在 ${localDay(value)}调整了这个计划`))
  else assert.doesNotMatch(html, /老师在|调整了这个计划/)
  assert.equal((html.match(/调整了这个计划/g) ?? []).length, shown ? 1 : 0)
  p.dispose()
})
test('teacher line follows the student local time zone', async () => {
  const original = process.env.TZ
  try {
    const p = page(backend({ active: plan({ teacherAdjustedAt: '2026-10-14T16:30:00Z' }), latestFinished: null }))
    await flush()
    process.env.TZ = 'Asia/Shanghai'; await p.ui.reload(); await flush()
    let html = await p.html(); assert.ok(html.includes('老师在 10 月 15 日调整了这个计划'))
    process.env.TZ = 'UTC'; await p.ui.reload(); await flush()
    html = await p.html(); assert.ok(html.includes('老师在 10 月 14 日调整了这个计划'))
    p.dispose()
  } finally { if (original === undefined) delete process.env.TZ; else process.env.TZ = original }
})
for (const action of ['switch', 'logout', 'dispose']) test(`teacher line clears on ${action} and a late old-student plan cannot restore it`, async () => {
  let hold = false; const late = deferred()
  const p = page((url, options) => hold && url.endsWith('/plan') ? late.promise : backend({ active: url.includes('student-a') ? plan({ teacherAdjustedAt: '2026-10-15T06:00:00Z' }) : null, latestFinished: null })(url, options))
  await flush()
  assert.match(await p.html(), /调整了这个计划/)
  hold = true; const op = p.ui.reload(); await flush(); hold = false
  if (action === 'switch') p.auth.selectedStudent.value = studentB; else if (action === 'logout') p.auth.isLoggedIn.value = false; else { p.lifecycle.forEach(fn => fn()) }
  await flush()
  late.resolve(reply({ active: plan({ teacherAdjustedAt: '2026-10-15T06:00:00Z' }), latestFinished: null })); await op; await flush()
  assert.equal(p.ui.plans.value.active, null)
  assert.doesNotMatch(await p.html(), /调整了这个计划/)
  p.dispose()
})

// ===== ADR-0019 continuous plans: ordered books, student expansion on teacher-controlled plans =====

const putBodies = h => h.requests.filter(r => r.options.method === 'PUT').map(r => JSON.parse(r.options.body))

test('teacher plan: appending units and a book sends the full book list and keeps the daily count', async () => {
  const h = harness(backend({ active: plan({ controller: 'Teacher', unitIds: ['unit-b'] }), latestFinished: null }))
  await flush()
  assert.equal(h.state.currentLocked.value, true)
  assert.equal(h.state.lockedUnit('unit-b'), true)
  assert.equal(h.state.lockedUnit('unit-a'), false)
  // The teacher's book stays and cannot be removed or replaced.
  await h.state.selectBook('book-b'); await h.state.removeSegment(0)
  assert.equal(h.state.bookId.value, 'book-a'); assert.equal(h.state.segments.value.length, 1)
  h.state.unitIds.value = ['unit-b', 'unit-a']
  await h.state.addSegment(); await h.state.selectBook('book-b')
  assert.equal(h.state.segmentIndex.value, 1)
  assert.equal(h.state.canSave.value, true)
  await h.state.save()
  assert.deepEqual(putBodies(h), [{ version: 1, segments: [{ bookId: 'book-a', unitIds: ['unit-b', 'unit-a'] }, { bookId: 'book-b', unitIds: null }], dailyNewWords: 20 }])
  h.dispose()
})

test('teacher plan: turning partial units into the whole book is an expansion; narrowing is blocked before any write', async () => {
  const h = harness(backend({ active: plan({ controller: 'Teacher' }), latestFinished: null }))
  await flush()
  h.state.unitIds.value = ['unit-a']
  assert.equal(h.state.expansionValid.value, false)
  assert.equal(h.state.canSave.value, false)
  await h.state.save()
  assert.equal(putBodies(h).length, 0)
  assert.match(h.state.error.value, /只能追加词书或单元/)
  h.state.unitIds.value = []
  assert.equal(h.state.expansionValid.value, true)
  await h.state.save()
  assert.deepEqual(putBodies(h), [{ version: 1, segments: [{ bookId: 'book-a', unitIds: null }], dailyNewWords: 20 }])
  h.dispose()
})

test('own plan: a second book switches to the book list contract and books cannot repeat', async () => {
  const h = harness(backend({ active: plan(), latestFinished: null }))
  await flush()
  await h.state.addSegment()
  await h.state.selectBook('book-a')
  assert.equal(h.state.bookId.value, '', 'a book already in the plan cannot be chosen again')
  assert.equal(h.state.usedElsewhere('book-a'), true)
  await h.state.selectBook('book-b'); h.state.unitIds.value = ['unit-a']
  await h.state.selectSegment(0)
  assert.deepEqual([...h.state.unitIds.value], ['unit-b', 'unit-a'])
  await h.state.save()
  assert.deepEqual(putBodies(h), [{ version: 1, segments: [{ bookId: 'book-a', unitIds: ['unit-b', 'unit-a'] }, { bookId: 'book-b', unitIds: ['unit-a'] }], dailyNewWords: 20 }])
  h.dispose()
})

test('the page lists teacher books in order, explains expansion and never says a plan completed by itself', async () => {
  const active = plan({ controller: 'Teacher', totalWords: 80, startDate: '2026-10-01', segments: [{ bookId: 'book-a', unitIds: ['unit-b', 'unit-a'] }, { bookId: 'book-b', unitIds: null }] })
  const p = page(backend({ active, latestFinished: null }))
  await flush()
  const summary = await p.html()
  assert.ok(summary.indexOf('Fixture A') < summary.indexOf('Fixture B'))
  for (const text of ['追加范围', '提高词数', '老师管理计划', '整本书', '词书学完后会继续复习']) assert.ok(summary.includes(text), text)
  assert.doesNotMatch(summary, /搜索词书名称|＋ 添加词书/)
  await p.ui.toggleEditor()
  const html = await p.html()
  for (const text of ['学习的词书', '按顺序学完一本再学下一本', '老师安排', '可以追加', '＋ 添加词书'])
    assert.ok(html.includes(text), text)
  assert.doesNotMatch(html, />换书<|>移除</, 'teacher books cannot be replaced or removed')
  assert.doesNotMatch(html, /搜索词书名称|class="units"/, 'the catalog and units stay closed until asked for')
  assert.doesNotMatch(html, /只能提高每日数量/)
  p.dispose()
})

test('settings always need a book and never send an empty scope', async () => {
  // A scope-less row can only come from data written before ADR-0026; it is edited like a new plan.
  const active = plan({ bookId: '', unitIds: null, segments: [], totalWords: 0 })
  const h = harness(backend({ active, latestFinished: null }))
  await flush()
  assert.equal(h.state.reviewOnly, undefined)
  assert.deepEqual([...h.state.segments.value.map(row => row.bookId)], [''])
  assert.equal(h.state.canSave.value, false)
  h.state.dailyNewWords.value = 12
  await h.state.save()
  assert.equal(h.requests.some(r => r.options.method !== 'GET'), false)
  await h.state.selectBook('book-b')
  await flush()
  assert.equal(h.state.canSave.value, true)
  h.dispose()
})

test('an empty catalog explains that no plan can be set yet', async () => {
  const emptyCatalog = () => reply({ books: [] })
  const fetchImpl = (url, options) => url.endsWith('/plan') ? reply({ active: null, latestFinished: null }) : emptyCatalog(url, options)
  const h = harness(fetchImpl)
  await flush()
  assert.equal(h.state.ready.value, true)
  assert.equal(h.state.books.value.length, 0)
  assert.equal(h.state.canSave.value, false)
  h.dispose()
  const p = page(fetchImpl)
  await flush()
  const html = await p.html()
  assert.match(html, /词库暂时没有可用的词书，暂时无法设置背单词计划/)
  assert.doesNotMatch(html, /暂不学习新词|只复习已学词/)
  p.dispose()
})

test('current settings load without a retired-plan response field',async()=>{
 const h=harness(backend({active:plan()}));await flush();assert.equal(h.state.error.value,'');assert.equal(h.state.plans.value.active.id,plan().id);assert.equal(h.state.plans.value.latestFinished,undefined);h.dispose()
})

test('units toggle in click order, a teacher unit stays, whole book resets an own book only', async () => {
  const h = harness(backend({ active: plan({ controller: 'Teacher', unitIds: ['unit-b'] }), latestFinished: null }))
  await flush()
  h.state.toggleUnit('unit-b')
  assert.deepEqual([...h.state.unitIds.value], ['unit-b'], 'the teacher unit cannot be unticked')
  h.state.toggleUnit('unit-a')
  assert.deepEqual([...h.state.unitIds.value], ['unit-b', 'unit-a'])
  h.state.toggleUnit('unit-a')
  assert.deepEqual([...h.state.unitIds.value], ['unit-b'])
  h.state.wholeBook()
  assert.deepEqual([...h.state.unitIds.value], [], 'a teacher unit list can still become the whole book')
  h.dispose()
  const whole = harness(backend({ active: plan({ controller: 'Teacher', unitIds: null }), latestFinished: null }))
  await flush()
  whole.state.toggleUnit('unit-a')
  assert.deepEqual([...whole.state.unitIds.value], [], 'a teacher whole book cannot be narrowed')
  whole.dispose()
})

test('a unit failure stays on the book list, not the page error, and a retry reloads the units', async () => {
  let failing = false
  const h = harness((url, options) => failing && url.includes('/units?') ? new Response('private raw body', { status: 503 }) : backend({ active: plan(), latestFinished: null })(url, options))
  await flush()
  failing = true
  await h.state.addSegment(); await h.state.selectBook('book-b')
  assert.equal(h.state.error.value, '')
  assert.match(h.state.unitsError.value, /暂时不可用/)
  assert.ok(!h.state.unitsError.value.includes('private'))
  assert.equal(h.state.canSave.value, false)
  failing = false
  await h.state.retryUnits()
  assert.equal(h.state.unitsError.value, '')
  assert.equal(h.state.canSave.value, true)
  h.dispose()
})

test('count and scope are independent versioned updates, including when units cannot load', async () => {
  const active = plan({ controller: 'Teacher' })
  const h = harness(backend({ active }, (url, options) =>
    options.method === 'PUT' ? reply(active) : url.includes('/units?') ? reply(null, 503) : undefined))
  await flush()
  assert.equal(h.state.unitsReady.value, false)
  await h.state.save('count', 19)
  assert.equal(putBodies(h).length, 0)
  await h.state.save('count', 25)
  assert.deepEqual(putBodies(h), [{ version: 1, dailyNewWords: 25 }])
  h.dispose()

  const own = harness(backend({ active: plan() }))
  await flush()
  await own.state.selectBook('book-b')
  await own.state.save('scope')
  assert.deepEqual(putBodies(own), [{ version: 1, bookId: 'book-b', unitIds: [] }])
  own.dispose()
})

test('creating a plan offers the first session; later saves and version conflicts do not', async () => {
  let active = null, conflict = false
  const p = page((url, options) => {
    if (options.method === 'POST') { active = plan({ totalWords: 50, startDate: '2026-10-01' }); return reply(active) }
    if (options.method === 'PUT') return conflict ? reply(null, 409) : reply(active)
    return backend({ active, latestFinished: null })(url, options)
  })
  await flush()
  let html = await p.html()
  assert.match(html, /先选一本词书/); assert.match(html, /选择词书和单元，开始日常背单词。/)
  await p.ui.toggleEditor()
  assert.match(await p.html(), /先选一本词书。/, 'the save bar says what is missing')
  await p.ui.selectBook('book-a'); await p.ui.saveScope(); await flush()
  html = await p.html()
  assert.match(html, /计划已创建/); assert.match(html, /开始今日学习/); assert.match(html, /调整范围/)
  await p.ui.saveCount(30); await flush()
  html = await p.html()
  assert.match(html, /计划已更新/); assert.doesNotMatch(html, /开始今日学习/)
  conflict = true
  const shown = []
  p.ui.board.value = { querySelector: selector => ({ scrollIntoView: () => shown.push(selector) }) }
  await p.ui.saveCount(40); await flush()
  assert.deepEqual(shown, ['.message, .ip-alert'], 'a failed save brings its reason into view')
  html = await p.html()
  assert.match(html, /已重新读取/); assert.doesNotMatch(html, /开始今日学习|class="message done"/)
  p.dispose()
})

test('a saved plan stays on screen while it is read again; a failed read shows only the retry', async () => {
  const late = deferred(); let mode = 'ok'
  const p = page((url, options) => url.endsWith('/plan') && mode !== 'ok' ? late.promise : backend({ active: plan({ totalWords: 50, startDate: '2026-10-01' }), latestFinished: null })(url, options))
  await flush(); mode = 'held'
  const pending = p.ui.reload(); await flush()
  assert.match(await p.html(), /Fixture A/)
  late.resolve(reply(null, 503)); await pending; await flush()
  const html = await p.html()
  assert.match(html, /暂时不可用/); assert.match(html, /重试/); assert.doesNotMatch(html, /Fixture A|每日学习量/)
  p.dispose()
})
