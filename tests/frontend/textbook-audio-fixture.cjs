// Dynamic loopback fixture for the real User Portal build; no upstream services.
const http = require('node:http'), fs = require('node:fs'), path = require('node:path')
const directory = path.resolve(__dirname, '../../src/user_portal/frontend/dist')
const tone = fs.readFileSync(path.join(__dirname, 'fixtures/textbook-audio/tone.mp3'))
const students = [{ id: '11111111-1111-1111-1111-111111111111', name: '验收学生甲', isDefault: true }, { id: '22222222-2222-2222-2222-222222222222', name: '验收学生乙', isDefault: false }]
const userInfo = { userId: 'fixture-account', username: 'fixture-account', authMethod: 'Password' }
const documents = [{ id: 'aaaaaaaa-0000-4000-8000-000000000001', title: '教材甲 · 纯录音', subject: '英语', grade: '七年级', audioCount: 3 },
  { id: 'aaaaaaaa-0000-4000-8000-000000000002', title: '教材乙', subject: null, grade: null, audioCount: 1 }]
const node = (id, name, path, audioCount, children = []) => ({ id, levelName: children.length ? 'Unit' : 'Section', name, path, audioCount, children })
// One Unit with two Sections: selecting any of them loads the whole Unit queue in directory order,
// and continuous playback wraps from 录音 3 back to 第一段 · 问候与介绍.
const structure = [node('bbbbbbbb-0000-4000-8000-000000000001', 'Unit 1 问候', 'Unit 1 问候', 0, [
  node('bbbbbbbb-0000-4000-8000-000000000002', 'Section A', 'Unit 1 问候 > Section A', 2),
  node('bbbbbbbb-0000-4000-8000-000000000003', 'Section B', 'Unit 1 问候 > Section B', 1)])]
const file = (n, fileName) => ({ id: `cccccccc-0000-4000-8000-00000000000${n}`, fileName, contentType: 'audio/mpeg', sizeBytes: 9000 })
const audio = { 'bbbbbbbb-0000-4000-8000-000000000002': [file(1, '第一段 · 问候与介绍.mp3'), file(2, '第二段 · 课堂对话.mp3')],
  'bbbbbbbb-0000-4000-8000-000000000003': [file(3, '录音 3.mp3')] }
