// 催一下: reminder texts, when the button shows, the student-portal link, environment detection and the
// local 今天已催 marks. Transpiles and runs the real utils/nudge.ts, utils/dailyRoster.ts and the shared
// studentLink.ts / shareText.ts.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/teacher_portal/frontend')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')
const ts = createRequire(path.join(frontend, 'package.json'))('typescript')

function load(file, resolve = () => ({})) {
  const { outputText } = ts.transpileModule(fs.readFileSync(file, 'utf8'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2020 } })
  const exports = {}
  new Function('exports', 'require', outputText)(exports, resolve)
  return exports
}
const roster = load(path.join(frontend, 'src/utils/dailyRoster.ts'))
const nudge = load(path.join(frontend, 'src/utils/nudge.ts'), name => name === './dailyRoster' ? roster : {})
const links = load(path.join(shared, 'utils/studentLink.ts'))
const share = load(path.join(shared, 'utils/shareText.ts'))

const TODAY = '2026-11-10'
const LINK = 'https://ry.example/?go=vocabulary'
const STATES = { c: 'checkedIn', m: 'missed', n: 'noPlan', p: 'pending' }
// Eight states, oldest first, ending today.
const vocab = (pattern, extra = {}) => ({
  studentId: 's1', available: true, localDate: TODAY, vocabularySize: 100, dueReviews: 10,
  plan: { id: 'p', studentId: 's1', bookId: 'b', dailyNewWords: 20, controller: 'Teacher', status: 'Active', segments: [{ bookId: 'b', unitIds: null }] },
  checkIns: { today: TODAY, firstPlanDate: '2026-09-01', totalCheckInDays: 5, currentStreak: 1, days: [...pattern].map((c, i) => ({ date: roster.shiftDate(TODAY, i - 7), state: STATES[c] })) },
  errorProne: { total: 0 }, progress: null, ...extra,
})
// Minutes per day, oldest first, ending today; null = before tracking started.
const listening = (minutes, extra = {}) => ({
  studentId: 's1', available: true, today: TODAY, trackingFrom: '2026-10-01', monthCheckIns: 3,
  days: minutes.map((value, i) => ({ date: roster.shiftDate(TODAY, i - 7), listenedMs: value === null ? null : value * 60000, completed: value !== null && value > 10, state: 'x' })),
  ...extra,
})

test('vocabulary: only a student with a plan who has not finished today is reminded', () => {
  assert.equal(nudge.vocabularyNudge(vocab('cccccccc'), '张小明', LINK), null, 'finished today')
  assert.equal(nudge.vocabularyNudge(vocab('cccccccp', { plan: null }), '张小明', LINK), null, 'no plan yet: the teacher sets it up first')
  assert.equal(nudge.vocabularyNudge(vocab('cccccccp', { available: false }), '张小明', LINK), null)
  assert.equal(nudge.vocabularyNudge(vocab('nnnnnnnn'), '张小明', LINK), null)
  assert.equal(nudge.vocabularyNudge(vocab('cccccccp'), '张小明', LINK), `张小明，今天的背单词还没完成，记得完成哦：${LINK}`)
  assert.equal(nudge.vocabularyNudge(vocab('ccccccmp'), '张小明', LINK), `张小明，昨天的背单词没完成，今天记得完成哦：${LINK}`)
  assert.equal(nudge.vocabularyNudge(vocab('ccccmmmp'), '张小明', LINK), `张小明，背单词已经连续 3 天没完成了，今天一定要补上哦：${LINK}`)
  assert.equal(nudge.vocabularyNudge(vocab('cccmmnmp'), '张小明', LINK), `张小明，背单词已经连续 3 天没完成了，今天一定要补上哦：${LINK}`, 'days without settings do not break the run')
  assert.equal(nudge.vocabularyNudge(vocab('cccccccp', { dueReviews: 60 }), '张小明', LINK), `张小明，今天的背单词还没完成（还有 60 个单词待复习），记得完成哦：${LINK}`)
})

