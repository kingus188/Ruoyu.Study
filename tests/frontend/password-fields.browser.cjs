// Production-build password controls against synthetic loopback responses only.
const assert = require('node:assert/strict')
const { chromium } = require('playwright')
const { createFixture } = require('./login-fixture.cjs')
const fixture = createFixture()
let browser, base, assertions = 0
const flows = []
const check = (value, description) => { assert.ok(value, description); assertions++ }
const control = values => fetch(base + '/__control', { method: 'POST', body: JSON.stringify(values) })

async function layout(page, portal, width) {
  await page.locator('.drawer-container').evaluate(el => Promise.all(el.getAnimations({ subtree: true }).filter(animation => animation.effect.getTiming().iterations !== Infinity).map(animation => animation.finished.catch(() => {}))))
  const geometry = await page.locator('.drawer-container').evaluate(el => {
    const title = el.querySelector('.dialog-title').getBoundingClientRect()
    const bodyElement = el.querySelector('.drawer-body')
    const body = bodyElement.getBoundingClientRect()
    const input = el.querySelector('.password-control')
    const toggle = el.querySelector('.password-toggle').getBoundingClientRect()
    const bounds = input.getBoundingClientRect()
    const style = getComputedStyle(input)
    return {
      titleLeft: title.left, bodyLeft: body.left + parseFloat(getComputedStyle(bodyElement).paddingLeft),
      inputWidth: bounds.width, wrapperWidth: input.parentElement.getBoundingClientRect().width,
      inputHeight: bounds.height, toggleWidth: toggle.width, toggleHeight: toggle.height,
      paddingRight: parseFloat(style.paddingRight), fontSize: parseFloat(style.fontSize),
      borderColor: style.borderColor, boxShadow: style.boxShadow,
      brandColor: getComputedStyle(el.querySelector('.submit-btn')).backgroundColor,
      documentOverflow: document.documentElement.scrollWidth > innerWidth,
      drawerOverflow: el.scrollWidth > el.clientWidth,
    }
  })
  check(Math.abs(geometry.titleLeft - geometry.bodyLeft) < 1, 'heading and content share the same inner edge')
  check(Math.abs(geometry.inputWidth - geometry.wrapperWidth) < 1 && geometry.inputHeight === 48, 'password input fills its existing field frame')
  check(geometry.toggleWidth === (width < 768 ? 44 : 40) && geometry.toggleHeight === geometry.toggleWidth, 'reveal control has an appropriate pointer target')
  check(geometry.paddingRight >= 54, 'password text cannot run into the reveal control')
  check(geometry.fontSize === (width < 768 ? 16 : 15), 'field keeps its desktop and touch text sizing')
  check(!geometry.documentOverflow && !geometry.drawerOverflow, 'no horizontal overflow')
  const brand = portal === 'teacher' ? 'rgb(63, 91, 121)' : 'rgb(47, 99, 80)'
  check(geometry.brandColor === brand && geometry.borderColor === brand && geometry.boxShadow !== 'none', 'focus has the portal-brand border and visible ring: ' + JSON.stringify(geometry))
}

async function fillChange(page, current, next) {
  await page.getByLabel('当前密码', { exact: true }).fill(current)
  await page.getByLabel('新密码', { exact: true }).fill(next)
  await page.getByLabel('确认新密码', { exact: true }).fill(next)
}

