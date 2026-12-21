const assert = require('node:assert/strict')
const fs = require('node:fs/promises')
const path = require('node:path')
const { pathToFileURL } = require('node:url')
const { chromium, webkit, devices } = require('playwright')
const { createFixture, mockAnalyzedWorksheet } = require('./emenda-fixture.cjs')

const screenshotDir = process.env.EMENDA_SCREENSHOT_DIR

async function capture(page, name) {
  if (!screenshotDir) return
  await fs.mkdir(screenshotDir, { recursive: true })
  await page.evaluate(() => document.fonts.ready)
  await page.screenshot({ path: path.join(screenshotDir, name + '.png'), scale: 'css', animations: 'disabled' })
}

async function assertFocus(control, outlined) {
  await control.and(control.page().locator(':focus')).waitFor()
  const actual = await control.evaluate(el => ({
    focused: document.activeElement === el,
    outlined: getComputedStyle(el).outlineStyle !== 'none',
  }))
  assert.deepEqual(actual, { focused: true, outlined })
}

async function run(browser, mobile, base, photos) {
  const errors = []
  const name = mobile ? 'iphone' : 'desktop'
  const page = await browser.newPage({
    ...(mobile ? devices['iPhone 13'] : { viewport: { width: 1366, height: 860 } }),
    locale: 'zh-CN', timezoneId: 'Asia/Shanghai', reducedMotion: 'reduce',
  })
  page.on('pageerror', error => errors.push(error.message))
  const activate = control => mobile ? control.tap() : control.click()
  page.setDefaultTimeout(8000)
  const sheet = await mockAnalyzedWorksheet(page, { canAdjustQuestion: true }, photos)
  await page.route('**/api/students/*/worksheet-pages/check', route => route.fulfill({ json: { success: true, data: [] } }))
  await page.route('**/api/students/*/exams**', route => route.fulfill({
    json: { success: true, data: { items: [], subjects: [3], hasMore: false } },
  }))
  await page.goto(base)
  await activate(page.locator('.login-landing-btn'))
  await page.getByLabel('账号', { exact: true }).fill('fixture-account')
  await page.getByLabel('密码', { exact: true }).fill('fixture-password')
  await activate(page.locator('button[type=submit]'))

  const upload = page.locator('.mistake-capture')
  await upload.waitFor()
  assert.equal(await upload.locator('input[type=file]').count(), 1)
  assert.equal(await upload.locator('[capture]').count(), 0)
  assert.equal(await upload.getByRole('button').count(), 1)
  const recognized = page.locator('.sheet-row').filter({ hasText: '待审核' })
  await recognized.waitFor()
  await page.locator('.drawer-overlay').waitFor({ state: 'hidden' })
  await page.locator('.list-enter-active, .list-leave-active').first().waitFor({ state: 'hidden' })
  await capture(page, name + '-upload')

  const detail = page.getByRole('dialog', { name: '上传记录详情' })
  const close = detail.getByRole('button', { name: '← 返回上传记录' })
  await activate(recognized)
  const question = detail.locator('[data-question-id=q1]')
  await activate(question.getByRole('button', { name:'修改', exact:true }))
  const editor = question.getByRole('form')
  await editor.getByRole('textbox').fill('请把题干裁完整')
  await activate(editor.getByRole('button', { name: '收起', exact:true }))
  await activate(close)

  const [chooser] = await Promise.all([
    page.waitForEvent('filechooser'),
    activate(upload.getByRole('button', { name: /上传错题/ })),
  ])
  await chooser.setFiles(photos.map((buffer, index) => ({ name: 'worksheet-' + index + '.png', mimeType: 'image/png', buffer })))
  await upload.getByRole('button', { name: '继续选图' }).waitFor()
  assert.equal(await upload.getByRole('button', { name: '拍照添加' }).count(), 0)
  await activate(upload.getByRole('button', { name: '提交 2 张' }))
  // Saved photos are readable even before an external analysis has been published.
  const saved = page.locator('.sheet-row').filter({ hasText: '已保存' })
  await activate(saved)
  await detail.getByRole('heading', { name: '已保存', exact: true }).waitFor()
  assert.equal(await detail.locator('[data-question-id]').count(), 0)
  await activate(close)
  await saved.waitFor()
  Object.assign(sheet, { analysisJob: 'sample-job', resultTotal: 3, resultIncorrect: 1, resultUncertain: 1 })
  await activate(page.getByRole('button', { name: '考试档案', exact: true }))
  await page.locator('.exams .upload-zone').waitFor()
  await activate(page.getByRole('button', { name: '错题本', exact: true }))
  const card = recognized
  await card.waitFor()
  if (mobile) await card.evaluate(el => el.scrollIntoView({ block: 'center', behavior: 'instant' }))
  await activate(card)
  const original = detail.getByRole('button', { name: '放大原卷' })
  const gallery = detail.getByRole('region', { name: '试卷照片' })
  await gallery.scrollIntoViewIfNeeded()
  await original.locator('img').evaluate(img => img.decode())
  await assertFocus(close, false)
  await capture(page, name + '-detail')
  await activate(original)
  const full = page.getByRole('button', { name: '查看原图', exact: true })
  await activate(full)
  await activate(page.getByRole('button', { name: '关闭大图', exact: true }))
  await original.waitFor()
  await activate(close)
  await card.waitFor()
  await assertFocus(card, false)
  await capture(page, name + '-returned')
  assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))

  // The same phone can now be used with a keyboard, including focus restoration to the original upload row.
  await page.keyboard.press('Enter')
  await close.waitFor()
  await assertFocus(close, true)
  await gallery.scrollIntoViewIfNeeded()
  await original.waitFor()
  // Reopen in the same turn, before the browser delivers the old close event.
  await card.evaluate(async opener => {
    const dialog = document.querySelector('.sheet-detail[open]')
    const closed = new Promise(resolve => dialog.addEventListener('close', resolve, { once: true }))
    dialog.close()
    opener.click()
    await closed
  })
  await gallery.scrollIntoViewIfNeeded()
  await original.waitFor()
  await page.keyboard.press('Tab')
  assert(await detail.evaluate(el => el.contains(document.activeElement) &&
    getComputedStyle(document.activeElement).outlineStyle !== 'none'))
  await page.keyboard.press('Escape')
  await card.waitFor()
  await assertFocus(card, true)

  await activate(page.getByRole('button', { name: '作业', exact: true }).first())
  await page.keyboard.press('Tab')
  assert(await page.evaluate(() => {
    const focused = document.activeElement
    const marker = focused.matches('.tabbar-item') ? focused.querySelector('.tabbar-icon') : focused
    return focused.matches(':focus-visible') && getComputedStyle(marker).outlineStyle !== 'none'
  }))
  assert.deepEqual(errors, [])
  await page.close()
}

async function main() {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  try {
    for (const mobile of [false, true]) {
      const browser = await (mobile ? webkit : chromium).launch()
      try {
        const sheet = await browser.newPage({ viewport: { width: 740, height: 1080 } })
        await sheet.goto(pathToFileURL(path.join(__dirname, 'fixtures/emenda-worksheet.html')).href)
        await sheet.evaluate(() => document.fonts.ready)
        const first = await sheet.screenshot()
        await sheet.evaluate(() => document.querySelector('main').replaceChildren(document.querySelector('#continuation-page').content.cloneNode(true)))
        const second = await sheet.screenshot()
        await sheet.close()
        await run(browser, mobile, 'http://127.0.0.1:' + server.address().port, [first, second])
      } finally { await browser.close() }
    }
  } finally { server.close() }
}

main().catch(error => { console.error(error); process.exitCode = 1 })
