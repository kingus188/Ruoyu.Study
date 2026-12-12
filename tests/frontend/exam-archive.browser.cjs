const assert = require('node:assert/strict')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

async function run() {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const browser = await chromium.launch()
  try {
    const page = await browser.newPage({ viewport: { width: 390, height: 844 }, locale: 'zh-CN' })
    const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4z8AAAAMBAQDJ/pLvAAAAAElFTkSuQmCC', 'base64')
    const photo = { name: 'paper.png', mimeType: 'image/png', buffer: png }
    let exam, listReads = 0, created = 0, starts = 0, started = false, finished = false, closed = false
    const receipts = []
    await page.route('**/api/students/*/worksheet-pages', async route => {
      assert.equal(route.request().method(), 'PUT')
      assert.deepEqual(route.request().postDataBuffer(), png)
      receipts.push(require('node:crypto').randomUUID())
      await route.fulfill({ json: { success: true, data: { imageId: receipts.at(-1) } } })
    })
    await page.route('**/api/students/*/exams**', route => {
      const req = route.request(), url = new URL(req.url()), parts = url.pathname.split('/').slice(5)
      const ok = data => route.fulfill({ json: { success: true, data } })
      if (!parts.length) {
        listReads++
        return ok({ items: exam && (!url.searchParams.has('subject') || url.searchParams.get('subject') === String(exam.subject)) ? [exam] : [], subjects: [2,3], hasMore: false })
      }
      if (parts[1] === 'pages') return route.fulfill({ contentType: 'image/png', body: png })
      if (parts[1] === 'details') { Object.assign(exam, req.postDataJSON()); return ok({}) }
      if (parts[1] === 'analysis') {
        // Creating the analysis only binds the task; it waits in AwaitingStart until 上传记录 starts it.
        if (req.method() === 'POST') { created++; exam.analysisJob = 'sample-job'; return ok({ id: exam.analysisJob, status: started ? 'Queued' : 'AwaitingStart' }) }
        if (closed) return ok({ status: 'Closed', summary:{ total:4, incorrect:2, uncertain:1 } })
        if (finished) return ok({ status:'Succeeded', summary:{ total:3, incorrect:1, uncertain:1 } })
        return ok({ status: started ? 'Queued' : 'AwaitingStart' })
      }
      if (req.method() === 'PUT') {
        const manifest = req.postDataJSON()
        for (const field of ['title', 'subject', 'examDate', 'score', 'maxScore']) assert.equal(manifest[field], null)
        assert.equal(receipts.length, 2)
        assert.deepEqual(manifest.pages, receipts)
        exam = { id:parts[0], ...manifest, pageCount:2, score:null, maxScore:null, analysisJob:null }
      }
      return ok(exam)
    })
    // The bound task appears in 上传记录 as 待分析; only its 分析 button starts it.
    const task = studentId => ({ id: 'sample-job', studentId, status: started ? 'Queued' : 'AwaitingStart', version: 0, createdAt: '2026-12-10T00:00:00Z', updatedAt: '2026-12-10T00:00:00Z',
      sources: [{ id: 'source-1', links: { thumbnailUrl: `/api/emenda/extractions/sample-job/sources/source-1?studentId=${encodeURIComponent(studentId)}&size=thumbnail` } }], questions: [] })
    await page.route('**/api/emenda/options', route => route.fulfill({ json: { success: true, data: { enabled: true, canUpload: true, canReview: true, canStart: true } } }))
    await page.route('**/api/emenda/extractions**', route => {
      const req = route.request(), url = new URL(req.url()), studentId = url.searchParams.get('studentId')
      if (req.method() === 'POST' && url.pathname.endsWith('/start')) {
        starts++; started = true
        return route.fulfill({ json: { success: true, data: task(studentId) } })
      }
      if (req.method() === 'GET' && url.pathname.endsWith('/extractions') && exam?.analysisJob && !finished) {
        return route.fulfill({ json: { success: true, data: [task(studentId)], hasMore: false } })
      }
      return route.continue()
    })
    await page.goto('http://127.0.0.1:' + server.address().port)
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号', { exact:true }).fill('fixture-account')
    await page.getByLabel('密码', { exact:true }).fill('fixture-password')
    await page.locator('button[type=submit]').click()
    const button = name => page.getByRole('button', { name, exact:true })
    await page.locator('.mistake-capture').waitFor()
    assert.equal(listReads, 0)
    assert.equal(await page.locator('.portal-tabbar .active .tabbar-label').innerText(), '收录')
    await page.locator('.mistake-capture input[type=file]').setInputFiles(photo)
    await button('考试档案').click()
    await button('存入试卷').click()
    assert(await button('保存到考试档案').isDisabled())
    assert(!(await page.getByLabel('考试名称').isVisible()))
    await page.locator('.exams input[type=file]').setInputFiles([photo, { ...photo, name:'paper2.png' }])
    await button('第 2 页前移').click()
    await button('错题本').click()
    await button('提交 1 张').waitFor()
    await button('考试档案').click()
    await button('保存到考试档案').click()
    await button('放大原卷').waitFor()
    assert.equal(created, 0)
    await button('下一页').click()
    await page.getByText('2 / 2', {exact:true}).waitFor()
    await page.getByRole('heading', {name:'未命名试卷'}).waitFor()
    await button('返回考试档案').click()
    await page.getByRole('heading', {name:/考试日期待补/}).waitFor()
    await page.locator('.exams .record').click()
    await button('下一页').click()
    await page.getByText('2 / 2', {exact:true}).waitFor()
    await button('编辑考试资料').click()
    await page.getByLabel('考试名称').fill('临时名称')
    await button('取消编辑').click()
    await page.getByRole('heading', {name:'未命名试卷'}).waitFor()
    await page.getByText('2 / 2', {exact:true}).waitFor()
    await button('编辑考试资料').click()
    await page.getByLabel('考试名称').fill('数学月考')
    await page.getByLabel('学科', {exact:true}).selectOption('2')
    await page.getByLabel('考试日期').fill('2026-12-08')
    await page.getByLabel('实得分').fill('92.5')
    await button('保存资料').click()
    await page.getByText('92.5 分', {exact:true}).waitFor()
    await page.getByText('2 / 2', {exact:true}).waitFor()
    await button('编辑考试资料').click()
    assert.equal(await page.getByLabel('考试名称').inputValue(), '数学月考')
    await page.getByLabel('满分', {exact:true}).fill('100')
    await button('保存资料').click()
    await page.getByText('92.5 / 100 分', {exact:true}).waitFor()
    await button('建立错题分析任务').click()
    await page.getByText('错题分析任务已建立，尚未开始。请到「上传记录」点击「分析」开始。').waitFor()
    assert.equal(created, 1)
    assert.equal(starts, 0, 'creating the task never starts the analysis')
    assert.equal(await button('建立错题分析任务').count(), 0, 'the exam card offers no start action')
    assert.equal(await page.getByRole('button', { name: /开始分析/ }).count(), 0, 'no button on the exam card starts the analysis')
    await button('错题本').click()
    await page.getByText('待分析', { exact:true }).waitFor()
    // The waiting card itself is locked (aria-disabled), so its own 分析 button is activated directly.
    await button('分析').dispatchEvent('click')
    await page.getByText('等待处理', { exact:true }).waitFor()
    assert.equal(starts, 1)
    await button('考试档案').click()
    await page.getByText('已建任务', { exact:true }).waitFor()
    await page.locator('.exams .record').click()
    await page.getByText('分析中，可以稍后回来查看。').waitFor()
    finished = true
    await button('刷新分析状态').click()
    await page.getByText('识别 3 题 · 判错 1 题 · 待核实 1 题').waitFor()
    assert.equal(receipts.length, 2)
    await button('查看上传记录详情').click()
    const review = page.getByRole('dialog', {name:'上传记录详情'})
    await review.waitFor()
    assert(await review.getByRole('button', {name:'确认',exact:true}).first().isVisible())
    await review.getByRole('button',{name:'关闭详情'}).click()
    closed = true
    await button('考试档案').click()
    await button('英语').click()
    await page.getByText('暂无英语考试档案。').waitFor()
    await button('数学').click()
    await page.locator('.exams .record').click()
    await page.getByText(/上次分析：识别 4 题 · 判错 2 题 · 待核实 1 题。上传记录已结束或已移除/).waitFor()
    const mistake = { id: 'test-item', questionText: '本卷专属题目', createdAt: '2026-12-10T00:00:00Z' }
    let fromBook = false
    await page.route('**/api/mistake/list?**', route => {
      assert.equal(new URL(route.request().url()).searchParams.get('examId'), fromBook ? null : exam.id)
      return route.fulfill({ json: { success: true, total: 1, totalPages: 1, data: [mistake] } })
    })
    await page.route('**/api/mistake/test-item?**', route => route.fulfill({ json: {
      success: true, data: { ...mistake, sourceExam: { id: exam.id, title: exam.title } },
    } }))
    await button('查看本卷错题').click()
    await page.getByText('本卷专属题目', { exact: true }).click()
    await button('来源考试：数学月考').click()
    await page.getByRole('heading', {name:'数学月考'}).waitFor()
    await button('查看本卷错题').waitFor()
    fromBook = true
    await page.reload()
    await page.getByText('本卷专属题目', { exact: true }).click()
    await button('来源考试：数学月考').click()
    await page.getByRole('heading', { name: '数学月考' }).waitFor()
    await button('放大原卷').waitFor()
    assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
  } finally { await browser.close(); await new Promise(resolve => server.close(resolve)) }
}
run().catch(error => {console.error(error);process.exitCode=1})
