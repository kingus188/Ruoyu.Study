// Portal skins: the browser-local choice, the pre-paint boot script and what makes 晴空 a scheme of its own.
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

test('a skin is paper or sky; anything else, including the retired night and system values, means paper', () => {
  for (const value of ['paper', 'sky']) assert.equal(skin.normalizeSkin(value), value)
  for (const value of [null, undefined, '', 'night', 'system', 'SKY', 1, {}]) assert.equal(skin.normalizeSkin(value), 'paper')
  assert.deepEqual([...skin.SKIN_OPTIONS].map(o => o.value), ['paper', 'sky'])
  assert.deepEqual([...skin.SKIN_OPTIONS].map(o => o.label), ['纸墨', '晴空'])
  assert.equal(skin.DEFAULT_SKIN, 'paper')
})

test('the choice lives in this browser only: the default is no entry, blocked storage is harmless', () => {
  const storage = memoryStorage()
  assert.equal(skin.readSkin(storage), 'paper')
  assert.equal(skin.writeSkin(storage, 'sky'), true)
  assert.equal(storage.values.get('portalSkin'), 'sky')
  assert.equal(skin.readSkin(storage), 'sky')
  assert.equal(skin.writeSkin(storage, 'paper'), true)
  assert.equal(storage.values.has('portalSkin'), false)
  assert.equal(skin.readSkin(memoryStorage({ portalSkin: 'night' })), 'paper')
  assert.equal(skin.readSkin(blockedStorage), 'paper')
  assert.equal(skin.readSkin(null), 'paper')
  assert.equal(skin.writeSkin(blockedStorage, 'sky'), false)
  assert.equal(skin.writeSkin(null, 'sky'), false)
})

test('applying a skin sets the root attribute and the browser chrome colour, and leaves light and dark to the browser', () => {
  const doc = fakeDocument()
  skin.applySkin(doc, 'sky')
  assert.equal(doc.attributes.get('data-skin'), 'sky')
  assert.equal(doc.meta.content, skin.SKIN_THEME_COLORS.sky)
  skin.applySkin(doc, 'paper')
  assert.equal(doc.attributes.has('data-skin'), false)
  assert.equal(doc.meta.content, skin.SKIN_THEME_COLORS.paper)
  assert.doesNotThrow(() => skin.applySkin(null, 'sky'))
  const source = read('src/ruoyu.common/frontend/shared/utils/portalSkin.ts') + read('src/ruoyu.common/frontend/shared/composables/usePortalSkin.ts')
  assert.doesNotMatch(source, /prefers-color-scheme|matchMedia|colorScheme/, 'no skin follows or sets the device dark mode')
})

const entries = [
  'src/user_portal/frontend/index.html',
  'src/user_portal/frontend/console/index.html',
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
  for (const stored of ['sky', 'paper', null, 'night', 'system', 'sepia']) {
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
  for (const file of ['src/user_portal/frontend/src/main.ts', 'src/user_portal/frontend/src/console/main.ts',
    'src/teacher_portal/frontend/src/main.ts', 'src/teacher_portal/frontend/src/console/main.ts']) {
    const source = read(file)
    assert.match(source, /import \{ usePortalSkin \} from '@shared\/composables\/usePortalSkin'/, file)
    assert.match(source, /\nusePortalSkin\(\)\n/, file)
  }
})

/** Custom properties declared in the first block whose selector is exactly `selector`, with their values. */
function tokens(css, selector) {
  const start = css.indexOf(`${selector} {`)
  assert.notEqual(start, -1, `${selector} block exists`)
  const body = css.slice(start, css.indexOf('\n}', start))
  return new Map([...body.matchAll(/^\s*(--[\w-]+):\s*([^;]+);/gm)].map(m => [m[1], m[2].trim()]))
}

