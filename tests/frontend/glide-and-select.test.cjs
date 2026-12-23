// Segmented switches and tab rows move one marker to the chosen item (`@shared/utils/glide` + ink-paper.css),
// and drop-down fields draw the shared paper chevron (`.ip-select`) instead of the browser's own arrow.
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

class FakeResize {
  static all = []
  constructor(callback) { this.callback = callback; this.targets = new Set(); FakeResize.all.push(this) }
  observe(target) { this.targets.add(target) }
  disconnect() { this.targets.clear() }
  fire() { this.callback([]) }
}
class FakeMutation {
  static all = []
  constructor(callback) { this.callback = callback; this.disconnected = false; FakeMutation.all.push(this) }
  observe(target, options) { this.target = target; this.options = options }
  disconnect() { this.disconnected = true }
  fire(type = 'attributes') { this.callback([{ type }]) }
}

function load(globals = { ResizeObserver: FakeResize, MutationObserver: FakeMutation }) {
  const code = ts.transpileModule(read('src/ruoyu.common/frontend/shared/utils/glide.ts'), {
    compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
  }).outputText
  const exports = {}
  const styles = []
  const getComputedStyle = (el, pseudo) => { styles.push([el.dataset.glide, pseudo]); return { transform: 'none' } }
  vm.runInContext(`(function(exports){${code}\n})`, vm.createContext({ WeakMap, getComputedStyle, ...globals }))(exports)
  return { ...exports, styles }
}

class Item {
  constructor(left, width, attrs = {}) { Object.assign(this, { offsetLeft: left, offsetTop: 4, offsetWidth: width, offsetHeight: 36, attrs }) }
  getAttribute(name) { return this.attrs[name] ?? null }
}
class Row {
  constructor(items) {
    this.children = items; this.dataset = {}; this.offsetWidth = 360; this.vars = {}
    this.style = { setProperty: (name, value) => { this.vars[name] = value } }
    for (const item of items) item.offsetParent = this
  }
}
const pick = (row, index, attr = 'aria-pressed') => row.children.forEach((item, i) => { item.attrs[attr] = String(i === index) })

test('the first placement is still, later moves glide, and the marker follows the chosen item', () => {
  FakeResize.all.length = 0; FakeMutation.all.length = 0
  const { vGlide, styles } = load()
  const row = new Row([new Item(4, 100), new Item(108, 120), new Item(232, 96)])
  pick(row, 0)
  vGlide.mounted(row, { value: undefined })
  assert.deepEqual(row.vars, { '--glide-x': '4px', '--glide-y': '4px', '--glide-w': '100px', '--glide-h': '36px' })
  assert.deepEqual(styles, [['pending', '::before']], 'the resting place is committed while motion is off')
  assert.equal(row.dataset.glide, 'on')
  assert.equal(row.dataset.glideKind, undefined, 'a thumb by default')
  assert.equal(FakeResize.all[0].targets.size, 4, 'the row and every item are measured')
  assert.deepEqual([...FakeMutation.all[0].options.attributeFilter], ['aria-pressed', 'aria-selected', 'class'])

  pick(row, 2); FakeMutation.all[0].fire()
  assert.equal(row.vars['--glide-x'], '232px')
  assert.equal(row.vars['--glide-w'], '96px')
  assert.equal(styles.length, 1, 'a move while on is left to the transition')

  row.children[2].offsetWidth = 110; FakeResize.all[0].fire()
  assert.equal(row.vars['--glide-w'], '110px', 'a bolder label or a new count resizes the marker')

  vGlide.beforeUnmount(row)
  assert.ok(FakeMutation.all[0].disconnected)
  assert.equal(FakeResize.all[0].targets.size, 0)
})

test('with no chosen item the marker fades out, and comes back in place without sliding', () => {
  const { vGlide, styles } = load()
  const row = new Row([new Item(0, 80), new Item(84, 80)])
  pick(row, 1, 'aria-selected')
  vGlide.mounted(row, { value: 'line' })
  assert.equal(row.dataset.glideKind, 'line')
  assert.equal(row.vars['--glide-x'], '84px', 'tabs mark the selected tab')

  pick(row, -1, 'aria-selected'); vGlide.updated(row)
  assert.equal(row.dataset.glide, 'none')
  assert.equal(row.vars['--glide-x'], '84px', 'the faded marker stays where it was')

  pick(row, 0, 'aria-selected'); vGlide.updated(row)
  assert.equal(row.vars['--glide-x'], '0px')
  assert.equal(styles.length, 2, 'it reappears through the still pending state')
  assert.equal(row.dataset.glide, 'on')
})

