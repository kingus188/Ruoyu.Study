// Portal skins: the browser-local choice, the pre-paint boot script and what makes 日知 and 明窗 schemes of their own.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const read = file => fs.readFileSync(path.join(root, file), 'utf8')
const ts = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))('typescript')
const ctx = vm.createContext({ exports: {}, Object })
vm.runInContext(ts.transpileModule(read('src/ruoyu.common/frontend/shared/utils/portalSkin.ts'), {
  compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
}).outputText, ctx)
const skin = ctx.exports

function memoryStorage(initial = {}) {
  const values = new Map(Object.entries(initial))
  return { values, getItem: k => values.get(k) ?? null, setItem: (k, v) => values.set(k, String(v)), removeItem: k => values.delete(k) }
}
const blockedStorage = { getItem() { throw new Error('blocked') }, setItem() { throw new Error('blocked') }, removeItem() { throw new Error('blocked') } }

function fakeDocument() {
  const attributes = new Map(), meta = { content: '#f3efe6', setAttribute(name, value) { if (name === 'content') this.content = value } }
  return {
    attributes, meta,
    documentElement: { setAttribute: (n, v) => attributes.set(n, v), removeAttribute: n => attributes.delete(n) },
    querySelector: selector => selector === 'meta[name="theme-color"]' ? meta : null,
  }
}

test('a skin is paper, rizhi or mingchuang; anything else, including the retired sky, night and system values, means paper', () => {
  for (const value of ['paper', 'rizhi', 'mingchuang']) assert.equal(skin.normalizeSkin(value), value)
  assert.equal(skin.normalizeSkin('sky'), 'paper', 'the retired 晴空 choice falls back to paper')
  for (const value of [null, undefined, '', 'night', 'system', 'SKY', 'Mingchuang', 'constructor', 'toString', 1, {}]) assert.equal(skin.normalizeSkin(value), 'paper')
  assert.deepEqual([...skin.SKIN_OPTIONS].map(o => o.value), ['paper', 'rizhi', 'mingchuang'])
  assert.deepEqual([...skin.SKIN_OPTIONS].map(o => o.label), ['纸墨', '日知', '明窗'])
  assert.equal(skin.DEFAULT_SKIN, 'paper')
})

test('the choice lives in this browser only: the default is no entry, blocked storage is harmless', () => {
  const storage = memoryStorage()
  assert.equal(skin.readSkin(storage), 'paper')
  assert.equal(skin.writeSkin(storage, 'rizhi'), true)
  assert.equal(storage.values.get('portalSkin'), 'rizhi')
  assert.equal(skin.readSkin(storage), 'rizhi')
  assert.equal(skin.writeSkin(storage, 'mingchuang'), true)
  assert.equal(storage.values.get('portalSkin'), 'mingchuang')
  assert.equal(skin.readSkin(storage), 'mingchuang')
  assert.equal(skin.writeSkin(storage, 'paper'), true)
  assert.equal(storage.values.has('portalSkin'), false)
  assert.equal(skin.readSkin(memoryStorage({ portalSkin: 'night' })), 'paper')
  assert.equal(skin.readSkin(blockedStorage), 'paper')
  assert.equal(skin.readSkin(null), 'paper')
  assert.equal(skin.writeSkin(blockedStorage, 'rizhi'), false)
  assert.equal(skin.writeSkin(null, 'rizhi'), false)
})

