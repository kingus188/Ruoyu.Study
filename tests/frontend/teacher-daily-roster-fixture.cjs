// Serve the actual Teacher dist with synthetic class-roster BFF responses on an isolated loopback port.
// Six students cover a long streak, a student-controlled plan, a review backlog, three missed days,
// a finished scope and no settings. No downstream services or real accounts are contacted.
const fs = require('node:fs'), path = require('node:path'), http = require('node:http')
const root = path.resolve(__dirname, '../..'), dist = path.join(root, 'src/teacher_portal/frontend/dist')
const TODAY = '2026-10-17'
const identity = { id: '11111111-1111-1111-1111-111111111111', userId: '11111111-1111-1111-1111-111111111111', name: 'Fixture teacher', subjects: [3] }
const token = `e30.${Buffer.from(JSON.stringify({ sub: identity.id, exp: 4102444800 })).toString('base64url')}.fixture`
const id = n => `2222222${n}-2222-2222-2222-222222222222`
const students = [
  { id: id(1), name: '陈语', grade: 8, gradeName: '八年级', isDefault: true },
  { id: id(2), name: '林悦', grade: 8, gradeName: '八年级' },
  { id: id(3), name: '张昊然', grade: 8, gradeName: '八年级' },
  { id: id(4), name: '王思远', grade: 8, gradeName: '八年级' },
  { id: id(5), name: '李沐', grade: 9, gradeName: '九年级' },
  { id: id(6), name: '赵子舟', grade: 7, gradeName: '七年级' },
]
const shift = (date, days) => { const [y, m, d] = date.split('-').map(Number); return new Date(Date.UTC(y, m - 1, d + days)).toISOString().slice(0, 10) }
// Per student: plan settings, totals and the last 8 days (oldest first) as c=checkedIn m=missed n=noPlan, the last being today.
const vocab = {
  [id(1)]: { plan: { daily: 20, controller: 'Teacher', segments: [{ bookId: 'b1', unitIds: ['u1', 'u2', 'u3'] }], total: 156 }, size: 486, due: 31, streak: 9, total: 18, days: 'cccccccc', errors: ['accompany', 'environment', 'necessary', 'library'], learned: 66 },
  [id(2)]: { plan: { daily: 30, controller: 'Student', segments: [{ bookId: 'b2', unitIds: null }], total: 545 }, size: 1320, due: 58, streak: 6, total: 29, days: 'cccccccp', errors: ['accompany', 'library'], learned: 338 },
  [id(3)]: { plan: { daily: 15, controller: 'Teacher', segments: [{ bookId: 'b1', unitIds: ['u1', 'u2'] }], total: 100 }, size: 210, due: 96, streak: 0, total: 9, days: 'cmmcmcmp', errors: ['accompany', 'environment', 'necessary', 'library', 'separate', 'pronounce', 'receive'], learned: 58 },
  [id(4)]: { plan: { daily: 20, controller: 'Teacher', segments: [{ bookId: 'b2', unitIds: ['u1'] }], total: 120 }, size: 342, due: 44, streak: 0, total: 20, days: 'ccccmmmp', errors: ['environment', 'separate', 'pronounce'], learned: 92 },
  [id(5)]: { plan: { daily: 20, controller: 'Teacher', segments: [{ bookId: 'b2', unitIds: ['u1'] }], total: 120 }, size: 760, due: 12, streak: 14, total: 40, days: 'cccccccc', errors: ['library'], learned: 120 },
  [id(6)]: { plan: null, size: 35, due: 18, streak: 0, total: 0, days: 'nnnnnnnn', errors: [], learned: 0 },
}
const listen = {
  [id(1)]: [16, 0, 12, 18, 9, 14, 11, 13], [id(2)]: [22, 25, 19, 30, 21, 24, 23, 0], [id(3)]: [0, 0, 0, 0, 0, 0, 0, 0],
  [id(4)]: [8, 11, 6, 0, 9, 7, 4, 2], [id(5)]: [15, 13, 17, 12, 16, 14, 13, 11], [id(6)]: [12, 0, 11, 13, 0, 12, 0, 6],
}
const STATE = { c: 'checkedIn', m: 'missed', n: 'noPlan', p: 'pending' }
const meanings = { accompany: 'v. 陪伴；伴随', environment: 'n. 环境', necessary: 'adj. 必要的', library: 'n. 图书馆', separate: 'adj. 分开的', pronounce: 'v. 发音', receive: 'v. 收到' }
const planOf = studentId => {
  const v = vocab[studentId]
  if (!v.plan) return null
  const first = v.plan.segments[0]
  return { id: studentId.replace('2222222', '4444444'), studentId, bookId: first?.bookId ?? '', unitIds: first ? first.unitIds : null, segments: v.plan.segments, dailyNewWords: v.plan.daily, controller: v.plan.controller, controllerTeacherId: v.plan.controller === 'Teacher' ? identity.id : null, status: 'Active', startDate: '2026-09-20', totalWords: v.plan.total, version: 3, createdAt: '2026-09-20T00:00:00Z', updatedAt: '2026-10-01T00:00:00Z' }
}
const checkIns = (studentId, from, to) => {
  const v = vocab[studentId], days = []
  for (let date = from; date <= to; date = shift(date, 1)) {
    const back = (Date.parse(TODAY) - Date.parse(date)) / 86400000
    const state = back < 0 ? 'future' : back <= 7 ? STATE[v.days[7 - back]] : v.plan ? (back % 5 === 0 ? 'missed' : 'checkedIn') : 'noPlan'
    days.push({ date, state })
  }
  return { studentId, today: TODAY, firstPlanDate: v.plan ? '2026-09-20' : null, totalCheckInDays: v.total, currentStreak: v.streak, days }
}
const errorPage = (studentId, page, size) => {
  const words = vocab[studentId].errors
  return {
    studentId, requestNow: `${TODAY}T08:00:00Z`, windowStart: '2026-09-17T08:00:00Z', windowEnd: `${TODAY}T08:00:00Z`, page, size, total: words.length,
    thresholds: { windowDays: 30, minimumAttempts: 3, errorRateThreshold: 0.5, minimumForgetCount: 2 },
    stateCoverageStart: '2026-09-01T00:00:00Z', answerCoverageStart: '2026-09-01T00:00:00Z', knownStateLogCount: 20, unknownStateLogCount: 0, historyInsufficient: false,
    items: words.slice((page - 1) * size, page * size).map(word => ({
      wordKey: word, meaningKey: meanings[word], word, meaning: meanings[word], snapshotIncomplete: false, attemptCount: 5, errorCount: 3, errorRate: 0.6, lastAnsweredAt: `${TODAY}T01:00:00Z`,
      recordedForgetCount: 1, forgetCount: 1, stateCoverageStart: '2026-09-01T00:00:00Z', answerCoverageStart: '2026-09-01T00:00:00Z', knownStateLogCount: 5, unknownStateLogCount: 0, historyInsufficient: false,
      englishToChinese: { attempts: 2, errors: 1, correctRate: 0.5 }, chineseToEnglish: { attempts: 2, errors: 1, correctRate: 0.5 }, fillLetters: { attempts: 1, errors: 1, correctRate: 0 }, reasons: ['high-error-rate'],
    })),
  }
}
const listeningDays = (studentId, month) => {
  const minutes = listen[studentId], days = []
  const last = new Date(Date.UTC(Number(month.slice(0, 4)), Number(month.slice(5)), 0)).getUTCDate()
  for (let day = 1; day <= last; day++) {
    const date = `${month}-${String(day).padStart(2, '0')}`
    const back = (Date.parse(TODAY) - Date.parse(date)) / 86400000
    const ms = back < 0 ? null : date < '2026-10-01' ? null : (back <= 7 ? minutes[7 - back] : (day * 7) % 19) * 60000
    days.push({ date, listenedMs: ms, completed: ms !== null && ms > 600000, state: ms === null ? (back < 0 ? 'future' : 'noData') : ms > 600000 ? 'checkedIn' : back === 0 ? 'pending' : 'missed' })
  }
  return days
}
// Synthetic notebooks for the drawer's plan tab; the search matches by prefix like Lexarbor.
const notebooks = {}
const notebookOf = studentId => notebooks[studentId] ??= [{ id: `nb-${studentId}`, wordKey: 'curious', meaningKey: '好奇的', word: 'curious', partOfSpeech: 'adj.', meaning: '好奇的', status: 'ready', addedBy: 'student', addedAt: '2026-10-16T08:00:00Z', learned: false }]
const notebookSearch = keyword => keyword && 'library'.startsWith(keyword) ? [{ wordId: 'w-library', word: 'library', wordKey: 'library', phoneticUk: null, phoneticUs: 'ˈlaɪbreri', bookId: 'b1', bookName: '人教版八年级上册', meaningId: 'm-library', partOfSpeech: 'n.', meaning: '图书馆', meaningKey: '图书馆' }] : []
// Synthetic word lists for the drawer's 学习情况 tab: mastered words match the roster's 已掌握 and due meanings its 待复习.
const WORD_BANK = [['apple', 'n. 苹果'], ['borrow', 'v. 借入'], ['light', 'n. 光；灯', 'adj. 轻的'], ['look after', '照顾'], ['library', 'n. 图书馆'], ['environment', 'n. 环境'],
  ['necessary', 'adj. 必要的'], ['accompany', 'v. 陪伴；伴随'], ['separate', 'adj. 分开的', 'v. 分开'], ['pronounce', 'v. 发音'], ['receive', 'v. 收到'], ['curious', 'adj. 好奇的'],
  ['patient', 'adj. 有耐心的', 'n. 病人'], ['journey', 'n. 旅行'], ['decide', 'v. 决定'], ['popular', 'adj. 受欢迎的'], ['knowledge', 'n. 知识'], ['explain', 'v. 解释'],
  ['translate', 'v. 翻译'], ['improve', 'v. 改进'], ['weather', 'n. 天气'], ['festival', 'n. 节日'], ['quiet', 'adj. 安静的'], ['interview', 'n. 面试；采访']]
