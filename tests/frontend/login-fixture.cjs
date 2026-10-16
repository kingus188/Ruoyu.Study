// Local browser fixture: serves real production builds and synthetic BFF responses.
// Request evidence records field names only; never records credential values.
const http = require('node:http')
const fs = require('node:fs')
const path = require('node:path')
const root = path.resolve(__dirname, '../..')
let scenario = 'success'
let changeScenario = 'success'
let changeDelay = 0
const methods = { user: 'Password', teacher: 'Password', assistant: 'Password' }
const clientErrors = []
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
    const control = JSON.parse(raw)
    if (typeof control.scenario === 'string') scenario = control.scenario
    if (typeof control.changeScenario === 'string') changeScenario = control.changeScenario
    if (Number.isFinite(control.changeDelay)) changeDelay = Math.max(0, control.changeDelay)
    if (typeof control.authMethod === 'string') {
      if (['user', 'teacher', 'assistant'].includes(control.portal)) methods[control.portal] = control.authMethod
      else Object.keys(methods).forEach(key => { methods[key] = control.authMethod })
    }
    json({ scenario, changeScenario, changeDelay, methods }); return
  }
  if (url.pathname === '/__client-error' && req.method === 'POST') {
    for await (const _ of req) { /* Never retain arbitrary error text. */ }
    clientErrors.push('browser-error'); json({ success: true }); return
  }
  if (url.pathname === '/__evidence') { json({ scenario, changeScenario, requests, clientErrors }); return }
  if (pathname.startsWith('/api/')) {
    let raw = ''; for await (const chunk of req) raw += chunk
    const body = raw ? JSON.parse(raw) : {}
    requests.push({ path: url.pathname, method: req.method, fields: Object.keys(body), passwordWhitespacePreserved: typeof body.password === 'string' ? body.password.startsWith(' ') && body.password.endsWith(' ') : undefined, bearerPresent: /^Bearer .+/.test(req.headers.authorization || ''), currentWhitespacePreserved: typeof body.currentPassword === 'string' ? body.currentPassword.startsWith(' ') && body.currentPassword.endsWith(' ') : undefined, newWhitespacePreserved: typeof body.newPassword === 'string' ? body.newPassword.startsWith(' ') && body.newPassword.endsWith(' ') : undefined })
    if (pathname.endsWith('-login')) {
      const method = pathname.includes('password-login') ? 'Password' : 'Sms'
      if (scenario === 'delay') await new Promise(resolve => setTimeout(resolve, 6000))
      if (scenario === 'failure') { json({ success: false, message: 'Fixture permission denied' }); return }
      if (scenario === '502') { res.statusCode = 502; json({ success: false }); return }
      if (scenario === 'invalid') { res.end('{bad'); return }
      methods[portal] = method
      json(loginData(portal, method)); return
    }
    if (pathname === '/api/auth/me') {
      if (scenario === '401') { res.statusCode = 401; json({ success: false }); return }
      json(loginData(portal, methods[portal])); return
    }
    if (pathname === '/api/auth/change-password') {
      // Capture this attempt's outcome before a later control request changes it.
      const outcome = changeScenario
      if (changeDelay) await new Promise(resolve => setTimeout(resolve, changeDelay))
      res.setHeader('Cache-Control', 'no-store')
      const failures = {
        wrong: [400, 'CURRENT_PASSWORD_INCORRECT', '当前密码不正确，多次输错会暂时锁定账号登录'],
        weak: [400, 'NEW_PASSWORD_WEAK', '新密码至少 8 位，且须包含大写字母、小写字母和数字'],
        required: [400, 'PASSWORD_REQUIRED', '请输入当前密码和新密码'],
        forbidden: [403, 'PASSWORD_CHANGE_NOT_ALLOWED', '仅账号密码登录的用户可以修改密码，请使用账号密码登录后再试'],
        '401': [401, 'SESSION_EXPIRED', '登录已失效，请重新登录'],
        '502': [502, 'PASSWORD_CHANGE_UNAVAILABLE', '暂时无法修改密码，请稍后再试'],
      }
      if (outcome === 'invalid') { res.end('{bad'); return }
      if (outcome === 'network') { res.destroy(); return }
      const failure = failures[outcome]
      if (failure) { res.statusCode = failure[0]; json({ success: false, code: failure[1], message: failure[2] }); return }
      json({ success: true, code: 'PASSWORD_CHANGED', message: '密码已修改，所有设备都需要重新登录' }); return
    }
    if (pathname === '/api/auth/send-sms-code') { json({ success: true }); return }
    if (pathname === '/api/auth/check-teacher') { json({ isTeacher: false }); return }
    if (pathname === '/api/student/open-subjects') { json({ success: true, data: [{ subject: 2, subjectName: '英语' }] }); return }
    if (pathname === '/api/enum-options') { json({ success: true, subjects: [{ value: 2, label: '英语' }], grades: [{ value: 7, label: '七年级' }] }); return }
    if (scenario === '401' && req.headers.authorization) { res.statusCode = 401; json({ success: false }); return }
    json({ success: true, data: [], items: [], total: 0, totalCount: 0 }); return
  }
  const directory = process.env.PORTAL_FIXTURE_DIST_ROOT
    ? path.join(path.resolve(process.env.PORTAL_FIXTURE_DIST_ROOT), portal)
    : path.join(root, `src/${portal}_portal/frontend/dist`)
  const requested = path.resolve(directory, '.' + pathname)
  if (!requested.startsWith(directory + path.sep) && requested !== directory) { res.statusCode = 403; res.end(); return }
  const filename = fs.existsSync(requested) && fs.statSync(requested).isFile() ? requested : path.join(directory, 'index.html')
  const ext = path.extname(filename)
  res.setHeader('Content-Type', ({ '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.css': 'text/css', '.woff2': 'font/woff2', '.woff': 'font/woff' })[ext] || 'application/octet-stream')
  if (ext === '.html') {
    const monitoring = `<script>addEventListener('error',()=>fetch('/__client-error',{method:'POST',body:'error'}));addEventListener('unhandledrejection',()=>fetch('/__client-error',{method:'POST',body:'rejection'}))</script>`
    res.end(fs.readFileSync(filename, 'utf8').replace('<head>', '<head>' + monitoring)); return
  }
  fs.createReadStream(filename).pipe(res)
})
server.listen(Number(process.argv[2] || 0), '127.0.0.1', () => console.log(`Fixture: http://127.0.0.1:${server.address().port}`))