function createFixture() {
  const control = { scenario: 'normal', delay: 0, linkDelay: 0 }, requests = [], media = [], listening = []
  let links = 0
  const server = http.createServer(async (req, res) => {
    const url = new URL(req.url, 'http://fixture')
    const json = (data, status = 200) => { res.writeHead(status, { 'Content-Type': 'application/json', 'Cache-Control': 'no-store' }); res.end(JSON.stringify(data)) }
    const ok = data => json({ success: true, data })
    if (url.pathname === '/__control') {
      let raw = ''; for await (const chunk of req) raw += chunk
      const input = JSON.parse(raw || '{}')
      if (input.reset) { Object.assign(control, { scenario: 'normal', delay: 0, linkDelay: 0 }); links = 0; requests.length = media.length = listening.length = 0 }
      for (const key of ['scenario', 'delay', 'linkDelay']) if (key in input) control[key] = input[key]
      ok(control); return
    }
    if (url.pathname === '/__evidence') { ok({ requests, media, links, listening }); return }
    if (url.pathname.startsWith('/api/')) {
      requests.push({ path: url.pathname, method: req.method, studentId: url.searchParams.get('studentId') })
      if (url.pathname === '/api/auth/me' || url.pathname.endsWith('-login')) {
        const token = `eyJhbGciOiJub25lIn0.${Buffer.from(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 })).toString('base64url')}.fixture`
        json({ success: true, accessToken: token, refreshToken: 'fixture-refresh', userInfo, students, hasStudent: true, studentLookupConfirmed: true, isTeacher: false }); return
      }
      if (url.pathname === '/api/auth/check-teacher') { json({ isTeacher: false }); return }
      if (url.pathname === '/api/student/open-subjects') { ok([{ subject: 3, subjectName: '英语' }]); return }
      if (url.pathname === '/api/enum-options') { json({ success: true, subjects: [{ value: 3, label: '英语' }], grades: [] }); return }
      if ((url.pathname.startsWith('/api/textbook-audio/listening/') || url.pathname.startsWith('/api/textbook-audio/listening-passes/')) && req.method === 'PUT') {
        // Listening reports (ADR-0022): record session, bearer presence and the cumulative body.
        // A Unit run keeps scopeNodeId = the Unit while nodeId = the Section of each recording.
        let raw = ''; for await (const chunk of req) raw += chunk
        listening.push({ session: url.pathname.split('/').pop(), studentId: url.searchParams.get('studentId'), authorization: !!req.headers.authorization, ...JSON.parse(raw) })
        res.writeHead(204).end(); return
      }
      if (url.pathname === '/api/learning/clock') { ok({now:'2026-10-27T04:00:00Z',today:'2026-10-27',offsetMinutes:480}); return }
      if (url.pathname === '/api/textbook-audio/listening-calendar') {
        const month=url.searchParams.get('month') || '2026-10', count=new Date(month+'-01T00:00:00Z'); count.setUTCMonth(count.getUTCMonth()+1); count.setUTCDate(0)
        ok({studentId:url.searchParams.get('studentId'),today:'2026-10-27',trackingFrom:'2026-10-27',month,days:Array.from({length:count.getUTCDate()},(_,i)=>({date:month+'-'+String(i+1).padStart(2,'0'),listenedMs:month==='2026-10'&&i===26?600001:null,completed:month==='2026-10'&&i===26,state:month==='2026-10'&&i===26?'checkedIn':month+'-'+String(i+1).padStart(2,'0')<'2026-10-27'?'noData':'future'}))}); return
      }
      if (url.pathname.startsWith('/api/textbook-audio/listening-days/')) {
        const date=url.pathname.split('/').pop(), tracked=date==='2026-10-27'
        ok({studentId:url.searchParams.get('studentId'),today:'2026-10-27',trackingFrom:'2026-10-27',date,listenedMs:tracked?600001:null,completed:tracked,page:1,pageSize:50,totalCount:tracked?2:0,items:tracked?[1,2].map(n=>({id:String(n),startedAt:`2026-10-27T0${n}:00:00Z`,documentTitle:'English textbook',scopePath:'Unit 1',nodePath:'Unit 1 > Section A',fileName:'lesson.mp3',listenedMs:n===1?300001:300000})):[]}); return
      }
      if (url.pathname.startsWith('/api/textbook-audio/')) {
        const scenario = control.scenario, parts = url.pathname.split('/')
        if (url.pathname.endsWith('/content')) {
          // Same-origin relay as served by the BFF: token capability, single Range, no Portal identity.
          // `dest` separates the native media request (audio) from a page fetch buffering the next recording.
          media.push({ at: Date.now(), path: url.pathname, nodeId: parts[4], audioId: parts[6], dest: req.headers['sec-fetch-dest'] ?? '',
            authorization: !!req.headers.authorization, cookie: !!req.headers.cookie, range: !!req.headers.range, token: url.searchParams.get('token') === 'fixture-token' })
          if (url.searchParams.get('token') !== 'fixture-token') { json({ success: false }, 404); return }
          res.setHeader('Accept-Ranges', 'bytes'); res.setHeader('Content-Type', 'audio/mpeg'); res.setHeader('Cache-Control', 'no-store')
          const range = /^bytes=(\d+)-(\d*)$/.exec(req.headers.range || '')
          if (range) {
            const start = Number(range[1]), end = Math.min(Number(range[2] || tone.length - 1), tone.length - 1)
            if (start > end) { res.writeHead(416).end(); return }
            res.setHeader('Content-Range', `bytes ${start}-${end}/${tone.length}`); res.setHeader('Content-Length', end - start + 1)
            res.writeHead(206).end(tone.subarray(start, end + 1))
          } else { res.setHeader('Content-Length', tone.length); res.end(tone) }
          return
        }
        if (url.pathname.endsWith('/playback')) {
          links++
          if (control.linkDelay) await new Promise(resolve => setTimeout(resolve, control.linkDelay))
          if (scenario === 'link-failure') { json({ success: false }, 503); return }
          const [nodeId, audioId] = [parts[4], parts[6]]
          ok({ audioId, url: `/api/textbook-audio/nodes/${nodeId}/audio/${audioId}/content?token=fixture-token`, expiresAt: scenario === 'expired' ? '2000-01-01T00:00:00Z' : '2035-01-01T00:00:00Z' }); return
        }
        if (url.pathname === '/api/textbook-audio/documents') { ok({ items: documents }); return }
        if (url.pathname.endsWith('/structure')) { ok({ documentId: parts[4], nodes: parts[4] === documents[0].id ? structure : [] }); return }
        if (control.delay) await new Promise(resolve => setTimeout(resolve, control.delay))
        const status = { forbidden: 403, missing: 404, failure: 503 }[scenario]
        if (status) { json({ success: false }, status); return }
        ok({ nodeId: parts[4], items: scenario === 'empty' ? [] : audio[parts[4]] ?? [] }); return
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
  return { server, control, requests, media, listening, students, userInfo, documents, structure }
}
if (require.main === module) {
  const { server } = createFixture()
  server.listen(0, '127.0.0.1', () => console.log(`Textbook audio fixture: http://127.0.0.1:${server.address().port}`))
}
module.exports = { createFixture }
