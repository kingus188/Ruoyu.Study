// Follow one mixed-subject upload through two signed-in portals and a shared synthetic BFF.
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { pathToFileURL } = require('node:url')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

async function run() {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const base = 'http://127.0.0.1:' + server.address().port
  const browser = await chromium.launch()
  const output = process.env.EMENDA_SCREENSHOT_DIR
  if (output) fs.mkdirSync(output, { recursive: true })
  try {
    const paper = await browser.newPage({ viewport: { width: 740, height: 1080 } })
    await paper.goto(pathToFileURL(path.join(__dirname, 'fixtures/emenda-worksheet.html')).href)
    await paper.evaluate(() => document.fonts.ready)
    await paper.locator('#question-12 + article .work').evaluate(el => { el.textContent = '2x = 12，x = …' })
    const math = await paper.screenshot()
    const mathCrop = await paper.locator('#question-12').screenshot()
    await paper.locator('main').evaluate(node => {
      node.innerHTML = '<div class="meta">七年级英语　·　课堂练习</div><h1 class="title">Simple past tense</h1><h3>用所给动词的正确形式填空</h3><article><p>15. Yesterday, Amy ____ (go) to school.</p><div class="work">goes <span class="mark">×</span></div></article>'
    })
    const englishCrop = await paper.locator('main article').screenshot()
    await paper.locator('main').evaluate(el => el.insertAdjacentHTML('beforeend', '<article><p>16. Last Sunday, we ____ (visit) a museum.</p></article>'))
    const english = await paper.screenshot()
    await paper.close()

    function question(n, subject, statement, studentAnswer, referenceAnswer) {
      const sourceId = 'source-' + n
      return {
        question: { id: 'q' + n, subject, questionNumber: String(n), statement, studentAnswer, referenceAnswer,
          explanation: '', evidence: '', outcome: 'incorrect', regions: [{ sourceId, x0: 0, y0: 0, x1: 1, y1: 1 }] },
        itemId: 'item-' + n, itemDeleted: false, images: [{ sourceId, width: 650, height: 150 }]
      }
    }
    const questions = [question(12, 2, '解方程：3(x − 2) = 12。', 'x = 14/3', 'x = 6'),
      question(15, 3, 'Yesterday, Amy ____ (go) to school.', 'goes', 'went')]
    const reviews = new Map([['q12', 1], ['q15', 1]])
    const writes = []
    const errors = []
    async function portal(role) {
      const teacher = role === 'teacher'
      const p = await browser.newPage({ viewport: { width: 390, height: 844 }, locale: 'zh-CN', hasTouch: true })
      p.on('pageerror', error => errors.push(error.message))
      p.setDefaultTimeout(10000)
      await p.route('**/api/emenda/**', async route => {
        const url = new URL(route.request().url())
        const endpoint = url.pathname
        const ok = data => route.fulfill({ json: { success: true, data } })
        if (endpoint.endsWith('/options')) return ok({ enabled: true, canUpload: !teacher, canReview: true,
          reviewSubjects: teacher ? [2] : undefined, canReadOriginals: true })
        if (endpoint.endsWith('/extractions') || endpoint.endsWith('/sample-job')) {
          const list = endpoint.endsWith('/extractions')
          const pending = questions.filter(q => q.question.outcome === 'unknown' || reviews.get(q.question.id) === 1)
          const count = pending.filter(q => !teacher || q.question.subject === 2).length
          const progress = { state: count ? 'pending' : pending.length ? 'otherSubjects' : 'reviewed', pendingCount: count }
          const job = { id: 'sample-job', studentId: url.searchParams.get('studentId'), grade: 7, status: 'Succeeded',
            createdAt: '2026-11-28T02:30:00Z', updatedAt: '2026-11-28T02:31:00Z', version: questions.length === 2 ? 2 : 3, questions,
            sources: [12, 15].map(n => ({ id: 'source-' + n, width: 740, height: 1080 })) }
          return list ? route.fulfill({ json: { success: true, data: [{ ...job, reviewProgress: progress }], hasMore: false } }) : ok(job)
        }
        if (endpoint.includes('/sources/')) return route.fulfill({ contentType: 'image/png', body: endpoint.endsWith('source-12') ? math : english })
        const target = questions.find(q => endpoint.includes('/questions/' + q.question.id + '/'))
        if (!target) return route.continue()
        const id = target.question.id
        assert.notEqual(target.question.outcome, 'unknown', 'An unlinked question cannot request an item, a crop or a write.')
        if (endpoint.includes('/images/')) return route.fulfill({ contentType: 'image/png', body: id === 'q12' ? mathCrop : englishCrop })
        if (endpoint.endsWith('/mistake')) return ok({ id: target.itemId, reviewStatus: reviews.get(id) })
        if (endpoint.endsWith('/review')) {
          assert(!teacher || target.question.subject === 2)
          assert.equal(reviews.get(id), 1)
          const body = route.request().postDataJSON()
          assert.equal(body.expectedVersion, 2)
          assert.equal(body.reviewStatus, 2)
          reviews.set(id, 2)
          writes.push([role, id])
          return ok({ success: true })
        }
        return route.continue()
      })
      await p.goto(base + (teacher ? '/teacher/' : '/'))
      await p.locator('.login-landing-btn').click()
      await p.getByLabel('账号', { exact: true }).fill('fixture-account')
      await p.getByLabel('密码', { exact: true }).fill('fixture-password')
      await p.locator('button[type=submit]').click()
      const list = p.getByRole('region', { name: '上传记录', exact: true })
      const card = list.locator('.upload-card')
      async function capture(step, label, action) {
        await card.getByText(label, { exact: true }).waitFor()
        await card.getByText(action + ' ›', { exact: true }).waitFor()
        assert.equal(await card.count(), 1)
        await card.scrollIntoViewIfNeeded()
        await card.locator('img').evaluate(img => img.decode())
        if (output) {
          await p.evaluate(() => document.fonts.ready)
          await list.screenshot({ path: path.join(output, step + '-' + role + '.png'), scale: 'css', animations: 'disabled' })
        }
      }
      async function confirm(id) {
        await card.click()
        if (teacher) {
          const foreign = p.locator('[data-question-id=q15]')
          await foreign.waitFor()
          assert.equal(await foreign.getByRole('button', { name: '确认错题', exact: true }).count(), 0)
        }
        const row = p.locator('[data-question-id=' + id + ']')
        await row.getByRole('button', { name: '确认错题', exact: true }).click()
        await row.getByRole('button', { name: '确定收录' }).click()
        await row.getByRole('button', { name: /已确认.*展开/ }).waitFor()
        await p.getByRole('button', { name: '关闭详情' }).click()
      }
      return { p, card, capture, confirm }
    }
    const [student, teacher] = await Promise.all([portal('student'), portal('teacher')])
    await Promise.all([student.capture(1, '待核对 2 题', '去核对'), teacher.capture(1, '待核对 1 题', '去核对')])
    await teacher.confirm('q12')
    await student.p.reload()
    await Promise.all([student.capture(2, '待核对 1 题', '去核对'), teacher.capture(2, '其他学科待核对', '查看结果')])
    await student.confirm('q15')
    await teacher.p.reload()
    await Promise.all([student.capture(3, '已核对', '查看结果'), teacher.capture(3, '已核对', '查看结果')])
    assert.deepEqual(writes, [['teacher', 'q12'], ['student', 'q15']])
    // A new extraction result includes one unresolved question on each source page.
    for (const [n, subject, sourceId, statement, evidence] of [
      [13, 2, 'source-12', '解方程：2x + 5 = 17。', '最后一行的答案看不清。'],
      [16, 3, 'source-15', 'Last Sunday, we ____ (visit) a museum.', '照片里没看到填空的答案。']
    ]) {
      const row = question(n, subject, statement, null, '')
      row.question.outcome = 'unknown'
      row.question.evidence = evidence
      row.question.regions[0].sourceId = sourceId
      row.images = []
      row.itemId = null
      questions.push(row)
    }
    for (const [role, session] of [['student', student], ['teacher', teacher]]) {
      await session.p.reload()
      await session.capture('mixed', role === 'student' ? '待核对 2 题' : '待核对 1 题', '去核对')
      await session.card.click()
      const dialog = session.p.getByRole('dialog', { name: '上传记录详情' })
      await dialog.locator('[data-question-id=q12] .confirmed-toggle').waitFor()
      await dialog.getByRole('list', {name:'核对进度'}).getByText(role === 'student' ? '待核对 2 题' : '待核对 1 题').waitFor()
      assert.doesNotMatch(await dialog.innerText(), /题看不出对错|请再看一眼|待判定/)
      assert.deepEqual(await dialog.locator('.question').evaluateAll(nodes => nodes.map(n => n.dataset.questionId)), ['q12', 'q13', 'q15', 'q16'])
      for (const id of ['q13', 'q16']) {
        const row = dialog.locator('[data-question-id=' + id + ']')
        if (role === 'teacher' && id === 'q16') {
          await row.getByText('仅查看', { exact: true }).waitFor()
          assert.equal(await row.locator('button:disabled').count(), 0)
        } else {
          for (const name of [/^修改/, /^不是错题/, /^确认错题/]) assert(await row.getByRole('button', { name }).isDisabled())
          await row.getByText('本题操作即将开放', { exact: true }).waitFor()
        }
        if (output) await row.screenshot({ path: path.join(output, role + '-' + id + '.png'), animations: 'disabled', scale: 'css' })
      }
      await dialog.locator('[data-question-id=q16]').getByRole('button', { name: '查看第 2 张原图' }).click()
      await dialog.getByRole('button', { name: '放大第 2 张原图' }).waitFor()
      if (output) {
        await session.p.setViewportSize({width:1366,height:960})
        await dialog.locator('.detail-body').evaluate(el => el.scrollTop = 0)
        await dialog.screenshot({path:path.join(output, role + '-desktop.png'), animations:'disabled', scale:'css'})
      }
    }
    assert.deepEqual(errors, [])
    console.log('Both portals passed all three stages for the same mixed-subject upload.')
  } finally {
    await browser.close()
    await new Promise(resolve => server.close(resolve))
  }
}
run().catch(error => { console.error(error); process.exitCode = 1 })
