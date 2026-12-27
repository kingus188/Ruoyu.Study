// Exercise both built portals against one synthetic homework record.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

test('a teacher assigns one specific exercise and both portals download it with their own session', async t => {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  t.after(() => server.close())
  const browser = await chromium.launch()
  t.after(() => browser.close())
  const base = 'http://127.0.0.1:' + server.address().port
  const student = '11111111-1111-1111-1111-111111111111'
  const report = '22222222-2222-4222-8222-222222222222'
  const file = '33333333-3333-4333-8333-333333333333'
  const homework = '44444444-4444-4444-8444-444444444444'
  const archive = '/api/students/' + student + '/analysis-reports'
  const revision = archive + '/' + report + '/revisions/2'
  const path = revision + '/files/' + file + '?subject=3&exercise=1'
  const assignment = '/api/homework/analysis-exercises/' + [student,3,report,2,file].join('/')
  const item = { id: report, title: '英语阅读定位', summary: '先找依据', revision: 2, subject: 3, term: '九上', analysisDate: '2026-12-13' }
  const task = { id: homework, studentId: student, subject: 3, title: '阅读定位练习', status: 1, homeworkType: 'Normal',
    gradingType: 'CommentOnly', createdAt: new Date().toISOString(), detail: { imagePaths: [] },
    attachments: [{ kind: 'link', url: 'https://portal.test' + path, displayName: '定位练习.pdf' },
      { kind: 'link', url: 'https://example.org/help', displayName: '阅读提示' }] }
  const posts = [], downloads = [], errors = []
  let published = false, signedOut = false
  const reviews = []
  async function login(teacher) {
    const page = await browser.newPage({ viewport: { width: 390, height: 844 }, acceptDownloads: true })
    page.setDefaultTimeout(6000)
    page.on('pageerror', e => errors.push(e.message))
    await page.route('**/*', async route => {
      const req = route.request(), url = new URL(req.url())
      if (url.origin !== base) { errors.push(url.origin); return route.abort() }
      const p = url.pathname.replace(/^\/teacher/, '')
      const json = data => route.fulfill({ json: data })
      if (p === archive) return json({ items: [item], hasMore: false })
      if (p === revision) return json({ ...item, versions: [{ revision: 2, reason: '最新' }],
        body: { ...item, scope: '阅读作业', findings: [] },
        files: [{ id: file, audience: 'student', purpose: 'exercise', name: '定位练习.pdf', homeworkId: published ? homework : null },
          ...(teacher ? [{ id: 'key', audience: 'teacher', name: '答案.pdf', purpose: 'answer' },
            { id: 'guide', audience: 'teacher', name: '教师练习.pdf', purpose: 'exercise' }] : [])] })
      if (p + url.search === path) {
        downloads.push([teacher, !!req.headers().authorization])
        return route.fulfill({ contentType: 'application/octet-stream', body: '%PDF-1.7 synthetic' })
      }
      if (p === assignment && req.method() === 'POST') {
        posts.push(req.postDataJSON())
        published = true
        return json({ success: true, data: { homeworkId: homework } })
      }
      if (signedOut && p.startsWith('/api/')) return route.fulfill({ status: 401, json: { success: false } })
      if (p === '/api/homework/' + homework + '/review') {
        reviews.push(req.postDataJSON())
        Object.assign(task, { status: 3 })
        task.detail.reviewComments = req.postDataJSON().reviewComments
        return json({ success: true })
      }
      if (p === '/api/homework/' + homework) return json({ success: true, data: task })
      if (p === '/api/homework') return json({ success: true, data: { items: [task], pageMeta: { page: 1, size: 20, totalCount: 1, totalPages: 1 } } })
      return route.continue()
    })
    await page.goto(base + (teacher ? '/teacher/' : '/'))
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号', { exact: true }).fill('fixture-account')
    await page.getByLabel('密码', { exact: true }).fill('fixture-password')
    await page.locator('button[type=submit]').click()
    await page.getByRole('button', { name: '学情分析', exact: true }).click()
    await page.locator('.analysis-archive .report').click()
    await page.getByRole('heading', { name: '本版资料' }).waitFor()
    return page
  }
  async function download(page) {
    const link = page.locator('.assignment-attachments a')
    assert.equal(await link.count(), 1)
    assert.equal(await link.first().getAttribute('href'), 'https://example.org/help')
    const file = page.waitForEvent('download')
    await page.getByRole('button', { name: '下载练习 PDF', exact: true }).click()
    assert.equal((await file).suggestedFilename(), '定位练习.pdf')
  }
  const teacher = await login(true)
  const assign = teacher.getByRole('button', { name: '布置为作业', exact: true })
  assert.equal(await assign.count(), 1)
  await assign.click()
  const confirm = teacher.getByRole('button', { name: '确认布置' })
  await confirm.waitFor()
  assert.ok(await confirm.evaluate(button => {
    const rect = button.getBoundingClientRect()
    return document.elementFromPoint(rect.left + rect.width / 2, rect.top + rect.height / 2) === button
  }), 'the confirmation is visible above mobile navigation')
  await teacher.getByLabel('作业标题').fill(task.title)
  assert.equal(posts.length, 0)
  await teacher.getByRole('button', { name: '确认布置' }).click()
  await teacher.locator('.exercise-task').getByText('待提交').waitFor()
  assert.deepEqual(posts, [{ title: task.title, instructions: '完成附件中的练习后，拍照提交作答。' }])
  const studentPage = await login(false)
  assert.equal(await studentPage.locator('.exercise-task').count(), 0)
  await studentPage.locator('.portal-tabbar').getByRole('button', { name: /作业/ }).click()
  await studentPage.getByText(task.title, { exact: true }).first().click()
  await studentPage.getByText('学情练习', { exact: true }).waitFor()
  await download(studentPage)
  task.status = 3
  task.detail.reviewComments = '已找到原文'
  await teacher.getByRole('button', { name: /返回列表/ }).click()
  await teacher.locator('.analysis-archive .report').click()
  await teacher.locator('.exercise-task').getByText('已批阅').waitFor()
  await teacher.getByRole('button', { name: '查看作答', exact: true }).click()
  await teacher.getByText('已找到原文', { exact: true }).first().waitFor()
  await download(teacher)
  // This page takes the drawer away on every close, which is not an expired sign-in.
  const expired = teacher.getByText(/登录已过期/)
  const comment = teacher.getByLabel(/^评语/)
  const close = teacher.getByRole('button', { name: '关闭作业详情', exact: true })
  const open = teacher.getByRole('button', { name: '查看作答', exact: true })
  await close.click()
  await comment.waitFor({ state: 'detached' })
  Object.assign(task, { status: 2, canReview: true })
  task.detail.reviewComments = ''
  await open.click()
  await comment.fill('不要了')
  await close.click()
  await teacher.getByRole('button', { name: '放弃并关闭', exact: true }).click()
  await comment.waitFor({ state: 'detached' })
  assert.equal(await expired.count(), 0, 'giving up a comment is not an expired sign-in')
  await open.click()
  await comment.waitFor()
  assert.equal(await comment.inputValue(), '', 'a comment that was given up stays away')
  await comment.fill('先找依据，再选答案')
  await teacher.getByRole('button', { name: '完成批阅', exact: true }).click()
  await teacher.getByText('批阅完成', { exact: true }).first().waitFor()
  assert.equal(await expired.count(), 0, 'a recorded review is not called unsent')
  assert.equal(reviews.length, 1)
  // A sign-in that really ran out says so.
  await comment.waitFor({ state: 'detached' })
  await open.click()
  await comment.fill('写到一半')
  signedOut = true
  await teacher.getByRole('button', { name: '更新批阅', exact: true }).click()
  await expired.first().waitFor()
  assert.equal(posts.length, 1)
  assert.deepEqual(downloads, [[false, true], [true, true]])
  assert.deepEqual(errors, [])
})
