// Vocabulary check-in strip and month calendar: runs the actual useVocabularyCheckIns composable and the
// actual VocabularyCheckIns.vue script and template with a controlled BFF. Streak and day-state rules are
// computed by Student (VocabularyCheckInServiceTests); the page shows them as returned.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/user_portal/frontend')
const requirePortal = createRequire(path.join(frontend, 'package.json'))
const ts = requirePortal('typescript'), vue = requirePortal('vue')
const { parse, compileScript, compileTemplate } = requirePortal('@vue/compiler-sfc')
const { renderToString } = requirePortal('@vue/server-renderer')
const flush = async () => { for (let i = 0; i < 12; i++) { await new Promise(r => setImmediate(r)); await vue.nextTick() } }
const deferred = () => { let resolve; const promise = new Promise(done => { resolve = done }); return { promise, resolve } }
const reply = (data, status = 200) => new Response(JSON.stringify({ success: status === 200, data }), { status })
const pad = n => String(n).padStart(2, '0')
const iso = d => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`
const shift = (value, days) => { const [y, m, d] = value.split('-').map(Number); return iso(new Date(y, m - 1, d + days)) }
const today = iso(new Date())
const monday = shift(today, -((new Date().getDay() + 6) % 7))
const week = Array.from({ length: 7 }, (_, i) => shift(monday, i))
const thisMonth = today.slice(0, 7)
const shiftMonth = (key, delta) => iso(new Date(Number(key.slice(0, 4)), Number(key.slice(5)) - 1 + delta, 1)).slice(0, 7)

// Server answer for any requested range: before the first plan no plan, a 无计划 gap three days ago,
// check-ins otherwise, today pending and future after it.
function calendar(url, { firstPlanDate = shift(today, -40), total = 12, streak = 4, student = 'student-a' } = {}) {
  const query = new URL('http://fixture' + url).searchParams
  const days = []
  for (let date = query.get('from'); date <= query.get('to'); date = shift(date, 1))
    days.push({ date, state: date > today ? 'future' : date === today ? 'pending' : date < firstPlanDate ? 'noPlan' : date === shift(today, -3) ? 'noPlan' : 'checkedIn' })
  return { studentId: student, today, firstPlanDate, totalCheckInDays: total, currentStreak: streak, days }
}

let online = true
function harness(fetchImpl) {
  const lifecycle = [], requests = []
  const auth = { isLoggedIn: vue.ref(true), selectedStudent: vue.ref({ id: 'student-a' }), apiFetch: async (url, options) => { requests.push({ url, options }); return url === '/api/learning/clock' ? reply({today, now:today+'T04:00:00Z',offsetMinutes:480}) : fetchImpl(url, options) } }
  const context = vm.createContext({ console, AbortController, Response, URL, Date, setInterval:()=>0, clearInterval:()=>{}, setTimeout, clearTimeout, navigator: { get onLine() { return online } } })
  const cache = new Map()
  function load(filename, source = fs.readFileSync(filename, 'utf8')) {
    if (cache.has(filename)) return cache.get(filename)
    const exports = {}; cache.set(filename, exports)
    const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(name => {
      if (name === 'vue') return { ...vue, onUnmounted: fn => lifecycle.push(fn) }
      if (name.endsWith('useAuth')) return { useAuth: () => auth }
      if (name.endsWith('useVocabularyCheckIns')) return load(path.join(frontend, 'src/composables/useVocabularyCheckIns.ts'))
      if (name.endsWith('/types/vocabularyCheckIns')) return load(path.join(frontend, 'src/types/vocabularyCheckIns.ts'))
      if (name.endsWith('/utils/requestDeadline')) return load(path.join(frontend, 'src/utils/requestDeadline.ts'))
      throw Error(`Unexpected import ${name}`)
    }, exports)
    return exports
  }
  return { auth, requests, lifecycle, load, dispose() { lifecycle.forEach(fn => fn()) } }
}
function composable(fetchImpl) {
  const h = harness(fetchImpl), scope = vue.effectScope()
  const state = scope.run(() => h.load(path.join(frontend, 'src/composables/useVocabularyCheckIns.ts')).useVocabularyCheckIns())
  return { ...h, state, dispose() { h.dispose(); scope.stop() } }
}
// Runs the real component script once and renders its real template against that state.
function page(fetchImpl) {
  const h = harness(fetchImpl)
  const filename = path.join(frontend, 'src/components/VocabularyCheckIns.vue')
  const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
  const script = compileScript(descriptor, { id: 'checkins' })
  const template = compileTemplate({ source: descriptor.template.content, filename, id: 'checkins', compilerOptions: { bindingMetadata: script.bindings } })
  assert.deepEqual(template.errors, [])
  const props = vue.reactive({ refreshKey: 0 })
  const scope = vue.effectScope()
  const ui = scope.run(() => h.load(filename, script.content).default.setup(props, { expose() {}, emit() {} }))
  const render = h.load(filename + '.render', template.code).render
  return { ...h, ui, props, html: () => renderToString(vue.createSSRApp({ setup: () => ui, render })), dispose() { scope.stop(); h.dispose() } }
}
const text = html => html.replace(/<!--.*?-->/g, '').replace(/<[^>]+>/g, ' ').replace(/\s+/g, ' ')

test('the strip reads this Monday-to-Sunday week with the local offset and shows totals and seven dots', async () => {
  const h = composable(url => reply(calendar(url)))
  await flush()
  const request = new URL('http://fixture' + h.requests.filter(r=>r.url!=='/api/learning/clock')[0].url)
  assert.equal(request.pathname, '/api/vocabulary/students/student-a/check-ins')
  assert.equal(request.searchParams.get('from'), week[0]); assert.equal(request.searchParams.get('to'), week[6])
  assert.equal(request.searchParams.get('tzOffsetMinutes'), String(480))
  assert.equal(h.state.week.value.totalCheckInDays, 12)
  assert.equal(h.state.week.value.days.length, 7)
  assert.equal(h.state.week.value.days.find(d => d.date === today).state, 'pending')
  h.dispose()
})

test('the rendered strip shows 已打卡 N 天, 连续 M 天, pending today and no-plan days without counting them as misses', async () => {
  const p = page(url => reply(calendar(url, { total: 30, streak: 7 })))
  await flush()
  const html = await p.html(), view = text(html)
  assert.match(view, /累计已打卡 30 天/); assert.match(view, /已连续打卡 7 天/)
  assert.ok(view.indexOf('已连续打卡 7 天') < view.indexOf('累计已打卡 30 天'), 'streak is the primary feedback')
  const dots = [...html.matchAll(/data-state="([a-zA-Z]+)"/g)].map(m => m[1])
  assert.equal(dots.length, 7)
  assert.equal(dots[week.indexOf(today)], 'pending')
  if (week.indexOf(shift(today, -3)) >= 0) assert.equal(dots[week.indexOf(shift(today, -3))], 'noPlan')
  assert.ok(html.includes('aria-expanded="false"'))
  assert.doesNotMatch(html, /id="vocabulary-checkin-calendar"/, 'the month calendar stays closed until tapped')
  assert.equal(p.requests.filter(r=>r.url!=='/api/learning/clock').length, 1, 'only the week is read before the calendar opens')
  p.dispose()
})

for (const total of [0,30]) test(`without a streak the strip preserves ${total} accumulated days with encouraging feedback`, async () => {
  const p = page(url => reply(calendar(url, { total, streak: 0 })))
  await flush()
  const view = text(await p.html())
  assert.match(view, new RegExp(`已打卡 ${total} 天`)); assert.doesNotMatch(view, /连续.*0 天/)
  assert.ok(view.includes(total ? '每一天的坚持都算数' : '从今天开始积累'))
  p.dispose()
})

test('the month calendar opens on demand, aligns Monday-first and navigates only between the first plan month and now', async () => {
  const firstPlanDate = shift(thisMonth + '-01', -1) // last day of the previous month
  const p = page(url => reply(calendar(url, { firstPlanDate })))
  await flush()
  assert.equal(p.requests.filter(r=>r.url!=='/api/learning/clock').length, 1)
  p.ui.toggle(); await flush()
  const monthQuery = new URL('http://fixture' + p.requests.filter(r=>r.url!=='/api/learning/clock')[1].url).searchParams
  assert.equal(monthQuery.get('from'), thisMonth + '-01')
  assert.equal(monthQuery.get('to').slice(0, 7), thisMonth)
  let html = await p.html()
  for (const label of ['已打卡', '未打卡', '无计划', '今天未完成']) assert.ok(text(html).includes(label), label)
  const firstWeekday = (new Date(Number(thisMonth.slice(0, 4)), Number(thisMonth.slice(5)) - 1, 1).getDay() + 6) % 7
  assert.equal((html.match(/is-placeholder/g) ?? []).length, firstWeekday)
  assert.equal(p.ui.canGoForward.value, false)
  assert.equal(p.ui.canGoBack.value, true)
  await p.ui.loadMonth(shiftMonth(p.ui.shownMonth.value, -1)); await flush()
  assert.equal(p.ui.shownMonth.value, firstPlanDate.slice(0, 7))
  assert.equal(p.ui.canGoBack.value, false, 'no navigation before the month of the first plan')
  assert.equal(p.ui.canGoForward.value, true)
  html = await p.html()
  assert.ok(html.includes('status-noPlan'))
  p.dispose()
})

test('the month keeps its grid while loading, then shows month totals, joined check-in runs and a way back to this month', async () => {
  // This month: days 1-3 checked in, day 4 missed, the rest as the server computes them.
  const pattern = date => date.slice(0, 7) === thisMonth && Number(date.slice(8)) <= 4 ? (Number(date.slice(8)) === 4 ? 'missed' : 'checkedIn') : null
  let hold = false; const late = deferred()
  const p = page(url => {
    const data = calendar(url, { firstPlanDate: shift(thisMonth + '-01', -1) })
    data.days = data.days.map(day => ({ ...day, state: pattern(day.date) ?? day.state }))
    return hold ? late.promise.then(() => reply(data)) : reply(data)
  })
  await flush()
  hold = true; p.ui.toggle(); await flush()
  let html = await p.html()
  const daysInMonth = new Date(Number(thisMonth.slice(0, 4)), Number(thisMonth.slice(5)), 0).getDate()
  assert.match(html, /calendar-days is-loading/, 'the loading month draws placeholder dates instead of collapsing')
  assert.equal((html.match(/status-loading/g) ?? []).length, daysInMonth)
  assert.match(text(html), /加载日历…/)
  assert.doesNotMatch(html, /aria-label="上个月" disabled/, 'month buttons stay usable while a month loads')
  hold = false; late.resolve(); await flush()
  html = await p.html()
  const checked = [...html.matchAll(/class="day-cell status-checkedIn/g)].length
  const missed = [...html.matchAll(/class="day-cell status-missed/g)].length
  assert.match(text(html), new RegExp(`已打卡 ${checked} 天 · 未打卡 ${missed} 天`))
  assert.ok(missed >= 1)
  // Days 1-3 are one run unless a Sunday ends a row inside it.
  const sundays = [1, 2].filter(day => new Date(Number(thisMonth.slice(0, 4)), Number(thisMonth.slice(5)) - 1, day).getDay() === 0).length
  const firstThree = [1, 2, 3].map(day => html.match(new RegExp(`class="day-cell status-[a-zA-Z]+[^"]*"[^>]*aria-label="${day}日 `))[0])
  assert.equal(firstThree.filter(cell => cell.includes('join-next')).length, 2 - sundays)
  assert.equal(firstThree.filter(cell => cell.includes('join-prev')).length, 2 - sundays)
  assert.match(html, new RegExp(`aria-label="${Number(today.slice(8))}日 [^"]*（今天）"`))
  assert.doesNotMatch(text(html), /回到本月/)
  await p.ui.loadMonth(shiftMonth(thisMonth, -1)); await flush()
  html = await p.html()
  assert.match(text(html), /回到本月/)
  p.ui.goToCurrent(); await flush()
  assert.equal(p.ui.shownMonth.value, thisMonth)
  p.dispose()
})