test('listening: reminded until today passes ten minutes, never before tracking starts', () => {
  assert.equal(nudge.listeningNudge(listening([12, 12, 12, 12, 12, 12, 12, 11]), '李华', LINK), null, 'passed today')
  assert.equal(nudge.listeningNudge(listening([null, null, null, null, null, null, null, null]), '李华', LINK), null)
  assert.equal(nudge.listeningNudge(listening([12, 12, 12, 12, 12, 12, 12, 0], { available: false }), '李华', LINK), null)
  assert.equal(nudge.listeningNudge(listening([12, 12, 12, 12, 12, 12, 12, 4]), '李华', LINK), `李华，今天的听课文还没达标（已听 4 分钟），记得听 10 分钟以上哦：${LINK}`)
  assert.equal(nudge.listeningNudge(listening([12, 12, 12, 12, 12, 12, 12, 0]), '李华', LINK), `李华，今天还没听课文，记得听 10 分钟以上哦：${LINK}`)
  assert.equal(nudge.listeningNudge(listening([12, 0, 0, 0, 0, 0, 0, 0]), '李华', LINK), `李华，已经一周没听课文了，今天记得听 10 分钟以上哦：${LINK}`)
})

test('listening reminders quote the goal Studia returned instead of a fixed ten minutes', () => {
  assert.equal(nudge.listeningNudge(listening([12, 12, 12, 12, 12, 12, 12, 4], { goalMs: 900000 }), '李华', LINK), `李华，今天的听课文还没达标（已听 4 分钟），记得听 15 分钟以上哦：${LINK}`)
  assert.equal(nudge.listeningNudge(listening([12, 12, 12, 12, 12, 12, 12, 0], { goalMs: 450000 }), '李华', LINK), `李华，今天还没听课文，记得听 7 分 30 秒以上哦：${LINK}`)
  assert.equal(nudge.listeningNudge(listening([12, 12, 12, 12, 12, 12, 12, 0], { goalMs: 0 }), '李华', LINK), `李华，今天还没听课文，记得听 10 分钟以上哦：${LINK}`, 'an invalid goal falls back to ten minutes')
  assert.equal(roster.listenGoalLabel(45000), '45 秒')
  assert.equal(roster.listenGoalLabel(600001), '10 分 0.001 秒')
  assert.match(nudge.listeningNudge(listening([12, 12, 12, 12, 12, 12, 12, 0.5]), '李华', LINK), /已听不足 1 分钟/)
})

test('homework: only a homework waiting for the student, worded by its deadline', () => {
  const now = new Date(2026, 10, 10, 15, 0)
  const at = (day, hour, minute = 0) => new Date(2026, 10, day, hour, minute).toISOString()
  assert.equal(nudge.homeworkNudge({ title: '阅读', status: 2 }, '王芳', LINK, now), null, 'submitted')
  assert.equal(nudge.homeworkNudge({ title: '阅读', status: 3 }, '王芳', LINK, now), null, 'reviewed')
  assert.equal(nudge.homeworkNudge({ title: 'Unit 3 阅读练习', status: 1, deadline: at(10, 20) }, '王芳', LINK, now), `王芳，作业《Unit 3 阅读练习》还没提交，截止时间是今天 20:00，记得按时提交哦：${LINK}`)
  assert.equal(nudge.homeworkNudge({ title: '阅读', status: 1, deadline: at(11, 8, 30) }, '王芳', LINK, now), `王芳，作业《阅读》还没提交，截止时间是明天 08:30，记得按时提交哦：${LINK}`)
  assert.equal(nudge.homeworkNudge({ title: '阅读', status: 1, deadline: at(20, 21) }, '王芳', LINK, now), `王芳，作业《阅读》还没提交，截止时间是11月20日 21:00，记得按时提交哦：${LINK}`)
  assert.equal(nudge.homeworkNudge({ title: '阅读', status: 1, deadline: at(9, 20) }, '王芳', LINK, now), `王芳，作业《阅读》已经过了截止时间，请尽快提交哦：${LINK}`)
  assert.equal(nudge.homeworkNudge({ title: ' ', status: 1, deadline: null }, '王芳', LINK, now), `王芳，作业《作业》还没提交，记得完成哦：${LINK}`)
  assert.equal(nudge.homeworkNudge({ title: '阅读', status: 1, deadline: 'not a date' }, '王芳', LINK, now), `王芳，作业《阅读》还没提交，记得完成哦：${LINK}`)
})