test('a hidden row waits, and the directive works without observers', () => {
  const { vGlide } = load({})
  const row = new Row([new Item(0, 80, { 'aria-pressed': 'true' })])
  row.offsetWidth = 0
  vGlide.mounted(row, { value: undefined })
  assert.equal(row.dataset.glide, 'pending', 'no marker is placed while the row has no size')
  row.offsetWidth = 200; vGlide.updated(row)
  assert.equal(row.dataset.glide, 'on')
  vGlide.beforeUnmount(row)
})

test('ink-paper.css draws the marker under the items and keeps it still when asked', () => {
  const css = read('src/ruoyu.common/frontend/shared/styles/ink-paper.css')
  const rule = selector => css.match(new RegExp(`\\n${selector.replace(/[[\]().*"=]/g, '\\$&')} \\{([^}]*)\\}`))?.[1] || ''
  assert.match(rule('[data-glide]'), /isolation: isolate/)
  const marker = rule('[data-glide]::before')
  assert.match(marker, /z-index: -1/)
  assert.match(marker, /transform: translate\(var\(--glide-x, 0px\), var\(--glide-y, 0px\)\)/)
  assert.match(marker, /pointer-events: none/)
  assert.match(rule('[data-glide-kind="line"][data-glide]::before'), /height: 2px/)
  assert.match(css, /\[data-glide="pending"\]::before \{ transition: none; \}/)
  assert.match(css, /\[data-glide="none"\]::before \{ opacity: 0; \}/)
  assert.match(css, /prefers-reduced-motion: reduce\) \{\r?\n  \[data-glide\] \{ --glide-duration: 0s; \}/)
})

// Each control keeps its static active style for the moment before the directive runs.
const glides = [
  ['src/ruoyu.common/frontend/shared/components/data/CollectionHeader.vue', /<div v-glide class="collection-switch"/, /\.collection-switch\[data-glide\] button\[aria-pressed=true\] \{ background: transparent; box-shadow: none; \}/],
  ['src/ruoyu.common/frontend/shared/components/common/LoginDialog.vue', /v-glide class="login-methods"/, /\.login-methods\[data-glide\] button\[aria-pressed="true"\] \{ background: transparent; box-shadow: none; \}/],
  ['src/user_portal/frontend/src/components/HomeworkList.vue', /<div v-glide="'line'" class="status-tabs"/, /\.status-tabs\[data-glide\] \.status-tab::after \{ display: none; \}/],
  ['src/user_portal/frontend/src/components/HomeworkList.vue', /<div v-glide class="homework-shortcuts"/, /\.homework-shortcuts\[data-glide\] \.shortcut-btn\.active \{ background: transparent; box-shadow: none; \}/],
  ['src/user_portal/frontend/src/App.vue', /<nav v-glide="'line'" class="vocabulary-tabs"/, /\.vocabulary-tabs:not\(\[data-glide\]\) button\.active::after/],
  ['src/teacher_portal/frontend/src/components/DailyBoard.vue', /<nav v-glide="'line'" class="dz-tabs"/, /\.dz-tabs:not\(\[data-glide\]\) \.dz-tab\.on::after/],
  ['src/teacher_portal/frontend/src/components/DailyBoard.vue', /<div v-glide class="dz-filters"/, /\.dz-filters\[data-glide\] \.dz-filter\.on \{ background: transparent; \}/],
  ['src/teacher_portal/frontend/src/components/RecordList.vue', /<div v-glide class="status-filter"/, /\.status-filter\[data-glide\] \.status-filter-btn\.active \{ background: transparent; box-shadow: none; \}/],
  ['src/ruoyu.common/frontend/shared/components/data/ExamScoreFields.vue', /<div v-if="model\.scoreToken" v-glide class="ip-segment modes"/, null],
  ['src/ruoyu.common/frontend/shared/components/practice/PracticeTypeSwitch.vue', /<div v-glide class="ip-segment"/, null],
  // Homework creation picks its type with cards; the student drawer's 学习计划 / 学习情况 tabs keep the segmented bar.
  ['src/teacher_portal/frontend/src/components/CreateTaskModal.vue', /v-glide class="segmented-bar" role="tablist"/, /\.segmented-bar\[data-glide\] \.segmented-btn\.active \{ background: transparent; \}/],
]
for (const [file, markup, handover] of glides) {
  test(`${path.basename(file)} ${markup.source.match(/class="([\w-]+)/)[1]} glides its marker`, () => {
    const source = read(file)
    assert.match(source, markup)
    assert.match(source, /import \{ vGlide \} from '(@shared|\.\.\/\.\.)\/utils\/glide'/)
    // A null handover means the shared class in ink-paper.css hands the look over.
    if (!handover) assert.match(read('src/ruoyu.common/frontend/shared/styles/ink-paper.css'), /\.ip-segment\[data-glide\] > button\[aria-pressed="true"\] \{ background: transparent; box-shadow: none; \}/)
    else assert.match(source, handover, 'the item hands its own active look to the marker only once the directive runs')
  })
}

