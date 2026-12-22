const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const ts = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))('typescript')
const read = file => fs.readFileSync(path.join(root, file), 'utf8')
const consoleDir = 'src/teacher_portal/frontend/src/console/'
const panel = read(`${consoleDir}MistakesPanel.vue`)
const dialog = read(`${consoleDir}MistakeDialog.vue`)
const stage = read(`${consoleDir}PhotoStage.vue`)
const picker = read(`${consoleDir}StudentPicker.vue`)
const shell = read('src/ruoyu.common/frontend/shared/components/layout/ConsoleDialog.vue')

const context = vm.createContext({ Date, Math, Intl, URLSearchParams })
function loadModule(file) {
  const exports = {}
  const code = ts.transpileModule(read(file), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  const resolve = id => loadModule(id.startsWith('@shared/')
    ? `src/ruoyu.common/frontend/shared/${id.slice(8)}.ts`
    : path.join(path.dirname(file), `${id}.ts`))
  vm.runInContext(`(function(exports, require){${code}\n})`, context)(exports, resolve)
  return exports
}
const mistakes = loadModule(`${consoleDir}mistakes.ts`)
const plain = value => JSON.parse(JSON.stringify(value))

const row = {
  id: 'm1', studentId: 's1', studentName: '陈语桐', subject: 1, grade: 7,
  reviewStatus: 1, rootCause: null, images: [], createdAt: null,
}

test('a draft lists only the fields that saving would change', () => {
  const { draftChanges, subjectLabel, gradeLabel } = mistakes
  assert.deepEqual(plain(draftChanges(row, { subject: 1, grade: 7, student: null })), [])
  assert.deepEqual(plain(draftChanges(row, { subject: 2, grade: 8, student: { id: 's2', name: '林悦', grade: 8 } })), [
    { field: '学科', from: subjectLabel(1), to: subjectLabel(2) },
    { field: '年级', from: gradeLabel(7), to: gradeLabel(8) },
    { field: '学生', from: '陈语桐', to: '林悦' },
  ])
  // Picking the student who already owns the item is not a change.
  assert.deepEqual(plain(draftChanges(row, { subject: 1, grade: 7, student: { id: 's1', name: '陈语桐', grade: 7 } })), [])
})

test('the grade grid holds every grade once, by school stage', () => {
  const { GRADES } = loadModule(`${consoleDir}options.ts`)
  const stages = plain(mistakes.GRADE_STAGES)
  assert.deepEqual(stages.map(s => [s.stage, s.grades.map(g => g.short).join('')]), [
    ['小学', '一二三四五六'], ['初中', '一二三'], ['高中', '一二三'],
  ])
  assert.deepEqual(stages.flatMap(s => s.grades.map(g => g.value)), plain(GRADES).map(g => g.value))
})

test('every filter applies at once from the first page', () => {
  assert.match(panel, /applied\[key\] = value\s+void load\(1\)/)
  assert.match(panel, /applied\.student = student\s+void load\(1\)/)
  assert.match(panel, /function clearFilters\(\) \{[\s\S]*?void load\(1\)/)
  assert.match(panel, /query\.set\('studentId', applied\.student\.id\)/)
  assert.match(panel, /for \(const key of \['subject', 'grade', 'reviewStatus'\] as const\) if \(applied\[key\]\) query\.set/)
  assert.doesNotMatch(panel, />\s*查询\s*</)
})

test('a save sends the draft, and a student only when the item moves', () => {
  assert.match(dialog, /api\.put<MistakeRow>\(`\/api\/console\/mistakes\/\$\{row\.id\}`, \{\s+subject: draft\.subject,\s+grade: draft\.grade,\s+\.\.\.\(draft\.student \? \{ studentId: draft\.student\.id \} : \{\}\),/)
  assert.match(dialog, /if \(!row \|\| busy\.value \|\| !changes\.value\.length\) return/)
  // A failure keeps the draft: only the message changes.
  assert.match(dialog, /catch \(e\) \{\s+formError\.value = consoleErrorMessage\(e\)\s+\} finally/)
})

test('unsaved changes stop closing and stepping until the administrator decides', () => {
  assert.match(dialog, /if \(!changes\.value\.length\) \{\s+go\(target\)\s+return\s+\}[\s\S]*?leaving\.value = target/)
  assert.match(dialog, /@close="requestClose"/)
  assert.match(dialog, /requestStep\(-1\)[\s\S]*requestStep\(1\)/)
  assert.match(dialog, /@click="discard">放弃修改</)
  assert.match(dialog, /@click="leaving = null">继续编辑</)
})

test('J and K do not step while the administrator types a name', () => {
  assert.match(dialog, /closest\('input\[type="search"\]'\)\) return\s+const key = event\.key\.toLowerCase\(\)/)
  assert.match(picker, /type="search"/)
  assert.match(dialog, /event\.isComposing/)
})

test('turning a photo only changes how it is viewed', () => {
  assert.match(stage, /title="向右转（只影响查看，不改动照片）"/)
  assert.doesNotMatch(stage, /api\.(put|post)|fetch\(/)
})

test('the console dialog keeps its old layout unless a caller asks for flush or tools', () => {
  assert.match(shell, /closeOnOverlay: false, flush: false/)
  assert.match(shell, /<div v-if="\$slots\.tools" class="cx-dialog-tools"><slot name="tools" \/><\/div>/)
  assert.match(shell, /\.cx-dialog-foot\.is-flush \{\s+flex-wrap: wrap;/)
})

test('subjects take their colours from the shared data-subject rules', () => {
  assert.equal(mistakes.subjectKey(4), 'physics')
  assert.match(panel, /class="ip-subject" :data-subject="subjectKey\(row\.subject\)"/)
  assert.match(dialog, /:data-subject="subjectKey\(s\.value\)"/)
  assert.doesNotMatch(read(`${consoleDir}mistakes.ts`), /--color-accent/)
})

/** Runs the page's own setup code with a stubbed API, so the save-and-next flow is exercised for real. */
function mountPanel(get) {
  const vueRequire = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
  const vue = vueRequire('vue')
  const { parse, compileScript } = vueRequire('@vue/compiler-sfc')
  const { descriptor } = parse(panel)
  const code = ts.transpileModule(compileScript(descriptor, { id: 'mistakes' }).content, {
    compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022, esModuleInterop: true },
  }).outputText
  const exports = {}
  const stub = new Proxy({ __esModule: true }, { get: (target, key) => (key in target ? target[key] : {}) })
  const resolve = id => {
    if (id === 'vue') return { ...vue, onMounted: () => {}, onBeforeUnmount: () => {} }
    if (id === './mistakes' || id === './options') return loadModule(`${consoleDir}${id.slice(2)}.ts`)
    if (id.endsWith('consoleApi')) return { consoleErrorMessage: e => e.message }
    return stub
  }
  new Function('exports', 'require', 'window', code)(exports, resolve, { scrollTo() {} })
  const state = exports.default.setup({ api: { get } }, { expose() {}, emit() {}, attrs: {}, slots: {} })
  const read = key => vue.unref(state[key])
  return { state, read }
}
const items = (...ids) => ids.map(id => ({ ...row, id }))
const pageOf = (list, page = 1, total = list.length) => ({ items: list, total, page, pageSize: 20 })

test('saving an item that leaves the filter opens the one that took its place', async () => {
  let list = items('a', 'b', 'c')
  const { state, read } = mountPanel(async () => pageOf(list))
  await state.load(1)
  state.open(read('page').items[0])
  list = items('b', 'c')
  await state.onSaved({ ...row, id: 'a', subject: 4 }, true)
  assert.equal(read('opened').id, 'b')
  assert.equal(read('savedNote'), '上一道已保存：学科改为物理')
})

test('saving the last item of a page goes on to the next page', async () => {
  const first = items(...Array.from({ length: 20 }, (_, i) => `p${i}`))
  const { state, read } = mountPanel(async url => (/[?&]page=2&/.test(url) ? pageOf(items('q'), 2, 21) : pageOf(first.slice(), 1, 21)))
  await state.load(1)
  state.open(read('page').items[19])
  await state.onSaved({ ...first[19], grade: 8 }, true)
  assert.equal(read('opened').id, 'q')
  assert.equal(read('position'), 21)
})

test('closing during the reload keeps the dialog closed and still confirms the save', async () => {
  let release
  let calls = 0
  const { state, read } = mountPanel(() => (++calls === 1 ? Promise.resolve(pageOf(items('a', 'b'))) : new Promise(resolve => { release = resolve })))
  await state.load(1)
  state.open(read('page').items[0])
  const saving = state.onSaved({ ...row, id: 'a', subject: 4 }, true)
  state.opened.value = null
  release(pageOf(items('a', 'b')))
  await saving
  assert.equal(read('opened'), null)
  assert.equal(read('notice'), '已保存：学科改为物理')
})

test('a failed step says so in the dialog and clears once stepping works again', async () => {
  const first = items(...Array.from({ length: 20 }, (_, i) => `p${i}`))
  let fail = true
  const { state, read } = mountPanel(async url => {
    if (!/[?&]page=2&/.test(url)) return pageOf(first.slice(), 1, 21)
    if (fail) throw new Error('错题服务暂时不可用')
    return pageOf(items('q'), 2, 21)
  })
  await state.load(1)
  state.open(read('page').items[19])
  await state.step(1)
  assert.equal(read('opened').id, 'p19')
  assert.equal(read('stepError'), '错题服务暂时不可用')
  fail = false
  await state.step(1)
  assert.equal(read('opened').id, 'q')
  assert.equal(read('stepError'), '')
})
