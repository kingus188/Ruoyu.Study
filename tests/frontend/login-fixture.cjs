// Local browser fixture: serves real production builds and synthetic BFF responses.
// Request evidence records field names only; never records credential values.
const http = require('node:http')
const fs = require('node:fs')
const path = require('node:path')
const root = path.resolve(__dirname, '../..')
function createFixture() {
let scenario = 'success'
let changeScenario = 'success'
let changeDelay = 0
const methods = { user: 'Password', teacher: 'Password', assistant: 'Password' }
const clientErrors = []
const requests = []
const capability = Object.fromEntries(['user', 'teacher', 'assistant'].map(key => [key, { smsLoginEnabled: true, scenario: 'success', delay: 0 }]))
const sending = Object.fromEntries(['user', 'teacher', 'assistant'].map(key => [key, { scenario: 'success', delay: 0 }]))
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
    const sites = ['user', 'teacher', 'assistant'].includes(control.portal) ? [control.portal] : Object.keys(capability)
    for (const site of sites) {
      if (typeof control.smsLoginEnabled === 'boolean') capability[site].smsLoginEnabled = control.smsLoginEnabled
      if (typeof control.capabilityScenario === 'string') capability[site].scenario = control.capabilityScenario
      if (Number.isFinite(control.capabilityDelay)) capability[site].delay = Math.max(0, control.capabilityDelay)
      if (typeof control.sendScenario === 'string') sending[site].scenario = control.sendScenario
      if (Number.isFinite(control.sendDelay)) sending[site].delay = Math.max(0, control.sendDelay)
    }
    if (typeof control.scenario === 'string') scenario = control.scenario
    if (typeof control.changeScenario === 'string') changeScenario = control.changeScenario
    if (Number.isFinite(control.changeDelay)) changeDelay = Math.max(0, control.changeDelay)
    if (typeof control.authMethod === 'string') {
      if (['user', 'teacher', 'assistant'].includes(control.portal)) methods[control.portal] = control.authMethod
      else Object.keys(methods).forEach(key => { methods[key] = control.authMethod })
    }
    json({ scenario, changeScenario, changeDelay, methods, capability, sending }); return
  }
  if (url.pathname === '/__client-error' && req.method === 'POST') {
    for await (const _ of req) { /* Never retain arbitrary error text. */ }
    clientErrors.push('browser-error'); json({ success: true }); return
  }
  if (url.pathname === '/__evidence') { json({ scenario, changeScenario, requests, clientErrors, capability, sending }); return }
  if (pathname.startsWith('/api/')) {
    let raw = ''; for await (const chunk of req) raw += chunk
    const body = raw ? JSON.parse(raw) : {}
    requests.push({ path: url.pathname, method: req.method, fields: Object.keys(body), passwordWhitespacePreserved: typeof body.password === 'string' ? body.password.startsWith(' ') && body.password.endsWith(' ') : undefined, bearerPresent: /^Bearer .+/.test(req.headers.authorization || ''), currentWhitespacePreserved: typeof body.currentPassword === 'string' ? body.currentPassword.startsWith(' ') && body.currentPassword.endsWith(' ') : undefined, newWhitespacePreserved: typeof body.newPassword === 'string' ? body.newPassword.startsWith(' ') && body.newPassword.endsWith(' ') : undefined })
    if (pathname === '/api/auth/login-options') {
      const options = { ...capability[portal] }
      if (options.delay) await new Promise(resolve => setTimeout(resolve, options.delay))
      res.setHeader('Cache-Control', 'no-store')
      if (options.scenario === 'invalid') { res.end('{bad'); return }
      if (options.scenario === 'network') { res.setHeader('Content-Length', '100'); res.write('{'); setImmediate(() => res.destroy()); return }
      if (options.scenario === 'failure') { res.statusCode = 502; json({ success: false, code: 'LOGIN_OPTIONS_UNAVAILABLE', message: 'Fixture unavailable' }); return }
      if (options.scenario === 'malformed') { json({ passwordEnabled: true }); return }
      json({ passwordEnabled: true, smsLoginEnabled: options.smsLoginEnabled }); return
    }
    if (pathname.endsWith('-login')) {
      const method = pathname.includes('password-login') ? 'Password' : 'Sms'
      const loginScenario = scenario
      if (loginScenario === 'delay') await new Promise(resolve => setTimeout(resolve, 6000))
      if (method === 'Sms' && (!capability[portal].smsLoginEnabled || loginScenario === 'disabled')) { res.statusCode = 403; json({ success: false, code: 'SMS_LOGIN_DISABLED', message: '短信登录已停用，请使用账号密码登录' }); return }
      if (loginScenario === 'failure') { json({ success: false, message: 'Fixture permission denied' }); return }
      if (loginScenario === '502') { res.statusCode = 502; json({ success: false }); return }
      if (loginScenario === 'invalid') { res.end('{bad'); return }
      methods[portal] = method
      json(loginData(portal, method)); return
    }
    if (pathname === '/api/auth/sso') {
      if (!body.refreshToken || !/^Bearer .+/.test(req.headers.authorization || '')) { res.statusCode = 401; json({ success: false }); return }
      json(loginData(portal, 'RefreshToken')); return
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
    if (pathname === '/api/auth/send-sms-code') {
      const send = { ...sending[portal] }, enabled = capability[portal].smsLoginEnabled
      if (send.delay) await new Promise(resolve => setTimeout(resolve, send.delay))
      if (!enabled || send.scenario === 'disabled') { res.statusCode = 403; json({ success: false, code: 'SMS_LOGIN_DISABLED', message: '短信登录已停用，请使用账号密码登录' }); return }
      if (send.scenario === 'invalid') { res.end('{bad'); return }
      if (send.scenario === 'network') { res.setHeader('Content-Length', '100'); res.write('{'); setImmediate(() => res.destroy()); return }
      if (send.scenario === '502') { res.statusCode = 502; json({ success: false }); return }
      json({ success: send.scenario !== 'failure' }); return
    }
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
return { server, requests, clientErrors }
}
module.exports = { createFixture }
if (require.main === module) {
  const { server } = createFixture()
  server.listen(Number(process.argv[2] || 0), '127.0.0.1', () => console.log(`Fixture: http://127.0.0.1:${server.address().port}`))
}
