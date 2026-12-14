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

async function scenario(role, viewport, roster = students) {
  const context = await browser.newContext({ viewport })
  const page = await context.newPage()
  const defaults = []
  page.on('pageerror', error => errors.push(error.message))
  page.on('console', message => { if (message.type() === 'error') errors.push(message.text()) })
  page.on('request', request => { if (!request.url().startsWith(base) && !/^(data:|blob:)/.test(request.url())) external.push(request.url()) })
  await page.route(/\/api\/auth\/(me|password-login|sms-login)$/, async route => {
    const response = await route.fetch()
    await route.fulfill({ response, json: { ...(await response.json()), students: roster } })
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
  const trigger = page.locator('.student-switch')
  await trigger.click()
  const dialog = page.getByRole('dialog', { name: '切换学生' })
  await dialog.waitFor()
  const dialogId = await dialog.getAttribute('id')
  check(dialogId && await trigger.getAttribute('aria-expanded') === 'true'
    && await trigger.getAttribute('aria-controls') === dialogId, 'the expanded switch points to the open dialog')
}

async function checkSearch(role, viewport) {
  const roster = [...students, ...Array.from({ length: 10 }, (_, i) => ({
    id: 'extra-' + i, name: '测试学生' + i, gradeName: '九年级',
  }))]
  const { context, page, defaults } = await scenario(role, viewport, roster)
  try {
    await open(page)
    const field = page.getByRole('searchbox', { name: '搜索学生姓名' })
    const confirm = page.locator('.confirm-btn')
    const rows = page.locator('.student-card')
    if (viewport.width === 320) {
      await field.focus()
      await page.evaluate(() => {
        Object.defineProperty(visualViewport, 'height', { configurable: true, value: 336 })
        visualViewport.dispatchEvent(new Event('resize'))
      })
      const footer = await confirm.boundingBox()
      check(footer.y + footer.height <= 336, 'confirm stays above the simulated keyboard')
      check((await page.locator('.student-list').boundingBox()).height >= 72, 'a result fits above the keyboard')
    }
    await field.fill(' 学生9 ')
    check(await rows.count() === 1 && await confirm.isDisabled(), 'a filtered-out selection cannot be confirmed')
    check(await rows.locator('mark').innerText() === '学生9' && await rows.locator('.student-name').innerText() === '测试学生9', 'the matching fragment is highlighted in the original name')
    await rows.click()
    check(await confirm.isEnabled() && await page.locator('.secondary-btn').isVisible(), 'both actions target the visible choice')
    const pending = confirm.locator('#pending-student')
    check(await pending.innerText() === '测试学生9', 'confirmation identifies the pending student')
    await field.fill('无匹配')
    check(await rows.count() === 0 && await page.getByText('未找到匹配的学生').isVisible(), 'empty search feedback')
    check(await confirm.isDisabled() && await pending.count() === 0 && await page.locator('.secondary-btn').count() === 0, 'hidden choice is absent from the footer')
    await page.getByRole('button', { name: '查看全部学生' }).click()
    check(await field.inputValue() === '' && await pending.innerText() === '测试学生9', 'showing the roster restores the pending name')
    check(await field.evaluate(el => el === document.activeElement), 'showing the roster returns focus to search')
    await field.fill('学生甲')
    await page.getByRole('button', { name: '清空搜索' }).click()
    check(await field.evaluate(el => el === document.activeElement), 'clear returns focus to the search field')
    check(await rows.count() === roster.length && await confirm.isEnabled(), 'clear restores the pending choice')
    await page.getByRole('button', { name: '确认选择', exact: true }).click()
    await page.locator('.student-switch').filter({ hasText: '测试学生9' }).waitFor()
    await open(page)
    check(await field.inputValue() === '' && defaults.length === 0, 'reopening resets search and keeps the default')
    check(await page.locator('.student-card.active').evaluate(el => {
      const row = el.getBoundingClientRect(), list = el.parentElement.getBoundingClientRect()
      return row.top >= list.top - 1 && row.bottom <= list.bottom + 1
    }), 'reopening reveals the current student at the end of the roster')
    await field.fill('测试')
    await page.keyboard.press('Escape')
    await page.locator('.student-menu').waitFor({ state: 'detached' })
    await open(page)
    check(await field.inputValue() === '', 'dismissal discards an unfinished search')
    await page.keyboard.press('Escape')
    await page.locator('.student-menu').waitFor({ state: 'detached' })
    await page.getByRole('button', { name: '我的', exact: true }).click()
    const profile = page.locator('.profile-panel')
    const cards = profile.locator('.student-card')
    const toggle = profile.locator('.profile-expand')
    await toggle.waitFor()
    check(await cards.count() === 4 && await toggle.getAttribute('aria-expanded') === 'false', 'a long profile list starts collapsed')
    check(await profile.locator('[aria-current="true"]').innerText().then(text => text.includes('测试学生9')), 'the preview includes the active student even at the end of the list')
    check(await profile.locator('.profile-count').innerText() === String(roster.length), 'the heading shows the full count')
    await toggle.press('Enter')
    check(await cards.count() === roster.length && await toggle.getAttribute('aria-expanded') === 'true', 'all linked students are available')
    await profile.getByRole('button', { name: '切换到测试学生8' }).click()
    await toggle.click()
    check(await cards.count() === 4 && await profile.locator('[aria-current="true"]').innerText().then(text => text.includes('测试学生8')), 'collapsing retains the new selection')
    check(await profile.locator('.student-default').count() === 1 && !defaults.length, 'switching keeps the original default')
    check(await profile.evaluate(el => el.scrollWidth <= el.clientWidth), 'profile fits its container')
    await profile.getByRole('button', { name: '切换当前学生' }).click()
    await field.waitFor()
  } finally { await context.close() }
}

(async () => {
  await new Promise(resolve => fixture.server.listen(0, '127.0.0.1', resolve))
  base = `http://127.0.0.1:${fixture.server.address().port}`
  browser = await chromium.launch({ headless: true })
  for (const role of ['user', 'teacher']) {
    for (const viewport of viewports) await checkSearch(role, viewport)
    for (const viewport of viewports) {
      const label = `${role} ${viewport.width}x${viewport.height}`
      const { context, page, defaults } = await scenario(role, viewport)
      try {
        await open(page)
        const panel = page.locator('.student-menu')
        check(await panel.getByRole('searchbox').count() === 0, 'short rosters need no search field')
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
        check(await page.locator('.student-switch').getAttribute('aria-expanded') === 'false', `${label}: the switch reports dismissal`)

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
  console.log(JSON.stringify({ checks, cases: 12, errors, external }, null, 2))
})().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => {
  if (browser) await browser.close()
  await new Promise(resolve => fixture.server.close(resolve))
})
