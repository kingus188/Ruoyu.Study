// Real SignaCore HTTP host + all three production BFFs and production frontend builds.
// The two loopback hosts are started by the acceptance commands in tests/frontend/README.md.
const { chromium } = require('playwright')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const provider = JSON.parse(fs.readFileSync(process.argv[2], 'utf8'))
const consumer = JSON.parse(fs.readFileSync(process.argv[3], 'utf8'))
const base = consumer.address
const sites = ['student', 'teacher', 'assistant']
const labels = { student: '学生', teacher: '教师', assistant: '助教' }
const prefix = role => role === 'student' ? '/' : `/${role}/`
const access = role => role === 'student' ? 'authToken' : `${role}AuthToken`
const refresh = role => role === 'student' ? 'userRefreshToken' : `${role}RefreshToken`
const dataKey = role => role === 'student' ? 'userData' : `${role}Data`
let checks = 0, hops = 0, browser
const errors = []
const check = (value, label) => { assert.ok(value, label); checks++ }
const control = (url, data) => fetch(url + '/__control', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(data) }).then(r => { assert.equal(r.status, 200) })
async function menu(page) {
  await page.locator('.topbar-account').click()
  await page.locator('.menu-access-status').waitFor({ state: 'hidden' })
}
function destination(page, role) { return page.locator('button.menu-site').filter({ has: page.locator('b').filter({ hasText: new RegExp(`^${labels[role]}$`) }) }) }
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
    const source = sites[i], context = await browser.newContext({ viewport: { width: i === 2 ? 390 : 1440, height: 900 } })
    const page = await context.newPage()
    page.on('pageerror', e => errors.push(e.name))
    let logins = 0
    page.on('request', r => { if (/\/api\/auth\/(password|sms)-login$/.test(r.url())) logins++ })
    try {
      console.log(`Start ${method}/${source}`)
      await login(page, source, method, '1390000000' + (i + 1))
      await account(page, source)
      for (const role of sites.filter(r => r !== source)) check((await pair(page, role)).every(x => x === null), 'no prior destination login')
      let current = source
      for (const target of [sites[(i+1)%3], sites[(i+2)%3], source, sites[(i+2)%3], sites[(i+1)%3], source]) {
        const before = await pair(page, current)
        await menu(page)
        await destination(page, target).click()
        await page.waitForURL(base + prefix(target))
        await page.locator('.topbar-account').waitFor()
        await account(page, target)
        assert.deepEqual(await pair(page, current), before, 'exchange preserves source session')
        current = target; hops++
      }
      check(logins === 1, 'all six hops required only the initial form login')
      console.log(`Passed ${method}/${source}: six hops, one form login`)
    } finally { await context.close() }
  }
  const context = await browser.newContext(), page = await context.newPage()
  try {
    await login(page, 'student', 'password')
    // A successful switch replaces a pre-existing different destination account.
    await page.evaluate(() => {
      localStorage.setItem('teacherAuthToken', 'synthetic-old-other-account')
      localStorage.setItem('teacherRefreshToken', 'synthetic-old-other-refresh')
      localStorage.setItem('teacherData', JSON.stringify({ userInfo: { userId: 'other-account' } }))
    })
    await menu(page); await destination(page, 'teacher').click()
    await page.waitForURL(base + '/teacher/'); await page.locator('.topbar-account').waitFor(); await account(page, 'teacher')
    await menu(page); await destination(page, 'student').click()
    await page.waitForURL(base + '/'); await page.locator('.topbar-account').waitFor()
    const sourcePair = await pair(page, 'student'), targetPair = await pair(page, 'teacher')
    // Revoke after the menu's successful permission lookup, before target admission.
    await menu(page)
    await control(base, { teacher: false, assistant: true })
    const denied = page.waitForResponse(r => r.url() === base + '/teacher/api/auth/sso')
    await destination(page, 'teacher').click()
    check((await denied).status() === 403, 'fresh target membership overrides a previously visible menu')
    await page.waitForTimeout(100)
    assert.deepEqual(await pair(page,'student'),sourcePair); assert.deepEqual(await pair(page,'teacher'),targetPair)
    check(page.url() === base + '/', 'denial does not navigate or replace the destination')
    await control(base, { teacher: true, assistant: true })
    // Invalid current bearer fails real JWT validation before the exchange.
    check(await page.evaluate(async () => (await fetch('/teacher/api/auth/sso', { method:'POST', headers:{ Authorization:'Bearer invalid-signature', 'Content-Type':'application/json' }, body:JSON.stringify({ refreshToken:localStorage.getItem('userRefreshToken') }) })).status) === 401, 'invalid signature rejected by real JWT middleware')
    await menu(page)
    await control(provider.address, { removeTrustFrom:'alpha', removeTrustTo:'beta' })
    const noTrust = page.waitForResponse(r => r.url() === base + '/teacher/api/auth/sso')
    await destination(page,'teacher').click()
    check((await noTrust).status() === 401, 'missing trust rejects the next exchange')
    await page.waitForTimeout(100)
    assert.deepEqual(await pair(page,'teacher'),targetPair)
    await page.keyboard.press('Escape')
    await control(provider.address, { accountActive:false })
    const disabled = await page.evaluate(async () => (await fetch('/assistant/api/auth/sso', { method:'POST', headers:{ Authorization:'Bearer '+localStorage.getItem('authToken'), 'Content-Type':'application/json' }, body:JSON.stringify({ refreshToken:localStorage.getItem('userRefreshToken') }) })).status)
    check(disabled === 401, 'disabled account cannot continue with an earlier valid JWT')
  } finally {
    await control(provider.address, { accountActive:true })
    await control(base, { teacher:true, assistant:true })
    await context.close()
  }
  check(errors.length === 0, 'no uncaught browser errors')
  console.log(JSON.stringify({ checks, hops, freshLoginCases:6, passwordAndSms:true, actualProviderAndThreeBffs:true, errors }, null, 2))
})().catch(error => { console.error(error.message); process.exitCode = 1 }).finally(async () => { if (browser) await browser.close() })
