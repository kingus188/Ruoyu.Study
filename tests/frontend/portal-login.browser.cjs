// Controlled production-build checks. Only synthetic loopback responses and an
// owned Chromium profile are used; request evidence never retains credentials.
const assert = require('node:assert/strict')
const fs = require('node:fs/promises')
const path = require('node:path')
const { chromium } = require('playwright')
const { createFixture } = require('./login-fixture.cjs')
const fixture = createFixture(), errors = [], flows = []
let browser, base, assertions = 0
const check = (value, description) => { assert.ok(value, description); assertions++ }
const control = values => fetch(base + '/__control', { method: 'POST', body: JSON.stringify(values) })
const tokenKey = site => site === 'user' ? 'authToken' : site + 'AuthToken'
async function opened(page) {
  await page.locator('.login-landing-btn').focus()
  await page.keyboard.press('Enter')
  await page.getByLabel('账号', { exact: true }).waitFor()
}
async function closed(page, method) {
  if (method === 'escape') await page.keyboard.press('Escape')
  else if (method === 'overlay') await page.locator('.drawer-overlay').click({ position: { x: 4, y: 4 } })
  else if (method === 'swipe') {
    const handle = page.locator('.drawer-handle')
    await handle.evaluate(el => {
      for (const [type, y] of [['touchstart', 0], ['touchmove', 200], ['touchend', 200]]) {
        const touch = new Touch({ identifier: 1, target: el, clientX: 100, clientY: y })
        el.dispatchEvent(new TouchEvent(type, { bubbles: true, touches: type === 'touchend' ? [] : [touch], changedTouches: [touch] }))
      }
    })
  } else await page.getByRole('button', { name: '关闭登录', exact: true }).click()
  await page.locator('.drawer-overlay').waitFor({ state: 'hidden' })
}
async function noOverflow(page) {
  check(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1 && [...document.querySelectorAll('.drawer-container,.drawer-body,form')].every(x => x.scrollWidth <= x.clientWidth + 1)), 'document and login form have no horizontal overflow')
}
async function picture(page, name) {
  if (!process.env.PORTAL_LOGIN_SCREENSHOT_DIR) return
  await fs.mkdir(process.env.PORTAL_LOGIN_SCREENSHOT_DIR, { recursive: true })
  await page.screenshot({ path: path.join(process.env.PORTAL_LOGIN_SCREENSHOT_DIR, name + '.png'), animations: 'disabled' })
}
async function fillSms(page) {
  await page.getByRole('button', { name: '手机号登录', exact: true }).click()
  await page.getByLabel('手机号', { exact: true }).fill('13800000000')
  await page.getByLabel('验证码', { exact: true }).fill('123456')
}
(async () => {
  await new Promise(resolve => fixture.server.listen(0, '127.0.0.1', resolve))
  base = `http://127.0.0.1:${fixture.server.address().port}`
  browser = await chromium.launch({ headless: true })
  for (const site of ['user', 'teacher']) for (const [width, height] of [[360, 800], [390, 844], [1440, 900]]) {
    const context = await browser.newContext({ viewport: { width, height }, hasTouch: width < 768 })
    const page = await context.newPage()
    page.on('pageerror', () => errors.push('pageerror'))
    page.on('console', msg => { if (msg.type() === 'error' && !msg.text().startsWith('Failed to load resource:') && !msg.text().includes('net::ERR_EMPTY_RESPONSE')) errors.push('console-error') })
    const prefix = site === 'user' ? '/' : `/${site}/`
    await control({ portal: site, smsLoginEnabled: false, capabilityScenario: 'success', capabilityDelay: 150, sendScenario: 'success', sendDelay: 0, scenario: 'success' })
    await page.goto(base + prefix)
    await page.locator('#login-landing-title:not(:empty)').waitFor()
    await page.evaluate(() => document.fonts.ready)
    check(await page.locator('.portal-view').evaluate(view =>
      view.scrollHeight === view.clientHeight && view.scrollWidth === view.clientWidth
    ), 'the default welcome page fits without a scrollbar')
    await opened(page)
    check(await page.locator('.login-methods').count() === 0, 'loading omits method switch')
    check(await page.getByLabel('密码', { exact: true }).isEnabled(), 'password immediately usable')
    await page.waitForTimeout(200)
    check(await page.locator('#login-phone,#login-code,.verify-btn').count() === 0, 'disabled omits SMS inputs and send')
    check(!(await page.locator('.drawer-body').innerText()).includes('手机号'), 'disabled omits SMS explanatory text')
    await page.getByLabel('账号', { exact: true }).click()
    check(await page.getByLabel('账号', { exact: true }).evaluate(x => x === document.activeElement), 'account label focuses its input')
    await noOverflow(page); await picture(page, `${site}-${width}-password`)
    const secret = page.getByLabel('密码', { exact: true })
    await secret.fill('fixture-only')
    await page.getByRole('button', { name: '显示密码' }).click()
    check(await secret.getAttribute('type') === 'text' && await secret.inputValue() === 'fixture-only', 'showing the password preserves input')
    await page.locator('.submit-btn').focus()
    await page.keyboard.press('Tab')
    check(await page.getByRole('button', { name: '关闭登录' }).evaluate(el => el === document.activeElement), 'Tab stays in the dialog')
    await closed(page, 'button')
    check(await page.locator('.login-landing-btn').evaluate(el => el === document.activeElement), 'close restores focus to the sign-in button')
    for (const scenario of ['failure', 'malformed', 'invalid']) {
      await control({ portal: site, capabilityScenario: scenario, capabilityDelay: 0 })
      await opened(page); await page.waitForTimeout(70)
      check(await secret.getAttribute('type') === 'password' && await secret.inputValue() === '', 'reopening resets the password and its visibility')
      check(await page.locator('.login-methods').count() === 0 && await page.getByLabel('密码', { exact: true }).isEnabled(), 'discovery failure retains password fallback')
      await closed(page, 'escape')
    }
    await control({ portal: site, smsLoginEnabled: true, capabilityScenario: 'success' })
    await opened(page)
    await page.getByRole('button', { name: '手机号登录', exact: true }).waitFor()
    check(await page.getByLabel('密码', { exact: true }).getAttribute('type') === 'password', 'password input remains masked')
    await page.getByRole('button', { name: '显示密码' }).click()
    await page.getByRole('button', { name: '手机号登录', exact: true }).click()
    await page.getByRole('button', { name: '账号密码登录', exact: true }).click()
    check(await secret.getAttribute('type') === 'password', 'changing methods resets password visibility')
    await page.getByRole('button', { name: '手机号登录', exact: true }).focus(); await page.keyboard.press('Enter')
    await page.getByLabel('手机号', { exact: true }).waitFor()
    check(!(await page.locator('.login-footer').innerText()).includes('自动创建'), 'SMS footer makes no admission promise')
    check(await page.getByLabel('验证码', { exact: true }).getAttribute('autocomplete') === 'one-time-code', 'OTP keeps accessible label and autocomplete')
    await noOverflow(page); await picture(page, `${site}-${width}-sms`)
    await page.getByLabel('手机号', { exact: true }).fill('13800000000')
    await page.getByLabel('验证码', { exact: true }).fill('123456')
    for (const outcome of ['failure', '502', 'invalid', 'network']) {
      await control({ portal: site, sendScenario: outcome })
      const before = fixture.requests.filter(x => x.path === prefix + 'api/auth/send-sms-code').length
      await page.locator('.verify-btn').click()
      await page.getByRole('alert').filter({ hasText: '验证码发送失败，请稍后重试' }).waitFor()
      check(await page.locator('.verify-btn').innerText() === '获取验证码' && await page.locator('.verify-btn').isEnabled(), 'failed send has no countdown and permits deliberate retry')
      await page.waitForTimeout(70)
      check(fixture.requests.filter(x => x.path === prefix + 'api/auth/send-sms-code').length === before + 1, `failed send is not automatically retried (${outcome}: before=${before}, after=${fixture.requests.filter(x => x.path === prefix + 'api/auth/send-sms-code').length})`)
    }
    await control({ portal: site, sendScenario: 'success', sendDelay: 250 })
    const before = fixture.requests.filter(x => x.path === prefix + 'api/auth/send-sms-code').length
    await page.locator('.verify-btn').click()
    check(await page.locator('.verify-btn').innerText() === '发送中…', 'pending send has no countdown')
    check(await page.locator('.submit-btn').isDisabled(), 'pending send blocks SMS submit')
    await page.getByLabel('验证码', { exact: true }).press('Enter')
    await page.waitForFunction(() => /^\d+s$/.test(document.querySelector('.verify-btn')?.textContent))
    check(fixture.requests.filter(x => x.path === prefix + 'api/auth/send-sms-code').length === before + 1, 'only one send request issued')
    check(await page.locator('.submit-btn').isEnabled(), 'confirmed countdown permits SMS login')
    await page.getByLabel('手机号', { exact: true }).fill('13900000000')
    check(await page.locator('.verify-btn').innerText() === '获取验证码' && await page.getByLabel('验证码', { exact: true }).inputValue() === '', 'phone edit clears timer and code')
    await control({ portal: site, sendScenario: 'disabled', sendDelay: 0 })
    await page.locator('.verify-btn').click()
    await page.getByRole('alert').filter({ hasText: '短信登录已停用，请使用账号密码登录' }).waitFor()
    check(await page.locator('.login-methods,#login-code,.verify-btn').count() === 0, 'current disabled send returns to password and hides SMS')
    await noOverflow(page); await picture(page, `${site}-${width}-disabled`)
    await closed(page, width < 768 ? 'swipe' : 'overlay')
    await control({ portal: site, sendScenario: 'success', scenario: 'disabled' })
    await opened(page); await fillSms(page)
    await page.getByLabel('验证码', { exact: true }).press('Enter')
    await page.getByRole('alert').filter({ hasText: '短信登录已停用，请使用账号密码登录' }).waitFor()
    check(await page.evaluate(key => !localStorage.getItem(key), tokenKey(site)), 'disabled login writes no token')
    await closed(page, 'escape')
    await control({ portal: site, scenario: 'success', capabilityDelay: 350 })
    await opened(page)
    await page.getByLabel('账号', { exact: true }).fill('fixture-account')
    await page.getByLabel('密码', { exact: true }).fill('  fixture-password-CANARY  ')
    await page.getByLabel('密码', { exact: true }).press('Enter')
    await page.locator('.drawer-overlay').waitFor({ state: 'hidden' })
    check(await page.evaluate(key => !!localStorage.getItem(key), tokenKey(site)), 'password succeeds without waiting for capability lookup')
    await page.waitForTimeout(400)
    check(await page.locator('.drawer-overlay').count() === 0, 'late capability does not reopen successful login')
    check(await page.evaluate(() => [...Object.values(localStorage), ...Object.values(sessionStorage)].every(v => !v.includes('fixture-password-CANARY') && !v.includes('123456') && !v.includes('13800000000'))), 'credentials never enter storage')
    await page.getByRole('button', { name: '我的', exact: true }).click()
    await page.getByRole('button', { name: /退出登录/ }).click()
    await control({ portal: site, scenario: 'success', capabilityDelay: 0, sendScenario: 'success', sendDelay: 0 })
    await opened(page); await fillSms(page)
    await page.getByLabel('验证码', { exact: true }).press('Enter')
    await page.locator('.drawer-overlay').waitFor({ state: 'hidden' })
    check(await page.evaluate(key => !!localStorage.getItem(key), tokenKey(site)), 'enabled SMS uses existing successful initialization')
    const calls = fixture.requests.filter(x => x.path.startsWith(prefix + 'api/auth/'))
    check(calls.filter(x => x.path.endsWith('password-login')).every(x => x.passwordWhitespacePreserved === true), 'password whitespace preserved')
    check(calls.some(x => x.path.endsWith('login-options')) && calls.some(x => x.path.endsWith('sms-login')), 'actual deployment prefix used for discovery and login')
    flows.push({ site, width, height, prefix, result: 'passed' })
    await context.close()
  }
  check(errors.length === 0, 'no unhandled browser errors')
  check(fixture.clientErrors.length === 0, 'fixture records zero error or unhandledrejection events')
  const result = { flows, assertions, unhandledBrowserErrors: errors.length, fixtureClientErrors: fixture.clientErrors.length, requestCount: fixture.requests.length, evidence: fixture.requests }
  if (process.env.PORTAL_LOGIN_RESULT) await fs.writeFile(process.env.PORTAL_LOGIN_RESULT, JSON.stringify(result, null, 2))
  console.log(`Portal login: ${flows.length} production-build Chromium flows, ${assertions} assertions, zero unhandled browser errors; synthetic loopback only.`)
})().catch(async error => { if (process.env.PORTAL_LOGIN_RESULT) await fs.writeFile(process.env.PORTAL_LOGIN_RESULT + '.failed', JSON.stringify({ flows, assertions, requests: fixture.requests, errors, fixtureClientErrors: fixture.clientErrors.length }, null, 2)); console.error(error); process.exitCode = 1 }).finally(async () => {
  if (browser) await browser.close()
  fixture.server.closeAllConnections(); fixture.server.close()
})