test('applying a skin sets the root attribute and the browser chrome colour, and leaves light and dark to the browser', () => {
  const doc = fakeDocument()
  skin.applySkin(doc, 'rizhi')
  assert.equal(doc.attributes.get('data-skin'), 'rizhi')
  assert.equal(doc.meta.content, skin.SKIN_THEME_COLORS.rizhi)
  skin.applySkin(doc, 'mingchuang')
  assert.equal(doc.attributes.get('data-skin'), 'mingchuang')
  assert.equal(doc.meta.content, skin.SKIN_THEME_COLORS.mingchuang)
  skin.applySkin(doc, 'paper')
  assert.equal(doc.attributes.has('data-skin'), false)
  assert.equal(doc.meta.content, skin.SKIN_THEME_COLORS.paper)
  assert.doesNotThrow(() => skin.applySkin(null, 'rizhi'))
  const source = read('src/ruoyu.common/frontend/shared/utils/portalSkin.ts') + read('src/ruoyu.common/frontend/shared/composables/usePortalSkin.ts')
  assert.doesNotMatch(source, /prefers-color-scheme|matchMedia|colorScheme/, 'no skin follows or sets the device dark mode')
})

const entries = [
  'src/user_portal/frontend/index.html',
  'src/user_portal/frontend/console/index.html',
  'src/user_portal/frontend/guides/index.html',
  'src/user_portal/frontend/guides/worksheet-upload.html',
  'src/user_portal/frontend/guides/book-screening.html',
  'src/teacher_portal/frontend/index.html',
  'src/teacher_portal/frontend/console/index.html',
]

test('every portal and console entry applies the stored skin in <head>, before its stylesheets and app', () => {
  const tag = `<script>${skin.skinBootScript}</script>`
  for (const file of entries) {
    const html = read(file)
    assert.equal(html.split(tag).length - 1, 1, `${file} carries the boot script exactly once`)
    const head = html.slice(0, html.indexOf('</head>'))
    assert.ok(head.includes(tag), `${file} runs it in <head>`)
    assert.ok(html.indexOf(tag) < html.indexOf('type="module"'), `${file} runs it before the app`)
    assert.ok(html.indexOf('name="theme-color"') < html.indexOf(tag), `${file} declares theme-color first, so the script can retint it`)
  }
})

test('the boot script agrees with the module on every stored value and survives blocked storage', () => {
  for (const stored of ['rizhi', 'mingchuang', 'sky', 'paper', null, 'night', 'system', 'sepia', 'constructor', 'toString', '__proto__']) {
    const doc = fakeDocument()
    const storage = memoryStorage(stored === null ? {} : { portalSkin: stored })
    vm.runInNewContext(skin.skinBootScript, { localStorage: storage, document: doc })
    const expected = skin.readSkin(storage)
    assert.equal(doc.attributes.get('data-skin') ?? 'paper', expected, `stored ${stored}`)
    assert.equal(doc.meta.content, skin.SKIN_THEME_COLORS[expected])
  }
  const doc = fakeDocument()
  assert.doesNotThrow(() => vm.runInNewContext(skin.skinBootScript, { localStorage: blockedStorage, document: doc }))
  assert.equal(doc.attributes.has('data-skin'), false)
})

test('every entry starts the shared skin listener (other tabs)', () => {
  for (const file of ['src/user_portal/frontend/src/guides.ts', 'src/user_portal/frontend/src/main.ts', 'src/user_portal/frontend/src/console/main.ts',
    'src/teacher_portal/frontend/src/main.ts', 'src/teacher_portal/frontend/src/console/main.ts']) {
    const source = read(file)
    assert.match(source, /import \{ usePortalSkin \} from '@shared\/composables\/usePortalSkin'/, file)
    assert.match(source, /\nusePortalSkin\(\)\r?\n/, file)
  }
})

/** Custom properties declared in the first block whose selector is exactly `selector`, with their values. */
function tokens(css, selector) {
  const start = css.indexOf(`${selector} {`)
  assert.notEqual(start, -1, `${selector} block exists`)
  const body = css.slice(start, css.indexOf('\n}', start))
  return new Map([...body.matchAll(/^\s*(--[\w-]+):\s*([^;]+);/gm)].map(m => [m[1], m[2].trim()]))
}

