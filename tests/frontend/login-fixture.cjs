// Local browser fixture: serves real production builds and synthetic BFF responses.
// Request evidence records field names only; never records credential values.
const http = require('node:http')
const fs = require('node:fs')
const path = require('node:path')
const root = path.resolve(__dirname, '../..')
let scenario = 'success'
const requests = []
const token = `eyJhbGciOiJub25lIn0.${Buffer.from(JSON.stringify({ sub: 'fixture-id', exp: 4102444800 })).toString('base64url')}.fixture`
function loginData(portal, method) {
  return { success: true, accessToken: token, refreshToken: 'fixture-refresh', userInfo: { userId: 'fixture-id', username: 'fixture-account', phone: '', authMethod: method, roles: [portal === 'user' ? 'student' : portal], subjects: [2], subjectsName: '英语', hasSubjects: true }, isTeacher: portal === 'teacher', isAssistant: portal === 'assistant', students: [{ id: 'fixture-student', name: '验收学生', grade: 7, gradeName: '七年级', isDefault: true }], hasStudent: true }
}
const server = http.createServer(async (req, res) => {
  const url = new URL(req.url, 'http://fixture')
  const portal = url.pathname.startsWith('/teacher/') ? 'teacher' : url.pathname.startsWith('/assistant/') ? 'assistant' : 'user'
  const pathname = url.pathname.replace(/^\/(teacher|assistant)/, '')
  const json = data => { res.setHeader('Content-Type', 'application/json'); res.end(JSON.stringify(data)) }
  if (url.pathname === '/__control' && req.method === 'POST') {
    let raw = ''; for await (const chunk of req) raw += chunk
    scenario = JSON.parse(raw).scenario
    json({ scenario }); return
  }
  if (url.pathname === '/__evidence') { json({ scenario, requests }); return }
  if (pathname.startsWith('/api/')) {
    let raw = ''; for await (const chunk of req) raw += chunk
    const body = raw ? JSON.parse(raw) : {}
    requests.push({ path: url.pathname, method: req.method, fields: Object.keys(body), passwordWhitespacePreserved: typeof body.password === 'string' ? body.password.startsWith(' ') && body.password.endsWith(' ') : undefined })
    if (pathname.endsWith('-login')) {
      const method = pathname.includes('password-login') ? 'password' : 'sms'
      if (scenario === 'delay') await new Promise(resolve => setTimeout(resolve, 6000))
      if (scenario === 'failure') { json({ success: false, message: 'Fixture permission denied' }); return }
      if (scenario === '502') { res.statusCode = 502; json({ success: false }); return }
      if (scenario === 'invalid') { res.end('{bad'); return }
      json(loginData(portal, method)); return
    }
    if (pathname === '/api/auth/me') {
      if (scenario === '401') { res.statusCode = 401; json({ success: false }); return }
      json(loginData(portal, 'restored')); return
    }
    if (pathname === '/api/auth/send-sms-code') { json({ success: true }); return }
    if (pathname === '/api/auth/check-teacher') { json({ isTeacher: false }); return }
    if (pathname === '/api/student/open-subjects') { json({ success: true, data: [{ subject: 2, subjectName: '英语' }] }); return }
    if (pathname === '/api/enum-options') { json({ success: true, subjects: [{ value: 2, label: '英语' }], grades: [{ value: 7, label: '七年级' }] }); return }
    if (scenario === '401' && req.headers.authorization) { res.statusCode = 401; json({ success: false }); return }
    json({ success: true, data: [], items: [], total: 0, totalCount: 0 }); return
  }
  const directory = path.join(root, `src/${portal}_portal/frontend/dist`)
  const requested = path.resolve(directory, '.' + pathname)
  if (!requested.startsWith(directory + path.sep) && requested !== directory) { res.statusCode = 403; res.end(); return }
  const filename = fs.existsSync(requested) && fs.statSync(requested).isFile() ? requested : path.join(directory, 'index.html')
  const ext = path.extname(filename)
  res.setHeader('Content-Type', ({ '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.css': 'text/css', '.woff2': 'font/woff2', '.woff': 'font/woff' })[ext] || 'application/octet-stream')
  fs.createReadStream(filename).pipe(res)
})
server.listen(Number(process.argv[2] || 0), '127.0.0.1', () => console.log(`Fixture: http://127.0.0.1:${server.address().port}`))
