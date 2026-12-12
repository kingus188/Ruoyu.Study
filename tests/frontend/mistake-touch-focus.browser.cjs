const assert = require('node:assert/strict')
const fs = require('node:fs/promises')
const path = require('node:path')
const { pathToFileURL } = require('node:url')
const { chromium, webkit, devices } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

const screenshotDir = process.env.EMENDA_SCREENSHOT_DIR

async function capture(page, name) {
  if (!screenshotDir) return
  await fs.mkdir(screenshotDir, { recursive: true })
  await page.evaluate(() => document.fonts.ready)
  await page.screenshot({ path: path.join(screenshotDir, name + '.png'), scale: 'css', animations: 'disabled' })
}

async function assertFocus(control, outlined) {
  const actual = await control.evaluate(el => ({
    focused: document.activeElement === el,
    outlined: getComputedStyle(el).outlineStyle !== 'none',
  }))
  assert.deepEqual(actual, { focused: true, outlined })
}

async function run(browser, mobile, base, photos, state) {
  const name = mobile ? 'iphone' : 'desktop'
  const page = await browser.newPage({
    ...(mobile ? devices['iPhone 13'] : { viewport: { width: 1366, height: 860 } }),
    locale: 'zh-CN', timezoneId: 'Asia/Shanghai', reducedMotion: 'reduce',
  })
  const activate = control => mobile ? control.tap() : control.click()
  const errors = []
  page.on('pageerror', error => errors.push(error.message))
  await page.route('**/api/students/*/exams**', route => route.fulfill({
    json: { success: true, data: { items: [], subjects: [3], hasMore: false } },
  }))
  await page.route('**/sample-job/sources/*?*', route => route.fulfill({
    contentType: 'image/png', body: photos[route.request().url().includes('/source-2?') ? 0 : 1],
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
  const recognized = page.locator('.upload-card.status-recognized')
  await recognized.waitFor()
  await page.locator('.drawer-overlay').waitFor({ state: 'hidden' })
  await page.locator('.list-enter-active, .list-leave-active').first().waitFor({ state: 'hidden' })
  await capture(page, name + '-upload')

  const jump = page.getByRole('button', { name: '查看已收录错题' })
  const archive = page.getByRole('region', { name: '已收录错题' })
  await archive.waitFor()
  assert.equal(await jump.isVisible(), mobile)
  if (mobile) {
    await activate(jump)
    assert(await archive.evaluate(el => document.activeElement === el && el.getBoundingClientRect().top < innerHeight))
  }

  const detail = page.getByRole('dialog', { name: '上传记录详情' })
  const close = detail.getByRole('button', { name: '关闭详情' })
  await activate(recognized)
  await activate(detail.getByRole('button', { name: '重新分析' }))
  const question = detail.locator('[data-question-id=q1]')
  const taskEditor = detail.locator('.task-editor')
  await taskEditor.getByRole('textbox').fill('请结合两页作答重新核对。')
  await activate(taskEditor.getByRole('button', { name:'收起' }))
  await activate(question.getByRole('button', { name:'修改', exact:true }))
  const editor = question.getByRole('form')
  await editor.getByRole('textbox').fill('请把题干裁完整')
  await activate(editor.getByRole('button', { name: '收起', exact:true }))
  await activate(close)

  const chooser = page.waitForEvent('filechooser')
  await activate(upload.getByRole('button', { name: /点击上传/ }))
  const files = photos.map((buffer, index) => ({ name: 'worksheet-' + index + '.png', mimeType: 'image/png', buffer }))
  await (await chooser).setFiles(mobile ? files : files.slice(0, 1))
  await upload.getByRole('button', { name: '继续选图' }).waitFor()
  if (!mobile) {
    const dataTransfer = await page.evaluateHandle(base64 => {
      const transfer = new DataTransfer()
      const bytes = Uint8Array.from(atob(base64), c => c.charCodeAt(0))
      transfer.items.add(new File([bytes], 'worksheet-1.png', { type: 'image/png' }))
      return transfer
    }, photos[1].toString('base64'))
    await upload.dispatchEvent('dragover', { dataTransfer })
    assert(await upload.evaluate(el => el.classList.contains('is-dragging')))
    await upload.dispatchEvent('drop', { dataTransfer })
    await dataTransfer.dispose()
    assert(!await upload.evaluate(el => el.classList.contains('is-dragging')))
  }
  await upload.getByRole('button', { name: '第 2 页前移' }).click()
  assert.match(await upload.locator('.photo-preview img').first().getAttribute('alt'), /worksheet-1.png/)
  await page.getByRole('button', { name: '考试档案', exact: true }).click()
  await page.getByRole('button', { name: '错题本', exact: true }).click()
  assert.match(await upload.locator('.photo-preview img').first().getAttribute('alt'), /worksheet-1.png/)
  assert.equal(await upload.getByRole('button', { name: '拍照添加' }).count(), 0)
  await activate(upload.getByRole('button', { name: '提交 2 张' }))
  // A queued upload cannot open a detail. Resume after the fixture finishes recognition.
  const queued = page.locator('.upload-card.status-pending').first()
  await queued.waitFor()
  assert.equal(await queued.getAttribute('aria-disabled'), 'true')
  state.admission = false
  await page.getByRole('button', { name: '考试档案', exact: true }).click()
  await page.getByRole('button', { name: '错题本', exact: true }).click()
  const card = recognized
  await card.waitFor()
  if (mobile) await card.evaluate(el => el.scrollIntoView({ block: 'center', behavior: 'instant' }))
  await activate(card.locator('.upload-title'))
  const original = detail.getByRole('button', { name: '放大第 1 张原图' })
  const gallery = detail.getByRole('region', { name: '原图' })
  await gallery.scrollIntoViewIfNeeded()
  await original.locator('img').evaluate(img => img.decode())
  await assertFocus(close, false)
  await capture(page, name + '-detail')
  await activate(original)
  const viewer = detail.getByRole('dialog', { name: '原图大图' })
  await viewer.locator('.highres-loaded').waitFor()
  await activate(viewer.getByRole('button', { name: '关闭大图' }))
  await viewer.waitFor({ state: 'hidden' })
  await activate(close)
  await assertFocus(card, false)
  await capture(page, name + '-returned')
  assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))

  // The same phone can now be used with a keyboard, including the native return to its opener.
  await page.keyboard.press('Enter')
  await assertFocus(close, true)
  await gallery.scrollIntoViewIfNeeded()
  await original.waitFor()
  // Reopen in the same turn, before the browser delivers the old close event.
  await card.evaluate(async opener => {
    const dialog = document.querySelector('.extraction-dialog[open]')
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
  const { server, state } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  try {
    for (const mobile of [false, true]) {
      const browser = await (mobile ? webkit : chromium).launch()
      try {
        state.admission = false
        const sheet = await browser.newPage({ viewport: { width: 740, height: 1080 } })
        await sheet.goto(pathToFileURL(path.join(__dirname, 'fixtures/emenda-worksheet.html')).href)
        await sheet.evaluate(() => document.fonts.ready)
        const first = await sheet.screenshot()
        await sheet.evaluate(() => document.querySelector('main').replaceChildren(document.querySelector('#continuation-page').content.cloneNode(true)))
        const second = await sheet.screenshot()
        await sheet.close()
        await run(browser, mobile, 'http://127.0.0.1:' + server.address().port, [first, second], state)
      } finally { await browser.close() }
    }
  } finally { server.close() }
}

main().catch(error => { console.error(error); process.exitCode = 1 })