test('refreshKey changes reload the strip and an opened month', async () => {
  const p = page(url => reply(calendar(url)))
  await flush(); p.ui.toggle(); await flush()
  const before = p.requests.filter(r=>r.url!=='/api/learning/clock').length
  p.props.refreshKey = 1; await flush()
  assert.equal(p.requests.filter(r=>r.url!=='/api/learning/clock').length, before + 2)
  p.dispose()
})

for (const action of ['switch', 'logout', 'dispose', 'reload']) test(`late check-in answers after ${action} never replace current data`, async () => {
  let hold = true; const late = deferred()
  const h = composable((url, options) => hold ? late.promise : reply(calendar(url, { total: 2, student: 'student-b' })))
  await flush()
  const held = h.requests.filter(r=>r.url!=='/api/learning/clock')[0]
  hold = false
  if (action === 'switch') h.auth.selectedStudent.value = { id: 'student-b' }
  else if (action === 'logout') h.auth.isLoggedIn.value = false
  else if (action === 'dispose') h.dispose()
  else await h.state.loadWeek()
  await flush()
  assert.equal(held.options.signal.aborted, true)
  late.resolve(reply(calendar(held.url, { total: 99 }))); await flush()
  assert.notEqual(h.state.week.value?.totalCheckInDays, 99)
  if (action === 'switch' || action === 'reload') assert.equal(h.state.week.value.totalCheckInDays, 2)
  else assert.equal(h.state.week.value, null)
  if (action !== 'dispose') h.dispose()
})