test('text and accent tokens stay readable on every surface of their own skin', () => {
  const css = read('src/ruoyu.common/frontend/shared/styles/ink-paper.css')
  const luminance = hex => {
    const [r, g, b] = [1, 3, 5].map(i => parseInt(hex.slice(i, i + 2), 16) / 255).map(v => v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4)
    return 0.2126 * r + 0.7152 * g + 0.0722 * b
  }
  const ratio = (a, b) => { const [light, dark] = [luminance(a), luminance(b)].sort((x, y) => y - x); return (light + 0.05) / (dark + 0.05) }
  const paper = tokens(css, ':root')
  for (const selector of [':root', ':root[data-skin="rizhi"]', ':root[data-skin="mingchuang"]']) {
    const own = tokens(css, selector)
    const value = name => { const raw = own.get(name) ?? paper.get(name); const ref = raw.match(/^var\((--[\w-]+)\)$/); return ref ? value(ref[1]) : raw }
    const check = (ink, surface) => assert.ok(ratio(value(ink), value(surface)) >= 4.5,
      `${selector}: ${ink} on ${surface} is ${ratio(value(ink), value(surface)).toFixed(2)}:1`)
    for (const ink of ['--color-text-secondary', '--color-text-tertiary', '--color-text-muted', '--ink-muted']) {
      for (const surface of ['--paper', '--paper-deep', '--color-surface', '--color-surface-elevated', '--color-surface-subtle']) check(ink, surface)
    }
    for (const hue of ['green', 'red', 'yellow', 'orange', 'blue']) check(`--color-accent-${hue}`, `--color-accent-${hue}-bg`)
  }
})

test('日知 is a visual scheme of its own: colour, shape, depth and the rail all change, not only colour', () => {
  const css = read('src/ruoyu.common/frontend/shared/styles/ink-paper.css')
  const paper = tokens(css, ':root'), rizhi = tokens(css, ':root[data-skin="rizhi"]')
  assert.deepEqual([...rizhi.keys()].filter(name => !paper.has(name) && !name.startsWith('--rizhi-')), [],
    'every 日知 token overrides a paper token, apart from its own --rizhi-* details')
  assert.ok(!rizhi.has('--font-display'), 'serif display type stays')
  for (const name of ['--radius-sm', '--radius-md', '--radius-lg', '--radius-xl']) {
    assert.ok(parseFloat(rizhi.get(name)) > parseFloat(paper.get(name)), `${name} is rounder`)
  }
  for (const name of ['--paper', '--paper-high', '--ink', '--line', '--seal', '--shadow-rest', '--shadow-elevated', '--rail-bg-from', '--rail-ink-rgb']) {
    assert.notEqual(rizhi.get(name), paper.get(name), `${name} differs`)
  }
  assert.equal(rizhi.get('--paper'), '#f6f4ee', 'rice paper')
  assert.equal(rizhi.get('--seal'), '#c2452f', 'a cinnabar seal')
  assert.equal(rizhi.get('--rail-bg-from'), '#fbfaf6', 'a light rail')
  assert.doesNotMatch(css, /data-skin="night"|data-skin="sky"|color-scheme/, 'no dark mode and no leftover 晴空 rules')

  for (const file of ['src/user_portal/frontend/src/styles/global.css', 'src/teacher_portal/frontend/src/styles/global.css']) {
    const portal = read(file)
    const base = tokens(portal, ':root'), tint = tokens(portal, ':root[data-skin="rizhi"]')
    for (const name of ['--role-accent', '--role-accent-soft', '--color-brand', '--color-brand-light', '--color-brand-lighter', '--color-brand-deep']) {
      assert.ok(tint.has(name), `${file}: 日知 sets ${name}`)
      assert.notEqual(tint.get(name), base.get(name), `${file}: 日知 ${name} is its own colour`)
    }
  }
  const student = tokens(read('src/user_portal/frontend/src/styles/global.css'), ':root[data-skin="rizhi"]')
  const teacher = tokens(read('src/teacher_portal/frontend/src/styles/global.css'), ':root[data-skin="rizhi"]')
  assert.equal(student.get('--color-brand'), '#2f6f87', 'students: 石青')
  assert.equal(teacher.get('--color-brand'), '#2e4a6b', 'teachers: 黛蓝')
})

