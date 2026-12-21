const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const ts = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))('typescript')
const read = file => fs.readFileSync(path.join(root, file), 'utf8')
const panel = read('src/teacher_portal/frontend/src/console/TeachersPanel.vue')

function loadLists() {
  const exports = {}
  const code = ts.transpileModule(read('src/ruoyu.common/frontend/shared/utils/consoleLists.ts'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext(`(function(exports){${code}\n})`, vm.createContext({ Date, Math }))(exports)
  return exports
}

test('mobile numbers read in 3-4-4 groups and other numbers stay as stored', () => {
  const { formatPhone } = loadLists()
  assert.equal(formatPhone('13800000001'), '138 0000 0001')
  assert.equal(formatPhone('02012345678'), '02012345678')
  assert.equal(formatPhone('+8613800000001'), '+8613800000001')
  assert.equal(formatPhone(''), '')
})

test('the teachers page searches as the administrator types and filters by subject with chips', () => {
  assert.match(panel, /watch\(\(\) => filters\.keyword,[\s\S]*?setTimeout\(search, SEARCH_DELAY\)/)
  assert.match(panel, /@keydown\.esc="clearKeyword"/)
  assert.match(panel, /aria-keyshortcuts="\/"/)
  // One chip per subject plus 全部; the pressed chip is the applied subject, which a click applies at once.
  assert.match(panel, /:aria-pressed="applied\.subject === 0" @click="pickSubject\(0\)"/)
  assert.match(panel, /v-for="s in SUBJECTS"[\s\S]*?:aria-pressed="applied\.subject === s\.value"[\s\S]*?@click="pickSubject\(s\.value\)"/)
  assert.match(panel, /function pickSubject\(value: number\) \{[\s\S]*?applied\.subject = value\s+search\(\)/)
  assert.match(panel, /if \(applied\.subject\) query\.set\('subject', String\(applied\.subject\)\)/)
  // Paging keeps to the applied filters and uses the shared numbered pager.
  assert.match(panel, /<ConsolePager[\s\S]*?:page-size="PAGE_SIZE"[\s\S]*?@go="load"/)
})

test('student access is a switch that confirms before it changes anything', () => {
  assert.match(panel, /role="switch"\s+:aria-checked="row\.studentPortalEnabled"/)
  assert.match(panel, /:aria-label="`学生端权限：\$\{row\.studentPortalEnabled \? '已开通' : '未开通'\}，点击更改`"/)
  assert.match(panel, /:disabled="!row\.userId \|\| saving"\s+:aria-label="`学生端权限/)
  // The switch only opens the confirmation; the PUT happens from its primary button.
  assert.match(panel, /@click="accessRow = row"/)
  assert.match(panel, /@click="saveStudentAccess">/)
  assert.match(panel, /student-access`, \{ enabled: !row\.studentPortalEnabled \}\)/)
})

test('subjects are edited on the shared grid, with the change listed before saving', () => {
  assert.match(panel, /<SubjectPicker v-model="adding\.subjects" :options="SUBJECTS"/)
  assert.match(panel, /:baseline="editing\.row\.subjects"[\s\S]*?added-label="新增"\s+removed-label="不再负责"/)
  assert.match(panel, /:disabled="saving \|\| !subjectsChanged" @click="saveSubjects"/)
  // A teacher record with no account can only be removed: no subject editor, no access switch.
  assert.match(panel, /<button\s+v-if="row\.userId"\s+type="button"\s+class="subject-strip"/)
  assert.match(panel, /function openSubjects\(row: TeacherRow\) \{\s+if \(!row\.userId\) return/)
  assert.match(panel, /row\.userId \? `\/api\/console\/teachers\/\$\{row\.userId\}` : `\/api\/console\/teachers\/by-phone\/\$\{row\.phone\}`/)
})

test('every row action names its teacher and confirmations appear as a toast', () => {
  for (const label of ['`修改 ${nameOf(row)} 的负责学科（${subjectSummary(row.subjects)}）`', '`修改 ${nameOf(row)} 的负责学科`', '`移除教师 ${nameOf(row)}`']) {
    assert.ok(panel.includes(`:aria-label="${label}"`), label)
  }
  assert.match(panel, /<ConsoleToast v-model="notice" \/>/)
  assert.doesNotMatch(panel, /cx-alert-ok/)
})