test('without a connection the strip and the calendar say so', async t => {
  online = false; t.after(() => { online = true })
  const h = composable(() => { throw new TypeError('offline') }); await flush()
  assert.equal(h.state.weekError.value, '网络断开了，联网后请重试')
  await h.state.loadMonth('2026-11'); assert.equal(h.state.monthError.value, '网络断开了，联网后请重试')
  h.dispose()
})

test('a failed read shows a retryable message and a retry restores the strip', async () => {
  let failing = true
  const p = page(url => failing ? new Response('private', { status: 503 }) : reply(calendar(url)))
  await flush()
  p.ui.toggle(); await flush()
  assert.doesNotMatch(await p.html(), /class="calendar"/, 'no empty calendar below the message')
  p.ui.toggle()
  assert.match(text(await p.html()), /打卡记录暂时不可用，请重试/)
  assert.doesNotMatch(await p.html(), /private/)
  failing = false; await p.ui.loadWeek(); await flush()
  assert.match(text(await p.html()), /已打卡 12 天/)
  p.dispose()
})

test('a refresh that fails keeps the days already on screen and the strip names each day', async () => {
  let failing = false
  const p = page(url => failing ? new Response('private', { status: 503 }) : reply(calendar(url)))
  await flush(); failing = true; await p.ui.loadWeek(); await flush()
  assert.match(text(await p.html()), /已打卡 12 天/)
  assert.doesNotMatch(await p.html(), /打卡记录暂时不可用/)
  assert.match(await p.html(), /role="img" aria-label="本周打卡：周一[^，]+(，周[二三四五六日][^，]+){6}"/)
  p.dispose()
})

test('a calendar opened before the first read returns names its month and loads it once the read arrives', async () => {
  const first = deferred(); let hold = true
  const p = page(url => hold ? first.promise.then(() => reply(calendar(url))) : reply(calendar(url)))
  await flush(); p.ui.toggle(); await flush()
  let html = await p.html()
  assert.match(text(html), /打卡日历/); assert.match(text(html), /加载日历…/); assert.doesNotMatch(text(html), /0年0月/)
  assert.equal(p.ui.canGoBack.value, false)
  hold = false; first.resolve(); await flush()
  html = await p.html()
  assert.match(text(html), new RegExp(`${Number(thisMonth.slice(0, 4))}年${Number(thisMonth.slice(5))}月`))
  assert.match(html, /aria-label="1日 /)
  p.dispose()
})
