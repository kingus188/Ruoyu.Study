// Sideways chip rows fade only the edges that still hide chips (`@shared/utils/scrollFade` + ink-paper.css);
// the teacher Daily roster wraps its filters and a long plan line instead of hiding or cutting them off.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')

const root = path.resolve(__dirname, '../..')
const req = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const ts = req('typescript')
const read = file => fs.readFileSync(path.join(root, file), 'utf8')

class FakeObserver {
  static all = []
  constructor(callback) { this.callback = callback; this.targets = new Set(); this.disconnected = 0; FakeObserver.all.push(this) }
  observe(target) { this.targets.add(target) }
  disconnect() { this.targets.clear(); this.disconnected++ }
  fire() { this.callback([]) }
}

function load() {
  const code = ts.transpileModule(read('src/ruoyu.common/frontend/shared/utils/scrollFade.ts'), {
    compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
  }).outputText
  const exports = {}
  vm.runInContext(`(function(exports){${code}\n})`, vm.createContext({ ResizeObserver: FakeObserver, WeakMap }))(exports)
  return exports
}
const { scrollFadeEdges, vScrollFade } = load()

class FakeRow extends EventTarget {
  constructor({ clientWidth, scrollWidth, items = 3 }) {
    super()
    Object.assign(this, { clientWidth, scrollWidth, scrollLeft: 0, dataset: {} })
    this.children = Array.from({ length: items }, (_, i) => ({ id: i }))
    this.removed = []
  }
  removeAttribute(name) { this.removed.push(name); if (name === 'data-scroll-fade') delete this.dataset.scrollFade }
  get fade() { return this.dataset.scrollFade }
}

test('names each edge that still hides content, with a pixel of slack for zoomed screens', () => {
  assert.equal(scrollFadeEdges(0, 300, 300), '', 'a row that fits fades nothing')
  assert.equal(scrollFadeEdges(0, 300, 300.6), '', 'sub-pixel rounding is not overflow')
  assert.equal(scrollFadeEdges(0, 300, 520), 'end')
  assert.equal(scrollFadeEdges(120, 300, 520), 'both')
  assert.equal(scrollFadeEdges(220, 300, 520), 'start', 'the last chip reads in full at the end')
  assert.equal(scrollFadeEdges(219.5, 300, 520), 'start')
})

test('the row follows its own scroll and size, and lets go when it unmounts', () => {
  FakeObserver.all.length = 0
  const row = new FakeRow({ clientWidth: 300, scrollWidth: 520 })
  vScrollFade.mounted(row)
  assert.equal(row.fade, 'end')
  const observer = FakeObserver.all[0]
  assert.equal(observer.targets.size, 4, 'the row and each chip are watched')

  row.scrollLeft = 100; row.dispatchEvent(new Event('scroll'))
  assert.equal(row.fade, 'both')
  row.scrollLeft = 220; row.dispatchEvent(new Event('scroll'))
  assert.equal(row.fade, 'start')

  row.clientWidth = 600; row.scrollLeft = 0; observer.fire()
  assert.equal(row.fade, undefined, 'a wider screen that fits every chip drops the fade')

  row.clientWidth = 300; row.children.push({ id: 3 }); vScrollFade.updated(row)
  assert.equal(row.fade, 'end', 'a re-render with more chips checks again')
  assert.equal(observer.targets.size, 5, 'a new chip is watched too')

  vScrollFade.beforeUnmount(row)
  assert.ok(observer.disconnected >= 1 && observer.targets.size === 0)
  row.scrollLeft = 100; row.dispatchEvent(new Event('scroll'))
  assert.equal(row.fade, 'end', 'no listener is left behind')
})

test('works without ResizeObserver, from scroll alone', () => {
  const code = ts.transpileModule(read('src/ruoyu.common/frontend/shared/utils/scrollFade.ts'), {
    compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
  }).outputText
  const exports = {}
  vm.runInContext(`(function(exports){${code}\n})`, vm.createContext({ WeakMap }))(exports)
  const row = new FakeRow({ clientWidth: 300, scrollWidth: 520 })
  exports.vScrollFade.mounted(row)
  row.scrollLeft = 220; row.dispatchEvent(new Event('scroll'))
  assert.equal(row.fade, 'start')
  exports.vScrollFade.beforeUnmount(row)
})

test('ink-paper.css fades only the marked edges', () => {
  const css = read('src/ruoyu.common/frontend/shared/styles/ink-paper.css')
  const rule = edge => css.match(new RegExp(`\\[data-scroll-fade="${edge}"\\]\\s*\\{([^}]*)\\}`))?.[1] || ''
  assert.match(rule('end'), /(?<!-webkit-)mask-image:\s*linear-gradient\(to right, #000 calc\(100% - var\(--scroll-fade-size\)\), transparent\)/)
  assert.match(rule('start'), /(?<!-webkit-)mask-image:\s*linear-gradient\(to left, #000 calc\(100% - var\(--scroll-fade-size\)\), transparent\)/)
  assert.match(rule('both'), /(?<!-webkit-)mask-image:\s*linear-gradient\(to right, transparent, #000 var\(--scroll-fade-size\), #000 calc\(100% - var\(--scroll-fade-size\)\), transparent\)/)
  for (const edge of ['end', 'start', 'both']) assert.match(rule(edge), /-webkit-mask-image:/, `${edge} keeps the WebKit prefix`)
})

test('the analysis subject pills use the shared fade; the Daily filters wrap instead of scrolling', () => {
  const analysis = read('src/ruoyu.common/frontend/shared/components/data/AnalysisReports.vue')
  assert.match(analysis, /<div v-if="options\.length > 1" v-scroll-fade class="subjects ip-chips"/)
  assert.match(analysis, /import \{ vScrollFade \} from '\.\.\/\.\.\/utils\/scrollFade'/)
  const subjects = analysis.match(/\n\.subjects \{([^}]*)\}/)[1]
  assert.doesNotMatch(subjects, /mask-image/, 'no fixed fade that dims the last subject')

  const daily = read('src/teacher_portal/frontend/src/components/DailyBoard.vue')
  const filters = daily.match(/\n\.dz-filters \{([^}]*)\}/)[1]
  assert.match(filters, /flex-wrap: wrap/, 'all six filters stay on screen')
  assert.doesNotMatch(filters, /overflow-x/, 'no filter hides past the screen edge')
})

test('a roster card wraps the plan line between its parts instead of ending in an ellipsis', () => {
  const daily = read('src/teacher_portal/frontend/src/components/DailyBoard.vue')
  const style = daily.slice(daily.indexOf('<style'))
  const base = style.match(/\n\.rr-name small \{([^}]*)\}/)[1]
  assert.match(base, /display: flex/)
  assert.match(base, /flex-wrap: wrap/)
  assert.doesNotMatch(base, /text-overflow|white-space: nowrap/, 'the line itself never truncates')
  const part = style.match(/\n\.rr-sub-part \{([^}]*)\}/)[1]
  assert.match(part, /white-space: nowrap/, 'each part stays whole')
  assert.match(part, /max-width: 100%/)
  assert.match(part, /text-overflow: ellipsis/, 'only a part wider than the column is cut')
  assert.equal((style.match(/\.rr-name small \{/g) || []).length, 1, 'one rule for every layout')
})
