// Real SignaCore HTTP host + both production BFFs and production frontend builds.
// The two loopback hosts are started by the acceptance commands in tests/frontend/README.md.
const { chromium } = require('playwright')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const provider = JSON.parse(fs.readFileSync(process.argv[2], 'utf8'))
const consumer = JSON.parse(fs.readFileSync(process.argv[3], 'utf8'))
const base = consumer.address
const sites = ['student', 'teacher']
const prefix = role => role === 'student' ? '/' : `/${role}/`
const access = role => role === 'student' ? 'authToken' : `${role}AuthToken`
const refresh = role => role === 'student' ? 'userRefreshToken' : `${role}RefreshToken`
const dataKey = role => role === 'student' ? 'userData' : `${role}Data`
let checks = 0, hops = 0, browser
const errors = []
const check = (value, label) => { assert.ok(value, label); checks++ }
async function login(page, role, method, phone) {
  await page.goto(base + prefix(role))
  await page.locator('.login-landing-btn').click()
  if (method === 'password') {
    await page.getByLabel('账号', { exact: true }).fill('http_contract_admin')
    await page.getByLabel('密码', { exact: true }).fill('HttpContract123')
  } else {
    await page.getByRole('button', { name: '手机号登录', exact: true }).click()
    await page.getByLabel('手机号', { exact: true }).fill(phone)
    await page.getByRole('button', { name: '获取验证码', exact: true }).click()
    await page.getByRole('button', { name: /\d+s/ }).waitFor()
    const reply = await fetch(provider.address + '/__otp?phone=' + encodeURIComponent('+86' + phone)).then(r => r.json())
    await page.getByLabel('验证码', { exact: true }).fill(reply.code)
  }
  await page.locator('.submit-btn').click()
  await page.locator('.topbar-account').waitFor()
}
async function account(page, role) {
  check(await page.evaluate(({ key, id }) => JSON.parse(localStorage.getItem(key))?.userInfo?.userId === id, { key: dataKey(role), id: consumer.accountId }), `${role}: exact source account installed`)
}
async function pair(page, role) { return page.evaluate(({ a, r }) => [localStorage.getItem(a), localStorage.getItem(r)], { a: access(role), r: refresh(role) }) }
;(async () => {
  browser = await chromium.launch({ headless: true })
  for (const method of ['password', 'sms']) for (let i = 0; i < sites.length; i++) {
    const source = sites[i], context = await browser.newContext({ viewport: { width: i === 1 ? 390 : 1440, height: 900 } })
    const page = await context.newPage()
    page.on('pageerror', e => errors.push(e.name))
    let logins = 0
    page.on('request', r => { if (/\/api\/auth\/(password|sms)-login$/.test(r.url())) logins++ })
    try {
      console.log(`Start ${method}/${source}`)
      const destination = page.waitForURL(base + '/teacher/')
      page.on('request', request => { if (request.url() === base + '/teacher/api/auth/sso') hops++ })
      await login(page, source, method, '1390000000' + (i + 1))
      await destination
      await page.locator('.topbar-account').waitFor()
      await account(page, 'teacher')
      check((await pair(page, 'teacher')).every(Boolean), 'teacher session established')
      check(logins === 1, 'one form login')
      await page.locator('.topbar-account').click()
      check(await page.locator('button.menu-site').count() === 0, 'teacher has no reverse portal action')
    } finally { await context.close() }
  }
  check(hops === 2, 'only the two student-site logins require an exchange')
  check(errors.length === 0, 'no uncaught browser errors')
  console.log(JSON.stringify({ checks, hops, freshLoginCases:4, passwordAndSms:true, actualProviderAndBothBffs:true, errors }, null, 2))
})().catch(error => { console.error(error.message); process.exitCode = 1 }).finally(async () => { if (browser) await browser.close() })
