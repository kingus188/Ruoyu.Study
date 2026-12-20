const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const ts = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))('typescript')
const file = path.join(root, 'src/user_portal/frontend/src/console/uploads.ts')

// Execute the actual console module.
function load() {
  const exports = {}
  const ctx = vm.createContext({ Date, Number, encodeURIComponent })
  const code = ts.transpileModule(fs.readFileSync(file, 'utf8'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext(`(function(exports){${code}\n})`, ctx)(exports)
  return exports
}

test('the grid loads medium thumbnails and the link opens the original', () => {
  const { imageUrl } = load()
  assert.equal(imageUrl('uploads/a b.jpg'), '/api/image?path=uploads%2Fa%20b.jpg&size=medium')
  assert.equal(imageUrl('uploads/a.jpg', true), '/api/image?path=uploads%2Fa.jpg&size=full')
})

test('only mistake photos can be assigned', () => {
  const { isMistakeImage } = load()
  assert.equal(isMistakeImage({ index: 0, path: 'p', type: 'Mistake' }), true)
  assert.equal(isMistakeImage({ index: 0, path: 'p', type: 'answer' }), false)
})

test('group outcomes name their cause', () => {
  const { assignStateMessage } = load()
  assert.match(assignStateMessage('not_authorized'), /Emenda 的 API key/)
  assert.equal(assignStateMessage('rejected', 'student_conflict'), '这条记录不属于该学生')
  assert.match(assignStateMessage('rejected', 'something_new'), /something_new/)
  assert.match(assignStateMessage('unavailable'), /稍后重试/)
  assert.equal(assignStateMessage(undefined), '')
})

test('upload times are shown in Beijing time', () => {
  const { formatDateTime } = load()
  assert.equal(formatDateTime('2026-11-05T18:10:00Z'), '2026-11-06 02:10')
  assert.equal(formatDateTime(null), '—')
  assert.equal(formatDateTime('not a date'), 'not a date')
})

test('list times read as today, yesterday, this year or an older date, in Beijing time', () => {
  const { shortDateTime } = load()
  const now = Date.parse('2026-12-20T04:00:00Z') // 12:00 in Beijing
  assert.equal(shortDateTime('2026-12-20T01:05:00Z', now), '今天 09:05')
  assert.equal(shortDateTime('2026-12-19T16:05:00Z', now), '今天 00:05', 'past midnight in Beijing is already today')
  assert.equal(shortDateTime('2026-12-19T15:59:00Z', now), '昨天 23:59')
  assert.equal(shortDateTime('2026-12-19T08:15:00Z', now), '昨天 16:15')
  assert.equal(shortDateTime('2026-03-02T00:00:00Z', now), '03-02 08:00')
  assert.equal(shortDateTime('2025-12-30T00:00:00Z', now), '2025-12-30')
  assert.equal(shortDateTime(null, now), '—')
})

test('an image belongs to one group at most, numbered from 1', () => {
  const { groupOfImages } = load()
  const owners = groupOfImages([{ imageIndices: [0, 1] }, { imageIndices: [3, 1] }])
  assert.deepEqual([...owners.entries()].map(entry => [...entry]), [[0, 1], [1, 1], [3, 2]])
})

test('shift-click covers both ends in either direction, and positions read as runs', () => {
  const { positionsBetween, positionRuns } = load()
  assert.deepEqual([...positionsBetween(4, 1)], [1, 2, 3, 4])
  assert.deepEqual([...positionsBetween(2, 2)], [2])
  assert.equal(positionRuns([5, 1, 2, 3, 7, 8]), '1–3、5、7、8')
  assert.equal(positionRuns([2]), '2')
})

const read = rel => fs.readFileSync(path.join(root, rel), 'utf8')

test('the record dialog keeps grouped images out of new groups and guards unsent groups', () => {
  const source = read('src/user_portal/frontend/src/console/UploadDetailDialog.vue')
  assert.match(source, /const selectable = \(image: ConsoleUploadImage\) => isMistakeImage\(image\) && !owners\.value\.has\(image\.index\)/)
  // Groups created on an earlier content revision no longer lock the positions they used.
  assert.match(source, /staleGroups\.value = new Set\(groups\.value\.map\(g => g\.requestKey\)\)/)
  assert.match(source, /staleGroups\.value\.has\(g\.requestKey\) \? \{ imageIndices: \[\] \} : g/)
  assert.match(source, /if \(pending\.value\.length > 0\) confirmingClose\.value = true/)
  assert.match(source, /title="放弃未提交的分组？"/)
  // Esc in the enlarged image goes back to the record instead of closing it.
  assert.match(source, /if \(event\.key === 'Escape'\) closeViewer\(\)[\s\S]*?event\.stopPropagation\(\)/)
  assert.match(source, /window\.addEventListener\('keydown', onViewerKey, true\)/)
})

test('the list filters by a student picked by name, and toasts only what the closed record cannot say', () => {
  const source = read('src/user_portal/frontend/src/console/UploadsPanel.vue')
  assert.match(source, /`\/api\/console\/students\?\$\{params\}`/)
  assert.match(source, /if \(STUDENT_ID\.test\(text\)\) \{\s*applyStudent\(text\.toLowerCase\(\), ''\)/)
  assert.match(source, /if \(closed\) \{\s*notice\.value = message/)
})
