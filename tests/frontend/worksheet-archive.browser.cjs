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
      let sheet, interrupted = true
      await page.route('**/api/emenda/options', route => route.fulfill({ json: { success: true, data: {
        enabled: true, canUpload: true, canReview: true, worksheetArchives: true,
      } } }))
      page.on('request', req => { if (req.url().includes('/api/emenda/extractions')) jobs.push(req.url()) })
      await page.route('**/api/students/*/worksheets**', route => {
        const request = route.request()
        const parts = new URL(request.url()).pathname.split('/').slice(5)
        const ok = data => route.fulfill({ json: { success: true, data } })
        if (request.method() === 'PUT') {
          saves.push({ id: parts[0], ...request.postDataJSON() })
          sheet = { id: parts[0], pageCount: 2, createdAt: '2026-12-12T10:35:00Z' }
          if (interrupted) { interrupted = false; return route.fulfill({ status: 503, json: { success: false } }) }
          return ok(sheet)
        }
        if (parts[1] === 'pages') return route.fulfill({ contentType: 'image/png', body: photos[Number(parts[2]) - 1].buffer })
        return ok({ items: sheet ? [sheet] : [], hasMore: false })
      })
      await page.goto('http://127.0.0.1:' + server.address().port)
      await page.locator('.login-landing-btn').click()
      await page.getByLabel('账号', { exact: true }).fill('fixture-account')
      await page.getByLabel('密码', { exact: true }).fill('fixture-password')
      await page.locator('button[type=submit]').click()
      const button = name => page.getByRole('button', { name, exact: true })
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
      await page.locator('.mistake-capture input[type=file]').setInputFiles(photos)
      await button('提交 2 张').click()
      await page.locator('.mistake-capture [role=alert]').waitFor()
      await button('提交 2 张').click()
      await page.getByText('已成功上传 2 张照片。').waitFor()
      assert.equal(saves.length, 2)
      assert.deepEqual(saves[0], saves[1])
      assert.equal(saves[0].pages.length, 2)
      await page.locator('.sheet-row').click()
      await button('下一页').click()
      await page.locator('.sheet-detail').getByText('2 / 2', { exact: true }).waitFor()
      await button('放大原卷').click()
      await button('查看原图').click()
      await button('关闭大图').click()
      await button('← 返回上传记录').click()
      await page.reload()
      await page.locator('.sheet-row').waitFor()
      assert.equal(await page.locator('.sheet-row').evaluate(el => getComputedStyle(el).borderTopWidth), '0px')
      assert.equal(await page.getByText(/待分析|建立错题分析任务|启动分析|分析失败/).count(), 0)
      assert.equal(await page.locator('.sheet-row').count(), 1)
      assert.deepEqual(jobs, [])
      // Simulate publication by an external worker after upload.
      Object.assign(sheet, { analysisJob: 'sample-job', resultTotal: 3, resultIncorrect: 2, resultUncertain: 1 })
      await page.reload()
      await page.locator('.sheet-row').click()
      await button('查看识别结果').click()
      const review = page.getByRole('dialog', { name: '上传记录详情' })
      await review.getByRole('button', { name: '确认', exact: true }).first().waitFor()
      assert.equal(await review.getByText('重新分析', { exact: true }).count(), 0)
      await review.getByRole('button', { name: '关闭详情' }).click()
      Object.assign(sheet, { analysisJob: null })
      await page.reload()
      await page.locator('.sheet-row').click()
      await page.locator('.sheet-detail').getByText(/识别 3 题/).waitFor()
      assert.equal(await button('查看识别结果').count(), 0)
      await button('下一页').click()
      await page.locator('.sheet-detail').getByText('2 / 2', { exact: true }).waitFor()
      assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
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
