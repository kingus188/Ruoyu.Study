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
  assert.match(assignStateMessage('not_authorized', 'authentication_required'), /身份信任配置/)
  assert.match(assignStateMessage('not_authorized', null), /AdminAudience/)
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