;(async () => {
  await new Promise(resolve => fixture.server.listen(0, '127.0.0.1', resolve))
  base = `http://127.0.0.1:${fixture.server.address().port}`
  browser = await chromium.launch({ headless: true })
  for (const portal of ['user', 'teacher']) for (const width of [320, 390, 1440]) {
    const height = width < 768 ? 844 : 900
    const context = await browser.newContext({ viewport: { width, height }, hasTouch: width < 768, isMobile: width < 768 })
    const page = await context.newPage()
    const errors = [], external = []
    page.on('pageerror', () => errors.push('pageerror'))
    page.on('request', request => { if (!request.url().startsWith(base) && !/^(data:|blob:)/.test(request.url())) external.push(request.url()) })
    await control({ portal, smsLoginEnabled: true, capabilityScenario: 'success', capabilityDelay: 0, changeDelay: 0, changeScenario: 'success', scenario: 'success' })
    const prefix = portal === 'user' ? '/' : '/teacher/'
    await page.goto(base + prefix)
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号', { exact: true }).fill('fixture-account')
    const password = page.getByLabel('密码', { exact: true })
    await password.fill('  Fixture Pass 1  ')
    await password.focus()
    check(await password.getAttribute('type') === 'password', 'login is masked initially')
    await layout(page, portal, width)
    await page.getByRole('button', { name: '显示密码', exact: true }).click()
    check(await password.getAttribute('type') === 'text', 'pointer reveals the existing login value')
    check(await password.inputValue() === '  Fixture Pass 1  ', 'toggling does not change the password')
    await page.getByRole('button', { name: '隐藏密码', exact: true }).focus()
    await page.keyboard.press('Enter')
    check(await password.getAttribute('type') === 'password', 'Enter hides the login password')
    await page.getByRole('button', { name: '显示密码', exact: true }).focus()
    await page.keyboard.press('Space')
    check(await password.getAttribute('type') === 'text', 'Space also toggles the password')
    await page.getByRole('button', { name: '手机号登录', exact: true }).click()
    check(await page.locator('.password-toggle').count() === 0 && await page.locator('#login-code').count() === 1, 'SMS has no password-specific control')
    await page.getByRole('button', { name: '账号密码登录', exact: true }).click()
    check(await password.getAttribute('type') === 'password' && await password.inputValue() === '', 'switching methods preserves existing secret cleanup and masks the field')
    await password.fill('  Fixture Pass 1  ')
    await password.press('Enter')
    await page.locator('.drawer-overlay').waitFor({ state: 'hidden' })
    const prefixLogin = prefix + 'api/auth/password-login'
    check(fixture.requests.some(request => request.path === prefixLogin && request.passwordWhitespacePreserved), 'the real login flow preserves whitespace')
    check(await page.evaluate(() => [...Object.values(localStorage), ...Object.values(sessionStorage)].every(value => !value.includes('Fixture Pass 1'))), 'the password never enters browser storage')
    const changesBefore = fixture.requests.filter(request => request.path === prefix + 'api/auth/change-password').length
    await page.getByRole('button', { name: '我的', exact: true }).click()
    await page.getByRole('button', { name: '修改密码', exact: true }).click()
    const dialog = page.locator('.drawer-container')
    check(await dialog.locator('input[type=password]').count() === 3, 'change-password starts with three masked inputs')
    check(await dialog.getByLabel('新密码', { exact: true }).getAttribute('autocomplete') === 'new-password', 'new-password autocomplete is retained')
    check(await dialog.getByLabel('新密码', { exact: true }).getAttribute('aria-describedby') === 'password-policy-hint', 'password requirements are programmatically associated')
    const submit = dialog.locator('button[type=submit]')
    await submit.click()
    check(await dialog.locator('#change-current-password:focus[aria-invalid=true]').count() === 1, 'empty submission focuses the first missing field')
    await fillChange(page, '  Old Pass 1  ', '  New Pass 2  ')
    const confirm = dialog.getByLabel('确认新密码', { exact: true })
    await confirm.fill('different')
    await submit.click()
    check(await confirm.evaluate(el => el === document.activeElement && el.getAttribute('aria-invalid') === 'true' && el.getAttribute('aria-describedby') === 'password-field-error'), 'mismatch focuses the confirmation and associates its inline error')
    check(await dialog.getByRole('alert').innerText() === '两次输入的新密码不一致', 'the error explains the mismatch')
    await confirm.fill('  New Pass 2  ')
    check(await dialog.getByRole('alert').count() === 0 && !await confirm.getAttribute('aria-invalid'), 'correction clears the stale warning')
    for (const label of ['当前密码', '新密码', '确认新密码']) {
      await dialog.getByRole('button', { name: `显示${label}`, exact: true }).click()
      check(await dialog.getByLabel(label, { exact: true }).getAttribute('type') === 'text', `${label} reveals independently`)
    }
    await page.getByRole('button', { name: '关闭修改密码', exact: true }).click()
    await page.locator('.drawer-overlay').waitFor({ state: 'hidden' })
    await page.getByRole('button', { name: '修改密码', exact: true }).click()
    check(await dialog.locator('input[type=password]').count() === 3, 'close and reopen restores all three masked inputs')
    check(await dialog.locator('.password-control').evaluateAll(inputs => inputs.every(input => input.value === '')), 'closing still clears all passwords')
    await fillChange(page, '  Old Pass 1  ', '  New Pass 2  ')
    for (const label of ['当前密码', '新密码', '确认新密码']) await dialog.getByRole('button', { name: `显示${label}`, exact: true }).click()
    await control({ portal, changeScenario: 'wrong', changeDelay: 400 })
    check(fixture.requests.filter(request => request.path === prefix + 'api/auth/change-password').length === changesBefore, 'no password-change write occurs before explicit submission')
    await dialog.locator('button[type=submit]').click()
    check(await dialog.locator('.password-toggle').evaluateAll(buttons => buttons.every(button => button.disabled)), 'busy locks every reveal control')
    check(await dialog.getByRole('button', { name: '关闭修改密码', exact: true }).isDisabled(), 'the existing close lock remains in force')
    await page.getByRole('alert').filter({ hasText: '当前密码不正确' }).waitFor()
    check(await dialog.locator('input[type=password]').count() === 3, 'a known failure clears and masks every field')
    const attempts = fixture.requests.filter(request => request.path === prefix + 'api/auth/change-password').slice(changesBefore)
    check(attempts.length === 1 && attempts[0].currentWhitespacePreserved && attempts[0].newWhitespacePreserved, 'the existing two-field password-change payload is unchanged: ' + JSON.stringify(attempts))
    check(errors.length === 0 && external.length === 0 && fixture.clientErrors.length === 0, 'no runtime errors or external requests')
    flows.push({ portal, width, height, result: 'passed' })
    await context.close()
  }
  console.log(`Password fields: ${flows.length} production-build Chromium flows, ${assertions} assertions, zero browser errors; synthetic loopback only.`)
})().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => {
  if (browser) await browser.close()
  fixture.server.closeAllConnections()
  fixture.server.close()
})
