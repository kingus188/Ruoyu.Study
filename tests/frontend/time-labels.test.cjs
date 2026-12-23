// One way to write a moment in both portals: calendar days in local time, 24-hour, no seconds.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')

const root = path.resolve(__dirname, '../..')
const ts = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))('typescript')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')

function load(file, resolve = () => ({})) {
  const exports = {}
  const code = ts.transpileModule(fs.readFileSync(file, 'utf8'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext(`(function(require,exports){${code}\n})`, vm.createContext({ Date, Number, String, Math }))(resolve, exports)
  return exports
}
const dateTime = load(path.join(shared, 'utils/dateTime.ts'))
const { dayLabel, momentLabel, clockLabel, weekdayLabel, exactLabel } = dateTime

const now = new Date(2026, 11, 11, 8, 30) // a Friday morning
const at = (...parts) => new Date(...parts).toISOString()

test('days read as 今天 / 明天 / 昨天, then the date, with the year only outside this year', () => {
  assert.equal(dayLabel(at(2026, 11, 11, 0, 5), now), '今天')
  assert.equal(dayLabel(at(2026, 11, 12, 23, 0), now), '明天')
  assert.equal(dayLabel(at(2026, 11, 10, 23, 0), now), '昨天')
  assert.equal(dayLabel(at(2026, 11, 9, 12), now), '12月9日')
  assert.equal(dayLabel(at(2026, 0, 3, 12), now), '1月3日')
  assert.equal(dayLabel(at(2025, 11, 9, 12), now), '2025年12月9日')
  assert.equal(dayLabel(at(2027, 0, 2, 12), now), '2027年1月2日')
})

test('a day is a calendar day, not the last 24 hours', () => {
  // Last night at 23:00 is under 24 hours before 08:30 today, yet it was yesterday.
  assert.equal(dayLabel(at(2026, 11, 10, 23, 0), now), '昨天')
  assert.equal(momentLabel(at(2026, 11, 10, 23, 0), now), '昨天 23:00')
})

test('moments add a 24-hour clock without seconds', () => {
  assert.equal(momentLabel(at(2026, 11, 11, 15, 38, 22), now), '今天 15:38')
  assert.equal(momentLabel(at(2026, 11, 9, 8, 5), now), '12月9日 08:05')
  assert.equal(momentLabel(new Date(2025, 2, 1, 0, 0), now), '2025年3月1日 00:00')
  assert.equal(clockLabel(at(2026, 11, 11, 7, 4)), '07:04')
})

test('the exact label spells out year, weekday and minute for a tooltip', () => {
  assert.equal(weekdayLabel(at(2026, 11, 11, 12)), '周五')
  assert.equal(weekdayLabel(at(2026, 11, 13, 12)), '周日')
  assert.equal(exactLabel(at(2026, 11, 11, 15, 38, 59)), '2026年12月11日 周五 15:38')
})

test('missing or unreadable values give an empty label', () => {
  for (const value of [null, undefined, '', 'not a date', new Date(NaN)]) {
    assert.equal(dayLabel(value, now), '')
    assert.equal(momentLabel(value, now), '')
    assert.equal(clockLabel(value), '')
    assert.equal(weekdayLabel(value), '')
    assert.equal(exactLabel(value), '')
  }
})

test('record cards and details use the same labels', () => {
  const record = load(path.join(shared, 'utils/record.ts'), name => name === './dateTime' ? dateTime : {})
  const today = new Date(); today.setHours(9, 7, 0, 0)
  assert.equal(record.formatTime(today.toISOString()), '今天')
  assert.equal(record.formatDateTime(today.toISOString()), '今天 09:07')
  assert.equal(record.formatTime(''), '')
})

test('tutor history rows under 今天 and 昨天 show the time alone', () => {
  const text = fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/components/TutorHistory.vue'), 'utf8')
  assert.match(text, /\{\{ historyTime\(group\.label, item\.updatedAt\) \}\}<\/time>/)
  const source = text.match(/const historyTime = [^\n]+/)[0].replace(/^const historyTime = /, '').replace(/\(group: string, value: string\)/, '(group, value)')
  const historyTime = vm.runInNewContext(`(${source})`, { clockLabel, momentLabel })
  const value = new Date(2025, 10, 28, 20, 31, 40).toISOString()
  assert.equal(historyTime('今天', value), '20:31')
  assert.equal(historyTime('昨天', value), '20:31')
  assert.equal(historyTime('更早', value), '2025年11月28日 20:31')
})

test('an upload card clips the separator dot when its time wraps to a new line', () => {
  const text = fs.readFileSync(path.join(shared, 'components/data/UploadRecordCard.vue'), 'utf8')
  const meta = text.match(/\n\.upload-meta \{[^}]*\}/)[0]
  assert.match(meta, /overflow: hidden;/)
  assert.match(text, /\.upload-time::before \{[^}]*left: -6px;/)
})

const sources = dir => fs.readdirSync(dir, { withFileTypes: true }).flatMap(entry => {
  const file = path.join(dir, entry.name)
  if (entry.isDirectory()) return entry.name === 'node_modules' || entry.name === 'console' ? [] : sources(file)
  return /\.(vue|ts)$/.test(entry.name) ? [file] : []
})
const portalFiles = [
  path.join(root, 'src/user_portal/frontend/src'),
  path.join(root, 'src/teacher_portal/frontend/src'),
  shared,
].flatMap(sources)
const rel = file => path.relative(root, file)

test('portal pages format moments through the shared helper, never the browser locale', () => {
  const offenders = portalFiles.filter(file => {
    const text = fs.readFileSync(file, 'utf8')
    return /new Date\([^)]*\)\.toLocale(Date|Time)?String\(|\.toLocaleDateString\(|\bconst dayLabel = \(/.test(text)
  }).map(rel)
  assert.deepEqual(offenders, [])
})

test('every busy label ends with the typographic ellipsis', () => {
  const offenders = portalFiles.flatMap(file => fs.readFileSync(file, 'utf8').split('\n')
    .map((line, i) => /[一-龥]\.\.\.(?=['"<`])/.test(line) ? `${rel(file)}:${i + 1}` : null)
    .filter(Boolean))
  assert.deepEqual(offenders, [])
})

test('time elements beside short labels carry the exact moment as a tooltip', () => {
  const files = {
    'src/ruoyu.common/frontend/shared/components/data/UploadRecordCard.vue': 1,
    'src/ruoyu.common/frontend/shared/components/data/UploadRecordDetail.vue': 1,
    'src/ruoyu.common/frontend/shared/components/data/RecordDetail.vue': 1,
    'src/ruoyu.common/frontend/shared/components/data/EmendaWorkspace.vue': 1,
    'src/ruoyu.common/frontend/shared/components/data/NotebookPhotoTasks.vue': 1,
    'src/user_portal/frontend/src/components/RecordDetail.vue': 1,
    'src/user_portal/frontend/src/components/HomeworkDetail.vue': 3,
    'src/user_portal/frontend/src/components/TutorHistory.vue': 1,
    'src/user_portal/frontend/src/components/TutorRecents.vue': 1,
    'src/user_portal/frontend/src/components/AiTutorMemories.vue': 1,
    'src/teacher_portal/frontend/src/components/NormalHomeworkReviewModal.vue': 1,
  }
  for (const [file, count] of Object.entries(files)) {
    const text = fs.readFileSync(path.join(root, file), 'utf8')
    assert.equal((text.match(/<time\b[^>]*:title="exactLabel\(/g) || []).length, count, file)
  }
})
