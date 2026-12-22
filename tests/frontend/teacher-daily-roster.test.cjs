// Display rules of the teacher Daily class roster: reminders, filters, the attention order and the
// class trend. Transpiles and runs the real utils/dailyRoster.ts.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/teacher_portal/frontend')
const ts = createRequire(path.join(frontend, 'package.json'))('typescript')

const source = fs.readFileSync(path.join(frontend, 'src/utils/dailyRoster.ts'), 'utf8')
const { outputText } = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2020 } })
const roster = {}
new Function('exports', 'require', outputText)(roster, () => ({}))

const TODAY = '2026-10-17'
// Eight states, oldest first, ending today: c=checkedIn m=missed n=noPlan p=pending.
const STATES = { c: 'checkedIn', m: 'missed', n: 'noPlan', p: 'pending' }
const vocab = (studentId, pattern, extra = {}) => ({
  studentId, available: true, localDate: TODAY, vocabularySize: 100, dueReviews: 10,
  plan: { id: `plan-${studentId}`, studentId, bookId: 'b', dailyNewWords: 20, controller: 'Teacher', status: 'Active', segments: [{ bookId: 'b', unitIds: null }] },
  checkIns: { today: TODAY, firstPlanDate: '2026-09-01', totalCheckInDays: 5, currentStreak: 1, days: [...pattern].map((c, i) => ({ date: roster.shiftDate(TODAY, i - 7), state: STATES[c] })) },
  errorProne: { total: 0 },
  progress: null,
  ...extra,
})
const word = key => ({ wordKey: key, meaningKey: `${key}-m`, word: key, meaning: `${key} meaning` })
const listening = (studentId, minutes, extra = {}) => ({
  studentId, available: true, today: TODAY, trackingFrom: '2026-10-01', monthCheckIns: 3,
  days: minutes.map((value, i) => ({ date: roster.shiftDate(TODAY, i - 7), listenedMs: value === null ? null : value * 60000, completed: value !== null && value > 10, state: 'x' })),
  ...extra,
})

test('dates and the seven-day window end today', () => {
  assert.equal(roster.shiftDate('2026-11-01', -1), '2026-10-31')
  assert.deepEqual(roster.recentDates(TODAY), ['2026-10-11', '2026-10-12', '2026-10-13', '2026-10-14', '2026-10-15', '2026-10-16', '2026-10-17'])
  assert.equal(roster.weekdayLabel(TODAY), '六')
})

test('missed days in a row skip days without settings and ignore today', () => {
  assert.equal(roster.missedRun(vocab('a', 'ccccmmmp')), 3)
  assert.equal(roster.missedRun(vocab('a', 'cccmmnmp')), 3, 'a day without settings does not break the run')
  assert.equal(roster.missedRun(vocab('a', 'ccccccmp')), 1)
  assert.equal(roster.missedRun(vocab('a', 'cccccccp')), 0)
  assert.equal(roster.missedRun({ ...vocab('a', 'cccccccc'), checkIns: null }), 0)
})

test('reminders are ordered by importance', () => {
  const labels = row => roster.vocabularyFlags(row).map(flag => flag.label)
  assert.deepEqual(labels(vocab('a', 'cccccccp')), [])
  assert.deepEqual(labels(vocab('a', 'ccccccmp')), ['昨天未完成'])
  assert.deepEqual(labels(vocab('a', 'ccccmmmp', { dueReviews: 60, errorProne: { total: 6 } })), ['已 3 天未完成', '复习积压', '易错词偏多'])
  assert.deepEqual(labels(vocab('a', 'nnnnnnnn', { plan: null })), ['未设置'])
  assert.deepEqual(labels({ studentId: 'x', available: false }), ['读取失败'])
  assert.equal(roster.isBacklog(vocab('a', 'cccccccc', { dueReviews: 59 })), false)
  assert.equal(roster.isBacklog(vocab('a', 'cccccccc', { dueReviews: 60 })), true)
})

test('filters never count an unread student as done or missed', () => {
  const rows = [vocab('a', 'ccccccmc'), vocab('b', 'cccccccp', { dueReviews: 90 }), vocab('c', 'nnnnnnnn', { plan: null }), { studentId: 'd', available: false }]
  const ids = filter => rows.filter(row => roster.matchesVocabularyFilter(row, filter)).map(row => row.studentId)
  assert.deepEqual(ids('all'), ['a', 'b', 'c', 'd'])
  assert.deepEqual(ids('missed'), ['a'])
  assert.deepEqual(ids('today'), ['a'])
  assert.deepEqual(ids('backlog'), ['b'])
  assert.deepEqual(ids('unset'), ['c'])
  assert.deepEqual(ids('attention'), ['a', 'b', 'c', 'd'])
  assert.equal(roster.vocabularyAttention({ studentId: 'd', available: false }), 0, 'an unread student does not jump the queue')
  assert.ok(roster.vocabularyAttention(rows[0]) > roster.vocabularyAttention(vocab('e', 'cccccccc')), 'a missed day comes before a clean week')
})

test('the class trend counts only students with settings on each day', () => {
  const trend = roster.vocabularyTrend([vocab('a', 'cccccccc'), vocab('b', 'ccccccmp'), vocab('c', 'nnnnnnnn', { plan: null })], TODAY)
  assert.equal(trend.length, 7)
  assert.deepEqual(trend.at(-2), { date: '2026-10-16', done: 1, total: 2, today: false })
  assert.deepEqual(trend.at(-1), { date: TODAY, done: 1, total: 2, today: true })
})

