// Real production builds, synthetic BFF replies and an owned loopback browser.
const assert = require('node:assert/strict')
const fs = require('node:fs/promises')
const path = require('node:path')
const { chromium } = require('playwright')
const { createFixture } = require('./login-fixture.cjs')
const fixture = createFixture()
const errors = [], external = []
let browser, base, checks = 0
const check = (value, label) => { assert.ok(value, label); checks++ }
const prefix = role => role === 'user' ? '/' : `/${role}/`
const tokenKey = role => role === 'user' ? 'authToken' : `${role}AuthToken`
const delay = ms => new Promise(resolve => setTimeout(resolve, ms))

async function scenario(role, settings = {}) {
  const state = { teacher: false, assistant: false, students: true, delay: 0, ...settings }
  const context = await browser.newContext({ viewport: { width: 1440, height: 900 } })
  const page = await context.newPage()
  page.on('pageerror', error => errors.push(error.message))
  page.on('console', message => { if (message.type() === 'error') errors.push(message.text()) })
  page.on('request', request => { if (!request.url().startsWith(base) && !/^(data:|blob:)/.test(request.url())) external.push(request.url()) })
  for (const target of ['teacher', 'assistant']) {
    await page.route(`**/api/auth/check-${target}*`, async route => {
      const captured = { ...state }
      await delay(captured.delay)
      await route.fulfill({ json: { [target === 'teacher' ? 'isTeacher' : 'isAssistant']: captured[target] } })
    })
  }
  await page.route('**/api/auth/me', async route => {
    const captured = { ...state }
    const response = await route.fetch()
    const data = await response.json()
    if (!captured.students) data.students = []
    if (captured.wrongAccount) data.userInfo.userId = 'another-account'
    await delay(captured.delay)
    await route.fulfill({ response, json: data })
  })
  async function login(site = role) {
    await page.goto(base + prefix(site))
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号', { exact: true }).fill('fixture-account')
    await page.getByLabel('密码', { exact: true }).fill('fixture-only')
    await page.locator('.submit-btn').click()
    await page.locator('.topbar-account').waitFor()
  }
  await login()
  return { page, context, state, login }
}

async function open(page, trigger = '.topbar-account') {
  await page.locator(trigger).click()
  await page.locator('.account-menu').waitFor()
  await page.locator('.menu-access-status').waitFor({ state: 'hidden' })
}

