// Exam archive display rules: the score split, month grouping, weekdays and the analysis chip and note.
// Loads the real utils/examArchive.ts and checks how ExamArchive.vue lays out the score and analysis.
const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')

const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/user_portal/frontend')
const ts = createRequire(path.join(frontend, 'package.json'))('typescript')
const source = fs.readFileSync(path.join(frontend, 'src/utils/examArchive.ts'), 'utf8')
const rules = {}
vm.runInNewContext(ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText, { exports: rules, Date })
const { scoreParts, scoreText, groupByMonth, weekday, analysisLabel, analysisNote } = rules
const component = fs.readFileSync(path.join(frontend, 'src/components/ExamArchive.vue'), 'utf8')
const template = component.split('<script')[0]
const style = component.split('<style')[1]

test('the score splits into a figure, its full marks and a share of them', () => {
  assert.deepEqual({ ...scoreParts({ score: 92.5, maxScore: 120 }) }, { value: '92.5', rest: '/ 120', share: 92.5 / 120 })
  assert.deepEqual({ ...scoreParts({ score: 88, maxScore: null }) }, { value: '88', rest: '分', share: null })
  assert.equal(scoreParts({ score: 130, maxScore: 120 }).share, 1, 'the meter never overflows')
  assert.equal(scoreParts({ score: 5, maxScore: 0 }).share, null, 'no share without positive full marks')
  for (const maxScore of [100, null]) {
    assert.deepEqual({ ...scoreParts({ score: null, maxScore }) }, { value: null, rest: '成绩待补', share: null }, 'a bare 满分 never reads as a result')
  }
  assert.equal(scoreText({ score: 92.5, maxScore: 120 }), '92.5 / 120 分')
  assert.equal(scoreText({ score: null, maxScore: 100 }), '满分 100 分')
})

test('exams group by consecutive month, undated ones under 考试日期待补', () => {
  const groups = groupByMonth([{ examDate: '2026-12-08' }, { examDate: '2026-12-03' }, { examDate: '2026-11-21' }, { examDate: null }])
  assert.deepEqual(JSON.parse(JSON.stringify(groups.map(g => [g.label, g.items.length]))), [['2026 年 12 月', 2], ['2026 年 11 月', 1], ['考试日期待补', 1]])
  assert.equal(weekday('2026-12-08'), '周二')
  assert.equal(weekday('bad'), '')
})

test('the analysis chip and note follow the analysis state', () => {
  assert.equal(analysisLabel('', false), '待分析')
  assert.equal(analysisLabel('waiting', true), '待分析')
  assert.equal(analysisLabel('processing', true), '分析中')
  assert.equal(analysisLabel('ready', true), '已完成')
  assert.equal(analysisLabel('failed', true), '分析失败')
  assert.equal(analysisLabel('closed', true), '已结束')
  assert.equal(analysisLabel('', true), '', 'no chip while the first read is pending')
  assert.match(analysisNote('ready'), /核对后收录到错题本/)
  assert.equal(analysisNote('closed'), '上传记录已结束或已移除。')
  assert.equal(analysisNote('closed', true), '本卷已核对。')
  assert.equal(analysisNote('closed', false), '任务在核对完成前已移除。')
  assert.equal(analysisNote('waiting'), '')
})

test('the detail keeps the score text whole and the analysis sentence as the live status', () => {
  assert.match(template, /<strong class="score-figure"[^>]*><b v-if="selected\.score != null">\{\{ selected\.score \}\}<\/b>\{\{ selected\.score != null \? ' ' \+/, 'the figure and its unit read as one phrase, e.g. “92.5 / 120 分”')
  assert.match(template, /<dl v-if="analysisCounts" class="analysis-counts" aria-hidden="true">/)
  assert.match(template, /<p role="status" :class="analysisCounts \? 'visually-hidden' : 'analysis-copy'">/, 'screen readers still hear the full result sentence')
  assert.match(style, /\.detail-side \{\s*order: -1;/, 'phones read the score and the analysis before the pages')
  assert.match(style, /@container \(min-width: 660px\) \{[\s\S]*?\.detail-side \{[^}]*position: sticky;/, 'wide screens keep them beside the pages')
})

test('the photo picker takes dropped files and each page opens a preview', () => {
  assert.match(template, /@drop\.prevent="drop"/)
  assert.match(template, /:aria-label="'放大查看第 ' \+ \(i \+ 1\) \+ ' 页'" @click="previewPhoto\(i\)"/)
  assert.match(component, /function drop\(event: DragEvent\) \{\s*dragging\.value = false\s*if \(!busy\.value\) addPhotos/)
})

test('the page zoom works like the other galleries: every page, a counter, swipes and 查看原图', () => {
  assert.match(template, /<ImagePreview v-model:visible="zoom" v-model:index="zoomIndex" gallery-gestures :image-urls="pageUrls" :original-urls="originalUrls"\s+:load-original="loadOriginalPage" :initial-index="zoomIndex" \/>/)
  assert.match(component, /function openZoom\(\) \{\s*zoomIndex\.value = position\.value - 1\s*zoom\.value = true\s*\}/, 'the zoom opens at once on the page in view')
  assert.match(component, /watch\(zoomIndex, index => \{[\s\S]*?position\.value = index \+ 1/, 'paging in the zoom moves the viewer with it')
  assert.match(component, /async function loadOriginalPage\(index: number\) \{[\s\S]*?readPage\(index \+ 1\)/, 'the full photo loads only on 查看原图')
  assert.doesNotMatch(template, /class="exams-intro|class="kicker"/, 'no slogan panel above the list')
  assert.match(template, /<img v-image-state :src="imageUrl"/, 'the page tile shimmers and fails calmly like other server images')
})

test('the exam card only creates the analysis task; the learner starts it in 上传记录', () => {
  assert.match(template, /<button\s+v-if="!selected\.analysisJob"\s+type="button"\s+class="primary"\s+:disabled="busy"\s+@click="analyze"\s*>\s*建立错题分析任务\s*<\/button>/, 'the action builds the task and disappears once one exists')
  assert.doesNotMatch(template, /analysisState === 'waiting'/, 'a waiting task offers no start action on the exam card')
  assert.match(component, /result\.status === 'AwaitingStart'\) \{[\s\S]*?错题分析任务已建立，尚未开始。请到「上传记录」点击「分析」开始。/, 'the waiting state points to 上传记录')
  assert.match(template, /\{\{ exam\.analysisJob \? '已建任务' : '待分析' \}\}/, 'the list marks a created task, not a started analysis')
})

test('the linked mistakes open from the analysis card and list below the pages', () => {
  assert.match(template, /<button v-if="selected\.analysisJob" type="button" class="secondary" :aria-expanded="showMistakes"/)
  assert.match(template, /<\/aside>\s*<\/div>\s*<section v-if="showMistakes" class="exam-mistakes"[^>]*>\s*<h3 id="exam-mistakes-heading">本卷错题<\/h3>\s*<RecordList :key="selected\.id" :exam-id="selected\.id"/)
})