test('晴空 is a visual scheme of its own: type, shape, depth and colour all change, not only colour', () => {
  const css = read('src/ruoyu.common/frontend/shared/styles/ink-paper.css')
  const paper = tokens(css, ':root'), sky = tokens(css, ':root[data-skin="sky"]')
  assert.deepEqual([...sky.keys()].filter(name => !paper.has(name)), [], 'every sky token overrides a paper token')
  assert.equal(sky.get('--font-display'), 'var(--font-sans)', 'sans-serif headings instead of serif')
  for (const name of ['--radius-sm', '--radius-md', '--radius-lg', '--radius-xl']) {
    assert.ok(parseFloat(sky.get(name)) > parseFloat(paper.get(name)), `${name} is rounder`)
  }
  for (const name of ['--paper', '--paper-high', '--ink', '--line', '--shadow-rest', '--shadow-elevated', '--rail-bg-from', '--rail-ink-rgb']) {
    assert.notEqual(sky.get(name), paper.get(name), `${name} differs`)
  }
  assert.equal(sky.get('--rail-bg-from'), '#ffffff', 'a light rail')
  assert.doesNotMatch(css, /data-skin="night"|color-scheme/, 'no dark mode: the browser keeps light and dark')
  assert.match(css, /:root\[data-skin="sky"\] \.page-overline \[lang="en"\] \{\s*display: none;/, 'the page title drops the English eyebrow')

  for (const file of ['src/user_portal/frontend/src/styles/global.css', 'src/teacher_portal/frontend/src/styles/global.css']) {
    const portal = read(file)
    const base = tokens(portal, ':root'), tint = tokens(portal, ':root[data-skin="sky"]')
    for (const name of ['--role-accent', '--role-accent-soft', '--color-brand', '--color-brand-light', '--color-brand-lighter', '--color-brand-deep']) {
      assert.ok(tint.has(name), `${file}: sky sets ${name}`)
      assert.notEqual(tint.get(name), base.get(name), `${file}: sky ${name} is its own colour`)
    }
  }
  const student = tokens(read('src/user_portal/frontend/src/styles/global.css'), ':root[data-skin="sky"]')
  const teacher = tokens(read('src/teacher_portal/frontend/src/styles/global.css'), ':root[data-skin="sky"]')
  assert.notEqual(student.get('--color-brand'), teacher.get('--color-brand'), 'the two portals keep distinct role colours')
})

test('the rail and console sidebar take every colour from the rail tokens, so 晴空 can turn them light', () => {
  const shell = read('src/ruoyu.common/frontend/shared/components/layout/PortalShell.vue')
  const rail = shell.match(/  \.portal-rail \{[^}]*\}/)[0]
  assert.match(rail, /--paper: var\(--rail-paper\);/)
  assert.match(rail, /var\(--rail-bg-from\).*var\(--rail-bg-to\)/s)
  const console = read('src/ruoyu.common/frontend/shared/components/layout/ConsoleShell.vue')
  assert.equal((console.match(/--paper: var\(--rail-paper\);/g) || []).length, 2, 'the console sidebar and sign-in ink panel')
  for (const [file, source] of [['PortalShell', shell], ['ConsoleShell', console]]) {
    assert.doesNotMatch(source, /#1d2a24|#17211c|#fbf8f0|#fffdf8/, `${file} takes its dark ink and light text from tokens`)
    assert.doesNotMatch(source, /rgba\(243, 239, 230|rgba\(255, 255, 255/, `${file} draws rail ink and washes from --rail-ink-rgb / --rail-wash-rgb`)
    assert.match(source, /:root\[data-skin="sky"\] \.(rail-nav-item|cx-tab)/, `${file} has its 晴空 navigation rules`)
  }
})

test('skin rules in scoped styles never use :global(), which would turn the whole selector global', () => {
  // `:global(:root[data-skin="sky"]) .x { display: none }` compiles to `:root[data-skin=sky] { display: none }`
  // and hides the entire page. A plain `:root[data-skin="sky"] .x` stays scoped to the component.
  for (const file of ['src/ruoyu.common/frontend/shared/components/layout/PortalShell.vue',
    'src/ruoyu.common/frontend/shared/components/layout/ConsoleShell.vue']) {
    assert.doesNotMatch(read(file), /:global\(\s*:root/, file)
  }
})

test('subject pills, filled buttons and brand tints come from tokens', () => {
  for (const file of ['src/user_portal/frontend/src/components/RecordCard.vue', 'src/teacher_portal/frontend/src/components/RecordCard.vue',
    'src/teacher_portal/frontend/src/components/HomeworkCard.vue']) {
    const source = read(file)
    assert.match(source, /\.subject-pill\.chemistry \{ background: var\(--color-accent-plum-bg\); color: var\(--color-accent-plum\);/, file)
    assert.match(source, /\.subject-pill\.politics \{ background: var\(--color-accent-violet-bg\); color: var\(--color-accent-violet\);/, file)
  }
  const picker = read('src/teacher_portal/frontend/src/components/WorksheetPicker.vue')
  assert.doesNotMatch(picker, /background: var\(--color-brand\);\s*color: #fff;/, 'text on the brand fill is --color-on-brand')
  const vocabulary = read('src/user_portal/frontend/src/components/VocabularyLearning.vue')
  assert.match(vocabulary, /button\.practice-entry \{[^}]*var\(--vocab-tint, var\(--color-accent-green-bg\)\);[^}]*var\(--tint-brand-border\);/, 'the unit sprint card keeps the accent green in paper')
  assert.match(vocabulary, /:root\[data-skin="sky"\] \.learning, :root\[data-skin="sky"\] \.study \{ --vocab-tint: var\(--tint-brand\); \}/, 'sky tints the card, including the teleported study layer, with the role colour')
})

test('paper looks the same as before: new tokens default to the literals they replaced', () => {
  const css = read('src/ruoyu.common/frontend/shared/styles/ink-paper.css')
  const paper = css.slice(css.indexOf(':root {'), css.indexOf(':root[data-skin="sky"]'))
  const token = name => paper.match(new RegExp(`\\n  ${name}: ([^;]+);`))?.[1]
  assert.equal(token('--color-on-brand'), '#ffffff', 'filled brand buttons kept white text')
  assert.equal(token('--color-on-accent'), '#fffdf8')
  assert.equal(token('--rail-badge-ring'), '#1a251f')
  assert.equal(token('--tint-brand'), '#e7efe9', 'the AI tutor tint')
  assert.equal(token('--tint-brand-border'), token('--color-accent-green-border'))
  assert.equal(token('--color-accent-violet-border'), '#ddd6fe')

  // The update notice keeps its fixed ink green in paper and only follows the role colour in sky.
  const notice = read('src/ruoyu.common/frontend/shared/components/layout/PortalUpdateNotice.vue')
  assert.match(notice, /\.release-update \{[^}]*color: #fff;\s*background: #244b3a;/)
  assert.match(notice, /\.release-update:hover \{ background: #1d3f31; \}/)
  assert.match(notice, /:root\[data-skin="sky"\] \.release-update \{[^}]*background: var\(--color-brand\);/)
  const tutor = read('src/user_portal/frontend/src/components/AiTutor.vue')
  assert.match(tutor, /--tutor-mark-end: #24503f;/)
  assert.match(tutor, /:root\[data-skin="sky"\] \.ai-tutor \{ --tutor-mark-end: var\(--color-brand-deep\); \}/)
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
  assert.match(picker, /\.skin-swatch--sky/)
  const console = read('src/ruoyu.common/frontend/shared/components/layout/ConsoleShell.vue')
  assert.equal((console.match(/@click="toggleSkin"/g) || []).length, 2, 'the narrow top bar and the wide sidebar')
  assert.match(console, /skin\.value === 'sky' \? '切换到纸墨皮肤' : '切换到晴空皮肤'/)
})
