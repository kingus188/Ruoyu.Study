// Follow one mixed-subject upload through two signed-in portals and a shared synthetic BFF.
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { pathToFileURL } = require('node:url')
const { chromium } = require('playwright')
const { createFixture, withImageLinks } = require('./emenda-fixture.cjs')

async function run() {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const base = 'http://127.0.0.1:' + server.address().port
  const browser = await chromium.launch()
  const output = process.env.EMENDA_SCREENSHOT_DIR
  if (output) fs.mkdirSync(output, { recursive: true })
  let resumeList
  const finalListRead = new Promise(resolve => { resumeList = resolve })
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
        question: { id: 'q' + n, subject, grade: 7, questionNumber: String(n), statement, studentAnswer, referenceAnswer,
          explanation: '', evidence: '', outcome: 'incorrect', regions: [{ sourceId, x0: 0, y0: 0, x1: 1, y1: 1 }] },
        itemId: 'item-' + n, itemDeleted: false, images: [{ sourceId, width: 650, height: 150 }]
      }
    }
    const questions = [question(12, 2, '解方程：3(x − 2) = 12。', 'x = 14/3', 'x = 6'),
      question(15, 3, 'Yesterday, Amy ____ (go) to school.', 'goes', 'went')]
    const recognized = [9, 10, 11, 12, 15, 16].map(n => {
      const page = n < 15 ? questions[0] : questions[1]
      return { ...page, itemId: null, images: [], question: { ...page.question, id: 'q' + n, questionNumber: String(n), outcome: 'correct' } }
    })
    const confirmed = new Set()
    let found = false, queued = false, initialStatus = 'Failed'
    let rejectHint = true
    const hint = '第12题和第15题也做错了，请补进来。'
    const errors = []
    async function portal() {
      const total = recognized.length
      const p = await browser.newPage({ viewport: { width: 390, height: 844 }, locale: 'zh-CN', hasTouch: true })
      p.on('pageerror', error => errors.push(error.message))
      p.setDefaultTimeout(10000)
      await p.route('**/api/emenda/**', async route => {
        const url = new URL(route.request().url())
        const endpoint = url.pathname
        const ok = data => route.fulfill({ json: { success: true, data } })
        if (endpoint.endsWith('/options')) return ok({ enabled: true, canUpload: true, canReview: true,
          canReadOriginals: true, canRemoveMistake: true, canAdjustQuestion: true, canReanalyze: true })
        if (endpoint.endsWith('/extractions') || endpoint.endsWith('/sample-job')) {
          const list = endpoint.endsWith('/extractions')
          if (confirmed.size === questions.length) {
            if (list) await finalListRead
            return list ? ok([]) : route.fulfill({status:404,json:{success:false}})
          }
          const candidates = found ? questions : []
          const job = { id: 'sample-job', studentId: url.searchParams.get('studentId'), grade: 7, status: initialStatus,
            createdAt: '2026-11-28T02:30:00Z', updatedAt: '2026-11-28T02:31:00Z', version: initialStatus === 'Succeeded' ? (found ? 2 : 1) : 0,
            reanalysisStatus: queued ? 'Queued' : null,
            questions: list ? recognized.map(view => candidates.find(q => q.question.id === view.question.id) ?? view) : candidates,
            sources: [12, 15].map(n => ({ id: 'source-' + n, width: 740, height: 1080 })) }
          withImageLinks(job)
          return list ? route.fulfill({ json: { success: true, data: [job], hasMore: false } }) : ok({ ...job, summary: { total, incorrect: found ? questions.length : 0 } })
        }
        if (endpoint.endsWith('/retry')) {
          assert.equal(initialStatus, 'Failed')
          assert.deepEqual(Object.keys(route.request().postDataJSON()), ['requestKey'])
          initialStatus = 'Queued'
          return ok(withImageLinks({id:'sample-job', studentId:url.searchParams.get('studentId'), status:initialStatus,
            grade:7, version:0, sources:[{id:'source-12'}, {id:'source-15'}], questions:[], createdAt:'2026-11-28T02:30:00Z',
            updatedAt:'2026-11-28T02:31:00Z'}))
        }
        if (endpoint.endsWith('/reanalyze')) {
          const body = route.request().postDataJSON()
          assert.equal(body.expectedVersion, 1)
          assert.equal(body.instruction, hint)
          assert(!found)
          if (rejectHint) {
            rejectHint = false
            return route.fulfill({status:503, json:{success:false, errorCode:'EMENDA_UNAVAILABLE'}})
          }
          queued = true
          return route.fulfill({ status:202, json:{success:true, data:{jobId:'sample-job', requestKey:body.requestKey, status:'Queued'}} })
        }
        if (endpoint.includes('/sources/')) return route.fulfill({ contentType: 'image/png', body: endpoint.endsWith('source-12') ? math : english })
        const target = questions.find(q => endpoint.includes('/questions/' + q.question.id + '/'))
        if (!target) return route.continue()
        const id = target.question.id
        assert(found, 'A zero-mistake detail must not fetch mistake items or crops.')
        if (endpoint.includes('/images/')) return route.fulfill({ contentType: 'image/png', body: id === 'q12' ? mathCrop : englishCrop })
        if (endpoint.endsWith('/review')) {
          assert.equal(route.request().postDataJSON().reviewStatus, 2)
          confirmed.add(id)
          return ok({ success: true, jobDeleted: false, jobArchived: confirmed.size === questions.length })
        }
        if (endpoint.endsWith('/mistake')) return ok({ id: target.itemId, reviewStatus: confirmed.has(id) ? 2 : 1 })
        return route.continue()
      })
      await p.goto(base + '/')
      await p.locator('.login-landing-btn').click()
      await p.getByLabel('账号', { exact: true }).fill('fixture-account')
      await p.getByLabel('密码', { exact: true }).fill('fixture-password')
      await p.locator('button[type=submit]').click()
      const list = p.getByRole('region', { name: '上传记录', exact: true })
      const card = list.locator('.upload-card')
      const dialog = p.getByRole('dialog', { name: '上传记录详情' })
      async function open() {
        await card.getByText('识别完成', { exact: true }).waitFor()
        assert.doesNotMatch(await card.innerText(), /待核对|待审核/)
        await card.click()
      }
      async function inspect() {
        const visible = found ? questions : []
        const count = visible.length
        await dialog.getByRole('heading', {name: '识别 ' + total + ' 题 · 收录 ' + count + ' 题', exact: true}).waitFor()
        await dialog.getByRole('button', {name: '重新分析'}).waitFor()
        assert.deepEqual(await dialog.locator('.question').evaluateAll(nodes => nodes.map(n => n.dataset.questionId)),
          visible.map(view => view.question.id))
        for (const view of visible) {
          await dialog.locator('[data-question-id=' + view.question.id + ']')
            .getByRole('button', {name: confirmed.has(view.question.id) ? /已确认/ : /^确认$/}).waitFor()
        }
        const gallery = dialog.getByRole('region', {name:'原图', exact:true})
        for (const pageNumber of [1, 2]) {
          await gallery.getByRole('button', {name:'第 ' + pageNumber + ' 张原图', exact:true}).click()
          await gallery.locator('.photo[aria-label="放大第 ' + pageNumber + ' 张原图"] img').evaluate(img => img.decode())
        }
        if (output && found && !confirmed.size) {
          for (const [device, width, height] of [['desktop',1366,1000], ['mobile',390,844]]) {
            await p.setViewportSize({width,height})
            await dialog.locator('.detail-body').evaluate(el => el.scrollTop = 0)
            await dialog.locator('img').first().waitFor()
            await dialog.locator('img').evaluateAll(images => Promise.all(images.map(img => img.decode())))
            await p.evaluate(() => document.fonts.ready)
            await dialog.screenshot({path:path.join(output, 'student-' + count + '-' + device + '.png'), animations:'disabled', scale:'css'})
          }
        }
      }
      return { p, open, dialog, inspect }
    }
    const student = await portal()
    const upload = student.p.locator('.upload-card')
    await upload.getByText('处理失败', {exact:true}).click()
    assert.equal(await student.dialog.getByRole('textbox').count(), 0)
    await student.dialog.getByRole('button', {name:'用原图重试'}).click()
    await student.dialog.waitFor({state:'hidden'})
    await upload.getByText('排队中', {exact:true}).waitFor()
    initialStatus = 'Succeeded'
    await student.open()
    await student.inspect()
    await student.dialog.getByRole('button', {name:'重新分析'}).click()
    const submitHint = student.dialog.getByRole('button', {name:'开始分析'})
    assert(await submitHint.isEnabled())
    await student.dialog.locator('.task-editor textarea').fill(hint)
    await submitHint.click()
    await student.dialog.getByRole('alert').waitFor()
    assert.equal(await student.dialog.locator('.task-editor textarea').inputValue(), hint)
    await student.dialog.getByRole('button', {name:'开始分析'}).click()
    await student.dialog.waitFor({state:'hidden'})
    await student.p.locator('.upload-card').getByText('重新分析已排队').waitFor()
    found = true; queued = false
    await student.open()
    await student.dialog.getByRole('heading', {name:'识别 6 题 · 收录 2 题'}).waitFor()
    await student.inspect()
    for (const view of questions) {
      const card = student.dialog.locator('[data-question-id=' + view.question.id + ']')
      await card.getByRole('button', {name:'确认', exact:true}).click()
      await card.getByRole('button', {name:'确定收录', exact:true}).click()
      if (view === questions[0]) {
        await card.getByRole('button', {name:/已确认/}).waitFor()
      }
    }
    await student.dialog.waitFor({state:'hidden'})
    await student.p.locator('.upload-card').waitFor({state:'hidden'})
    resumeList()
    assert.equal(confirmed.size, 2)
    assert.deepEqual(errors, [])
  } finally {
    resumeList()
    await browser.close()
    await new Promise(resolve => server.close(resolve))
  }
}
run().catch(error => { console.error(error); process.exitCode = 1 })
