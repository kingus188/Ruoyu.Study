// The re-practice row in both portals' homework lists. Renders the actual PracticeCard.vue with the real
// practice, record and date helpers.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')
const req = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const vue = req('vue'), ts = req('typescript'), compiler = req('@vue/compiler-sfc'), { renderToString } = req('@vue/server-renderer')

const cache = new Map()
function load(file) {
  if (cache.has(file)) return cache.get(file)
  const exports = {}; cache.set(file, exports)
  let source = fs.readFileSync(file, 'utf8')
  if (file.endsWith('.vue')) source = compiler.compileScript(compiler.parse(source, { filename: file }).descriptor, { id: path.basename(file), inlineTemplate: true }).content
  const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  const resolve = name => {
    if (name === 'vue') return vue
    const base = name.startsWith('@shared/') ? path.join(shared, name.slice(8)) : path.join(path.dirname(file), name)
    return load(name.endsWith('.vue') ? base : base + '.ts')
  }
  vm.runInNewContext(`(function(require,exports){${code}\n})`, { console, Date, Intl })(resolve, exports)
  return exports
}
const card = load(path.join(shared, 'components/practice/PracticeCard.vue')).default
const now = new Date().toISOString()
const base = { id: 'p', title: '函数与方程', state: 'pending', subject: 2, assignedAt: now, total: 10, correct: 7, wrong: 2, blank: 1, late: false }
const render = (task, props = {}) => renderToString(vue.createSSRApp(card, { task: { ...base, ...task }, ...props }))
const text = html => html.replace(/<!--.*?-->/g, '').replace(/<[^>]+>/g, ' ').replace(/\s+/g, ' ').trim()

test('the row words its facts like the homework rows beside it', async () => {
  const raw = await render({ deadline: now })
  assert.match(text(raw), /^数学 函数与方程 待提交 错题重练 截止 今天 \d\d:\d\d 今天 布置 去提交$/)
  assert.match(raw, /class="row-mark" data-subject="math"/, 'the student row leads with the subject in its shared colour')
  assert.doesNotMatch(text(await render({})), /截止/, 'self-assigned work has no deadline')
  assert.match(text(await render({ state: 'review', late: true })), /待确认 错题重练 逾期提交/)
})

test('a finished paper shows its counts only: no deadline, score or rate', async () => {
  const done = text(await render({ state: 'completed', deadline: now }))
  assert.match(done, /共 10 题 · 正确 7 · 错误 2 · 未作答 1/)
  assert.doesNotMatch(done, /截止|分|%/)
})

test('the next step is a button only while it waits on this side', async () => {
  const primary = async (state, teacher) => /row-action is-primary/.test(await render({ state }, { teacher }))
  for (const state of ['submitted', 'failed', 'review']) {
    assert.equal(await primary(state, false), true, state)
    assert.equal(await primary(state, true), true, state)
  }
  assert.equal(await primary('pending', false), true)
  assert.equal(await primary('pending', true), false, 'the teacher waits for the student')
  for (const state of ['grading', 'completed', 'canceled']) assert.equal(await primary(state, false), false, state)
})

test('the teacher row leads with a state seal and names the subject only on a mixed board', async () => {
  const mixed = await render({}, { teacher: true })
  assert.match(mixed, /class="row-mark" aria-hidden="true"><svg/)
  assert.match(mixed, /class="ip-subject" data-subject="math">数学</)
  assert.doesNotMatch(await render({}, { teacher: true, hideSubject: true }), /数学/)
})

test('the re-practice record leads with the outcome and leaves out counts that say nothing', async () => {
  const stats = load(path.join(shared, 'components/practice/PracticeStats.vue')).default
  const show = async value => text(await renderToString(vue.createSSRApp(stats, { stats: { original: 1, attempts: 0, wrong: 0, blank: 0, effective: '', open: false, ...value } })))
  assert.equal(await show({}), '未重练 原始错误 1')
  assert.equal(await show({ latest: now, outcome: 'wrong', attempts: 2, wrong: 1 }), '上次错误 今天 原始错误 1 重练 2 重练错误 1')
  assert.equal(await show({ latest: now, outcome: 'blank', attempts: 0, blank: 1, open: true }), '上次未作答 有重练作业未完成 今天 原始错误 1 重练 0 重练错误 0 未作答 1')
})

test('the type switch presses one option and reports the next', async () => {
  const file = path.join(shared, 'components/practice/PracticeTypeSwitch.vue')
  const html = await renderToString(vue.createSSRApp(load(file).default, { modelValue: 'ordinary' }))
  assert.match(html, /role="group" aria-label="作业类型"/)
  assert.deepEqual([...html.matchAll(/aria-pressed="(\w+)"[^>]*>([^<]+)/g)].map(m => [m[2].trim(), m[1]]), [['全部作业', 'false'], ['普通作业', 'true'], ['错题重练', 'false']])
  assert.match(fs.readFileSync(file, 'utf8'), /@click="\$emit\('update:modelValue', option\.value\)"/)
  for (const list of ['src/user_portal/frontend/src/components/HomeworkList.vue', 'src/teacher_portal/frontend/src/components/RecordList.vue'])
    assert.match(fs.readFileSync(path.join(root, list), 'utf8'), /<PracticeTypeSwitch v-model="practiceType"/)
})

test('checkboxes share one drawing and a picked chip keeps the real input', () => {
  const css = fs.readFileSync(path.join(shared, 'styles/ink-paper.css'), 'utf8')
  assert.match(css, /\ninput\[type="checkbox"\]:not\(\[data-switch\]\) \{[^}]*appearance: none/)
  assert.match(css, /:where\(input\[type="checkbox"\]:disabled\) \{ opacity/, 'a tile that hides its input keeps it hidden while disabled')
  assert.match(css, /forced-colors: active\) \{ input\[type="checkbox"\]/)
  assert.match(css, /\.ip-pick\.ip-pick > input\[type="checkbox"\] \{ position: absolute; inset: 0;[^}]*opacity: 0; \}/)
  const audio = fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/components/TextbookAudio.vue'), 'utf8')
  assert.equal(audio.match(/class="player-toggle"><input data-switch type="checkbox"/g).length, 2, 'the player keeps its own switches')
})
