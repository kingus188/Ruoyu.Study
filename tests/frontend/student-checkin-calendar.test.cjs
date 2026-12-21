// Check-in task calendar in the student homework drawer: runs the actual CalendarGrid.vue script and
// template against a controlled fetchCalendar and checks the summary, the day states and the clicks.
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

function mount(answer) {
  const filename = path.join(frontend, 'src/components/CalendarGrid.vue')
  const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
  const script = compileScript(descriptor, { id: 'calendar' })
  const template = compileTemplate({ source: descriptor.template.content, filename, id: 'calendar', compilerOptions: { bindingMetadata: script.bindings } })
  assert.deepEqual(template.errors, [])
  const emitted = [], mounted = []
  const context = vm.createContext({ console, Date, Math })
  const run = source => {
    const exports = {}
    const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(name => {
      if (name === 'vue') return { ...vue, onMounted: fn => mounted.push(fn) }
      if (name === '@/composables/useHomework') return { useHomework: () => ({ fetchCalendar: async () => answer() }) }
      throw Error(`Unexpected import ${name}`)
    }, exports)
    return exports
  }
  const scope = vue.effectScope()
  const ui = scope.run(() => run(script.content).default.setup(vue.reactive({ homeworkId: 'hw-1' }), { expose() {}, emit: (...args) => emitted.push(args) }))
  const { render } = run(template.code)
  mounted.forEach(fn => fn())
  return { ui, emitted, html: () => renderToString(vue.createSSRApp({ setup: () => ui, render })), dispose: () => scope.stop() }
}

test('an open window tells missed days from days to come and leads with today', async () => {
  // Nine days back to four ahead; today still open, the two days before it done.
  const view = windowOf(-9, 4, [-9, -8, -6, -5, -2, -1])
  const p = mount(() => ({ success: true, data: view }))
  await flush()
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
  assert.equal(p.emitted.filter(([name]) => name === 'loaded').length, 1)
  p.dispose()
})

test('a checked day opens its photos and today opens the check-in; other days do nothing', async () => {
  const view = windowOf(-3, 2, [-3, -2])
  const p = mount(() => ({ success: true, data: view }))
  await flush()
  const cells = p.ui.cells.value
  p.ui.onDayClick(cells.find(c => c.state === 'done'))
  p.ui.onDayClick(cells.find(c => c.state === 'missed'))
  p.ui.onDayClick(cells.find(c => c.state === 'upcoming'))
  p.ui.onDayClick(cells.find(c => c.isToday))
  const clicks = p.emitted.filter(([name]) => name === 'day-click').map(([, day]) => day)
  assert.equal(clicks.length, 2)
  assert.deepEqual({ ...clicks[0] }, { date: shift(-3), status: 'submitted', imageCount: 2, imagePaths: ['p-3-a', 'p-3-b'] })
  assert.deepEqual({ ...clicks[1] }, { date: shift(0), status: 'absent', imageCount: 0, imagePaths: [] })
  p.dispose()
})

test('consecutive checked days in one week row read as a run', async () => {
  const p = mount(() => ({ success: true, data: windowOf(-13, 0, [-13, -12, -11, -10, -9, -8, -7, -6, -5, -4, -3, -2, -1, 0]) }))
  await flush()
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
  let p = mount(() => ({ success: true, data: windowOf(-20, -1, [-20, -19, -18, -10]) }))
  await flush()
  assert.match(text(await p.html()), /打卡已结束 漏打 16 天 完成率 20%/)
  p.dispose()
  p = mount(() => ({ success: true, data: windowOf(-6, -1, [-6, -5, -4, -3, -2, -1]) }))
  await flush()
  assert.match(text(await p.html()), /全部打卡完成 完成率 100%/)
  p.dispose()
  p = mount(() => ({ success: true, data: windowOf(3, 9, []) }))
  await flush()
  const page = text(await p.html())
  assert.match(page, new RegExp(`${Number(shift(3).slice(5, 7))}月${Number(shift(3).slice(8))}日开始打卡 共 7 天`))
  p.dispose()
})

test('a failed read says so in place with a retry instead of an empty calendar', async () => {
  let fail = true
  const p = mount(() => fail ? { success: false, message: '打卡日历暂时不可用' } : { success: true, data: windowOf(-1, 1, [-1]) })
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
  p.dispose()
})