test('readable check-ins still participate in filters when overview failed', () => {
  const row = vocab('partial', 'ccccccmc', { available: false, vocabularySize: null, dueReviews: null, plan: null })
  assert.equal(roster.checkInState(row, TODAY), 'checkedIn')
  assert.equal(roster.matchesVocabularyFilter(row, 'today'), true)
  assert.equal(roster.matchesVocabularyFilter(row, 'missed'), true)
  assert.equal(roster.matchesVocabularyFilter(row, 'unset'), false, 'an unread setting is not an absent setting')
  assert.equal(roster.matchesVocabularyFilter(row, 'backlog'), false)
})

test('listening uses the strict ten-minute pass and untracked days are not zero', () => {
  const silent = listening('a', [0, 0, 0, 0, 0, 0, 0, 0])
  const short = listening('b', [20, 20, 20, 20, 20, 20, 8, 3])
  const fresh = listening('c', [null, null, null, null, null, null, null, 0])
  const good = listening('d', [20, 20, 20, 20, 20, 20, 11, 12])
  assert.deepEqual(roster.listeningFlags(silent).map(flag => flag.label), ['近 7 天没听'])
  assert.deepEqual(roster.listeningFlags(short).map(flag => flag.label), ['昨天未达标'])
  assert.deepEqual(roster.listeningFlags(fresh), [], 'tracking that started today is not a silent week')
  assert.deepEqual(roster.listeningFlags(listening('e', [null, null, null, null, null, null, null, null])), [])
  assert.deepEqual(roster.listeningFlags(good), [])
  assert.equal(roster.weekPasses(good), 7)
  assert.equal(roster.listenedMinutes(fresh, '2026-10-16'), null)
  assert.equal(roster.matchesListeningFilter(good, 'today'), true)
  assert.equal(roster.matchesListeningFilter(short, 'missed'), true)
  const trend = roster.listeningTrend([silent, short, fresh, good], TODAY)
  assert.deepEqual(trend.at(-2), { date: '2026-10-16', done: 1, total: 3, today: false })
})

// The table rows are separate grids with fixed tracks. Their minimum widths must fit the narrowest table
// (an 884px board, 16px padding each side), and the number tracks need room for four digits and a unit,
// or 1320 词 runs into the next column.
test('the compact roster table fits its board and keeps number columns apart', () => {
  const sfc = fs.readFileSync(path.join(frontend, 'src/components/DailyBoard.vue'), 'utf8')
  const compact = sfc.slice(sfc.indexOf('@container daily-board (min-width: 884px)'), sfc.indexOf('@container daily-board (min-width: 1020px)'))
  const minimum = track => Number((track.match(/minmax\((\d+)px/) || track.match(/^(\d+)px$/))[1])
  const tracks = rule => rule.match(/minmax\([^)]*\)|\d+px/g)
  const row = compact.match(/  \.rr \{ grid-template-columns: ([^;]+); column-gap: (\d+)px; [^}]*padding: \d+px (\d+)px;/)
  const rowTracks = tracks(row[1])
  const rowMin = rowTracks.reduce((sum, track) => sum + minimum(track), 0) + (rowTracks.length - 1) * Number(row[2])
  assert.ok(rowMin <= 884 - 2 * Number(row[3]), `row minimum ${rowMin}px fits the 884px board`)
  const nums = compact.match(/  \.rr-nums \{ grid-template-columns: ([^;]+); column-gap: (\d+)px;/)
  const numTracks = tracks(nums[1])
  const numsMin = numTracks.reduce((sum, track) => sum + minimum(track), 0) + (numTracks.length - 1) * Number(nums[2])
  assert.ok(numsMin <= minimum(rowTracks[3]), `number tracks (${numsMin}px) fit their column`)
  assert.ok(minimum(numTracks[1]) >= 56, '已掌握 has room for four digits and a unit')
  assert.ok(minimum(numTracks[4]) >= 96, 'the book progress text does not run under the actions')
  assert.match(compact, /\.rr-num, button\.rr-num \{ align-items: flex-end; justify-content: center; text-align: right; \}/, 'numbers line up on the right and on the row\'s centre line')
  assert.match(compact, /\.wk-row \{ [^}]*align-content: center; \}/, 'the week dots share that centre line although their tap target is taller')
  assert.match(sfc, /entry\.sub\.split\(' · '\)/, 'the plan line wraps between its parts instead of ending in an ellipsis')
})

// On a portrait tablet the summary spans the whole width, so yesterday's result and the seven-day trend share it.
test('the summary puts yesterday beside the seven-day trend on a tablet', () => {
  const sfc = fs.readFileSync(path.join(frontend, 'src/components/DailyBoard.vue'), 'utf8')
  const tablet = sfc.slice(sfc.indexOf('@media (min-width: 600px) and (max-width: 899px)'), sfc.indexOf('@media (min-width: 900px)'))
  assert.match(tablet, /\.dz-hero-main \{ grid-template-columns: minmax\(0, 1fr\) minmax\(\d+px, \d+px\);/, 'two columns')
  assert.match(tablet, /\.dz-trend \{[^}]*border-left: 1px dashed/, 'the trend is set off by the same divider as on a wide screen')
})