test('a dark marker turns its label light in step with the slide', () => {
  const daily = read('src/teacher_portal/frontend/src/components/DailyBoard.vue')
  assert.match(daily, /\.dz-filter \{[^}]*transition: color var\(--glide-duration, \.2s\)/)
  const modal = read('src/teacher_portal/frontend/src/components/CreateTaskModal.vue')
  assert.match(modal, /\.segmented-btn \{[^}]*transition: color var\(--glide-duration, \.2s\)/)
  assert.doesNotMatch(modal.match(/\n\.segmented-btn \{([^}]*)\}/)[1], /transition: all/)
})

test('drop-down fields share the paper chevron and keep room for it against scoped field rules', () => {
  const css = read('src/ruoyu.common/frontend/shared/styles/ink-paper.css')
  const rule = css.match(/\n\.ip-select:not\(#ip-select\) \{([^}]*)\}/)?.[1] || ''
  assert.match(rule, /(?<!-webkit-)appearance: none/)
  assert.match(rule, /padding-right: calc\(var\(--ip-select-inset-end\) \+ 24px\)/)
  assert.match(rule, /background-image: var\(--ip-select-chevron, url\("data:image\/svg\+xml/)
  assert.doesNotMatch(rule, /background:|padding:/, 'only longhands, so a field keeps its own colour and padding')
})

const selects = [
  'src/ruoyu.common/frontend/shared/components/practice/PracticeDraft.vue',
  'src/ruoyu.common/frontend/shared/components/practice/PracticeTask.vue',
  'src/teacher_portal/frontend/src/components/CreateTaskModal.vue',
  'src/user_portal/frontend/src/components/UnitPracticePanel.vue',
  'src/user_portal/frontend/src/components/ExamArchive.vue',
  'src/user_portal/frontend/src/components/AiTutorMemories.vue',
  'src/user_portal/frontend/src/components/BookScreening.vue',
  'src/ruoyu.common/frontend/shared/components/data/NotebookPartOfSpeech.vue',
  'src/ruoyu.common/frontend/shared/components/data/VocabularyNotebook.vue',
  'src/ruoyu.common/frontend/shared/components/AgentQuestions.vue',
  'src/user_portal/frontend/src/components/McpGrants.vue',
]
// These draw their own chevron already (an inline icon, a styled pseudo-element or a background image).
const ownChevron = {
  'src/teacher_portal/frontend/src/components/WorksheetPicker.vue': /\.filter select \{[^}]*url\("data:image\/svg\+xml/,
  'src/user_portal/frontend/src/components/TextbookAudio.vue': /\.player-speed::after \{/,
  'src/ruoyu.common/frontend/shared/components/data/VocabularyScopeBooks.vue': /select \{ appearance: none;[^}]*url\("data:image\/svg\+xml/,
  'src/ruoyu.common/frontend/shared/components/data/AnalysisReports.vue': /\.version svg \{/,
}

test('every portal drop-down draws a themed chevron', () => {
  const portalFiles = dir => fs.readdirSync(path.join(root, dir), { recursive: true })
    .filter(name => name.endsWith('.vue') && !name.includes('node_modules') && !name.includes('console'))
    .map(name => path.join(dir, name).split(path.sep).join('/'))
  const files = ['src/user_portal/frontend/src', 'src/teacher_portal/frontend/src', 'src/ruoyu.common/frontend/shared/components'].flatMap(portalFiles)
  for (const file of files) {
    const template = read(file).split('<script')[0]
    const tags = template.match(/<select\b[^>]*>/g) || []
    if (!tags.length) continue
    if (ownChevron[file]) { assert.match(read(file), ownChevron[file], `${file} keeps its own chevron`); continue }
    assert.ok(selects.includes(file), `${file} is listed`)
    for (const tag of tags) assert.match(tag, /class="[^"]*\bip-select\b/, `${file}: ${tag}`)
  }
})

test('the practice book picker reads as a heading, with its chevron flush after the name', () => {
  const panel = read('src/user_portal/frontend/src/components/UnitPracticePanel.vue')
  const picker = panel.match(/\.book-name select \{([^}]*)\}/)[1]
  assert.match(picker, /border:0;/)
  assert.match(picker, /--ip-select-inset:0px/)
  assert.doesNotMatch(picker, /--ip-select-chevron/, 'the shared muted chevron suits the light card')
})
