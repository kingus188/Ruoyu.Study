const assert = require('node:assert/strict')
const { test } = require('node:test')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')
const { randomUUID } = require('node:crypto')

const paper = { id: randomUUID(), title: '数学期末测试', subject: 2, pageCount: 2, score: 92, maxScore: 100 }
const pageId = randomUUID()
const correction = { id: randomUUID(), statement: '检查等式', referenceAnswer: 'x = 3', explanation: '代入原式验算。' }
const entry = revision => ({ revision, publishedAt: '2026-12-10T10:00:00Z', stale: revision === 1 })
const view = revision => ({
  sources: { originals: [{ position: 2, id: pageId }] },
  document: { version: 1, blocks: [
    { kind: 'heading', target: 'h-review', level: 1, children: [{ kind: 'text', text: '验算能挽回的分数 ' + revision }] },
    { kind: 'paragraph', children: [{ kind: 'text', text: '<script>alert(1)</script>' }, { kind: 'math', text: 'x^2' }] },
    { kind: 'exam-score', value: { earned: 91, maximum: 100 } },
    { kind: 'callout', target: 'suggestion', children: [{ kind: 'text', text: correction.explanation }] },
    { kind: 'exam-page', target: pageId, value: 2 },
  ] },
})

for (const teacher of [false, true]) test(teacher ? 'teacher keeps edits across competing revisions and explicitly publishes' :
  'learner reads retained reports by touch without draft operations', async t => {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  t.after(() => server.close())
  const browser = await chromium.launch()
  t.after(() => browser.close())
  const page = await browser.newPage({ viewport: teacher ? { width: 1280, height: 880 } : { width: 390, height: 844 },
    hasTouch: !teacher, locale: 'zh-CN' })
  page.setDefaultTimeout(6000)
  const errors = []
  page.on('pageerror', e => errors.push(e.message))
  let denied = false, empty = true, published = 2, saves = 0, publishes = 0
  let draft = { number: 2, body: '# 教师草稿' }
  const fingerprint = 'b'.repeat(64)
  const writes = []
  if (teacher) await page.route(/\/api\/auth\/(password-login|me|refresh)$/, async route => {
    const data = await (await route.fetch()).json()
    Object.assign(data.userInfo, { subjects: [2, 3], subjectsName: '数学、英语' })
    await route.fulfill({ json: data })
  })
  await page.route('**/api/emenda/options', route => route.fulfill({ json: {
    success: true, data: { enabled: true, canUpload: !teacher, canReview: !teacher, worksheetArchives: true },
  } }))
  await page.route('**/api/students/*/exams**', async route => {
    const req = route.request(), url = new URL(req.url())
    const resource = url.pathname.split('/exams')[1].split('/').slice(2).join('/')
    const ok = data => route.fulfill({ json: { success: true, data } })
    if (url.pathname.endsWith('/exams')) return ok({ items: [paper], subjects: [2, 3], hasMore: false })
    if (!resource) return ok(paper)
    if (resource === 'annotations/summary') return ok({ positions: [] })
    if (resource.endsWith('/annotation')) return ok({ document: { version: 1, marks: [] } })
    if (resource.startsWith('pages/')) return route.fulfill({ contentType: 'image/svg+xml',
      body: '<svg xmlns="http://www.w3.org/2000/svg" width="500" height="680"><rect width="500" height="680" fill="white"/></svg>' })
    if (denied) return route.fulfill({ status: 403 })
    if (resource === 'corrections') return ok({ examId: paper.id, items: [correction], hasMore: false })
    if (resource === 'report/history') return ok(empty ? [] : [entry(published), entry(1)])
    if (resource === 'report/published') {
      const revision = Number(url.searchParams.get('revision'))
      return ok({ ...view(revision), publication: entry(revision) })
    }
    writes.push(resource)
    if (resource === 'report/draft') {
      if (req.method() === 'GET') return ok(draft)
      const body = req.postDataJSON()
      assert.equal(body.expectedRevision, draft.number)
      if (!saves++) {
        draft = { number: 3, body: '# 已保存的另一版' }
        return route.fulfill({ status: 409, json: { errorCode: 'report_revision_changed', currentRevision: 3 } })
      }
      draft = { number: 4, body: body.body }
      return ok(draft)
    }
    if (resource === 'report/preview') return ok({ ...view(4), revision: 4, published, fingerprint })
    if (resource === 'report/publish') {
      const body = req.postDataJSON()
      assert.equal(body.expectedPublished, 2)
      assert.equal(body.expectedRevision, 4)
      assert.equal(body.fingerprint, fingerprint)
      assert(body.requestKey)
      publishes++
      published = 4
      return ok({ revision: published })
    }
    return route.fulfill({ status: 404 })
  })
  const button = name => page.getByRole('button', { name, exact: true })
  const tab = name => page.getByRole('tab', { name, exact: true })
  await page.goto('http://127.0.0.1:' + server.address().port + (teacher ? '/teacher/' : '/'))
  await page.locator('.login-landing-btn').click()
  await page.getByLabel('账号', { exact: true }).fill('fixture')
  await page.getByLabel('密码', { exact: true }).fill('fixture')
  await page.locator('button[type=submit]').click()
  await button('考试档案').click()
  await page.locator('.exams .record').click()
  await button('放大原卷').waitFor()
  await tab('原卷与批注').press('ArrowRight')
  await page.getByText(/还没有已发布的分析/).waitFor()
  empty = false
  await tab('关联错题').click()
  await page.getByText(/检查等式/).waitFor()
  if (teacher) await tab('关联错题').press('ArrowLeft')
  else await tab('试卷分析').tap()
  await page.getByRole('heading', { name: '验算能挽回的分数 2' }).waitFor()
  assert.equal(await page.locator('.reading script').count(), 0)
  await page.locator('.reading .katex').waitFor()
  if (process.env.EXAM_REPORT_SCREENSHOTS) await page.screenshot({
    path: require('node:path').join(process.env.EXAM_REPORT_SCREENSHOTS, teacher ? 'teacher.png' : 'learner.png'),
  })
  if (!teacher) {
    assert.equal(await button('编辑分析').count(), 0)
    assert.equal(await page.locator('details[open]').count(), 0)
    await page.locator('.report-reader summary').tap()
    await button('验算能挽回的分数 2').tap()
    assert.equal(await page.locator('.report-reader details[open]').count(), 0)
  }
  await page.getByLabel('发布记录').selectOption('1')
  await page.getByText(/原卷资料已有变化/).waitFor()
  await button('查看原卷 · 第 2 页 ↗').click()
  await page.locator('.record-photos').getByText('2 / 2', { exact: true }).waitFor()
  await tab('试卷分析').click()
  await page.getByRole('heading', { name: '验算能挽回的分数 1' }).waitFor()
  if (teacher) {
    await button('编辑分析').click()
    const area = page.getByLabel('分析正文 · Markdown')
    await area.fill('# 本地未保存内容')
    await page.getByLabel('插入引用').selectOption('::exam-score')
    const mine = await area.inputValue()
    assert(mine.includes('::exam-score'))
    await button('返回试卷列表').click()
    await button('继续编辑').click()
    assert.equal(await area.inputValue(), mine)
    await button('保存草稿').click()
    await page.getByText('# 已保存的另一版').waitFor()
    assert.equal(await area.inputValue(), mine)
    await button('保留我的内容，以新版为基础').click()
    await button('保存草稿').click()
    await button('预览已保存草稿').click()
    await page.getByText('学生视图预览 · 第 4 版').waitFor()
    assert.equal(publishes, 0)
    await button('发布给学生').click()
    await page.getByRole('heading', { name: '验算能挽回的分数 4' }).waitFor()
    assert.equal(publishes, 1)
  } else assert.deepEqual(writes, [])
  assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
  await tab('原卷与批注').click()
  await page.locator('.record-photos').getByText('2 / 2', { exact: true }).waitFor()
  denied = true
  await tab('试卷分析').click()
  await page.getByText(/试卷已不可用/).waitFor()
  assert.equal(await page.locator('.reading,.record-photos,.draft').count(), 0)
  assert.deepEqual(errors, [])
})
