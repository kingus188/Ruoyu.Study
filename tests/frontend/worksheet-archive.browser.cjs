// Exercise the student build with synthetic photos and no analysis service.
const assert = require('node:assert/strict')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

async function run() {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const browser = await chromium.launch()
  try {
    for (const width of [390, 1280]) {
      const page = await browser.newPage({ viewport: { width, height: 844 }, locale: 'zh-CN' })
      page.setDefaultTimeout(6000)
      const photos = [], saves = [], jobs = []
      let sheet, interrupted = true, secondPage = false, checks = 0, uploads = 0
      page.on('request', req => { if (req.url().endsWith('/worksheet-pages')) uploads++ })
      await page.route('**/api/students/*/worksheet-pages/check', route => {
        checks++
        assert.equal(route.request().postDataJSON().destination, 'worksheet')
        const data = sheet ? [{ kind: 'existing', position: 1, sourcePosition: 1, archiveId: sheet.id }] : []
        return route.fulfill({ json: { success: true, data } })
      })
      await page.route('**/api/emenda/options', route => route.fulfill({ json: { success: true, data: {
        enabled: true, canUpload: true, canReview: true, canReadReviewBatch: true, canRemoveMistake: true, worksheetArchives: true,
      } } }))
      page.on('request', req => { if (req.url().includes('/api/emenda/extractions')) jobs.push(req.url()) })
      await page.route('**/api/students/*/worksheets**', route => {
        const request = route.request()
        const parts = new URL(request.url()).pathname.split('/').slice(5)
        const ok = data => route.fulfill({ json: { success: true, data } })
        if (request.method() === 'PUT') {
          saves.push({ id: parts[0], ...request.postDataJSON() })
          // A fresh save stays among the uploads that still need the learner.
          sheet = { id: parts[0], pageCount: 2, createdAt: new Date(Date.now() - 3600000).toISOString() }
          if (interrupted) { interrupted = false; return route.fulfill({ status: 503, json: { success: false } }) }
          return ok(sheet)
        }
        if (parts[1] === 'pages') return route.fulfill({ contentType: 'image/png', body: photos[Number(parts[2]) - 1].buffer })
        if (sheet && parts[0] === sheet.id) return ok(sheet)
        if (secondPage && new URL(request.url()).searchParams.get('page') === '1') {
          return ok({ items: [{ id: 'newer', pageCount: 1, createdAt: new Date().toISOString(), resultTotal: 2, resultIncorrect: 0, resultUncertain: 0, analysisJob: null }], hasMore: true })
        }
        return ok({ items: sheet ? [sheet] : [], hasMore: false })
      })
      await page.goto('http://127.0.0.1:' + server.address().port)
      await page.locator('.login-landing-btn').click()
      await page.getByLabel('账号', { exact: true }).fill('fixture-account')
      await page.getByLabel('密码', { exact: true }).fill('fixture-password')
      await page.locator('button[type=submit]').click()
      const button = name => page.getByRole('button', { name, exact: true })
      // Finished uploads leave the page and stay in the full history.
      const inline = page.locator('.worksheet-archive > .sheets .sheet-row')
      const history = page.getByRole('dialog', { name: '全部上传记录' })
      const finished = history.locator('.sheet-row').filter({ hasText: '2 张照片' })
      const openHistory = async () => { await button('全部上传记录').click(); await history.waitFor() }
      const closeHistory = async () => { await button('关闭全部上传记录').click(); await history.waitFor({ state: 'detached' }) }
      const allClear = async () => {
        await page.getByText('目前没有待处理的上传', { exact: true }).waitFor()
        assert.equal(await inline.count(), 0)
      }
      await page.locator('.worksheet-archive').waitFor()
      for (const i of [1, 2]) {
        const png = await page.evaluate(n => {
          const canvas = document.createElement('canvas')
          canvas.width = 600; canvas.height = 750
          const ctx = canvas.getContext('2d')
          ctx.fillStyle = 'white'; ctx.fillRect(0, 0, 600, 750)
          ctx.fillStyle = '#172a40'; ctx.font = 'bold 32px sans-serif'
          ctx.fillText('数学练习    第 ' + n + ' 页', 48, 80)
          ctx.font = '26px sans-serif'
          ctx.fillText(n === 1 ? '1. 解方程   2x + 3 = 11' : '2. 计算   24 ÷ (3 + 5)', 48, 165)
          ctx.fillStyle = '#346695'
          ctx.fillText(n === 1 ? '2x = 8      x = 4' : '24 ÷ 8 = 3', 80, 235)
          return canvas.toDataURL().split(',')[1]
        }, i)
        photos.push({ name: 'page' + i + '.png', mimeType: 'image/png', buffer: Buffer.from(png, 'base64') })
      }
      const picker = page.locator('.mistake-capture input[type=file]')
      await picker.setInputFiles([...photos, { ...photos[0], name: 'renamed.png' }])
      await button('移除 1 张重复照片').click()
      assert.equal(uploads, 0)
      await button('提交 2 张').click()
      await page.locator('.mistake-capture [role=alert]').waitFor()
      await button('提交 2 张').click()
      await page.getByText('已成功上传 2 张照片。').waitFor()
      assert.equal(saves.length, 2)
      assert.deepEqual(saves[0], saves[1])
      assert.equal(saves[0].pages.length, 2)
      const review = page.getByRole('dialog', { name: '上传记录详情' })
      const gallery = review.getByRole('region', { name: '试卷照片', exact: true })
      const checkDetail = async status => {
        await review.getByRole('heading', { name: status, exact: true }).waitFor()
        await review.getByRole('button', { name: '返回上传记录' }).waitFor()
        await gallery.getByRole('button', { name: '放大原卷' }).waitFor()
        assert(await review.evaluate(el => el.matches('.ip-panel.sheet-detail') && !el.matches(':modal')))
        assert.equal(await review.locator('.recognition-summary').count(), 0)
        assert.equal(await page.getByRole('heading', { name: '上传记录', exact: true }).count(), 0)
        assert(await review.evaluate(el => el.scrollWidth <= el.clientWidth))
        return review.locator('.sheet-head > span').innerText()
      }
      assert.equal(checks, 1)
      assert.equal(uploads, 2)
      await picker.setInputFiles(photos[0])
      await button('提交 1 张').click()
      await button('查看原记录').click()
      assert.equal(uploads, 2)
      assert.equal(saves.length, 2)
      const uploadHeader = await checkDetail('已保存')
      await gallery.getByRole('button', { name: '下一页' }).click()
      await gallery.getByText('2 / 2', { exact: true }).waitFor()
      await button('放大原卷').click()
      await button('查看原图').click()
      await button('关闭大图').click()
      await button('返回上传记录').click()
      await page.reload()
      await page.locator('.sheet-row').waitFor()
      assert.equal(await page.locator('.sheet-row').evaluate(el => getComputedStyle(el).borderTopWidth), '0px')
      assert.equal(await page.getByText(/待分析|建立错题分析任务|启动分析|分析失败|待审核|已完成/).count(), 0)
      assert.equal(await page.locator('.sheet-row').count(), 1)
      assert.deepEqual(jobs, [])
      // Simulate publication by an external worker after upload.
      Object.assign(sheet, { analysisJob: 'sample-job', resultTotal: 3, resultIncorrect: 1, resultUncertain: 1 })
      secondPage = width === 1280
      const row = inline.last()
      const decisions = []
      const remove = width === 390
      // A single result spans subjects. Only the incorrect and uncertain items need review.
      await page.route('**/extractions/sample-job?*', async route => {
        const result = await (await route.fetch()).json()
        const [math, correct, english] = result.data.questions
        Object.assign(math.question, { subject: 2, grade: 7, questionNumber: '12', statement: '解方程：3(x − 2) = 12。',
          studentAnswer: 'x = 14/3', referenceAnswer: 'x = 6', evidence: '常数项漏乘了 3。' })
        Object.assign(english.question, { subject: 3, grade: 7, questionNumber: '15', statement: 'Yesterday, Amy ____ (go) to school.' })
        Object.assign(result.data, { questions: [math, correct, english],
          summary: { total: 3, incorrect: 1, uncertain: 1, collected: 2, requested: 0 } })
        return route.fulfill({ json: result })
      })
      let firstStatus = 1
      await page.route('**/sample-job/reviews?*', route => route.fulfill({ json: { success: true, data: {
        q1: { id: 'item-q1', reviewStatus: firstStatus }, q3: { id: 'item-q3', reviewStatus: 1 },
      } } }))
      await page.route('**/sample-job/questions/q1/review?*', route => {
        firstStatus = 2
        return route.fulfill({ json: { success: true, data: { success: true, jobArchived: false } } })
      })
      await page.route('**/sample-job/questions/q1/mistake?*', route => route.fulfill({ json: {
        success: true, data: { id: 'item-q1', reviewStatus: firstStatus },
      } }))
      await page.route('**/sample-job/questions/q3/*?*', route => {
        if (route.request().method() !== 'POST') return route.fallback()
        decisions.push(new URL(route.request().url()).pathname.split('/').pop())
        sheet.analysisJob = null
        return route.fulfill({ json: { success: true, data: { success: true, jobArchived: true, questionId: 'q3', version: 3 } } })
      })
      await page.evaluate(() => document.dispatchEvent(new Event('visibilitychange')))
      if (secondPage) {
        // Older pages load in the history; a pending group found there joins the page.
        await openHistory()
        // The drawer lies over the page: Back takes it away and stays in the portal.
        const address = page.url()
        await page.evaluate(() => window.history.back())
        await history.waitFor({ state: 'detached' })
        assert.equal(page.url(), address)
        await openHistory()
        await history.locator('.more').click()
        await finished.waitFor()
        await closeHistory()
      }
      await row.getByText('待审核').waitFor()
      assert.doesNotMatch(await row.innerText(), /判错|待核实/)
      assert.deepEqual(jobs, [])
      await row.click()
      assert.equal(await checkDetail('待审核 2 题'), uploadHeader)
      const subjects = () => review.locator('.question .subject-chip').allTextContents()
      assert.deepEqual(await subjects(), ['数学', '英语'])
      assert.deepEqual(await review.locator('.question').evaluateAll(cards => cards.map(c => c.dataset.questionId)), ['q1', 'q3'])
      await review.getByText('作答结果待核实', { exact: true }).waitFor()
      const jump = review.getByRole('button', { name: '查看原卷' })
      if (width < 960) {
        await jump.click()
        assert(await gallery.evaluate(el => el.closest('.sheet-pages') === document.activeElement))
      } else {
        assert.equal(await jump.count(), 0)
        assert((await gallery.boundingBox()).x < (await review.locator('.question').first().boundingBox()).x)
      }
      await gallery.getByRole('button', { name: '下一页' }).click()
      await gallery.getByText('2 / 2', { exact: true }).waitFor()
      await review.locator('[data-question-id=q1]').getByRole('button', { name: '确认', exact: true }).click()
      await button('确定收录').click()
      await review.getByRole('heading', { name: '待审核 1 题' }).waitFor()
      assert.deepEqual(await subjects(), ['英语'])
      await review.locator('[data-question-id=q3]:focus').waitFor()
      await gallery.getByText('2 / 2', { exact: true }).waitFor()
      assert(await review.locator('[data-question-id=q3]').evaluate(el => el.getBoundingClientRect().top < innerHeight))
      assert.equal(await review.locator('.question').count(), 1)
      await review.locator('[data-question-id=q3]').getByRole('button', { name: '确认', exact: true }).waitFor()
      await button('显示已确认').click()
      await review.locator('[data-question-id=q1]').getByText('已确认').waitFor()
      assert.deepEqual(await subjects(), ['数学', '英语'])
      assert.equal(await review.locator('[data-question-id=q1] .decision').count(), 0)
      assert.equal(await review.getByText('重新分析', { exact: true }).count(), 0)
      await review.getByRole('button', { name: '返回上传记录' }).click()
      await row.click()
      await review.getByRole('heading', { name: '待审核 1 题' }).waitFor()
      assert.equal(await review.locator('.question').count(), 1)
      await button(remove ? '移除' : '确认').click()
      assert.doesNotMatch(await review.innerText(), /本次上传将从列表移除/)
      await button(remove ? '确定移除' : '确定收录').click()
      await allClear()
      assert.deepEqual(decisions, [remove ? 'remove-mistake' : 'review'])
      await openHistory()
      await finished.getByText('已完成').waitFor()
      assert.doesNotMatch(await finished.innerText(), /判错|待核实|待审核/)
      secondPage = false
      await page.reload()
      await allClear()
      await openHistory()
      await finished.getByText('已完成').waitFor()
      const jobReads = jobs.length
      await finished.click()
      await history.waitFor({ state: 'detached' })
      assert.equal(await checkDetail('已完成'), uploadHeader)
      assert.doesNotMatch(await review.innerText(), /待审核|判错|待核实|查看识别结果|显示已确认/)
      assert.equal(await review.locator('.question').count(), 0)
      await gallery.getByRole('button', { name: '下一页' }).click()
      await gallery.getByText('2 / 2', { exact: true }).waitFor()
      await button('放大原卷').click()
      await button('查看原图').click()
      await button('关闭大图').click()
      await button('返回上传记录').click()
      await allClear()
      await page.locator('.history-link:focus').waitFor()
      assert.equal(jobs.length, jobReads)
      assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
      Object.assign(sheet, { resultTotal: 0, resultIncorrect: 0, resultUncertain: 0 })
      await page.reload()
      await allClear()
      await openHistory()
      await finished.getByText('已完成').waitFor()
      assert.doesNotMatch(await finished.innerText(), /全部正确|待审核/)
      Object.assign(sheet, { analysisJob: 'all-correct', resultTotal: 3 })
      const requested = width === 1280
      await page.route('**/extractions/all-correct?*', route => route.fulfill({ json: { success: true, data: {
        summary: { collected: requested ? 1 : 0 },
      } } }))
      await page.reload()
      const checked = requested ? row : finished
      if (!requested) { await allClear(); await openHistory() }
      await checked.getByText(requested ? '待审核' : '已完成').waitFor()
      // Finish the enabled page's lazy cover request before counting reads on the disabled page.
      await checked.locator('.cover img').waitFor()
      let readsWhileDisabled = 0
      await page.route('**/api/emenda/options', route => route.fulfill({ json: { success: true, data: {
        enabled: false, canUpload: false, canReview: false, worksheetArchives: true,
      } } }))
      await page.route('**/api/students/*/worksheets**', route => {
        readsWhileDisabled++
        return route.fulfill({ status: 503 })
      })
      await page.reload()
      await page.getByText('错题资料暂不可用。', { exact: false }).waitFor()
      assert.equal(await page.locator('.worksheet-archive').count(), 0)
      assert.equal(readsWhileDisabled, 0)
      await page.close()
    }
  } finally { await browser.close(); await new Promise(resolve => server.close(resolve)) }
}
run().catch(error => { console.error(error); process.exitCode = 1 })
