// Display details both portals share: part headings, open-paper pages, two-line row titles and one word for a retry.
const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')

const root = path.resolve(__dirname, '../..')
const read = file => fs.readFileSync(path.join(root, file), 'utf8')
const template = file => read(file).split('<script')[0]
const shared = 'src/ruoyu.common/frontend/shared/components/'
const student = 'src/user_portal/frontend/src/components/'
const teacher = 'src/teacher_portal/frontend/src/components/'

test('the parts of a dialog or detail view share the group heading', () => {
  const parts = {
    [student + 'HomeworkDetail.vue']: ['打卡日历', '作业要求', '我的提交'],
    [shared + 'data/HomeworkAttachments.vue']: ['附件', '相关链接'],
    [student + 'TextbookAudio.vue']: ['选择教材', '选择单元'],
    [teacher + 'NormalHomeworkReviewModal.vue']: ['作业要求', '学生提交', '评语'],
    [teacher + 'TaskProgressModal.vue']: ['学生', '打卡日历', '打卡要求'],
    [shared + 'data/AnalysisReports.vue']: ['主要发现', '本版资料'],
  }
  for (const [file, names] of Object.entries(parts))
    for (const name of names) assert.match(template(file), new RegExp(`<h3 class="ip-group-title[^"]*">${name}<`), `${name} in ${path.basename(file)}`)
})

test('an open paper or report replaces the collection heading', () => {
  const header = read(shared + 'data/CollectionHeader.vue')
  for (const [section, page] of [['exams', 'exams'], ['reports', 'analysis-archive']]) {
    assert.ok(header.includes(`.collection-header[data-section="${section}"]:has(+ .${page} > .topline)`), `${section} hides the heading`)
    assert.ok(header.includes(`.portal-view:has(> .collection-header[data-section="${section}"] + .${page} > .topline)`), `${section} sits flush at the top`)
  }
  assert.match(template(shared + 'data/AnalysisReports.vue'), /class="ip-page analysis-archive"[\s\S]*<div class="topline"/)
})

test('recording a score shares the row of paper actions', () => {
  assert.match(template(shared + 'data/ExamBrowser.vue'), /#actions>\s*<TeacherExamScore/)
  assert.match(template(shared + 'data/ExamGallery.vue'), /class="annotation-actions">\s*<slot name="actions" \/>/)
})

test('a row title takes two lines on a phone', () => {
  for (const [file, title] of [
    [student + 'HomeworkCard.vue', '\\.hw-title'], [teacher + 'HomeworkCard.vue', '\\.hw-title'],
    [shared + 'practice/PracticeCard.vue', '\\.is-student \\.row-title'], [shared + 'practice/PracticeCard.vue', '\\.is-teacher \\.row-title'],
    [shared + 'data/ExamBrowser.vue', '\\.summary strong'],
  ]) assert.match(read(file), new RegExp(`\\n  ${title} \\{[^}]*-webkit-line-clamp: 2;[^}]*white-space: normal;`), `${title} in ${path.basename(file)}`)
})

test('every read alert offers the same word', () => {
  for (const dir of [student, teacher, shared + 'data/'])
    for (const name of fs.readdirSync(path.join(root, dir)).filter(name => name.endsWith('.vue')))
      for (const [, , body] of template(dir + name).matchAll(/<(p|div)\b[^>]*class="ip-alert[^>]*>([\s\S]*?)<\/\1>/g))
        assert.doesNotMatch(body, />\s*(重新加载|重新读取|重试(作业|列表|目录|概览|易错词))\s*<\/button>/, `${name}: ${body.trim().slice(0, 80)}`)
})

test('the re-practice feed says whether its rows are known', async () => {
  const frontend = path.join(root, 'src/user_portal/frontend')
  const vue = require(path.join(frontend, 'node_modules/vue'))
  const ts = require(path.join(frontend, 'node_modules/typescript'))
  const { outputText } = ts.transpileModule(read(shared + 'practice/feed.ts'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } })
  const student = vue.ref()
  const listeners = {}
  let provided, answer
  const module = { exports: {} }
  const window = { addEventListener: (name, run) => { listeners[name] = run }, removeEventListener() {} }
  const practice = { changed() {}, filters: new Map(), request: () => answer() }
  new Function('require', 'module', 'exports', 'window', 'document', 'setInterval', 'clearInterval', outputText)(
    name => name === 'vue' ? { ...vue, provide: (key, value) => { provided = value }, onBeforeUnmount() {} } : practice,
    module, module.exports, window, { hidden: false }, () => 0, () => {})
  const settle = () => new Promise(resolve => setImmediate(resolve))

  module.exports.providePractice(() => student.value, async () => {})
  assert.equal(provided.state.value, 'ready', 'without a student nothing is on its way')
  answer = async () => [{ id: 'p', todo: true }]
  student.value = 'student-a'
  assert.equal(provided.state.value, 'loading')
  await settle()
  assert.deepEqual([provided.state.value, provided.rows.value.length], ['ready', 1])
  answer = async () => { throw new Error('down') }
  listeners.focus(); await settle()
  assert.deepEqual([provided.state.value, provided.rows.value.length], ['failed', 0])
  answer = async () => []
  listeners['practice-change'](); await settle()
  assert.equal(provided.state.value, 'ready', 'a retry clears the failure')
  student.value = undefined
  assert.equal(provided.state.value, 'ready')
})
