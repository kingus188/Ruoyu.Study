// Check-in task calendar shared by both portals: runs the actual CheckInCalendar.vue script and template
// for the summary, the day states and the clicks, and the student's CalendarGrid.vue against a
// controlled fetchCalendar for loading, failure and stale answers.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/user_portal/frontend')
const sharedCalendar = path.join(root, 'src/ruoyu.common/frontend/shared/components/data/CheckInCalendar.vue')
const requirePortal = createRequire(path.join(frontend, 'package.json'))
const ts = requirePortal('typescript'), vue = requirePortal('vue')
const { parse, compileScript, compileTemplate } = requirePortal('@vue/compiler-sfc')
const { renderToString } = requirePortal('@vue/server-renderer')
const flush = async () => { for (let i = 0; i < 8; i++) { await new Promise(r => setImmediate(r)); await vue.nextTick() } }
const pad = n => String(n).padStart(2, '0')
const iso = d => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`
const shift = days => { const d = new Date(); d.setHours(12, 0, 0, 0); d.setDate(d.getDate() + days); return iso(d) }
const text = html => html.replace(/<!--.*?-->/g, '').replace(/<[^>]+>/g, ' ').replace(/\s+/g, ' ')

/** A window from `from` to `to` days around today; `done` lists the offsets with photos. */
function windowOf(from, to, done) {
  const submissions = []
  for (let n = from; n <= to; n++) {
    const ok = done.includes(n)
    submissions.push({ date: shift(n), status: ok ? 'submitted' : 'absent', imageCount: ok ? 2 : 0, imagePaths: ok ? [`p${n}-a`, `p${n}-b`] : [] })
  }
  return { requiredDays: to - from + 1, windowStart: shift(from), windowEnd: shift(to), submissions }
}

/** Compiles one SFC; `imports` answers its imports. Returns the script module and the render function. */
function compile(filename, imports) {
  const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
  const script = compileScript(descriptor, { id: 'calendar' })
  const template = compileTemplate({ source: descriptor.template.content, filename, id: 'calendar', compilerOptions: { bindingMetadata: script.bindings } })
  assert.deepEqual(template.errors, [])
  const context = vm.createContext({ console, Date, Math })
  const run = source => {
    const exports = {}
    const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(name => {
      if (name in imports) return imports[name]
      throw Error(`Unexpected import ${name}`)
    }, exports)
    return exports
  }
  return { options: run(script.content).default, render: run(template.code).render }
}

const calendarComponent = () => {
  const { options, render } = compile(sharedCalendar, { vue })
  return { ...options, render }
}

/** Runs CheckInCalendar's setup with the given props; html() renders it. */
function draw(props) {
  const component = calendarComponent()
  const emitted = []
  const state = vue.reactive({ loading: false, error: '', viewer: 'student', today: shift(0), ...props })
  const scope = vue.effectScope()
  const ui = scope.run(() => component.setup(state, { expose() {}, emit: (...args) => emitted.push(args) }))
  // The template reads its props, so the page is drawn by mounting the component with the same props.
  return { ui, state, emitted, html: () => renderToString(vue.createSSRApp({ render: () => vue.h(component, state) })), dispose: () => scope.stop() }
}

/** Mounts the student's CalendarGrid, with the real CheckInCalendar inside, against `answer()`. */
function mountStudent(answer) {
  const child = calendarComponent()
  const { options, render } = compile(path.join(frontend, 'src/components/CalendarGrid.vue'), {
    vue: { ...vue, onMounted: fn => mounted.push(fn) },
    '@shared/components/data/CheckInCalendar.vue': { __esModule: true, default: child },
    '@/composables/useHomework': { useHomework: () => ({ fetchCalendar: async () => answer() }) },
  })
  const emitted = [], mounted = []
  const scope = vue.effectScope()
  const props = vue.reactive({ homeworkId: 'hw-1' })
  const ui = scope.run(() => options.setup(props, { expose() {}, emit: (...args) => emitted.push(args) }))
  mounted.forEach(fn => fn())
  return { ui, props, emitted, html: () => renderToString(vue.createSSRApp({ setup: () => ui, render })), dispose: () => scope.stop() }
}

test('an open window tells missed days from days to come and leads with today', async () => {
  // Nine days back to four ahead; today still open, the two days before it done.
  const p = draw({ view: windowOf(-9, 4, [-9, -8, -6, -5, -2, -1]) })
  const html = await p.html(), page = text(html)
  assert.match(page, /今天还没打卡/)
  assert.match(page, /连续 2 天/)
  assert.match(page, /漏打 3 天/)
  assert.match(page, /还剩 4 天/)
  assert.match(html, /aria-label="已打卡 6 天，共 14 天"/)
  assert.equal((html.match(/class="cal-day is-done/g) ?? []).length, 6)
  assert.equal((html.match(/class="cal-day is-missed/g) ?? []).length, 3, 'a past day without photos is a missed day')
  assert.equal((html.match(/class="cal-day is-upcoming/g) ?? []).length, 4, 'days after today are not counted as missed')
  assert.match(html, /class="cal-day is-open is-today"[^>]*aria-label="今天 [^"]*还没打卡，点击签到"/)
  assert.doesNotMatch(html, /is-today[^>]*disabled/, 'today stays clickable to sign in')
  assert.match(html, /class="cal-day is-missed[^"]*" disabled/)
  assert.match(html, /class="cal-day is-upcoming[^"]*" disabled/)
  assert.match(page, /2 张/)
  assert.match(page, /点已打卡的日子查看照片/)
  p.dispose()
})

test('a day with photos opens them and today opens the check-in; other days do nothing', async () => {
  const view = windowOf(-3, 2, [-3, -2])
  view.submissions[1] = { ...view.submissions[1], imageCount: 0, imagePaths: [] }
  const p = draw({ view })
  const cells = p.ui.cells.value
  p.ui.onDayClick(cells[0])
  p.ui.onDayClick(cells[1])
  p.ui.onDayClick(cells.find(c => c.state === 'missed'))
  p.ui.onDayClick(cells.find(c => c.state === 'upcoming'))
  p.ui.onDayClick(cells.find(c => c.isToday))
  const clicks = p.emitted.filter(([name]) => name === 'day-click').map(([, day]) => day)
  assert.equal(clicks.length, 2, 'a check-in without photos has nothing to open')
  assert.deepEqual({ ...clicks[0] }, { date: shift(-3), status: 'submitted', imageCount: 2, imagePaths: ['p-3-a', 'p-3-b'] })
  assert.deepEqual({ ...clicks[1] }, { date: shift(0), status: 'absent', imageCount: 0, imagePaths: [] })
  assert.equal(cells[1].clickable, false)
  assert.match(cells[1].label, /，已打卡$/)
  p.dispose()
})

test('a teacher only looks: today is not a button and its label does not ask to sign in', async () => {
  const p = draw({ view: windowOf(-3, 2, [-3]), viewer: 'teacher' })
  const html = await p.html()
  assert.match(html, /class="cal-day is-open is-today" disabled[^>]*aria-label="今天 [^"]*，还没打卡"/)
  p.ui.onDayClick(p.ui.cells.value.find(c => c.isToday))
  assert.equal(p.emitted.length, 0)
  p.ui.onDayClick(p.ui.cells.value[0])
  assert.equal(p.emitted.length, 1, 'photos still open')
  p.dispose()
})

test('days the read leaves out of the window count as not checked in', async () => {
  const p = draw({ view: { requiredDays: 5, windowStart: '2026-09-28', windowEnd: '2026-10-02', submissions: [
    { date: '2026-09-28', status: 'submitted', imageCount: 2, imagePaths: ['a.jpg', 'b.jpg'] },
    { date: '2026-09-30T00:00:00', status: 'submitted', imageCount: 1, imagePaths: ['c.jpg'] }] }, today: '2026-10-05' })
  assert.deepEqual([...p.ui.days.value.map(day => `${day.date}:${day.status}`)],
    ['2026-09-28:submitted', '2026-09-29:absent', '2026-09-30:submitted', '2026-10-01:absent', '2026-10-02:absent'])
  assert.equal(p.ui.leadingBlanks.value, 0, '28 September 2026 is a Monday')
  assert.equal(p.ui.cells.value[3].month, '10月', 'the 1st of a new month is marked')
  assert.match(text(await p.html()), /打卡已结束 漏打 3 天 完成率 40%/)
  p.dispose()
})

test('consecutive checked days in one week row read as a run', async () => {
  const p = draw({ view: windowOf(-13, 0, [-13, -12, -11, -10, -9, -8, -7, -6, -5, -4, -3, -2, -1, 0]) })
  const cells = p.ui.cells.value
  const blanks = p.ui.leadingBlanks.value
  cells.forEach((cell, i) => {
    const column = (blanks + i) % 7
    assert.equal(cell.joinNext, column < 6 && i < cells.length - 1, `${cell.date} joins the next day unless it ends a row`)
    assert.equal(cell.joinPrev, column > 0 && i > 0, `${cell.date} joins the previous day unless it starts a row`)
  })
  assert.match(text(await p.html()), /今天已打卡.*连续 14 天.*今天是最后一天/)
  p.dispose()
})

test('a finished window shows the rate, and a later one says when it starts', async () => {
  let p = draw({ view: windowOf(-20, -1, [-20, -19, -18, -10]) })
  assert.match(text(await p.html()), /打卡已结束 漏打 16 天 完成率 20%/)
  p.dispose()
  p = draw({ view: windowOf(-6, -1, [-6, -5, -4, -3, -2, -1]) })
  assert.match(text(await p.html()), /全部打卡完成 完成率 100%/)
  p.dispose()
  p = draw({ view: windowOf(3, 9, []) })
  const html = await p.html()
  assert.match(text(html), new RegExp(`${Number(shift(3).slice(5, 7))}月${Number(shift(3).slice(8))}日开始打卡 共 7 天`))
  assert.doesNotMatch(html, /ring-value/, 'no progress arc is drawn at zero days')
  assert.doesNotMatch(text(html), /点已打卡的日子查看照片/, 'no photo hint before there are photos')
  p.dispose()
})

test('the summary carries the portal\'s action beside it', async () => {
  const calendar = calendarComponent()
  const html = await renderToString(vue.createSSRApp({ render: () => vue.h(calendar, { view: windowOf(-1, 1, []), today: shift(0), viewer: 'teacher' },
    { action: () => vue.h('button', { class: 'section-nudge' }, '催一下') }) }))
  assert.match(html, /<span class="cal-action">(<!--\[-->)?<button class="section-nudge">催一下<\/button>/)
  const plain = await renderToString(vue.createSSRApp({ render: () => vue.h(calendar, { view: windowOf(-1, 1, []), today: shift(0) }) }))
  assert.doesNotMatch(plain, /cal-action/)
})

test('the student calendar reads, reports a failed read in place and retries', async () => {
  let fail = true
  const p = mountStudent(() => fail ? { success: false, message: '打卡日历暂时不可用' } : { success: true, data: windowOf(-1, 1, [-1]) })
  await flush()
  let html = await p.html()
  assert.match(html, /<p class="ip-alert" role="alert">打卡日历暂时不可用 <button type="button">重试<\/button><\/p>/)
  assert.doesNotMatch(html, /cal-days/)
  assert.equal(p.emitted.filter(([name]) => name === 'loaded').length, 0)
  fail = false
  await p.ui.loadCalendar(); await flush()
  html = await p.html()
  assert.doesNotMatch(html, /ip-alert/)
  assert.match(text(html), /今天还没打卡/)
  assert.equal(p.emitted.filter(([name]) => name === 'loaded').length, 1)
  p.dispose()
})

test('the student calendar keeps the answer for the task shown now when an earlier read lands late', async () => {
  const answers = []
  const p = mountStudent(() => new Promise(resolve => answers.push(resolve)))
  p.props.homeworkId = 'hw-2'
  await flush()
  assert.equal(answers.length, 2)
  answers[1]({ success: true, data: windowOf(-1, 1, [-1, 0]) })
  await flush()
  answers[0]({ success: true, data: windowOf(-5, 5, []) })
  await flush()
  assert.equal(p.ui.calendarView.value.submissions.length, 3, 'the later task stays on screen')
  assert.equal(p.ui.isLoading.value, false)
  assert.equal(p.emitted.filter(([name]) => name === 'loaded').length, 1)
  p.dispose()
})
