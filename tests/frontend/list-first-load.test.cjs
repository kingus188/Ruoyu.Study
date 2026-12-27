// Lists in both portals open on their loading state, not on an empty one: the first read starts before
// the first render, totals read as unknown until it lands, and the exam archive loads into row placeholders.
const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')

const root = path.resolve(__dirname, '../..')
const read = file => fs.readFileSync(path.join(root, file), 'utf8')
const parts = file => { const source = read(file); return { template: source.split('<script')[0], script: source.split('<script')[1].split('</script>')[0], style: source.split('<style')[1] ?? '' } }

for (const file of ['src/teacher_portal/frontend/src/components/RecordList.vue', 'src/user_portal/frontend/src/components/RecordList.vue']) {
  test(`${file.split('/src/')[1]} starts its first read before the first render`, () => {
    const { template, script } = parts(file)
    assert.match(script, /onBeforeMount\(\(\) => \{[^}]*void load(Records|Archive)\(\)/s, 'the first read is started from onBeforeMount')
    assert.doesNotMatch(script, /onMounted\(\(\) => \{[^}]*loadRecords\(/s, 'onMounted no longer starts it after an empty first paint')
    assert.match(script, /const countsUnknown = computed\(\(\) => recordList\.value\.length === 0 && \(isLoading\.value \|\| !!listError\.value\)\)/)
    assert.match(template, /countsUnknown \? '–' : totalCount/, 'the total reads as unknown while pending or after a failed read')
  })
}

test('the teacher homework filter keeps blank count pills while the first page loads and a dash after a failed read', () => {
  const { template } = parts('src/teacher_portal/frontend/src/components/RecordList.vue')
  assert.match(template, /<span class="ip-tab-count"[^>]*>\{\{ !tabsUnknown \? filter\.count : listError \|\| practiceOnly \? '–' : '' \}\}<\/span>/)
})

test('the student archive counts as loading from before its open-subject read', () => {
  const { script } = parts('src/user_portal/frontend/src/components/RecordList.vue')
  assert.doesNotMatch(script, /loadOpenSubjects\(\)\.then\(/, 'no gap between the subject read and the records read')
  assert.match(script, /async function loadArchive\(\) \{\s*cancelList\(\)\s*listRequest = new AbortController\(\)\s*const version = listVersion\s*isLoading\.value = true\s*try \{\s*(if \(!props\.examId\) )?await loadOpenSubjects\(listRequest\.signal\)/)
})

test('the exam archive loads into row placeholders with its upload slot already present', () => {
  const { template, script } = parts('src/ruoyu.common/frontend/shared/components/data/ExamBrowser.vue')
  assert.match(template, /<SkeletonCard v-if="!rows\.length && loading" variant="homework-rows" :count="3" \/>/)
  assert.match(template, /<p v-if="loading && rows\.length" class="hint ip-loading" role="status"/)
  assert.match(script, /onBeforeMount\(\(\) => void list\(\)\)/)
  assert.ok(template.includes('<slot name="upload" />'))
})