test('日知 changes the layout: a narrow icon rail, journal headings and context columns', () => {
  const shell = read('src/ruoyu.common/frontend/shared/components/layout/PortalShell.vue')
  assert.match(shell, /:root\[data-skin="rizhi"\] \.portal-rail,\s*:root\[data-skin="rizhi"\] \.portal-rail\.is-collapsed \{\s*width: 84px;/, 'one 84px rail, never collapsed')
  assert.match(shell, /<p v-if="rizhi" class="rail-verse" aria-hidden="true">日知其所亡<\/p>/)
  assert.match(shell, /v-if="paper"\s+class="rail-toggle"/, 'only paper collapses its rail: no toggle under 日知 or 明窗')
  assert.match(shell, /:class="\{ 'rail-tip': railCollapsed && paper \}"/, 'labels stay under their icons')

  const student = read('src/user_portal/frontend/src/App.vue')
  for (const page of ['学习手记', '作业与批阅', '学生账号']) assert.match(student, new RegExp(`<RizhiPageHead v-if="rizhi" eyebrow="${page}"`), page)
  assert.match(student, /<RizhiDailyAside v-if="rizhiAside"/)
  assert.match(student, /const rizhiAside = computed\(\(\) => rizhi\.value && wideDesktop\.value && !vocabularySession\.value\)/)
  assert.match(student, /\.ip-page\.rizhi-daily:not\(\.is-session\) \{[^}]*grid-template-columns: minmax\(0, 1fr\) 320px;/)

  // The aside reads only the homework the 作业 badge already counts: 待提交 of the last two weeks.
  const aside = read('src/user_portal/frontend/src/components/RizhiDailyAside.vue')
  assert.match(aside, /fetchHomeworkList\(\{ status: 1, page: 1, size: 4, \.\.\.homeworkDateBounds\(recentHomeworkRange\(\)\) \}/)
  assert.doesNotMatch(aside, /localStorage|sessionStorage/, 'the aside stores nothing')

  const vocabulary = read('src/user_portal/frontend/src/components/VocabularyLearning.vue')
  assert.match(vocabulary, /<RizhiLandscape v-if="rizhi" class="rizhi-scene"/)
  assert.match(vocabulary, /grid-template-areas: "hero hero" "checks sprint";/)

  const teacher = read('src/teacher_portal/frontend/src/App.vue')
  assert.match(teacher, /<RizhiPageHead v-if="rizhi" eyebrow="班级日常" eyebrow-en="CLASS JOURNAL"/)
  const board = read('src/teacher_portal/frontend/src/components/DailyBoard.vue')
  assert.match(board, /:root\[data-skin="rizhi"\] \.daily-board \{ container: none; \}/, 'student cards at every width, never the table')
  assert.match(board, /:root\[data-skin="rizhi"\] \.daily-board > \.dz-hero \{ grid-column: 2; grid-row: 2 \/ -1;/, 'the summary moves into a right column')

  const landscape = read('src/ruoyu.common/frontend/shared/components/layout/RizhiLandscape.vue')
  assert.match(landscape, /aria-hidden="true" focusable="false"/, 'the landscape is decoration only')
})

test('明窗 is a visual scheme of its own: white surfaces, indigo, sans type, no paper texture', () => {
  const css = read('src/ruoyu.common/frontend/shared/styles/ink-paper.css')
  const paper = tokens(css, ':root'), mingchuang = tokens(css, ':root[data-skin="mingchuang"]')
  assert.deepEqual([...mingchuang.keys()].filter(name => !paper.has(name) && !name.startsWith('--mingchuang-')), [],
    'every 明窗 token overrides a paper token, apart from its own --mingchuang-* details')
  assert.equal(mingchuang.get('--font-display'), 'var(--font-sans)', 'headings are set in the sans face, not the serif')
  for (const name of ['--radius-sm', '--radius-md', '--radius-lg']) {
    assert.ok(parseFloat(mingchuang.get(name)) > parseFloat(paper.get(name)), `${name} is rounder`)
  }
  for (const name of ['--paper', '--paper-high', '--ink', '--line', '--seal', '--shadow-rest', '--rail-bg-from', '--rail-ink-rgb']) {
    assert.notEqual(mingchuang.get(name), paper.get(name), `${name} differs`)
  }
  assert.equal(mingchuang.get('--paper'), '#f3f4f9', 'a cool grey canvas')
  assert.equal(mingchuang.get('--rail-bg-from'), '#ffffff', 'a white sidebar')
  assert.match(mingchuang.get('--mingchuang-gradient'), /var\(--color-brand\)/, 'the gradient follows the role colour')
  assert.equal(skin.SKIN_THEME_COLORS.mingchuang, mingchuang.get('--paper'), 'the browser chrome matches the canvas')

  for (const file of ['src/user_portal/frontend/src/styles/global.css', 'src/teacher_portal/frontend/src/styles/global.css']) {
    const portal = read(file)
    const base = tokens(portal, ':root'), tint = tokens(portal, ':root[data-skin="mingchuang"]')
    for (const name of ['--role-accent', '--role-accent-soft', '--color-brand', '--color-brand-light', '--color-brand-lighter', '--color-brand-deep']) {
      assert.ok(tint.has(name), `${file}: 明窗 sets ${name}`)
      assert.notEqual(tint.get(name), base.get(name), `${file}: 明窗 ${name} is its own colour`)
    }
    assert.equal(tint.get('--color-brand'), '#4f46e5', `${file}: indigo`)
  }
})

test('明窗 changes the layout: a wide white sidebar, the page title in the top bar and card grids', () => {
  const shell = read('src/ruoyu.common/frontend/shared/components/layout/PortalShell.vue')
  assert.match(shell, /<div v-if="mingchuang && isAuthenticated && currentTab" class="topbar-title">\s*<h1>\{\{ currentTab\.label \}\}<\/h1>/, 'the page title moves into the top bar')
  assert.match(shell, /<aside v-if="isAuthenticated" class="portal-rail" :class="\{ 'is-collapsed': railCollapsed && paper \}"/, 'only paper collapses the rail')
  assert.match(shell, /:root\[data-skin="mingchuang"\] \.portal-rail \{\s*width: 236px;/, 'one wide white rail')
  // Phones: 我的 leaves the five-tab bar and is reached from the avatar, which also keeps the portal switch.
  assert.match(shell, /const compactTabbar = computed\(\(\) => mingchuang\.value && props\.tabs\.length > 4 && props\.tabs\.some\(tab => tab\.id === 'me'\)\)/)
  assert.match(shell, /const tabbarTabs = computed\(\(\) => compactTabbar\.value \? props\.tabs\.filter\(tab => tab\.id !== 'me'\) : props\.tabs\)/)
  assert.match(shell, /v-for="tab in tabbarTabs"/)
  for (const file of ['src/user_portal/frontend/src/App.vue', 'src/teacher_portal/frontend/src/App.vue']) {
    assert.match(read(file), /const tabHints: Record<string, string> = \{/, `${file} gives every tab a one-line hint for the top bar`)
  }
  const list = read('src/user_portal/frontend/src/components/HomeworkList.vue')
  assert.match(list, /:root\[data-skin="mingchuang"\] \.group-items \{[^}]*grid-template-columns: repeat\(2, minmax\(0, 1fr\)\);/, 'homework in two columns of cards')
  const board = read('src/teacher_portal/frontend/src/components/DailyBoard.vue')
  assert.match(board, /:root\[data-skin="mingchuang"\] \.dz-hero-main \{[^}]*background: var\(--mingchuang-gradient\);/, 'the class summary is an indigo banner')
  const css = read('src/ruoyu.common/frontend/shared/styles/ink-paper.css')
  assert.match(css, /:root\[data-skin="mingchuang"\] \[data-glide\] \{/, 'tab rows become segmented controls')
})

test('the rail and console sidebar take every colour from the rail tokens, so 日知 can turn them light', () => {
  const shell = read('src/ruoyu.common/frontend/shared/components/layout/PortalShell.vue')
  const rail = shell.match(/  \.portal-rail \{[^}]*\}/)[0]
  assert.match(rail, /--paper: var\(--rail-paper\);/)
  assert.match(rail, /var\(--rail-bg-from\).*var\(--rail-bg-to\)/s)
  const console = read('src/ruoyu.common/frontend/shared/components/layout/ConsoleShell.vue')
  assert.equal((console.match(/--paper: var\(--rail-paper\);/g) || []).length, 2, 'the console sidebar and sign-in ink panel')
  for (const [file, source] of [['PortalShell', shell], ['ConsoleShell', console]]) {
    assert.doesNotMatch(source, /#1d2a24|#17211c|#fbf8f0|#fffdf8/, `${file} takes its dark ink and light text from tokens`)
    assert.doesNotMatch(source, /rgba\(243, 239, 230|rgba\(255, 255, 255/, `${file} draws rail ink and washes from --rail-ink-rgb / --rail-wash-rgb`)
    assert.match(source, /:root(\[data-skin="rizhi"\]|:is\(\[data-skin="rizhi"\], \[data-skin="mingchuang"\]\)) \.(rail-nav-item|cx-tab)/, `${file} has its 日知 navigation rules`)
  }
})

test('skin rules in scoped styles never use :global(), which would turn the whole selector global', () => {
  // `:global(:root[data-skin="rizhi"]) .x { display: none }` compiles to `:root[data-skin=rizhi] { display: none }`
  // and hides the entire page. A plain `:root[data-skin="rizhi"] .x` stays scoped to the component.
  for (const file of ['src/ruoyu.common/frontend/shared/components/layout/PortalShell.vue',
    'src/ruoyu.common/frontend/shared/components/layout/ConsoleShell.vue',
    'src/ruoyu.common/frontend/shared/components/layout/ProfilePanel.vue',
    'src/ruoyu.common/frontend/shared/components/layout/RizhiPageHead.vue',
    'src/user_portal/frontend/src/App.vue', 'src/user_portal/frontend/src/components/VocabularyLearning.vue',
    'src/user_portal/frontend/src/components/RizhiDailyAside.vue',
    'src/teacher_portal/frontend/src/App.vue', 'src/teacher_portal/frontend/src/components/DailyBoard.vue',
    'src/ruoyu.common/frontend/shared/components/data/MistakeBook.vue',
    'src/user_portal/frontend/src/components/HomeworkList.vue', 'src/user_portal/frontend/src/components/HomeworkCard.vue',
    'src/user_portal/frontend/src/components/WorksheetPhotoUpload.vue', 'src/user_portal/frontend/src/components/AiTutor.vue']) {
    assert.doesNotMatch(read(file), /:global\(\s*:root/, file)
  }
})

test('subject pills, filled buttons and brand tints come from tokens', () => {
  const palette = read('src/ruoyu.common/frontend/shared/styles/ink-paper.css')
  for (const [key, token] of [['math', 'blue'], ['chinese', 'yellow'], ['english', 'green'], ['physics', 'orange'], ['chemistry', 'plum'],
    ['biology', 'green'], ['history', 'red'], ['geography', 'blue'], ['politics', 'violet']]) {
    assert.match(palette, new RegExp(`\\n\\[data-subject="${key}"\\] \\{ --subject-hue: [^;]*var\\(--color-accent-${token}\\)`), key)
  }
  // One palette: a page paints a subject with --subject-* and never assigns its own colour to one.
  for (const file of ['src/user_portal/frontend/src/components/RecordCard.vue', 'src/user_portal/frontend/src/components/HomeworkCard.vue',
    'src/user_portal/frontend/src/components/HomeworkDetail.vue', 'src/teacher_portal/frontend/src/components/RecordCard.vue',
    'src/teacher_portal/frontend/src/components/HomeworkCard.vue', 'src/teacher_portal/frontend/src/components/HomeworkContextTags.vue',
    'src/ruoyu.common/frontend/shared/components/data/EmendaWorkspace.vue', 'src/ruoyu.common/frontend/shared/components/data/ExamBrowser.vue',
    'src/ruoyu.common/frontend/shared/components/data/AnalysisReports.vue', 'src/ruoyu.common/frontend/shared/components/practice/PracticeBook.vue',
    'src/ruoyu.common/frontend/shared/components/practice/PracticeCard.vue']) {
    const source = read(file)
    assert.match(source, /:data-subject="getSubjectClass\(/, file)
    assert.doesNotMatch(source, /\.(math|chemistry|politics) \{|\[data-subject="[^"]+"\] \{/, file)
  }
  const picker = read('src/teacher_portal/frontend/src/components/WorksheetPicker.vue')
  assert.doesNotMatch(picker, /background: var\(--color-brand\);\s*color: #fff;/, 'text on the brand fill is --color-on-brand')
  const vocabulary = read('src/user_portal/frontend/src/components/VocabularyLearning.vue')
  assert.match(vocabulary, /button\.practice-entry \{[^}]*var\(--vocab-tint, var\(--color-accent-green-bg\)\);[^}]*var\(--tint-brand-border\);/, 'the unit sprint card keeps the accent green in paper')
  assert.match(vocabulary, /:root\[data-skin="rizhi"\] \.learning, :root\[data-skin="rizhi"\] \.study, :root\[data-skin="mingchuang"\] \.learning, :root\[data-skin="mingchuang"\] \.study \{ --vocab-tint: var\(--tint-brand\); \}/, '日知 tints the card, including the teleported study layer, with the role colour')
})

test('the summary banner over extraction results keeps its paper green and follows the brand in the other skins', () => {
  const style = read('src/ruoyu.common/frontend/shared/components/data/EmendaWorkspace.vue').split('<style')[1]
  assert.match(style, /^\.recognition-summary \{[^}]*color: #fffdf5; background-color: #294d40;/m)
  assert.match(style, /:root\[data-skin="rizhi"\] \.recognition-summary \{ color: var\(--color-on-brand\); background-color: color-mix\(in srgb, var\(--color-brand-deep\) \d+%, black\); \}/)
  assert.match(style, /:root\[data-skin="mingchuang"\] \.recognition-summary \{ color: var\(--color-on-brand\); background: var\(--mingchuang-gradient\); \}/)
  for (const rule of ['task-hint', 'summary-counts']) assert.match(style, new RegExp(`:root:is\\(\\[data-skin="rizhi"\\], \\[data-skin="mingchuang"\\]\\) \\.${rule} \\{ (?!.*#)`), rule)
})

test('paper looks the same as before: new tokens default to the literals they replaced', () => {
  const css = read('src/ruoyu.common/frontend/shared/styles/ink-paper.css')
  const paper = css.slice(css.indexOf(':root {'), css.indexOf(':root[data-skin="rizhi"]'))
  const token = name => paper.match(new RegExp(`\\n  ${name}: ([^;]+);`))?.[1]
  assert.equal(token('--color-on-brand'), '#ffffff', 'filled brand buttons kept white text')
  assert.equal(token('--color-on-accent'), '#fffdf8')
  assert.equal(token('--rail-badge-ring'), '#1a251f')
  assert.equal(token('--tint-brand'), '#e7efe9', 'the AI tutor tint')
  assert.equal(token('--tint-brand-border'), token('--color-accent-green-border'))
  assert.equal(token('--color-accent-violet-border'), '#ddd6fe')

  // The update notice keeps its fixed ink green in paper and only follows the role colour in 日知 and 明窗.
  const notice = read('src/ruoyu.common/frontend/shared/components/layout/PortalUpdateNotice.vue')
  assert.match(notice, /\.release-update \{[^}]*color: #fff;\s*background: #244b3a;/)
  assert.match(notice, /\.release-update:hover \{ background: #1d3f31; \}/)
  assert.match(notice, /:root:is\(\[data-skin="rizhi"\], \[data-skin="mingchuang"\]\) \.release-update \{[^}]*background: var\(--color-brand\);/)
  const tutor = read('src/user_portal/frontend/src/components/AiTutor.vue')
  assert.match(tutor, /--tutor-mark-end: #24503f;/)
  assert.match(tutor, /:root:is\(\[data-skin="rizhi"\], \[data-skin="mingchuang"\]\) \.ai-tutor \{ --tutor-mark-end: var\(--color-brand-deep\); \}/)
  const recordCard = read('src/user_portal/frontend/src/components/RecordCard.vue')
  assert.match(recordCard, /linear-gradient\(135deg, #faf5ff 0%, #f3e8ff 100%\);\s*border: 1px solid #e9d5ff;/)
  assert.match(read('src/ruoyu.common/frontend/shared/components/layout/PortalShell.vue'), /box-shadow: 0 0 0 2px var\(--rail-badge-ring\);/)
  for (const file of ['src/user_portal/frontend/src/main.ts', 'src/teacher_portal/frontend/src/main.ts',
    'src/user_portal/frontend/src/console/main.ts', 'src/teacher_portal/frontend/src/console/main.ts']) {
    assert.doesNotMatch(read(file), /dark mode/i, `${file} does not claim to follow dark mode`)
  }
})

test('the skin is chosen on 我的, in the account menu and in the console', () => {
  const profile = read('src/ruoyu.common/frontend/shared/components/layout/ProfilePanel.vue')
  assert.match(profile, /<SkinPicker class="profile-skin" legend="外观" \/>/)
  const menu = read('src/ruoyu.common/frontend/shared/components/layout/PortalAccountMenu.vue')
  assert.match(menu, /<SkinPicker compact legend="外观" name="portal-skin-menu" \/>/)
  const picker = read('src/ruoyu.common/frontend/shared/components/common/SkinPicker.vue')
  assert.match(picker, /<fieldset class="skin-picker"/)
  assert.match(picker, /type="radio"/)
  assert.match(picker, /@change="setSkin\(option\.value\)"/)
  assert.match(picker, /\.skin-swatch--paper/)
  assert.match(picker, /\.skin-swatch--rizhi/)
  assert.match(picker, /\.skin-swatch--mingchuang/)
  assert.match(picker, /grid-template-columns: repeat\(3, /, 'one column per skin')
  const console = read('src/ruoyu.common/frontend/shared/components/layout/ConsoleShell.vue')
  assert.equal((console.match(/@click="toggleSkin"/g) || []).length, 2, 'the narrow top bar and the wide sidebar')
  // The console button steps through the skins in picker order: 纸墨 → 日知 → 明窗 → 纸墨.
  assert.match(console, /const nextSkin = computed\(\(\) => SKIN_OPTIONS\[\(SKIN_OPTIONS\.findIndex\(option => option\.value === skin\.value\) \+ 1\) % SKIN_OPTIONS\.length\]\)/)
  assert.match(console, /const skinToggleLabel = computed\(\(\) => `切换到\$\{nextSkin\.value\.label\}皮肤`\)/)
})
