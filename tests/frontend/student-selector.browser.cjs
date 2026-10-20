// Real production builds, synthetic two-student replies and an owned loopback browser.
const assert = require('node:assert/strict')
const { chromium } = require('playwright')
const { createFixture } = require('./login-fixture.cjs')
const fixture = createFixture()
const errors = [], external = []
let browser, base, checks = 0
const check = (value, label) => { assert.ok(value, label); checks++ }
const prefix = role => role === 'user' ? '/' : `/${role}/`
const students = [
  { id: 'fixture-student', name: '验收学生甲', grade: 7, gradeName: '七年级', isDefault: true },
  { id: 'fixture-student-b', name: '验收学生乙', grade: 8, gradeName: '八年级', isDefault: false },
]
const viewports = [{ width: 1440, height: 900 }, { width: 390, height: 844 }, { width: 320, height: 568 }]

async function scenario(role, viewport) {
  const context = await browser.newContext({ viewport })
  const page = await context.newPage()
  const defaults = []
  page.on('pageerror', error => errors.push(error.message))
  page.on('console', message => { if (message.type() === 'error') errors.push(message.text()) })
  page.on('request', request => { if (!request.url().startsWith(base) && !/^(data:|blob:)/.test(request.url())) external.push(request.url()) })
  await page.route(/\/api\/auth\/(me|password-login|sms-login)$/, async route => {
    const response = await route.fetch()
    await route.fulfill({ response, json: { ...(await response.json()), students } })
  })
  await page.route('**/api/student/set-default', async route => {
    defaults.push(JSON.parse(route.request().postData() || '{}'))
    await route.fulfill({ json: { success: true } })
  })
  await page.goto(base + prefix(role))
  await page.locator('.login-landing-btn').click()
  await page.getByLabel('账号', { exact: true }).fill('fixture-account')
  await page.getByLabel('密码', { exact: true }).fill('fixture-only')
  await page.locator('.submit-btn').click()
  await page.locator('.student-switch').waitFor()
  return { context, page, defaults }
}

async function open(page) {
  await page.locator('.student-switch').click()
  await page.getByRole('dialog', { name: '切换学生' }).waitFor()
}

(async () => {
  await new Promise(resolve => fixture.server.listen(0, '127.0.0.1', resolve))
  base = `http://127.0.0.1:${fixture.server.address().port}`
  browser = await chromium.launch({ headless: true })
  for (const role of ['user', 'teacher', 'assistant']) {
    for (const viewport of viewports) {
      const label = `${role} ${viewport.width}x${viewport.height}`
      const { context, page, defaults } = await scenario(role, viewport)
      try {
        await open(page)
        const panel = page.locator('.student-menu')
        const box = await panel.boundingBox()
        const trigger = await page.locator('.student-switch').boundingBox()
        if (viewport.width >= 1024) {
          check(box.y >= trigger.y + trigger.height && box.y - (trigger.y + trigger.height) <= 16 && Math.abs(box.x - trigger.x) <= 1, `${label}: popover sits below the student switch`)
          check(await page.locator('.student-menu-overlay').evaluate(el => getComputedStyle(el).backgroundColor === 'rgba(0, 0, 0, 0)'), `${label}: desktop popover keeps the page visible`)
        } else {
          check(Math.abs(box.y + box.height - viewport.height) <= 1 && box.width === viewport.width, `${label}: bottom sheet spans the viewport`)
        }
        check(box.y >= 0 && box.y + box.height <= viewport.height, `${label}: panel stays within the viewport`)
        check(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), `${label}: no horizontal overflow`)
        check(await page.evaluate(() => document.body.style.overflow === 'hidden'), `${label}: background scroll is locked`)
        const current = page.locator('.student-card').filter({ hasText: '验收学生甲' })
        check(await current.getAttribute('aria-pressed') === 'true' && await current.locator('.student-tag--current').count() === 1, `${label}: current student is selected and marked`)
        check(await page.locator('.secondary-btn').count() === 0, `${label}: current default student hides set default`)

        await page.keyboard.press('Shift+Tab')
        check(await page.evaluate(() => document.activeElement?.classList.contains('confirm-btn')), `${label}: focus wraps inside the panel`)
        await page.keyboard.press('Escape')
        await panel.waitFor({ state: 'detached' })
        check(await page.evaluate(() => document.activeElement?.classList.contains('student-switch') && document.body.style.overflow === ''), `${label}: Escape restores focus and scrolling`)

        await open(page)
        await page.mouse.click(viewport.width - 4, viewport.width >= 1024 ? viewport.height - 4 : 4)
        await panel.waitFor({ state: 'detached' })
        check(true, `${label}: outside click closes`)

        await open(page)
        await page.locator('.student-card').filter({ hasText: '验收学生乙' }).click()
        check(await page.locator('.student-card').filter({ hasText: '验收学生乙' }).getAttribute('aria-pressed') === 'true', `${label}: selection moves before confirmation`)
        check(await page.locator('.student-switch').innerText().then(text => text.includes('验收学生甲')), `${label}: selection alone does not switch`)
        if (viewport.width === 1440) {
          await page.locator('.secondary-btn').click()
          await panel.waitFor({ state: 'detached' })
          check(defaults.some(body => body.studentId === 'fixture-student-b'), `${label}: set default persists the chosen student`)
        } else {
          await page.locator('.confirm-btn').click()
          await panel.waitFor({ state: 'detached' })
        }
        await page.locator('.student-switch').filter({ hasText: '验收学生乙' }).waitFor()
        check(true, `${label}: confirmation switches the student`)
      } finally { await context.close() }
    }
  }
  check(errors.length === 0, `no runtime or console errors: ${errors.join('; ')}`)
  check(external.length === 0, 'no external requests')
  console.log(JSON.stringify({ checks, cases: 9, errors, external }, null, 2))
})().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => {
  if (browser) await browser.close()
  await new Promise(resolve => fixture.server.close(resolve))
})
