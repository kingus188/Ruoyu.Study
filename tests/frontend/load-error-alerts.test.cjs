// A read that fails says so in one shared alert (ink-paper.css `.ip-alert`: icon, message, retry at the line end),
// and nothing around it contradicts the failure: no empty state, no zero total, no "loading" line.
const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')

const root = path.resolve(__dirname, '../..')
const read = file => fs.readFileSync(path.join(root, file), 'utf8')
const parts = file => { const source = read(file); return { template: source.split('<script')[0], style: source.split('<style')[1] ?? '' } }
// Alerts that carry a retry button are read failures; validation hints without one keep their own look.
const alerts = template => [...template.matchAll(/(<(p|div)\b[^>]*role="alert"[^>]*>)([\s\S]*?)<\/\2>/g)]
  .filter(match => match[3].includes('<button')).map(match => match[1])

// Page and panel reads that offer a retry.
const readers = {
  'src/user_portal/frontend/src/components/HomeworkList.vue': ['homework-error'],
  'src/user_portal/frontend/src/components/RecordList.vue': [],
  'src/ruoyu.common/frontend/shared/components/data/ExamBrowser.vue': [],
  'src/user_portal/frontend/src/components/VocabularyCheckIns.vue': [],
  'src/user_portal/frontend/src/components/VocabularyLearning.vue': ['message error'],
  'src/user_portal/frontend/src/components/VocabularyPlans.vue': ['message error'],
  'src/user_portal/frontend/src/components/VocabularyStats.vue': [],
  'src/user_portal/frontend/src/components/StudentNotebook.vue': [],
  'src/user_portal/frontend/src/components/TextbookAudio.vue': ['audio-error'],
  'src/teacher_portal/frontend/src/components/RecordList.vue': [],
  'src/teacher_portal/frontend/src/components/DailyBoard.vue': [],
  'src/teacher_portal/frontend/src/components/VocabularyErrorProne.vue': ['read-error'],
  'src/teacher_portal/frontend/src/components/VocabularyWordList.vue': ['word-error'],
  'src/teacher_portal/frontend/src/components/VocabularyCheckInMonth.vue': [],
}

for (const [file, retired] of Object.entries(readers)) {
  test(`${file.split('/src/')[1] ?? path.basename(file)} reports a failed read with the shared alert`, () => {
    const { template, style } = parts(file)
    const found = alerts(template)
    assert.ok(found.length, 'the component has a read alert')
    for (const alert of found) assert.match(alert, /class="ip-alert( [\w-]+)?"/, `${alert} uses the shared alert`)
    for (const name of retired) {
      assert.doesNotMatch(template, new RegExp(`class="${name}"`), `${name} is retired from the template`)
      assert.doesNotMatch(style, new RegExp(`\\.${name.replace(' ', '\\.')}\\s*\\{`), `${name} is retired from the styles`)
    }
    assert.doesNotMatch(template, /class="ip-alert[^"]*"[^>]*>[^<]*(<span[^>]*>[^<]*<\/span>|<template[^>]*>[^<]*<\/template>)?[^<]*<button[^>]*class="(link|secondary)"/, 'the retry button takes the shared look')
  })
}

test('the shared alert button outranks a component\'s own bare button rule', () => {
  const css = read('src/ruoyu.common/frontend/shared/styles/ink-paper.css')
  assert.match(css, /\.ip-alert\.ip-alert > button \{/)
  assert.match(css, /\.ip-alert\.ip-alert > button:disabled \{/)
  assert.doesNotMatch(css, /^\.ip-alert > button/m, 'no single-class rule a scoped `button {}` could override')
})

test('the student lists never show an empty state under a failed read', () => {
  const { template } = parts('src/user_portal/frontend/src/components/RecordList.vue')
  assert.match(template, /<EmptyState v-else-if="props\.compactEmpty && displayRecords\.length === 0 && !listError"/, 'the compact empty line waits for a good read')
  assert.match(template, /v-else-if="displayRecords\.length === 0 && !listError"/, 'the empty state waits for a good read')
  assert.match(template, /<TransitionGroup\s+v-else-if="displayRecords\.length"/, 'a failed empty read renders nothing below the alert')
})

test('the student check-in strip stops saying it is loading once the read has failed', () => {
  const { template } = parts('src/user_portal/frontend/src/components/VocabularyCheckIns.vue')
  assert.match(template, /weekError \? '暂时读不到打卡记录' : '正在加载打卡记录…'/)
})

test('the error-prone statistics only mention stale data when some is on screen', () => {
  const source = read('src/user_portal/frontend/src/composables/useVocabularyStats.ts')
  assert.match(source, /errorProne\.value \? '易错词统计暂时不可用，请重试；已显示的数据未刷新' : '易错词统计暂时不可用，请重试'/)
})
