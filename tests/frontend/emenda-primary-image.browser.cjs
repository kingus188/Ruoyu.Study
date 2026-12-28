// Real User Portal build with synthetic API responses; no learner data or live services.
const assert = require('node:assert/strict')
const { chromium } = require('playwright')
const { createFixture, mockAnalyzedWorksheet } = require('./emenda-fixture.cjs')

async function run() {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  try {
    const browser = await chromium.launch()
    try {
      for (const width of [390, 1366]) {
        const page = await browser.newPage({ viewport: { width, height: 844 }, locale: 'zh-CN' })
        const raw = [], main = [], errors = []
        const record = { id: 'item-q1', questionText: 'Question 12', subjectName: '数学', gradeName: '七年级', createdAt: '2026-11-17T08:05:00Z' }
        let links, confirmed = false
        page.on('pageerror', error => errors.push(error.message))
        await page.route('**/sample-job?*', async route => {
          const response = await route.fetch()
          const body = await response.json()
          const v = body.data.questions[0]
          const url = '/api/mistake/' + v.itemId + '/images/0?studentId=' + body.data.studentId
          links = {
            displayUrl: url + '&size=small', detailUrl: url + '&size=small',
            thumbnailUrl: url + '&size=thumbnail', fullscreenUrl: url + '&size=medium', originalUrl: url
          }
          v.images = [{ width: 600, height: 410, links }]
          body.data.questions[2].images = []
          body.data.questions[2].itemId = null
          await route.fulfill({ json: body })
        })
        await page.route('**/q1/review?*', route => {
          confirmed = true
          return route.fulfill({ json: { success: true, data: { success: true, jobArchived: true } } })
        })
        await page.route('**/api/mistake/list?*', route => {
          const data = confirmed ? [{ ...record, questionText: '', imageUrl: links.detailUrl, thumbnailUrl: links.thumbnailUrl }] : []
          return route.fulfill({ json: { success: true, total: data.length, totalPages: 1, data } })
        })
        await page.route('**/api/mistake/item-q1?*', route => route.fulfill({ json: { success: true, data: {
          ...record, imageUrls: [links.detailUrl], thumbnailUrls: [links.thumbnailUrl],
          fullscreenUrls: [links.fullscreenUrl], originalUrls: [links.originalUrl]
        } } }))
        await page.route('**/q1/images/**', route => { raw.push(route.request().url()); return route.continue() })
        await page.route('**/api/mistake/item-q1/images/0?*', route => {
          const size = new URL(route.request().url()).searchParams.get('size') || 'full'
          main.push(size)
          return route.fulfill({ contentType: 'image/svg+xml',
            body: '<svg xmlns="http://www.w3.org/2000/svg" width="600" height="410"><rect width="600" height="410" fill="white"/><text x="15" y="35">Question 12</text><text x="15" y="175">Diagram</text><text x="15" y="380">Student work</text></svg>' })
        })
        await mockAnalyzedWorksheet(page)
        await page.goto('http://127.0.0.1:' + server.address().port)
        await page.locator('.login-landing-btn').click()
        await page.getByLabel('账号', { exact: true }).fill('fixture-account')
        await page.getByLabel('密码', { exact: true }).fill('fixture-password')
        await page.locator('button[type=submit]').click()
        await page.locator('.sheet-row').filter({ hasText: '待审核' }).click()
        const card = page.locator('.sheet-detail[open] [data-question-id=q1]')
        await card.scrollIntoViewIfNeeded()
        const empty = page.locator('[data-question-id=q3]')
        await empty.getByText('暂无题图', { exact: true }).waitFor()
        assert.equal(await empty.locator('.record-photos').count(), 0)
        assert.equal(await card.getByText('暂无题图', { exact: true }).count(), 0)
        await card.getByRole('button', { name: '确认', exact: true }).waitFor()
        assert.equal(await card.getByText(/^查看第\s*\d+\s*张原图$/).count(), 0)
        assert.equal(await empty.getByText(/^查看第\s*\d+\s*张原图$/).count(), 0)
        const pages = page.getByRole('region', { name: '试卷照片' })
        await pages.getByRole('button', { name: '下一页' }).click()
        await pages.getByRole('img', { name: '原卷第 2 页' }).waitFor()
        const tile = card.getByRole('button', { name: '放大第 1 张图片' })
        await tile.click()
        const enlarged = card.getByRole('dialog', { name: '错题裁图大图' })
        await enlarged.locator('.is-current .preview-image-highres.highres-loaded').waitFor()
        assert.equal(await enlarged.getByRole('button', { name: '下一张', exact: true }).count(), 0)
        await enlarged.getByRole('button', { name: '查看原图' }).click()
        await enlarged.locator('img[alt="原图"].highres-loaded').waitFor()
        assert(main.includes('small') && main.includes('medium') && main.includes('full'))
        await page.keyboard.press('Escape')
        await card.getByRole('button', { name: '确认', exact: true }).click()
        await card.getByRole('button', { name: '确定收录', exact: true }).click()
        // A text-only card does not request a crop. Use the image fallback to check the thumbnail.
        const archived = page.locator('.record-card.type-mistake')
        await archived.locator('.mistake-slice img').evaluate(img => img.decode())
        await archived.locator('.mistake-body').click()
        const drawer = page.locator('.detail-drawer')
        const savedPicture = drawer.getByRole('button', { name: '放大第 1 张图片' })
        await savedPicture.locator('img.is-shown:not([alt=""])').evaluate(img => img.decode())
        assert.equal(await drawer.locator('.gallery-controls').count(), 0)
        assert(main.includes('thumbnail'))
        await savedPicture.click()
        await page.locator('.image-preview-overlay:visible .is-current .preview-image-highres.highres-loaded').waitFor()
        assert.deepEqual(raw, [])
        assert.deepEqual(errors, [])
        await page.close()
        console.log('Primary image only at width', width)
      }
    } finally { await browser.close() }
  } finally { server.closeAllConnections(); await new Promise(resolve => server.close(resolve)) }
}
run().catch(error => { console.error(error); process.exitCode = 1 })