test('check-in: the text carries the days done so far', () => {
  assert.equal(nudge.checkInNudge({ title: '每日朗读打卡', actualDays: 6, requiredDays: 10 }, '欧阳娜娜', LINK), `欧阳娜娜，今天的《每日朗读打卡》打卡还没完成（已打卡 6/10 天），记得完成哦：${LINK}`)
  assert.equal(nudge.checkInNudge({ title: null, actualDays: 0, requiredDays: 7 }, '欧阳娜娜', LINK), `欧阳娜娜，今天的《打卡任务》打卡还没完成（已打卡 0/7 天），记得完成哦：${LINK}`)
})

test('今天已催 marks belong to one Beijing day and one target', () => {
  assert.equal(nudge.nudgeKey('vocabulary', 's1'), 'vocabulary:s1')
  assert.equal(nudge.nudgeKey('homework', 's1', 'h9'), 'homework:s1:h9')
  assert.equal(nudge.beijingDate(new Date('2026-11-10T15:59:00Z')), '2026-11-10')
  assert.equal(nudge.beijingDate(new Date('2026-11-10T16:00:00Z')), '2026-11-11', 'resets at Beijing midnight')
  const stored = JSON.stringify({ date: '2026-11-10', keys: ['vocabulary:s1', 7, 'homework:s1:h9'] })
  assert.deepEqual([...nudge.readNudgeMarks(stored, '2026-11-10')], ['vocabulary:s1', 'homework:s1:h9'])
  assert.equal(nudge.readNudgeMarks(stored, '2026-11-11').size, 0, 'yesterday’s marks are dropped')
  assert.equal(nudge.readNudgeMarks('{broken', '2026-11-10').size, 0)
  assert.equal(nudge.readNudgeMarks(null, '2026-11-10').size, 0)
})

test('student links open one place and survive only well-formed values', () => {
  assert.equal(links.buildStudentLink('https://ry.example/', { go: 'vocabulary', student: 's-1' }), 'https://ry.example/?go=vocabulary&student=s-1')
  assert.equal(links.buildStudentLink('https://ry.example', { go: 'homework', student: 's-1', id: 'h-2' }), 'https://ry.example/?go=homework&student=s-1&id=h-2')
  assert.equal(links.buildStudentLink('https://ry.example', { go: 'listening', id: 'ignored' }), 'https://ry.example/?go=listening', 'only homework carries an id')
  assert.deepEqual(links.parseStudentLink('?go=homework&student=s-1&id=h-2'), { go: 'homework', student: 's-1', id: 'h-2' })
  assert.deepEqual(links.parseStudentLink('?go=listening&student=s-1&id=h-2'), { go: 'listening', student: 's-1' })
  assert.deepEqual(links.parseStudentLink('?go=homework&student=%3Cscript%3E&id='), { go: 'homework' })
  assert.equal(links.parseStudentLink('?go=mistakes'), null)
  assert.equal(links.parseStudentLink(''), null)
  assert.equal(links.stripStudentLink('?go=homework&student=s-1&id=h-2&utm=x'), '?utm=x')
  assert.equal(links.stripStudentLink('?go=vocabulary'), '')
})

