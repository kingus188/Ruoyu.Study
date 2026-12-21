// Loopback-only browser fixture. Serves real Portal builds with synthetic Emenda and legacy BFF data.
// This is not an Emenda server/model or production authorization acceptance test.
const http = require('node:http'), fs = require('node:fs'), path = require('node:path')
const root = path.resolve(__dirname, '../..'), requests = []
const studentA = '11111111-1111-1111-1111-111111111111', studentB = '22222222-2222-2222-2222-222222222222'
const students = [{ id: studentA, name: '识题验收学生', grade: 8, gradeName: '八年级', isDefault: true }, { id: studentB, name: '切换验收学生', grade: 8, gradeName: '八年级' }]
const token = `e30.${Buffer.from(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 })).toString('base64url')}.fixture`
const state = { enabled: true, delay: 0, failImage: false, reviewStatus: 1, admission: false }
function question(id, number, outcome = 'incorrect') {
  return { question: { id, questionNumber: number, subject: 3, statement: 'Read the passage and choose the correct answer. 跨页题目按原图顺序阅读。', studentAnswer: 'A', referenceAnswer: 'B', explanation: '过去时态与上下文的时间线保持一致。', outcome, evidence: '原图中可见学生选择 A，参考答案为 B。', regions: [{ sourceId: 'source-2', x0: 0, y0: 0, x1: 1, y1: 1 }, { sourceId: 'source-1', x0: 0, y0: 0, x1: 1, y1: 1 }] }, itemId: outcome !== 'correct' ? 'item-' + id : null, itemDeleted: false, images: outcome === 'correct' ? [] : [{ sourceId: 'source-2', width: 900, height: 220 }, { sourceId: 'source-1', width: 900, height: 220 }] }
}
function withImageLinks(job) {
  function links(path) {
    const url = '/api/emenda/extractions/' + job.id + path + '?studentId=' + encodeURIComponent(job.studentId)
    return { displayUrl: url + '&size=small', detailUrl: url + '&size=small', thumbnailUrl: url + '&size=thumbnail', fullscreenUrl: url + '&size=medium', originalUrl: url }
  }
  for (const source of job.sources) source.links = links('/sources/' + source.id)
  for (const view of job.questions) view.images.forEach((crop, index) => {
    crop.links = links('/questions/' + view.question.id + '/images/' + job.version + '/' + index)
  })
  return job
}
function job(studentId, failed = false) {
  return withImageLinks({ id: failed ? 'failed-job' : 'sample-job', studentId, grade: 8, status: failed ? 'Failed' : state.admission ? 'Queued' : 'Succeeded', summary: failed || state.admission ? undefined : {total:3,incorrect:2}, version: 2, errorCode: failed ? 'fixture_model_unavailable' : null, createdAt: '2026-11-17T08:00:00Z', updatedAt: '2026-11-17T08:05:00Z', sources: [{ id: 'source-2', width: 900, height: 1200 }, { id: 'source-1', width: 900, height: 1200 }], questions: failed || state.admission ? [] : [question('q1', '<b>12</b>'), question('q2', '12', 'correct'), question('q3', null, 'unknown')] })
}
function loginData(role) {
  return { success: true, accessToken: token, refreshToken: 'synthetic-browser-fixture', userInfo: { userId: 'fixture-account', username: 'fixture-account', authMethod: 'Password', subjects: [3], subjectsName: '英语', roles: [role === 'user' ? 'student' : role] }, students, hasStudent: true, studentLookupConfirmed: true, isTeacher: role === 'teacher' }
}
function image(part) {
  const text = part ? 'Part 2: continue reading the question.' : 'Part 1: A photo can contain the beginning of one question.'
  return `<svg xmlns="http://www.w3.org/2000/svg" width="900" height="220" viewBox="0 0 900 220"><rect width="900" height="220" fill="#fbf8f0"/><path d="M25 175H875" stroke="#ded5c7"/><text x="30" y="60" font-family="serif" font-size="28" fill="#202b26">Question 12 · ${part ? 'continuation' : 'beginning'}</text><text x="30" y="115" font-family="sans-serif" font-size="21" fill="#34423a">${text}</text><text x="30" y="155" font-family="sans-serif" font-size="20" fill="#34423a">Student answer: A. Reference answer: B.</text></svg>`
}
function createFixture() {
  const server = http.createServer(async (req, res) => {
    try {
      const url = new URL(req.url, 'http://fixture'), role = url.pathname.startsWith('/teacher/') ? 'teacher' : 'user'
      const route = url.pathname.replace(/^\/teacher/, ''), json = (data, status = 200) => { if (res.destroyed) return; res.writeHead(status, { 'Content-Type': 'application/json', 'Cache-Control': 'no-store' }); res.end(JSON.stringify(data)) }
      if (url.pathname === '/__evidence') { json({ requests, state }); return }
      if (url.pathname === '/__control' && req.method === 'POST') {
        let raw = ''; for await (const chunk of req) raw += chunk
        const control = JSON.parse(raw)
        for (const key of ['enabled', 'failImage', 'admission']) if (typeof control[key] === 'boolean') state[key] = control[key]
        if (Number.isFinite(control.delay)) state.delay = Math.max(0, control.delay)
        if ([1, 2, 3].includes(control.reviewStatus)) state.reviewStatus = control.reviewStatus
        json(state); return
      }
      if (route.startsWith('/api/')) {
        const multipart = (req.headers['content-type'] || '').startsWith('multipart/form-data')
        let raw = ''; for await (const chunk of req) { if (!multipart && !route.endsWith('/worksheet-pages')) raw += chunk }
        const body = raw ? JSON.parse(raw) : {}
        requests.push({ path: url.pathname + url.search, method: req.method, fields: Object.keys(body), multipart, bearerPresent: /^Bearer /.test(req.headers.authorization || '') })
        const ok = data => json({ success: true, data }), studentId = url.searchParams.get('studentId') || studentA
        if (route.endsWith('/worksheet-pages/policy')) { ok({ maxUploadBytes: 15728640, maxInputEdge: 16384, maxInputPixels: 48000000, targetEdge: 8192, targetPixels: 16000000 }); return }
        if (route.endsWith('/worksheet-pages') && req.method === 'PUT') { ok({ imageId: require('node:crypto').randomUUID() }); return }
        if (route === '/api/auth/login-options') { json({ passwordEnabled: true, smsLoginEnabled: false }); return }
        if (route.endsWith('-login') || route === '/api/auth/me' || route === '/api/auth/refresh') { json(loginData(role)); return }
        if (route === '/api/auth/check-teacher') { json({ success: true, isTeacher: role === 'teacher' }); return }
        if (route === '/api/enum-options') { json({ subjects: [{ value: 3, displayName: '英语' }], grades: [] }); return }
        if (route === '/api/student/open-subjects') { json({ success: true, subjects: [3], data: [{ subject: 3, subjectName: '英语' }] }); return }
        if (route === '/api/emenda/options') { ok({ enabled: state.enabled, canUpload: state.enabled && role === 'user', canReview: state.enabled }); return }
        if (route.startsWith('/api/emenda/')) {
          const delay = state.delay
          if (delay) await new Promise(resolve => setTimeout(resolve, delay))
          if (!state.enabled) { json({ success: false, errorCode: 'EMENDA_UNAVAILABLE' }, 503); return }
          if (route === '/api/emenda/extractions') {
            if (req.method === 'POST') { state.admission = true; json({ success: true, data: job(studentId) }, 202); return }
            json({ success: true, data: studentId === studentA ? [job(studentId), job(studentId, true)] : [], hasMore: false }); return
          }
          if (/\/sources\/|\/images\//.test(route)) {
            if (state.failImage) { json({ success: false, errorCode: 'FIXTURE_IMAGE_FAILURE' }, 502); return }
            res.writeHead(200, { 'Content-Type': 'image/svg+xml', 'Cache-Control': 'no-store' }); res.end(image(route.endsWith('/1') || route.endsWith('source-1'))); return
          }
          if (route.endsWith('/mistake')) { ok({ id: 'item-q1', reviewStatus: state.reviewStatus, rootCause: '需核对上下文时态与原始作答。' }); return }
          if (route.endsWith('/review')) {
            if (body.expectedVersion !== job(studentId).version || state.reviewStatus !== 1) { json({ success: false, errorCode: 'CONFLICT' }, 409); return }
            state.reviewStatus = body.reviewStatus; ok({ success: true }); return
          }
          if (route.endsWith('/retry')) { state.admission = true; ok(job(studentId)); return }
          ok(job(studentId, route.endsWith('failed-job'))); return
        }
        if (route === '/api/mistake/list' || route === '/api/pending/list') { json({ success: true, data: [], items: [], total: 0, totalCount: 0, totalPages: 0 }); return }
        json({ success: true, data: [], items: [], jobs: [], total: 0, totalCount: 0 }); return
      }
      const dist = path.join(root, `src/${role === 'user' ? 'user' : role}_portal/frontend/dist`), file = path.resolve(dist, route.replace(/^\//, '') || 'index.html')
      if (!file.startsWith(dist + path.sep) || !fs.existsSync(file) || !fs.statSync(file).isFile()) { res.writeHead(404); res.end('Build the selected Portal before opening this fixture.'); return }
      const contentType = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.css': 'text/css', '.svg': 'image/svg+xml', '.woff2': 'font/woff2' }[path.extname(file)] || 'application/octet-stream'
      res.writeHead(200, { 'Content-Type': contentType }); fs.createReadStream(file).pipe(res)
    } catch (error) { if (!res.headersSent) res.writeHead(500); res.end('Fixture request failed.'); console.error(error.message) }
  })
  return { server, state, requests }
}
if (require.main === module) {
  const { server } = createFixture()
  server.listen(Number(process.env.PORT || 0), '127.0.0.1', () => console.log(`Emenda browser fixture: http://127.0.0.1:${server.address().port}/ (also /teacher/)`))
  process.on('SIGINT', () => server.close(() => process.exit(0)))
  process.on('SIGTERM', () => server.close(() => process.exit(0)))
}
// Enter the image galleries through a worksheet with published analysis results.
async function mockAnalyzedWorksheet(page, options = {}, photos = []) {
  const sheet = { id: 'sheet', pageCount: 2, createdAt: new Date().toISOString(), analysisJob: 'sample-job',
    resultTotal: 3, resultIncorrect: 1, resultUncertain: 1 }
  await page.route('**/api/emenda/options', async route => {
    const result = await (await route.fetch()).json()
    Object.assign(result.data, { worksheetArchives: true }, options)
    await route.fulfill({ json: result })
  })
  await page.route('**/api/students/*/worksheets**', route => {
    const request = route.request()
    const parts = new URL(request.url()).pathname.split('/').slice(5)
    if (parts[1] === 'pages') {
      const png = photos[Number(parts[2]) - 1]
      return png ? route.fulfill({ contentType: 'image/png', body: png })
        : route.fulfill({ contentType: 'image/svg+xml', body: image(false) })
    }
    if (request.method() === 'PUT') {
      Object.assign(sheet, { id: parts[0], createdAt: new Date().toISOString(), analysisJob: null,
        resultTotal: null, resultIncorrect: null, resultUncertain: null })
    }
    if (parts[0] === sheet.id) return route.fulfill({ json: { success: true, data: sheet } })
    return route.fulfill({ json: { success: true, data: { items: [sheet], hasMore: false } } })
  })
  return sheet
}

module.exports = { withImageLinks, createFixture, mockAnalyzedWorksheet }
