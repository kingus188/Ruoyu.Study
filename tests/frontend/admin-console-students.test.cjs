const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const ts = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))('typescript')
const consoleDir = path.join(root, 'src/user_portal/frontend/src/console')
const sharedDir = path.join(root, 'src/ruoyu.common/frontend/shared')
const read = name => fs.readFileSync(path.join(consoleDir, name), 'utf8')
const readShared = name => fs.readFileSync(path.join(sharedDir, name), 'utf8')

function run(source, modules = {}) {
  const exports = {}
  const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext(`(function(exports, require){${code}\n})`, vm.createContext({ Date, Math }))(exports, name => modules[name] ?? {})
  return exports
}

// Execute the actual helpers: students.ts re-exports the shared console list helpers.
function load() {
  const lists = run(readShared('utils/consoleLists.ts'))
  return run(read('students.ts'), { '@shared/utils/consoleLists': lists })
}

test('the subject grid uses one glyph per subject, with the usual short names', () => {
  const { subjectGlyph } = load()
  assert.deepEqual(['语文', '数学', '历史', '政治', '道德与法治', '生物'].map(subjectGlyph), ['语', '数', '史', '政', '道', '生'])
})

test('grade labels split into stage and year, and other labels stay whole', () => {
  const { gradeParts } = load()
  assert.deepEqual({ ...gradeParts('小学三年级') }, { stage: '小学', year: '三年级' })
  assert.deepEqual({ ...gradeParts('高中一年级') }, { stage: '高中', year: '一年级' })
  assert.deepEqual({ ...gradeParts('#7') }, { stage: '', year: '#7' })
})

test('creation dates read as Beijing calendar days ago', () => {
  const { relativeDay } = load()
  const now = Date.UTC(2026, 11, 19, 3, 0) // 11:00 in Beijing
  const at = (y, m, d, h = 0) => Date.UTC(y, m, d, h) / 1000
  assert.equal(relativeDay(at(2026, 11, 18, 17), now), '今天') // 01:00 on the 19th in Beijing
  assert.equal(relativeDay(at(2026, 11, 18, 15), now), '昨天') // 23:00 on the 18th in Beijing
  assert.equal(relativeDay(at(2026, 11, 10), now), '9 天前')
  assert.equal(relativeDay(at(2026, 9, 1), now), '2 个月前')
  assert.equal(relativeDay(at(2024, 11, 1), now), '2 年前')
  assert.equal(relativeDay(0, now), '')
})

test('the pager lists every page when there are few, and keeps the ends and neighbours otherwise', () => {
  const { pageWindow } = load()
  const pages = (current, count) => [...pageWindow(current, count)]
  assert.deepEqual(pages(1, 1), [1])
  assert.deepEqual(pages(3, 7), [1, 2, 3, 4, 5, 6, 7])
  assert.deepEqual(pages(1, 12), [1, 2, 3, 4, 0, 12])
  assert.deepEqual(pages(6, 12), [1, 0, 5, 6, 7, 0, 12])
  assert.deepEqual(pages(12, 12), [1, 0, 9, 10, 11, 12])
})

test('picked subjects follow the options order and keep subjects the options do not list', () => {
  const { orderSubjects } = load()
  const options = [{ value: 1, label: '语文' }, { value: 2, label: '数学' }, { value: 3, label: '英语' }]
  assert.deepEqual([...orderSubjects([3, 1], options)], [1, 3])
  assert.deepEqual([...orderSubjects([9, 2, 9], options)], [2, 9])
  assert.deepEqual([...orderSubjects([], options)], [])
})

test('the students page searches as the administrator types and lists subject changes before saving', () => {
  const panel = read('StudentsPanel.vue')
  assert.match(panel, /watch\(\(\) => filters\.name,[\s\S]*?setTimeout\(search, SEARCH_DELAY\)/)
  assert.match(panel, /:baseline="subjectsFor\.row\.openSubjects"/)
  assert.match(panel, /:disabled="saving \|\| !subjectsChanged" @click="saveSubjects"/)
  // Every row action names its student for screen readers, including the icon-only delete.
  for (const label of ['`编辑 ${row.name}`', '`${row.name} 的登录账户`', '`删除 ${row.name}`', '`修改 ${row.name} 的开放学科（${subjectSummary(row.openSubjects)}）`']) {
    assert.ok(panel.includes(`:aria-label="${label}"`), label)
  }
  // A create whose subjects failed stays on the page as a warning instead of a passing toast.
  assert.match(panel, /if \(created\.subjectsSaved\) return[\s\S]*?warning\.value = `已新建/)
  assert.match(panel, /<div v-if="warning" class="cx-alert cx-alert-warn/)
  const picker = readShared('components/console/SubjectPicker.vue')
  assert.match(picker, /\{\{ addedLabel \}\} \{\{ opened\.join\('、'\) \}\}/)
  assert.match(picker, /\{\{ removedLabel \}\} \{\{ closed\.join\('、'\) \}\}/)
  // Students' subjects open and close unless a page names the change otherwise.
  assert.match(picker, /addedLabel: '新开放', removedLabel: '将关闭'/)
})