test('the sending environment is read from the browser, iOS and Android alike', () => {
  const detect = (userAgent, { touch = 0, share: hasShare = false } = {}) => share.detectShareContext({ userAgent, maxTouchPoints: touch, hasShare })
  const iPhone = 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1'
  const iPhoneWeChat = 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Mobile/15E148 MicroMessenger/8.0.50(0x18003237) NetType/WIFI Language/zh_CN'
  const androidChrome = 'Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Mobile Safari/537.36'
  const androidHuawei = 'Mozilla/5.0 (Linux; Android 12; NOH-AN00; HMSCore 6.13) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/114.0.5735.196 HuaweiBrowser/15.0.4.312 Mobile Safari/537.36'
  const androidWeChat = 'Mozilla/5.0 (Linux; Android 14; 23127PN0CC) AppleWebKit/537.36 (KHTML, like Gecko) Version/4.0 Chrome/122.0.6261.120 Mobile Safari/537.36 XWEB/1220133 MMWEBSDK/20240404 MicroMessenger/8.0.49.2600(0x28003133) WeChat/arm64 Weixin NetType/WIFI Language/zh_CN ABI/arm64'
  const weCom = 'Mozilla/5.0 (Linux; Android 14) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/122.0 Mobile Safari/537.36 wxwork/4.1.30 MicroMessenger/7.0.1 Language/zh ColorScheme/Light'
  const mac = 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Safari/605.1.15'
  const macWeChat = 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) MicroMessenger/6.8.0(0x16080000) MacWechat/3.8.9 Language/zh_CN'
  const windows = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36 Edg/130.0.0.0'

  assert.deepEqual(detect(iPhone, { touch: 5, share: true }), { environment: 'mobile', platform: 'ios', canShare: true })
  assert.deepEqual(detect(mac, { touch: 5, share: true }), { environment: 'mobile', platform: 'ios', canShare: true }, 'iPadOS reports a Mac user agent')
  assert.deepEqual(detect(androidChrome, { touch: 5, share: true }), { environment: 'mobile', platform: 'android', canShare: true })
  assert.deepEqual(detect(androidHuawei, { touch: 5 }), { environment: 'mobile', platform: 'android', canShare: false }, 'no share sheet: 更多 is hidden')
  assert.equal(detect(iPhoneWeChat, { touch: 5, share: true }).environment, 'wechat')
  assert.equal(detect(androidWeChat, { touch: 5 }).environment, 'wechat')
  assert.equal(detect(weCom, { touch: 5 }).environment, 'wechat')
  assert.equal(detect(macWeChat).environment, 'wechat')
  assert.deepEqual(detect(mac, { share: true }), { environment: 'desktop', platform: 'other', canShare: false })
  assert.deepEqual(detect(windows, { touch: 10, share: true }), { environment: 'desktop', platform: 'other', canShare: false }, 'a touch laptop is still a computer')
})

test('the Messages/SMS link separates the body the way each platform expects', () => {
  assert.equal(share.smsHref('ios', '张小明，记得完成：https://x/?go=a&b=c'), 'sms:&body=%E5%BC%A0%E5%B0%8F%E6%98%8E%EF%BC%8C%E8%AE%B0%E5%BE%97%E5%AE%8C%E6%88%90%EF%BC%9Ahttps%3A%2F%2Fx%2F%3Fgo%3Da%26b%3Dc')
  assert.match(share.smsHref('android', 'hi'), /^sms:\?body=hi$/)
})

test('the panel shows the sentence and the trailing link apart, and names what the reminder is about', () => {
  const text = `张小明，今天的背单词还没完成，记得完成哦：${LINK}&student=s1`
  assert.deepEqual(nudge.splitNudgeText(text), { message: '张小明，今天的背单词还没完成，记得完成哦：', link: `${LINK}&student=s1` })
  assert.deepEqual(nudge.splitNudgeText('没有链接的文案'), { message: '没有链接的文案', link: null })
  assert.deepEqual(nudge.splitNudgeText(LINK), { message: LINK, link: null }, 'a bare link stays the message')
  assert.equal(nudge.nudgeKindLabel(nudge.nudgeKey('vocabulary', 's1')), '背单词')
  assert.equal(nudge.nudgeKindLabel(nudge.nudgeKey('listening', 's1')), '听课文')
  assert.equal(nudge.nudgeKindLabel(nudge.nudgeKey('homework', 's1', 'h1')), '作业')
  assert.equal(nudge.nudgeKindLabel('unknown:s1'), null)
})
