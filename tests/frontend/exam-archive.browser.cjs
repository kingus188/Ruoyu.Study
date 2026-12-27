const assert = require('node:assert/strict')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

async function run() {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const browser = await chromium.launch()
  try {
    const page = await browser.newPage({ viewport: { width: 390, height: 844 }, locale: 'zh-CN' })
    page.setDefaultTimeout(6000)
    const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4z8AAAAMBAQDJ/pLvAAAAAElFTkSuQmCC', 'base64')
    const photo = { name: 'paper.png', mimeType: 'image/png', buffer: png }
    let failExport = false
    let exam, listReads = 0, created = 0, starts = 0, started = false, finished = false, closed = false
    const archiveId = require('node:crypto').randomUUID()
    const receipts = [require('node:crypto').randomUUID()]
    await page.route('**/api/students/*/worksheet-pages/check', route => {
      const check = route.request().postDataJSON()
      assert.equal(check.destination, 'exam')
      assert.equal(check.hashes[1], require('node:crypto').createHash('sha256').update(png).digest('hex'))
      return route.fulfill({ json: { success: true, data: [
        { kind: 'reuse', position: 1, sourcePosition: 3, archiveId, imageId: receipts[0] },
      ] } })
    })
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
      if (parts[1] === 'annotations') return ok({ positions: [1] })
      if (parts[1] === 'exports') return route.fulfill({ status: 503 })
      if (parts[3] === 'annotation') {
        assert.equal(req.method(), 'GET')
        if (failExport && parts[2] === '2') return route.fulfill({ status: 503 })
        const marks = parts[2] === '1' ? [
          { type: 'check', x: .5, y: .5, width: .01, color: '#dc2626' },
          { id: 'note', type: 'text', text: '先找出并联支路。', x: .2, y: .3, width: 0, fontSize: .018, color: '#dc2626' },
        ] : []
        return ok({ document: { version: 1, marks }, editToken: 'saved' })
      }
      if (parts[1] === 'pages') return route.fulfill({ contentType: 'image/svg+xml',
        body: '<svg xmlns="http://www.w3.org/2000/svg" width="800" height="1130"><rect width="800" height="1130" fill="white"/></svg>' })
      if (parts[1] === 'details') { Object.assign(exam, req.postDataJSON()); return ok({}) }
      if (parts[1] === 'analysis') {
        // Count any attempts to create a job from the portal.
        if (req.method() === 'POST') { created++; exam.analysisJob = 'sample-job'; return ok({ id: exam.analysisJob, status: started ? 'Queued' : 'AwaitingStart' }) }
        if (closed && !finished) return ok({ status: 'Closed', summary: null })
        if (closed) return ok({ status: 'Closed', summary:{ total:4, incorrect:2, uncertain:1 } })
        if (finished) return ok({ status:'Succeeded', summary:{ total:3, incorrect:1, uncertain:1 } })
        return ok({ status: started ? 'Queued' : 'AwaitingStart' })
      }
      if (req.method() === 'PUT') {
        const manifest = req.postDataJSON()
        for (const field of ['title', 'subject', 'examDate', 'score', 'maxScore']) assert.equal(manifest[field], null)
        assert.equal(receipts.length, 2)
        assert.deepEqual(manifest.pages, receipts)
        assert.deepEqual(manifest.reuse, [{ archiveId, imageId: receipts[0] }])
        exam = { id:parts[0], ...manifest, pageCount:2, scoreToken:"fixture-token", score:null, maxScore:null, analysisJob:null }
      }
      return ok(exam)
    })
    await page.route('**/api/emenda/options', route => route.fulfill({ json: { success: true, data: { enabled: true, canUpload: true, canReview: true, worksheetArchives: true } } }))
    await page.route('**/api/students/*/worksheets**', route => route.fulfill({ json: { success: true, data: { items: [], hasMore: false } } }))
    page.on('request', req => { if (req.method() === 'POST' && req.url().includes('/start')) starts++ })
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
    await page.locator('.exams .upload-zone').waitFor()
    assert((await page.locator('.exams .upload-zone').boundingBox()).height <= 120)
    assert.equal(await page.locator('.exams input:not([type=file]), .exams select').count(), 0)
    assert(!(await page.getByLabel('考试名称').isVisible()))
    const second = await page.evaluate(() => document.createElement('canvas').toDataURL().split(',')[1])
    await page.locator('.exams input[type=file]').setInputFiles([photo, { ...photo, name:'paper2.png', buffer: Buffer.from(second, 'base64') }])
    await button('第 2 页前移').click()
    await button('错题本').click()
    await button('提交 1 张').waitFor()
    await button('考试档案').click()
    await button('保存 2 页').click()
    await button('确认复用 1 张照片').click()
    assert.equal(receipts.length, 1)
    await button('保存 2 页').click()
    await button('放大原卷').waitFor()
    assert.equal(created, 0)
    assert.equal(await button('考试档案').isVisible(), false)
    assert.equal(starts, 0)
    await page.getByLabel('设置试卷学科').selectOption('2')
    await page.locator('.heading .ip-subject').getByText('数学', { exact: true }).waitFor()
    assert.equal(exam.subject, 2)
    assert.equal(exam.score, null)
    assert.equal(exam.title, null)
    const viewer = page.locator('.exams .detail-image-wrapper')
    await viewer.locator('canvas').waitFor()
    assert.equal(await button('在线批改').count(), 0)
    const notes = page.getByRole('region', { name: '本页批注' })
    await notes.getByText('先找出并联支路。').waitFor()
    await button('隐藏批注').click()
    await notes.waitFor({ state: 'detached' })
    assert.equal(await viewer.locator('canvas').count(), 0)
    // Export all saved marks even while hidden. A broken second page must not produce a partial PDF.
    failExport = true
    let downloads = 0
    page.on('download', () => downloads++)
    await button('导出 PDF').click()
    await button('标准批注版').click()
    await page.getByText(/第 2 页导出失败/).waitFor()
    assert.equal(downloads, 0)
    failExport = false
    const downloading = page.waitForEvent('download')
    await button('标准批注版').click()
    const download = await downloading
    assert.match(download.suggestedFilename(), /带批注[.]pdf$/)
    const pdf = require('node:fs').readFileSync(await download.path()).toString('latin1')
    assert(pdf.startsWith('%PDF-1.4'))
    assert(pdf.includes('/Count 2 '))
    assert.equal(pdf.split('/Subtype /Image').length, 3)
    const pages = pdf.split('/DCTDecode').slice(1)
    const redPixels = await page.evaluate(async images => {
      const counts = []
      for (const base64 of images) {
        const image = new Image()
        image.src = 'data:image/jpeg;base64,' + base64
        await image.decode()
        const canvas = document.createElement('canvas')
        canvas.width = 595
        canvas.height = 842
        const ctx = canvas.getContext('2d')
        ctx.drawImage(image, 0, 0, 595, 842)
        const data = ctx.getImageData(260, 380, 80, 100).data
        let red = 0
        for (let i = 0; i < data.length; i += 4) if (data[i] > data[i+1] + 70) red++
        counts.push(red)
      }
      return counts
    }, pages.map(p => Buffer.from(p.slice(p.indexOf('stream\n') + 7, p.indexOf('\nendstream')), 'latin1').toString('base64')))
    assert(redPixels[0] > 10)
    assert.equal(redPixels[1], 0)
    const start = Number(pdf.split('startxref')[1].trim().split('\n')[0])
    assert.equal(pdf.slice(start, start + 4), 'xref')
    await button('显示批注').click()
    await notes.waitFor()
    await button('放大原卷').click()
    await page.locator('.preview-image-overlay canvas').waitFor()
    await button('关闭大图').click()
    await page.locator('.image-preview-overlay').waitFor({ state: 'detached' })
    const touch = { pointerId: 7, pointerType: 'touch', isPrimary: true, clientY: 250 }
    await viewer.dispatchEvent('pointerdown', { ...touch, clientX: 270 })
    await viewer.dispatchEvent('pointerup', { ...touch, clientX: 110 })
    await page.locator('.record-photos').getByText('2 / 2', {exact:true}).waitFor()
    await notes.waitFor({ state: 'detached' })
    await button('放大原卷').dispatchEvent('click')
    assert.equal(await button('关闭大图').isVisible(), false)
    await button('显示第 1 页').click()
    await button('显示第 2 页').click()
    await button('放大原卷').click()
    await button('关闭大图').click()
    await page.locator('.record-photos').getByText('2 / 2', {exact:true}).waitFor()
    await button('上一页').click()
    await button('下一页').click()
    await page.locator('.record-photos').getByText('2 / 2', {exact:true}).waitFor()
    await page.getByRole('heading', {name:'未命名试卷'}).waitFor()
    const [chooser] = await Promise.all([page.waitForEvent('filechooser'), button('继续上传').click()])
    await chooser.setFiles([photo])
    await button('保存 1 页').waitFor()
    await page.locator('.exams').getByRole('button', { name: '移除第 1 页' }).click()
    await page.getByRole('heading', {name:/未注明日期/}).waitFor()
    await page.locator('.exams .record').click()
    await button('下一页').click()
    await page.locator('.record-photos').getByText('2 / 2', {exact:true}).waitFor()
    await button('编辑考试资料').click()
    await page.getByLabel('考试名称').fill('临时名称')
    await button('取消编辑').click()
    await page.getByRole('heading', {name:'未命名试卷'}).waitFor()
    await page.locator('.record-photos').getByText('2 / 2', {exact:true}).waitFor()
    await button('编辑考试资料').click()
    await page.getByLabel('考试名称').fill('数学月考')
    await page.getByLabel('学科', {exact:true}).selectOption('2')
    await page.getByLabel('考试日期').fill('2026-12-08')
    await page.getByLabel('实得分').fill('92.5')
    await button('保存资料').click()
    await page.locator('.heading').getByText('92.5 分', {exact:true}).waitFor()
    await page.locator('.record-photos').getByText('2 / 2', {exact:true}).waitFor()
    await button('编辑考试资料').click()
    assert.equal(await page.getByLabel('考试名称').inputValue(), '数学月考')
    await page.getByLabel('满分', {exact:true}).fill('100')
    await button('保存资料').click()
    await page.locator('.heading').getByText('92.5 / 100 分', {exact:true}).waitFor()
    assert.equal(await page.locator('.score-figure b').innerText(), '92.5')
    await button('编辑考试资料').click()
    await button('A、B 卷分别计分').click()
    await page.getByLabel('A 卷实得分').fill('65.5')
    await page.getByLabel('A 卷满分').fill('60')
    await button('保存资料').click()
    await page.getByRole('alert').filter({hasText:'A 卷实得分不能超过满分。'}).waitFor()
    await page.getByLabel('A 卷满分').fill('70')
    await page.getByLabel('B 卷满分').fill('30')
    await button('保存资料').click()
    await page.locator('.heading').getByText(/A 卷 65.5/).waitFor()
    assert.equal(exam.score, null)
    await button('编辑考试资料').click()
    assert.equal(await page.getByLabel('A 卷实得分').inputValue(), '65.5')
    await page.getByLabel('B 卷实得分').fill('27')
    await button('保存资料').click()
    await page.locator('.heading').getByText('92.5 / 100 分', { exact: true }).waitFor()
    assert.equal(exam.scoreB, 27)
    assert.equal(await page.getByRole('button', { name: /分析|前往上传记录/ }).count(), 0)
    assert.equal(created + starts, 0)
    await button('返回试卷列表').click()
    exam.analysisJob = 'sample-job'
    await page.locator('.exams .record').click()
    await button('编辑考试资料').waitFor()
    assert.equal(await page.getByText('待分析').count(), 0)
    await button('返回试卷列表').click()
    finished = true
    await page.locator('.exams .record').click()
    await page.locator('.analysis-counts').getByText('3', { exact: true }).waitFor()
    assert.equal(receipts.length, 2)
    await button('查看识别结果').click()
    const review = page.getByRole('dialog', {name:'上传记录详情'})
    await review.waitFor()
    await review.getByRole('button', {name:'确认',exact:true}).first().waitFor({ state: 'visible' })
    await review.getByRole('button',{name:'关闭详情'}).click()
    closed = true
    await button('考试档案').click()
    await button('英语').click()
    await page.getByText('暂无英语考试档案').waitFor()
    await button('数学').click()
    await page.locator('.exams .record').click()
    await page.locator('.analysis-counts').getByText('4', { exact: true }).waitFor()
    const mistake = { id: 'test-item', questionText: '本卷专属题目', createdAt: '2026-12-10T00:00:00Z' }
    let fromBook = false
    await page.route('**/api/mistake/list?**', route => {
      if (!fromBook) assert.equal(new URL(route.request().url()).searchParams.get('examId'), exam.id)
      return route.fulfill({ json: { success: true, total: 1, totalPages: 1, data: [mistake] } })
    })
    await page.route('**/api/mistake/test-item?**', route => route.fulfill({ json: {
      success: true, data: { ...mistake, sourceExam: { id: exam.id, title: exam.title } },
    } }))
    await button('返回试卷列表').click()
    await page.locator('.exams .record').click()
    await button('查看本卷错题').click()
    const linked = page.getByText('本卷专属题目', { exact: true })
    await linked.waitFor()
    const view = page.locator('.portal-view')
    await view.evaluate(el => { el.scrollTop = el.scrollHeight })
    const back = button('返回试卷列表')
    assert.equal(await back.innerText(), '返回试卷列表')
    assert(await view.evaluate(el => el.scrollTop > 150))
    // Check before clicking: Playwright would otherwise scroll an offscreen button back into view.
    const bounds = await back.boundingBox()
    const frame = await view.boundingBox()
    assert(bounds.y >= frame.y && bounds.y <= frame.y + 10 && bounds.height >= 44)
    await back.click()
    await button('考试档案').waitFor()
    await page.locator('.exams .record').waitFor()
    assert.equal(await button('数学').getAttribute('aria-pressed'), 'true')
    finished = false // Retained mistakes remain accessible without any result counters.
    await page.locator('.exams .record').click()
    await button('查看本卷错题').click()
    assert.equal(await page.locator('.analysis-counts').count(), 0)
    await linked.click()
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
