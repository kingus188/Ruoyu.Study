// Dynamic loopback fixture for the real User Portal build; no upstream services.
const http = require('node:http'), fs = require('node:fs'), path = require('node:path')
const directory = path.resolve(__dirname, '../../src/user_portal/frontend/dist')
const tone = fs.readFileSync(path.join(__dirname, 'fixtures/textbook-audio/tone.mp3'))
const students = [{ id: '11111111-1111-1111-1111-111111111111', name: '验收学生甲', isDefault: true }, { id: '22222222-2222-2222-2222-222222222222', name: '验收学生乙', isDefault: false }]
const userInfo = { userId: 'fixture-account', username: 'fixture-account', authMethod: 'Password' }
function createFixture() {
  const control = { scenario: 'normal', delay: 0, linkDelay: 0 }, requests = [], media = []
  let links = 0
  const server = http.createServer(async (req, res) => {
    const url = new URL(req.url, 'http://fixture')
    const json = (data, status = 200) => { res.writeHead(status, { 'Content-Type': 'application/json', 'Cache-Control': 'no-store' }); res.end(JSON.stringify(data)) }
    const ok = data => json({ success: true, data })
    if (url.pathname === '/__control') {
      let raw = ''; for await (const chunk of req) raw += chunk
      const input = JSON.parse(raw || '{}')
      if (input.reset) { Object.assign(control, { scenario: 'normal', delay: 0, linkDelay: 0 }); links = 0; requests.length = media.length = 0 }
      for (const key of ['scenario', 'delay', 'linkDelay']) if (key in input) control[key] = input[key]
      ok(control); return
    }
    if (url.pathname === '/__evidence') { ok({ requests, media, links }); return }
    if (url.pathname === '/__media/tone.mp3') {
      media.push({ authorization: !!req.headers.authorization, cookie: !!req.headers.cookie, range: !!req.headers.range })
      res.setHeader('Access-Control-Allow-Origin', '*'); res.setHeader('Accept-Ranges', 'bytes'); res.setHeader('Content-Type', 'audio/mpeg'); res.setHeader('Cache-Control', 'no-store')
      const range = /^bytes=(\d+)-(\d*)$/.exec(req.headers.range || '')
      if (range) {
        const start = Number(range[1]), end = Math.min(Number(range[2] || tone.length - 1), tone.length - 1)
        if (start > end) { res.writeHead(416).end(); return }
        res.setHeader('Content-Range', `bytes ${start}-${end}/${tone.length}`); res.setHeader('Content-Length', end - start + 1)
        res.writeHead(206).end(tone.subarray(start, end + 1))
      } else { res.setHeader('Content-Length', tone.length); res.end(tone) }
      return
    }
    if (url.pathname.startsWith('/api/')) {
      requests.push({ path: url.pathname, method: req.method, studentId: url.searchParams.get('studentId'), page: url.searchParams.get('page') })
      if (url.pathname === '/api/auth/me' || url.pathname.endsWith('-login')) {
        const token = `eyJhbGciOiJub25lIn0.${Buffer.from(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 })).toString('base64url')}.fixture`
        json({ success: true, accessToken: token, refreshToken: 'fixture-refresh', userInfo, students, hasStudent: true, isTeacher: false }); return
      }
      if (url.pathname === '/api/auth/check-teacher') { json({ isTeacher: false }); return }
      if (url.pathname === '/api/student/open-subjects') { ok([{ subject: 3, subjectName: '英语' }]); return }
      if (url.pathname === '/api/enum-options') { json({ success: true, subjects: [{ value: 3, label: '英语' }], grades: [] }); return }
      if (url.pathname === '/api/vocabulary/catalog/books') { ok({ books: [{ id: 'book-a', bookName: '教材甲 · 纯录音' }, { id: 'book-b', bookName: '教材乙' }] }); return }
      if (/\/catalog\/books\/[^/]+\/units$/.test(url.pathname)) {
        if (control.delay) await new Promise(resolve => setTimeout(resolve, control.delay))
        ok({ units: [{ id: 'unit-a', number: 1, title: '问候（无单词）', wordCount: 0, meaningCount: 0 }, { id: 'unit-b', number: 2, title: '空目录', wordCount: 0, meaningCount: 0 }] }); return
      }
      if (url.pathname.includes('/api/textbook-audio/')) {
        const scenario = control.scenario
        if (url.pathname.endsWith('/playback')) {
          links++
          if (control.linkDelay) await new Promise(resolve => setTimeout(resolve, control.linkDelay))
          if (scenario === 'link-failure') { json({ success: false }, 503); return }
          const id = url.pathname.split('/').at(-2)
          ok({ trackId: id, url: `http://${req.headers.host}/__media/tone.mp3`, expiresAt: scenario === 'expired' ? '2000-01-01T00:00:00Z' : '2035-01-01T00:00:00Z' }); return
        }
        if (control.delay) await new Promise(resolve => setTimeout(resolve, control.delay))
        const status = { forbidden: 403, missing: 404, disabled: 422, quota: 429, failure: 503 }[scenario]
        if (status) { json({ success: false }, status); return }
        const bookId = url.pathname.split('/')[4], unitId = url.pathname.split('/')[6], currentPage = Number(url.searchParams.get('page') || 1)
        const all = unitId === 'unit-b' || scenario === 'empty' ? [] : Array.from({ length: 21 }, (_, index) => ({ id: `track-${index + 1}`, bookId, unitId,
          title: index === 0 ? '第一段 · 问候与介绍' : index === 1 ? '第二段 · 课堂对话' : `录音 ${index + 1}`, displayOrder: index, durationSeconds: 0.55, version: 'synthetic-v1' }))
        ok({ items: all.slice((currentPage - 1) * 20, currentPage * 20), totalCount: all.length, totalPage: Math.ceil(all.length / 20) }); return
      }
      if (url.pathname.endsWith('/today')) { json({ success: false, errorCode: 'VOCAB_PLAN_NOT_FOUND' }, 404); return }
      if (url.pathname.endsWith('/reviews')) { ok({ studentId: students[0].id, localDate: '2026-10-18', allDue: 0 }); return }
      json({ success: true, data: [], items: [], total: 0, totalCount: 0, totalPage: 0 }); return
    }
    const file = path.resolve(directory, '.' + url.pathname)
    if (!file.startsWith(directory + path.sep) && file !== directory) { res.writeHead(403).end(); return }
    const target = url.pathname === '/' ? path.join(directory, 'index.html') : file
    if (!fs.existsSync(target) || !fs.statSync(target).isFile()) { res.writeHead(404).end(); return }
    res.setHeader('Content-Type', ({ '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.css': 'text/css', '.woff2': 'font/woff2' })[path.extname(target)] || 'application/octet-stream')
    fs.createReadStream(target).pipe(res)
  })
  return { server, control, requests, media, students, userInfo }
}
if (require.main === module) {
  const { server } = createFixture()
  server.listen(0, '127.0.0.1', () => console.log(`Textbook audio fixture: http://127.0.0.1:${server.address().port}`))
}
module.exports = { createFixture }