const STAGES = ['learning', 'familiar', 'mastered']
const at = days => new Date(Date.parse(`${TODAY}T08:00:00Z`) + days * 86400000).toISOString()
const bankWord = i => { const entry = WORD_BANK[i % WORD_BANK.length], round = Math.floor(i / WORD_BANK.length); return round ? [`${entry[0]} ${round + 1}`, ...entry.slice(1)] : entry }
const meaningOf = (text, stage, i) => ({ meaningKey: text, meaning: text, snapshotIncomplete: false, stage, dueAt: at(stage === 'mastered' ? 12 + (i % 20) : -(i % 6)), reps: 3 + (i % 7), lapses: i % 3, firstLearnedAt: at(-40 - (i % 30)), lastReviewedAt: at(-(i % 9)) })
const wordLists = studentId => {
  const v = vocab[studentId]
  const mastered = Array.from({ length: v.size }, (_, i) => { const [word, ...texts] = bankWord(i); return { wordKey: word, word, snapshotIncomplete: false, meanings: texts.map((text, n) => meaningOf(text, n === 0 ? 'mastered' : STAGES[i % 2], i)) } })
  const due = Array.from({ length: v.due }, (_, i) => { const [word, text] = bankWord(i + 7); return { wordKey: word, word, snapshotIncomplete: false, meanings: [{ ...meaningOf(text, STAGES[i % 3], i), dueAt: at(-Math.floor((v.due - 1 - i) / 4)) }] } })
  return { mastered, due }
}
const wordPage = (studentId, view, query, page, size) => {
  const lists = wordLists(studentId), all = lists[view]
  const matched = query ? all.filter(item => item.wordKey.toLowerCase().includes(query.toLowerCase())) : all
  return { studentId, requestNow: `${TODAY}T08:00:00Z`, view, query: query || null, page, size, total: matched.length, counts: { mastered: lists.mastered.length, due: lists.due.length }, items: matched.slice((page - 1) * size, page * size) }
}
const vocabularyRoster = () => students.map(({ id: studentId }) => {
  const v = vocab[studentId]
  return {
    studentId, available: true, localDate: TODAY, vocabularySize: v.size, dueReviews: v.due, plan: planOf(studentId),
    checkIns: checkIns(studentId, shift(TODAY, -7), TODAY),
    errorProne: { total: v.errors.length },
    progress: v.plan ? { learnedWords: v.learned, totalWords: v.plan.total, learningProgress: v.plan.total ? v.learned / v.plan.total : 0 } : null,
  }
})
const listeningRoster = () => students.map(({ id: studentId }) => {
  const days = listeningDays(studentId, '2026-10')
  return { studentId, available: true, today: TODAY, trackingFrom: '2026-10-01', days: days.filter(day => day.date >= shift(TODAY, -7) && day.date <= TODAY), monthCheckIns: days.filter(day => day.completed).length }
})
const requests = []
const server = http.createServer(async (req, res) => {
  const url = new URL(req.url, 'http://fixture'), pathname = url.pathname
  const json = (body, status = 200) => { if (res.destroyed) return; res.writeHead(status, { 'Content-Type': 'application/json' }); res.end(JSON.stringify(body)) }
  if (pathname === '/__evidence') { json({ requests }); return }
  const api = pathname.replace(/^\/teacher/, '')
  if (api.startsWith('/api/')) {
    let raw = ''; for await (const chunk of req) raw += chunk
    const body = raw ? JSON.parse(raw) : null
    requests.push({ path: pathname + url.search, method: req.method, body })
    const ok = data => json({ success: true, data })
    if (api === '/api/auth/login-options') { json({ passwordEnabled: true, smsLoginEnabled: false }); return }
    if (api === '/api/auth/me' || api === '/api/auth/password-login') { json({ success: true, accessToken: token, refreshToken: 'synthetic-refresh', userInfo: identity, students, isTeacher: true, hasStudent: true }); return }
    if (api === '/api/enum-options') { json({ subjects: [{ value: 3, name: 'English', displayName: '英语' }], grades: [], uploadStatuses: [], reviewStatuses: [] }); return }
    if (api === '/api/admin/vocabulary/roster') { ok({ students: vocabularyRoster() }); return }
    if (api === '/api/admin/textbook-audio/roster') { ok({ students: listeningRoster() }); return }
    let m
    if ((m = api.match(/^\/api\/admin\/vocabulary\/students\/([^/]+)\/plan$/))) { ok({ active: planOf(m[1]), latestFinished: null }); return }
    if ((m = api.match(/^\/api\/admin\/vocabulary\/students\/([^/]+)\/check-ins$/))) { ok(checkIns(m[1], url.searchParams.get('from'), url.searchParams.get('to'))); return }
    if (api === '/api/admin/vocabulary/notebook/search') { ok({ items: notebookSearch((url.searchParams.get('keyword') || '').trim().toLowerCase()) }); return }
    if (url.pathname.endsWith('/notebook/photo/tasks')) { ok({ items: [] }); return }
      if (url.pathname.endsWith('/notebook/photo') && req.method === 'GET') { ok(null); return }
    if ((m = api.match(/^\/api\/admin\/vocabulary\/students\/([^/]+)\/notebook(\/items(?:\/([^/]+)\/remove)?)?$/))) {
      const items = notebookOf(m[1])
      if (m[3]) { notebooks[m[1]] = items.filter(item => item.id !== m[3]); ok(null); return }
      if (m[2]) {
        const pending = !body.meaningId, meaning = pending ? body.meaning : '图书馆'
        const item = { id: `nb-${m[1]}-${items.length}`, wordKey: body.word.toLowerCase(), meaningKey: meaning, word: body.word, partOfSpeech: body.partOfSpeech ?? 'n.', meaning, status: pending ? 'pending' : 'ready', addedBy: 'teacher', addedAt: new Date().toISOString(), learned: false }
        items.unshift(item); ok(item); return
      }
      ok({ items }); return
    }
    if ((m = api.match(/^\/api\/admin\/vocabulary\/students\/([^/]+)\/words$/))) { ok(wordPage(m[1], url.searchParams.get('view'), (url.searchParams.get('q') || '').trim(), Number(url.searchParams.get('page') || 1), Number(url.searchParams.get('size') || 20))); return }
    if ((m = api.match(/^\/api\/admin\/vocabulary\/students\/([^/]+)\/error-prone$/))) { ok(errorPage(m[1], Number(url.searchParams.get('page') || 1), Number(url.searchParams.get('size') || 20))); return }
    if ((m = api.match(/^\/api\/admin\/vocabulary\/plans\/([^/]+)$/)) && req.method === 'PUT') { const plan = planOf(m[1].replace('4444444', '2222222')); ok({ ...plan, ...body, controller: 'Teacher', version: plan.version + 1 }); return }
    if (api === '/api/admin/vocabulary/assign') { ok({ operationId: body.operationId, results: body.studentIds.map(studentId => ({ studentId, studentName: studentId, status: 'created', planId: studentId })) }); return }
    if (api === '/api/admin/vocabulary/catalog/books') { ok({ books: [{ id: 'b1', bookName: '人教版八年级上册', category: '教材同步', educationLevel: '初中', grade: '八年级', description: '按课本单元编排的核心词汇' }, { id: 'b2', bookName: '新概念英语 第二册', category: '拓展阅读', educationLevel: '初中', grade: '通用', description: '经典课文中的高频词' }, { id: 'b3', bookName: '中考核心 1600 词', category: '考试', educationLevel: '初中', grade: '九年级' }, { id: 'b4', bookName: '人教版八年级下册', category: '教材同步', educationLevel: '初中', grade: '八年级' }, { id: 'b5', bookName: '人教版七年级上册', category: '教材同步', educationLevel: '初中', grade: '七年级' }, { id: 'b6', bookName: '外研版八年级上册', category: '教材同步', educationLevel: '初中', grade: '八年级' }, { id: 'b7', bookName: '小学高频 800 词', category: '基础', educationLevel: '小学', grade: '通用' }] }); return }
    if (api.startsWith('/api/admin/vocabulary/catalog/books/')) { ok({ units: [1, 2, 3, 4, 5, 6, 7, 8].map(n => ({ id: `u${n}`, number: n, title: `Unit ${n}`, wordCount: 40, meaningCount: 42 })) }); return }
    if ((m = api.match(/^\/api\/admin\/textbook-audio\/students\/([^/]+)\/calendar$/))) { const month = url.searchParams.get('month') || '2026-10'; ok({ studentId: m[1], today: TODAY, trackingFrom: '2026-10-01', month, days: listeningDays(m[1], month) }); return }
    if ((m = api.match(/^\/api\/admin\/textbook-audio\/students\/([^/]+)\/days\/([^/]+)$/))) { ok({ studentId: m[1], today: TODAY, trackingFrom: '2026-10-01', date: m[2], listenedMs: 0, completed: false, page: 1, pageSize: 50, totalCount: 0, items: [] }); return }
    if (api === '/api/mistake/list') { json({ success: true, data: [], total: 0, totalPages: 0 }); return }
    json({ success: true, data: { items: [], totalCount: 0, total: 0, plans: [] }, items: [], jobs: [] }); return
  }
  const route = pathname.replace(/^\/teacher\/?/, '')
  const file = path.resolve(dist, route || 'index.html')
  if (!file.startsWith(dist + path.sep) && file !== path.join(dist, 'index.html')) { res.writeHead(404); res.end(); return }
  if (!fs.existsSync(file) || !fs.statSync(file).isFile()) { res.writeHead(404); res.end(); return }
  const type = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.css': 'text/css', '.svg': 'image/svg+xml', '.woff2': 'font/woff2', '.woff': 'font/woff' }[path.extname(file)] || 'application/octet-stream'
  res.writeHead(200, { 'Content-Type': type }); fs.createReadStream(file).pipe(res)
})
module.exports = { server, token, students, identity }
if (require.main === module) {
  server.listen(Number(process.env.PORT || 0), '127.0.0.1', () => console.log(`Fixture: http://127.0.0.1:${server.address().port}/teacher/`))
  process.on('SIGINT', () => server.close(() => process.exit(0)))
  process.on('SIGTERM', () => server.close(() => process.exit(0)))
}
