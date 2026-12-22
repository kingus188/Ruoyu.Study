// Waiting reads: a text line carries the shared ring, a card or page keeps its proportions, an unknown number is one quiet dash.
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

for (const file of [
  shared + 'data/VocabularyNotebook.vue', shared + 'data/VocabularyScopeBooks.vue', shared + 'data/VocabularyWordFamily.vue',
  shared + 'data/EmendaWorkspace.vue', shared + 'data/ExamBrowser.vue', shared + 'practice/PracticeBook.vue',
  student + 'StudentNotebook.vue', student + 'BookScreening.vue', student + 'VocabularyPlans.vue', student + 'VocabularyLearning.vue',
  teacher + 'VocabularyCheckInMonth.vue', teacher + 'VocabularyWordList.vue', teacher + 'CreateTaskModal.vue',
]) test(`${path.basename(file)} marks its waiting line with the shared ring`, () => {
  assert.match(template(file), /ip-loading/)
  assert.doesNotMatch(read(file), /\.loading::before/, 'no local spinner beside the shared one')
})

test('the class board waits in the outline of its summary and roster', () => {
  const board = template(teacher + 'DailyBoard.vue')
  assert.match(board, /<template v-if="loading && !hasRows">\s*<p class="dz-spoken" role="status">正在读取全班情况…<\/p>/)
  assert.match(board, /class="dz-hero dz-waiting" aria-hidden="true"/)
  assert.match(board, /class="roster dz-waiting"[^>]*aria-hidden="true"/)
})

test('the task card waits with its own title, and only while there is nothing to show', () => {
  const card = template(student + 'VocabularyLearning.vue')
  assert.match(card, /v-if="loading && !today && !noPlan" class="card progress is-waiting" aria-hidden="true"/)
  assert.match(card, /'is-spoken': !today && !noPlan \}" role="status">正在读取…/)
})

test('an unknown check-in number is a quiet dash, never a zero', () => {
  for (const file of [shared + 'data/ListeningCalendar.vue', student + 'VocabularyCheckIns.vue'])
    assert.match(template(file), /<b v-else class="ip-unknown">–<\/b>/)
})

test('the tutor history offers to read the list again after a failure', () => {
  assert.match(template(student + 'AiTutor.vue'), /v-if="historyError" class="ip-alert" role="alert">\{\{ historyError \}\} <button type="button" :disabled="!!historyAction" @click="refreshHistory">/)
})
