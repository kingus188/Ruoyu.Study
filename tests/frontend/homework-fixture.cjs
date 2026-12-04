// Real student build with owned, synthetic homework responses; no production services or credentials.
const { createFixture } = require('./login-fixture.cjs')
const students = [
  { id: '11111111-1111-1111-1111-111111111111', name: '验收学生甲', gradeName: '七年级', isDefault: true },
  { id: '22222222-2222-2222-2222-222222222222', name: '验收学生乙', gradeName: '八年级', isDefault: false },
]
const token = `eyJhbGciOiJub25lIn0.${Buffer.from(JSON.stringify({ sub: 'homework-fixture', exp: 4102444800 })).toString('base64url')}.fixture`
function createHomeworkFixture() {
  const fixture = createFixture(), original = fixture.server.listeners('request')[0]
  fixture.server.removeListener('request', original)
  const queries = []
  let fail = false, delay = 0
  const rows = Array.from({ length: 28 }, (_, index) => {
    const date = new Date(); date.setDate(date.getDate() - (index < 25 ? index % 5 : index === 25 ? 20 : 100)); date.setHours(12, 0, 0, 0)
    return { id: `00000000-0000-0000-0000-${String(index + 1).padStart(12, '0')}`, studentId: students[index === 27 ? 1 : 0].id,
      subject: index % 2 ? 3 : 2, status: index % 3 + 1, title: `${index % 2 ? '英语阅读' : '数学练习'} · 第 ${index + 1} 份`,
      createdAt: (index === 27 ? new Date() : date).toISOString(), homeworkType: 'Normal', gradingType: 'Points', maxScore: 100, detail: null }
  })
  fixture.server.on('request', async (req, res) => {
    const url = new URL(req.url, 'http://fixture')
    const json = (value, status = 200) => { res.statusCode = status; res.setHeader('Content-Type', 'application/json'); res.end(JSON.stringify(value)) }
    if (url.pathname === '/__homework_control') {
      let raw = ''; for await (const chunk of req) raw += chunk
      const control = JSON.parse(raw || '{}')
      fail = control.fail ?? fail; delay = control.delay ?? delay
      json({ fail, delay }); return
    }
    if (url.pathname === '/__homework_evidence') { json({ queries, clientErrors: fixture.clientErrors }); return }
    if (/\/api\/auth\/(password-login|sms-login|me|sso)$/.test(url.pathname)) {
      for await (const _ of req) { /* Never store credentials. */ }
      json({ success: true, accessToken: token, refreshToken: 'fixture-refresh', students, hasStudent: true, studentLookupConfirmed: true, isTeacher: false,
        userInfo: { userId: 'homework-fixture', username: 'fixture-account', authMethod: 'Password' } }); return
    }
    if (url.pathname === '/api/student/open-subjects') {
      json({ success: true, data: [{ subject: 2, subjectName: '数学' }, { subject: 3, subjectName: '英语' }] }); return
    }
    if (url.pathname === '/api/homework') {
      queries.push(Object.fromEntries(url.searchParams))
      const pause = delay; if (pause) await new Promise(resolve => setTimeout(resolve, pause))
      if (fail) { json({ success: false, message: 'Fixture unavailable' }, 503); return }
      const q = url.searchParams, from = Date.parse(q.get('createdFrom')), before = Date.parse(q.get('createdBefore'))
      const scoped = rows.filter(row => row.studentId === q.get('studentId') && Date.parse(row.createdAt) >= from && Date.parse(row.createdAt) < before)
      const counts = { 0: scoped.length, 1: 0, 2: 0, 3: 0 }; scoped.forEach(row => counts[row.status]++)
      const selected = scoped.filter(row => !q.get('status') || row.status === Number(q.get('status')))
        .sort((a, b) => b.createdAt.localeCompare(a.createdAt) || b.id.localeCompare(a.id))
      const page = Number(q.get('page') || 1), size = Number(q.get('size') || 20)
      json({ success: true, data: { items: selected.slice((page - 1) * size, page * size), statusCounts: counts,
        pageMeta: { page, size, totalCount: selected.length, totalPages: Math.ceil(selected.length / size) } } }); return
    }
    if (/^\/api\/homework\/[a-f\d-]+$/.test(url.pathname)) {
      const row = rows.find(item => item.id === url.pathname.split('/').at(-1))
      json({ success: true, data: { ...row, detail: { imagePaths: [], gradeValue: row?.status === 3 ? 90 : null } } }); return
    }
    return original(req, res)
  })
  return { ...fixture, queries }
}
module.exports = { createHomeworkFixture }
if (require.main === module) {
  const { server } = createHomeworkFixture()
  server.listen(0, '127.0.0.1', () => console.log(`Homework fixture: http://127.0.0.1:${server.address().port}`))
}
