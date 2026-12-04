// Serve the actual User Portal build with synthetic student plans, without upstream access.
const http = require('node:http')
const fs = require('node:fs')
const path = require('node:path')
const directory = path.resolve(__dirname, '../../src/user_portal/frontend/dist')
const token = `eyJhbGciOiJub25lIn0.${Buffer.from(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 })).toString('base64url')}.fixture`
const a = '11111111-1111-1111-1111-111111111111', b = '22222222-2222-2222-2222-222222222222'
const students = [{ id: a, name: '验收学生甲', isDefault: true }, { id: b, name: '验收学生乙', isDefault: false }]
const books = [{ id: 'book-a', bookName: '验收词书甲', category: '基础', educationLevel: '小学', grade: 'Grade IV' }, { id: 'book-b', bookName: '验收词书乙', category: '进阶', educationLevel: '初中', grade: '七年级' }, { id: 'book-c', bookName: '验收词书丙', category: '基础', educationLevel: '小学', grade: 'Grade V' }, { id: 'book-d', bookName: '验收词书丁', category: '进阶', educationLevel: '初中', grade: '八年级' }, { id: 'book-e', bookName: '验收词书戊', category: '考试', educationLevel: '初中', grade: '九年级' }]
const units = [{ id: 'unit-a', number: 1, title: '问候', wordCount: 20, meaningCount: 24 }, { id: 'unit-b', number: 2, title: '学校', wordCount: 30, meaningCount: 35 }, { id: 'unit-c', number: 3, title: '家庭', wordCount: 25, meaningCount: 28 }, { id: 'unit-d', number: 4, title: '食物', wordCount: 28, meaningCount: 30 }, { id: 'unit-e', number: 5, title: '天气', wordCount: 22, meaningCount: 24 }, { id: 'unit-f', number: 6, title: '运动', wordCount: 26, meaningCount: 29 }]
const teacher = { id: '44444444-4444-4444-4444-444444444444', studentId: b, bookId: 'book-b', unitIds: null, dailyNewWords: 20, controller: 'Teacher', status: 'Active', startDate: '2026-10-11', totalWords: 50, version: 1 }
let notebooks = {}
function largeNotebook() {
  const samples = [['observe', '观察；注视'], ['observation', '观察；观测'], ['observer', '观察者']]
  return Array.from({ length: 1048 }, (_, i) => {
    const [word, meaning] = samples[i] ?? [`fixture-${i % 1000}`, `释义 ${i}`]
    const spelling = i >= 1000 && i < 1003 ? samples[i % 1000][0] : word
    const recent = i < 24
    return { id: String(i), word: spelling, wordKey: spelling, meaning, meaningKey: meaning, addedBy: i < 182 ? 'teacher' : 'student',
      addedAt: recent ? new Date(Date.now() - i * 60000).toISOString() : '2025-10-01T00:00:00Z',
      partOfSpeech: i === 0 ? 'v.' : 'n.', status: i >= 1045 ? 'rejected' : 'ready', learned: i === 0 }
  })
}
let states = { [a]: { active: null, latestFinished: null }, [b]: { active: { ...teacher }, latestFinished: null } }, conflict = false, fail = false
const requests = []
const server = http.createServer(async (req, res) => {
  const url = new URL(req.url, 'http://fixture')
  let raw = ''; if (req.method !== 'GET') for await (const chunk of req) raw += chunk
  const body = raw ? JSON.parse(raw) : {}
  const json = (data, status = 200) => { res.statusCode = status; res.setHeader('Content-Type', 'application/json'); res.end(JSON.stringify(data)) }
  const ok = data => json({ success: true, data })
  if (url.pathname === '/__control') { if (body.reset) { notebooks = body.largeNotebook ? { [a]: largeNotebook() } : {}; states = { [a]: { active: null, latestFinished: null }, [b]: { active: { ...teacher }, latestFinished: null } }; requests.length = 0; conflict = false; fail = false } conflict = body.conflict ?? conflict; fail = body.fail ?? fail; ok({ conflict, fail }); return }
  if (url.pathname === '/__evidence') { ok({ states, requests }); return }
  if (url.pathname.startsWith('/api/')) {
    requests.push({ path: url.pathname, method: req.method, fields: Object.keys(body) })
    if (url.pathname.endsWith('-login') || url.pathname === '/api/auth/me') {
      json({ success: true, accessToken: token, refreshToken: 'fixture-refresh', userInfo: { userId: 'fixture-account', username: 'fixture-account' }, students, hasStudent: true, studentLookupConfirmed: true, isTeacher: false }); return
    }
    if (url.pathname === '/api/auth/check-teacher') { json({ isTeacher: false }); return }
    if (url.pathname === '/api/student/open-subjects') { ok([{ subject: 3, subjectName: '英语' }]); return }
    if (url.pathname === '/api/enum-options') { json({ success: true, subjects: [{ value: 3, label: '英语' }], grades: [] }); return }
    if (url.pathname === '/api/homework') { ok({ items: [], statusCounts: { 0: 0, 1: 0, 2: 0, 3: 0 }, pageMeta: { page: 1, size: 20, totalCount: 0, totalPages: 0 } }); return }
    if (url.pathname.startsWith('/api/vocabulary/')) {
      if (fail) { json({ success: false, errorCode: 'VOCAB_UNAVAILABLE' }, 503); return }
      if (url.pathname.endsWith('/catalog/books')) { ok(books.length ? { books } : { books: [] }); return }
      if (url.pathname.endsWith('/units')) { ok({ units }); return }
      const selected = url.pathname.match(/students\/([^/]+)\//)?.[1] ?? url.searchParams.get('studentId')
      const state = states[selected]
      if (!state) { json({ success: false }, 403); return }
      // ADR-0027 notebook: search answers one synthetic word; unknown words open the submission form.
      if (url.pathname === '/api/vocabulary/notebook/search') {
        const word = (url.searchParams.get('keyword') ?? '').trim().toLowerCase()
        // Prefix matching like Lexarbor: "app" also lists apple.
        ok({ items: word && 'apple'.startsWith(word) ? [['m-apple-1', '苹果', '验收词书甲'], ['m-apple-2', '苹果树', '验收词书乙']].map(([meaningId, meaning, bookName]) => ({ wordId: 'w-apple', word: 'apple', wordKey: 'apple', phoneticUk: 'ˈæpl', phoneticUs: 'ˈæpl', bookId: 'book-a', bookName, meaningId, partOfSpeech: 'n.', meaning, meaningKey: meaning })) : [] }); return
      }
      if (url.pathname.endsWith('/notebook/photo/tasks')) { ok({ items: [] }); return }
      if (url.pathname.endsWith('/notebook/photo') && req.method === 'GET') { ok(null); return }
      if (url.pathname.startsWith('/api/vocabulary/notebook')) {
        const items = notebooks[selected] ??= [{ id: '55555555-5555-5555-5555-555555555555', wordKey: 'curious', meaningKey: '好奇的', word: 'curious', partOfSpeech: 'adj.', meaning: '好奇的', status: 'ready', addedBy: 'teacher', addedAt: '2026-10-30T08:00:00Z', learned: true }]
        const isRecent = item => Date.parse(item.addedAt) >= Math.floor((Date.now() + 8 * 3600000) / 86400000) * 86400000 - 8 * 3600000 - 6 * 86400000
        if (url.pathname.endsWith('/summary')) {
          ok({ words: new Set(items.map(item => item.wordKey)).size, meanings: items.length,
            teacher: items.filter(item => item.addedBy === 'teacher').length, recent: items.filter(isRecent).length,
            rejected: items.filter(item => item.status === 'rejected').length })
          return
        }
        if (url.pathname.endsWith('/query')) {
          const params = url.searchParams, keyword = (params.get('keyword') ?? '').toLowerCase()
          const matched = items.filter(item => (item.word.toLowerCase().includes(keyword) || item.meaning.includes(keyword))
            && (!params.has('teacher') || item.addedBy === 'teacher') && (!params.has('recent') || isRecent(item))
            && (!params.has('rejected') || item.status === 'rejected')).sort((a, b) => b.addedAt.localeCompare(a.addedAt) || a.id.localeCompare(b.id))
          const page = Math.min(Number(params.get('page')), Math.max(1, Math.ceil(matched.length / 20)))
          ok({ page, total: matched.length, pageSize: 20, items: matched.slice((page - 1) * 20, page * 20) })
          return
        }
        if (url.pathname.endsWith('/membership')) {
          ok({ included: body.keys.filter(key => items.some(item => item.status !== 'rejected' && item.wordKey === key.wordKey && item.meaningKey === key.meaningKey)) })
          return
        }
        if (url.pathname.endsWith('/remove')) {
          const itemId = url.pathname.split('/').at(-2)
          notebooks[selected] = items.filter(item => item.id !== itemId)
          ok(null)
          return
        }
        if (req.method === 'POST') {
          const pending = !body.meaningId
          const item = { id: `66666666-6666-6666-6666-${String(items.length).padStart(12, '0')}`, wordKey: body.word.toLowerCase(), meaningKey: pending ? body.meaning : (body.meaningId === 'm-apple-1' ? '苹果' : '苹果树'), word: body.word, partOfSpeech: body.partOfSpeech ?? 'n.', meaning: pending ? body.meaning : (body.meaningId === 'm-apple-1' ? '苹果' : '苹果树'), status: pending ? 'pending' : 'ready', addedBy: 'student', addedAt: new Date().toISOString(), learned: false }
          items.unshift(item); ok(item); return
        }
        ok({ items }); return
      }
      if (url.pathname.endsWith('/today')) {
        if (!state.active) { json({ success: false, errorCode: 'VOCAB_PLAN_NOT_FOUND' }, 404); return }
        ok({ planId: state.active.id, localDate: url.searchParams.get('localDate'), newWords: { target: state.active.dailyNewWords, learned: 0, exhausted: true }, learning: { required: 0, completed: 0, fillReviewRequired: 0, fillReviewCompleted: 0 }, review: { inScopeRequired: 0, inScopeCompleted: 0, allDue: 0 }, dayCompleted: false, canLearnExtra: false, extraBatchSize: state.active.dailyNewWords }); return
      }
      if (url.pathname.endsWith('/reviews')) { ok({ studentId: selected, localDate: url.searchParams.get('localDate'), allDue: 0 }); return }
      if (url.pathname.endsWith('/check-ins')) { ok({ studentId: selected, today: new Date().toISOString().slice(0, 10), firstPlanDate: null, totalCheckInDays: 0, currentStreak: 0, days: [] }); return }
      if (url.pathname.endsWith('/plan')) { ok(state); return }
      if (conflict && req.method === 'PUT') { conflict = false; state.active.version++; state.active.controller = 'Teacher'; json({ success: false, errorCode: 'VOCAB_PLAN_VERSION_CONFLICT' }, 409); return }
      if (url.pathname.endsWith('/plans')) {
        state.active = { id: '33333333-3333-3333-3333-333333333333', studentId: selected, ...body, controller: 'Student', status: 'Active', startDate: '2026-10-11', totalWords: 50, version: 1 }; ok(state.active); return
      }
      if (url.pathname.endsWith('/end')) { json({ success: false, code: 'VOCAB_ROUTINE_CONTINUOUS' }, 409); return }
      if (req.method === 'PUT') { state.active = { ...state.active, ...body, ...(body.segments ? { bookId: body.segments[0]?.bookId ?? '', unitIds: body.segments[0]?.unitIds ?? null, totalWords: body.segments.length ? 50 : 0 } : {}), version: state.active.version + 1 }; ok(state.active); return }
    }
    json({ success: true, data: [], items: [], totalCount: 0 }); return
  }
  const requested = path.resolve(directory, '.' + url.pathname)
  if (!requested.startsWith(directory + path.sep) && requested !== directory) { res.statusCode = 403; res.end(); return }
  const filename = fs.existsSync(requested) && fs.statSync(requested).isFile() ? requested : path.join(directory, 'index.html')
  res.setHeader('Content-Type', ({ '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.css': 'text/css', '.woff2': 'font/woff2', '.woff': 'font/woff' })[path.extname(filename)] || 'application/octet-stream')
  fs.createReadStream(filename).pipe(res)
})
server.listen(0, '127.0.0.1', () => console.log(`Vocabulary fixture: http://127.0.0.1:${server.address().port}`))
