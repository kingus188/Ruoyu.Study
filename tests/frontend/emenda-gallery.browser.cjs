const fs = require('node:fs')
const path = require('node:path')
const { pathToFileURL } = require('node:url')
const assert = require('node:assert/strict')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

async function main() {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const browser = await chromium.launch()
  try {
    const sheet = await browser.newPage({ viewport: { width: 740, height: 1080 } })
    await sheet.goto(pathToFileURL(path.join(__dirname, 'fixtures/emenda-worksheet.html')).href)
    await sheet.evaluate(() => document.fonts.ready)
    const nextExercise = sheet.locator('#question-12 + article')
    await nextExercise.locator('.work').evaluate(el => { el.textContent = '解：2x = 22，x = 11　×' })
    const first = await sheet.screenshot()
    const crop = await sheet.locator('#question-12').screenshot()
    const nextCrop = await nextExercise.screenshot()
    await sheet.evaluate(() => document.querySelector('main').replaceChildren(document.querySelector('#continuation-page').content.cloneNode(true)))
    const second = await sheet.screenshot()
    const continuation = await sheet.locator('#second-part').screenshot()
    for (const width of [1366, 390]) {
      const page = await browser.newPage({ viewport: { width, height: width === 390 ? 844 : 860 }, hasTouch: width === 390, locale: 'zh-CN', timezoneId: 'Asia/Shanghai' })
      page.setDefaultTimeout(9000)
      const errors = [], reads = []
      let sourceCount = 2
      page.on('pageerror', error => errors.push(error.message))
      await page.route('**/sample-job?*', async route => {
        const result = await (await route.fetch()).json()
        const view = result.data.questions[0]
        Object.assign(view.question, { questionNumber: '12', subject: 2, statement: '解方程：3(x − 2) = 12。', studentAnswer: 'x = 14/3', referenceAnswer: 'x = 6', explanation: '将括号外的系数分配给每一项，再移项。', evidence: '第一行把 3(x − 2) 展开为 3x − 2。' })
        const [_, correct, unknown] = result.data.questions
        Object.assign(correct.question, { subject: 2, questionNumber: '11', statement: 'Only in the correct question' })
        Object.assign(unknown.question, { subject: 2, questionNumber: '14', statement: 'Only in the unknown question' })
        const other = structuredClone(view)
        Object.assign(other.question, { id: 'q13', questionNumber: '13', statement: '解方程：2x + 5 = 17。', studentAnswer: 'x = 11', evidence: '移项时将减 5 写成加 5。' })
        other.itemId = 'item-q13'
        other.images = other.images.slice(0, 1)
        other.question.regions = other.question.regions.slice(0, 1)
        result.data.questions = [correct, view, other, unknown]
        if (sourceCount === 0) result.data.sources = []
        if (sourceCount === 4) result.data.sources.push({ id: 'source-3' }, { id: 'source-4' })
        await route.fulfill({ json: result })
      })
      await page.route('**/sample-job/sources/*?*', route => {
        const id = new URL(route.request().url()).pathname.split('/').pop()
        reads.push(id)
        if (id === 'source-4' && reads.filter(entry => entry === id).length === 1) return route.fulfill({ status: 503 })
        return route.fulfill({ contentType: 'image/png', body: id === 'source-2' ? first : second })
      })
      await page.route('**/q1/images/*/*?*', route => route.fulfill({ contentType: 'image/png', body: new URL(route.request().url()).pathname.endsWith('/1') ? continuation : crop }))
      await page.route('**/q13/images/*/*?*', route => route.fulfill({ contentType: 'image/png', body: nextCrop }))
      await page.route('**/questions/*/mistake?*', route => route.fulfill({ json: { success: true, data: {
        reviewStatus: 1, rootCause: route.request().url().includes('/q13/') ? '移项时符号出错。' : '展开括号时漏乘了常数项。'
      } } }))
      await page.goto('http://127.0.0.1:' + server.address().port)
      await page.locator('.login-landing-btn').click()
      await page.getByLabel('账号', { exact: true }).fill('fixture-account')
      await page.getByLabel('密码', { exact: true }).fill('fixture-password')
      await page.locator('button[type=submit]').click()
      await page.getByText('去核对 ›', { exact: true }).click()
      const dialog = page.locator('.extraction-dialog[open]')
      await dialog.locator('.question[aria-label="题号 12"]').waitFor()
      const gallery = dialog.getByRole('region', { name: '上传原图' })
      const photo = gallery.getByRole('button', { name: '放大第 1 张原图' })
      await photo.waitFor()
      await gallery.locator('.thumb img').nth(1).waitFor()
      await gallery.evaluate(el => Promise.all([...el.querySelectorAll('img')].map(img => img.decode())))
      assert.deepEqual(reads, ['source-2', 'source-1'])
      const directory = process.env.EMENDA_GALLERY_SCREENSHOTS
      async function capture(name) {
        if (!directory) return
        fs.mkdirSync(directory, { recursive: true })
        await page.evaluate(() => document.fonts.ready)
        await page.screenshot({ path: path.join(directory, name + '.png'), animations: 'disabled' })
      }
      await capture(String(width))
      const summary = dialog.getByRole('region', { name: '识别结果概览' })
      assert.match(await summary.innerText(), /共识别 4 道题/)
      assert.deepEqual(await summary.locator('li').allTextContents(), ['错题 2', '正确 1', '待判定 1'])
      assert.deepEqual(await dialog.locator('.question').evaluateAll(cards => cards.map(card => card.dataset.questionId)), ['q1', 'q13'])
      assert.doesNotMatch(await dialog.textContent(), /Only in the (correct|unknown) question/)
      const frames = await dialog.locator('button.crop-frame').evaluateAll(buttons => buttons.map(b => [b.offsetWidth, b.offsetHeight]))
      assert.equal(frames.length, 3)
      assert(frames.every(frame => frame[0] === frames[0][0] && frame[1] === frames[0][1]))
      const card = dialog.locator('[data-question-id=q1]')
      if (width === 390) {
        await summary.getByRole('button', { name: '查看错题 ↓' }).click()
        await capture('390-mistakes')
      }
      const tile = card.getByRole('button', { name: '查看第 2 张裁图大图' })
      await tile.click()
      const enlarged = card.getByRole('dialog', { name: '错题裁图大图' })
      const fullImage = enlarged.locator('.preview-image-highres.highres-loaded')
      await fullImage.waitFor()
      assert.equal(await fullImage.getAttribute('src'), await tile.locator('img').getAttribute('src'))
      await capture(width + '-crop')
      await enlarged.getByRole('button', { name: '放大', exact: true }).click()
      assert.equal(await enlarged.locator('.zoom-level').innerText(), '125%')
      await enlarged.getByRole('button', { name: '上一张', exact: true }).click()
      assert.equal(await fullImage.getAttribute('src'), await card.locator('.crop-frame img').first().getAttribute('src'))
      await page.keyboard.press('Escape')
      assert(await dialog.isVisible())
      await gallery.getByRole('button', { name: '下一张原图' }).click()
      const secondPhoto = gallery.getByRole('button', { name: '放大第 2 张原图' })
      await secondPhoto.press('Enter')
      const viewer = gallery.getByRole('dialog', { name: '原图大图' })
      await viewer.locator('.preview-image-highres.highres-loaded').waitFor()
      assert.equal(await viewer.locator('.preview-image-highres').getAttribute('src'), await secondPhoto.locator('img').getAttribute('src'))
      await viewer.getByRole('button', { name: '放大', exact: true }).click()
      assert.equal(await viewer.locator('.zoom-level').innerText(), '125%')
      await viewer.getByRole('button', { name: '上一张', exact: true }).click()
      assert.equal(await viewer.locator('.nav-counter').innerText(), '1 / 2')
      await page.keyboard.press('Escape')
      await viewer.waitFor({ state: 'hidden' })
      assert(await dialog.isVisible())
      await gallery.getByRole('button', { name: '第 1 张原图', exact: true }).click()
      assert(await photo.isVisible())
      assert.deepEqual(reads, ['source-2', 'source-1'], 'revisiting a photo reuses its authorized bytes')
      assert(await dialog.locator('.detail-body').evaluate(el => el.scrollWidth <= el.clientWidth))
      if (width === 390) {
        await dialog.getByRole('button', { name: '关闭详情' }).click()
        reads.length = 0
        sourceCount = 4
        await page.getByText('去核对 ›', { exact: true }).click()
        await gallery.locator('.thumb img').nth(2).waitFor()
        assert.deepEqual(reads, ['source-2', 'source-1', 'source-3'])
        await gallery.getByRole('button', { name: '第 3 张原图', exact: true }).click()
        await gallery.getByRole('button', { name: '下一张原图' }).click()
        await gallery.getByRole('button', { name: '重新加载此图' }).click()
        await gallery.getByRole('button', { name: '放大第 4 张原图' }).waitFor()
        assert.equal(reads.filter(id => id === 'source-4').length, 2)
        await dialog.getByRole('button', { name: '关闭详情' }).click()
        sourceCount = 0
        await page.getByText('去核对 ›', { exact: true }).click()
        await dialog.locator('.question').first().waitFor()
        assert.equal(await gallery.count(), 0)
      }
      assert.deepEqual(errors, [])
      await page.close()
    }
  } finally {
    await browser.close()
    server.close()
  }
}
main().catch(error => { console.error(error); process.exitCode = 1 })