(async () => {
  await new Promise(resolve => fixture.server.listen(0, '127.0.0.1', resolve))
  base = `http://127.0.0.1:${fixture.server.address().port}`
  browser = await chromium.launch({ headless: true })
  for (const role of ['user', 'teacher', 'assistant']) {
    const s = await scenario(role, { teacher: role === 'user' })
    const { page } = s
    try {
      for (const [width, height] of [[320, 568], [360, 800], [390, 844], [768, 1024], [1024, 900], [1440, 900]]) {
        await page.setViewportSize({ width, height })
        const unframed = async () => check(await page.locator('.topbar-account').evaluate(el => {
          const style = getComputedStyle(el)
          return style.borderTopWidth === '0px' && style.backgroundColor === 'rgba(0, 0, 0, 0)' && style.boxShadow === 'none' && el.getBoundingClientRect().height >= 44
        }), `${role}/${width}: unframed account entry retains its touch target`)
        await unframed()
        await page.locator('.topbar-account').hover()
        await unframed()
        await open(page)
        await unframed()
        const menu = page.locator('.account-menu')
        const bounds = await menu.boundingBox()
        check(bounds.x >= 0 && bounds.y >= 0 && bounds.x + bounds.width <= width + 1 && bounds.y + bounds.height <= height + 1, `${role}/${width}: menu fits`)
        check(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1 && document.querySelector('.portal-topbar').scrollWidth <= document.querySelector('.portal-topbar').clientWidth + 1), `${role}/${width}: no overflow`)
        check(await page.locator('.menu-site').count() === 2, 'only current and confirmed target appear')
        check(await page.locator('.is-current[aria-current="page"]').count() === 1, 'current site is identified')
        check(await page.locator('.portal-shell').getAttribute('inert') !== null, 'background is inert')
        await page.keyboard.press('Shift+Tab')
        check(await page.evaluate(() => document.activeElement.classList.contains('menu-logout')), 'focus stays in menu')
        await page.keyboard.press('Tab')
        check(await page.getByLabel('关闭账号菜单').evaluate(el => el === document.activeElement), 'Tab wraps')
        if (process.env.PORTAL_ACCOUNT_SCREENSHOT_DIR && [390, 1440].includes(width)) {
          await fs.mkdir(process.env.PORTAL_ACCOUNT_SCREENSHOT_DIR, { recursive: true })
          await page.screenshot({ path: path.join(process.env.PORTAL_ACCOUNT_SCREENSHOT_DIR, `${role}-${width}.png`) })
        }
        await page.keyboard.press('Escape')
        await menu.waitFor({ state: 'detached' })
        check(await page.locator('.topbar-account').evaluate(el => el === document.activeElement), 'focus returns to trigger')
      }
      await open(page, '.rail-account')
      const rail = await page.locator('.rail-account').boundingBox()
      const panel = await page.locator('.account-menu').boundingBox()
      check(panel.y + panel.height <= rail.y + 1, 'sidebar menu opens above account')
      await page.getByRole('button', { name: '个人中心', exact: true }).click()
      await page.locator('.profile-panel').waitFor()
      await open(page)
      await page.locator('.account-menu-overlay').click({ position: { x: 2, y: 2 } })
      await page.locator('.account-menu').waitFor({ state: 'detached' })
      // Reopening reads current server facts instead of cached associations/roles.
      if (role === 'user') { s.state.teacher = false; s.state.assistant = true }
      else s.state.students = false
      await open(page)
      check(await page.locator('.menu-site').count() === (role === 'user' ? 2 : 1), 'revoked destinations disappear on reopen')
      check(await page.locator('.menu-site').filter({ hasText: role === 'user' ? '教师' : '学生' }).count() === 0, 'unauthorized target is absent from DOM')
      await page.keyboard.press('Escape')
      if (role === 'user') {
        for (const settings of [{ teacher: false, assistant: false }, { teacher: 'true', assistant: 1 }, { teacher: true, assistant: false, wrongAccount: true }]) {
          Object.assign(s.state, settings)
          await open(page)
          check(await page.locator('.menu-site').count() === 1, 'unknown, denied or malformed facts hide staff targets')
          await page.keyboard.press('Escape')
        }
        Object.assign(s.state, { teacher: true, assistant: false, wrongAccount: false, delay: 250 })
        await page.locator('.topbar-account').click()
        check(await page.locator('.menu-site').count() === 1, 'pending permissions expose no target')
        await page.keyboard.press('Escape')
        await delay(400)
        check(await page.locator('.account-menu').count() === 0, 'late replies cannot reopen menu')
        s.state.delay = 0
      }
      Object.assign(s.state, { teacher: true, assistant: true, students: true, wrongAccount: false })
      for (const [width, height] of [[390, 844], [1440, 900]]) {
        await page.setViewportSize({ width, height })
        await open(page)
        check(await page.locator('.menu-site').count() === 3, `${role}/${width}: multi-role account sees all three sites`)
        for (const label of ['学生', '教师', '助教']) {
          check(await page.locator('.menu-site').filter({ hasText: label }).count() === 1, `${role}: ${label} appears once`)
        }
        const bounds = await page.locator('.account-menu').boundingBox()
        check(bounds.x >= 0 && bounds.y >= 0 && bounds.x + bounds.width <= width + 1 && bounds.y + bounds.height <= height + 1, `${role}/${width}: three-site menu fits`)
        await page.keyboard.press('Escape')
      }
      // Removing a peer membership must remove only that peer on the next open.
      if (role !== 'user') {
        const peer = role === 'teacher' ? 'assistant' : 'teacher'
        s.state[peer] = false
        await open(page)
        check(await page.locator('.menu-site').count() === 2, `${role}: revoked peer leaves current and learner sites`)
        check(await page.locator(`a.menu-site[href="/${peer}/"]`).count() === 0, `${role}: revoked peer is absent`)
        await page.keyboard.press('Escape')
      }
      const ownToken = await page.evaluate(key => localStorage.getItem(key), tokenKey(role))
      await page.evaluate(key => localStorage.setItem(key, 'unrelated-site-canary'), role === 'assistant' ? 'teacherAuthToken' : 'assistantAuthToken')
      await open(page)
      await page.getByRole('button', { name: '退出登录', exact: true }).last().click()
      await page.locator('.login-landing').waitFor()
      check(ownToken && await page.evaluate(key => localStorage.getItem(key), tokenKey(role)) === null, 'logout clears current site')
      check(await page.evaluate(key => localStorage.getItem(key), role === 'assistant' ? 'teacherAuthToken' : 'assistantAuthToken') === 'unrelated-site-canary', 'logout retains other site session')
      check(await page.locator('.account-menu').count() === 0, 'logout removes menu')
    } finally { await s.context.close() }
  }
  // The existing profile shortcut must use the same authenticated exchange as the menu.
  {
    const s = await scenario('user', { teacher: true })
    try {
      const sourceToken = await s.page.evaluate(() => localStorage.getItem('authToken'))
      await open(s.page)
      await s.page.getByRole('button', { name: '个人中心', exact: true }).click()
      const switched = s.page.waitForResponse(r => r.url() === base + '/teacher/api/auth/sso', { timeout: 3000 })
      await s.page.getByRole('button', { name: /进入教师端/ }).click()
      const response = await switched, request = response.request()
      check(response.status() === 200, 'profile teacher shortcut exchanges successfully')
      check(request.method() === 'POST' && !!request.headers().authorization
        && JSON.stringify(Object.keys(request.postDataJSON())) === JSON.stringify(['refreshToken']), 'profile shortcut uses authenticated JSON')
      await s.page.waitForURL(base + '/teacher/')
      await s.page.locator('.topbar-account').waitFor()
      check(await s.page.evaluate(() => JSON.parse(localStorage.getItem('teacherData'))?.userInfo?.userId === 'fixture-id'), 'profile shortcut installs the same account')
      check(await s.page.evaluate(() => localStorage.getItem('authToken')) === sourceToken, 'profile shortcut preserves the source session')
    } finally { await s.context.close() }
  }
  for (const staff of ['teacher', 'assistant']) {
    const s = await scenario('user', { [staff]: true })
    try {
      // An existing target session is replaced only by a permitted authenticated switch.
      await s.login(staff)
      await open(s.page)
      await s.page.locator('button.menu-site').filter({ hasText: '学生' }).click()
      await s.page.waitForURL(base + '/')
      await s.page.locator('.topbar-account').waitFor()
      await open(s.page)
      if (staff === 'assistant') {
        await s.page.locator('button.menu-site').filter({ hasText: '助教' }).click()
        await s.page.waitForURL(base + '/assistant/')
        await s.page.locator('.topbar-account').waitFor()
      } else {
        let fields
        await s.page.route('**/teacher/api/auth/sso', async route => {
          fields = Object.keys(route.request().postDataJSON())
          check(!!route.request().headers().authorization, 'switch includes current bearer')
          const response = await route.fetch()
          await route.fulfill({ response })
        })
        await s.page.locator('button.menu-site').filter({ hasText: '教师' }).click()
        await s.page.waitForURL(base + '/teacher/')
        check(JSON.stringify(fields) === JSON.stringify(['refreshToken']), 'authorized teacher entry uses authenticated JSON SSO')
      }
      check(true, `${staff}: authorized round trip`)
    } finally { await s.context.close() }
  }
  for (const source of ['teacher', 'assistant']) {
    const target = source === 'teacher' ? 'assistant' : 'teacher'
    const s = await scenario(source, { teacher: true, assistant: true })
    try {
      await s.login(target)
      await s.page.goto(base + prefix(source))
      await s.page.locator('.topbar-account').waitFor()
      const sourceToken = await s.page.evaluate(key => localStorage.getItem(key), tokenKey(source))
      const targetToken = await s.page.evaluate(key => localStorage.getItem(key), tokenKey(target))
      await open(s.page)
      await s.page.locator('button.menu-site').filter({ hasText: target === 'teacher' ? '教师' : '助教' }).click()
      await s.page.waitForURL(base + prefix(target))
      await s.page.locator('.topbar-account').waitFor()
      await open(s.page)
      check(await s.page.locator('.menu-site').count() === 3, `${source}: peer session restores with three destinations`)
      await s.page.locator('button.menu-site').filter({ hasText: source === 'teacher' ? '教师' : '助教' }).click()
      await s.page.waitForURL(base + prefix(source))
      await s.page.locator('.topbar-account').waitFor()
      check(await s.page.evaluate(key => localStorage.getItem(key), tokenKey(source)) === sourceToken, `${source}: source session is preserved`)
      check(await s.page.evaluate(key => localStorage.getItem(key), tokenKey(target)) === targetToken, `${source}: peer session is preserved`)
    } finally { await s.context.close() }
  }
  check(errors.length === 0, `no runtime or console errors: ${errors.join('; ')}`)
  check(external.length === 0, 'no external requests')
  console.log(JSON.stringify({ checks, responsiveCases: 24, authorizedRoundTrips: 4, profileTeacherEntries: 1, errors, external }, null, 2))
})().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => {
  if (browser) await browser.close()
  await new Promise(resolve => fixture.server.close(resolve))
})
