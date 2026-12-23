const assert = require('node:assert/strict')
const fs = require('node:fs/promises')
const path = require('node:path')
const { chromium } = require('playwright')
const { createFixture } = require('./login-fixture.cjs')
const motionSettled = require('./motion-settled.cjs')

const fixture = createFixture()
let browser

async function checkHeader(header, width, name) {
  const heading = header.locator('.dialog-title')
  const close = header.getByRole('button', { name: /关闭/ })
  await heading.waitFor()
  // The dialogs scale in, which shrinks every measured box until the motion ends.
  await motionSettled(header)
  const type = await heading.evaluate(el => {
    const style = getComputedStyle(el)
    return [style.fontFamily, style.fontSize, style.fontWeight]
  })
  assert.match(type[0], /Serif/i, 'a window title uses the display family of the page headings')
  assert.deepEqual(type.slice(1), [width >= 960 ? '18px' : '17px', '600'])
  const target = await close.boundingBox()
  const icon = await close.locator('svg').boundingBox()
  const title = await heading.boundingBox()
  assert.deepEqual([target.width, target.height, icon.width, icon.height].map(Math.round), [44, 44, 16, 16])
  assert(title.x + title.width <= target.x + 1, name + ' title leaves room for close')
  if (process.env.DIALOG_HEADER_SCREENSHOT_DIR) {
    const dir = process.env.DIALOG_HEADER_SCREENSHOT_DIR
    await fs.mkdir(dir, { recursive: true })
    await header.screenshot({ path: path.join(dir, name + '-' + width + '.png'), animations: 'disabled' })
  }
  await close.click()
  await header.waitFor({ state: 'hidden' })
}

async function main() {
  await new Promise(resolve => fixture.server.listen(0, '127.0.0.1', resolve))
  const base = 'http://127.0.0.1:' + fixture.server.address().port
  browser = await chromium.launch()
  for (const width of [390, 1440]) {
    const page = await browser.newPage({ viewport: { width, height: width < 960 ? 844 : 900 }, hasTouch: width < 960, reducedMotion: 'reduce' })
    await page.goto(base)
    await page.locator('.login-landing-btn').click()
    await checkHeader(page.locator('.drawer-header'), width, 'login')

    await page.goto(base + '/teacher/')
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号', { exact: true }).fill('fixture-account')
    await page.getByLabel('密码', { exact: true }).fill('fixture-password')
    await page.locator('button[type=submit]').click()
    await page.getByRole('button', { name: '作业', exact: true }).first().click()
    await page.getByRole('button', { name: '新建任务', exact: true }).click()
    await checkHeader(page.locator('.create-task-drawer > .drawer-header'), width, 'assignment')

    await page.route('**/api/console/**', route => {
      const pathname = new URL(route.request().url()).pathname
      const data = pathname.endsWith('/session') ? { authenticated: true, displayName: '管理员' }
        : pathname.endsWith('/options') ? { grades: [], subjects: [] } : { items: [], total: 0 }
      return route.fulfill({ json: { success: true, data } })
    })
    await page.goto(base + '/console/index.html')
    await page.locator('.cx-page-head').getByRole('button', { name: '新建学生', exact: true }).click()
    await checkHeader(page.locator('.cx-dialog-head'), width, 'console')
    await page.close()
    console.log('Student, teacher and console dialog headers passed at ' + width + 'px')
  }
}
main().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => {
  await browser?.close()
  if (fixture.server.listening) await new Promise(resolve => fixture.server.close(resolve))
})
