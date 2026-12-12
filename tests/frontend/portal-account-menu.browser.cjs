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

async function scenario(role) {
  const context = await browser.newContext({ viewport: { width: 1440, height: 900 } })
  const page = await context.newPage()
  page.on('pageerror', error => errors.push(error.message))
  page.on('console', message => { if (message.type() === 'error') errors.push(message.text()) })
  page.on('request', request => { if (!request.url().startsWith(base) && !/^(data:|blob:)/.test(request.url())) external.push(request.url()) })
  async function login(site = role) {
    await page.goto(base + prefix(site))
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号', { exact: true }).fill('fixture-account')
    await page.getByLabel('密码', { exact: true }).fill('fixture-only')
    await page.locator('.submit-btn').click()
    await page.locator('.topbar-account').waitFor()
  }
  await login()
  return { page, context }
}

async function open(page, trigger = '.topbar-account') {
  await page.locator(trigger).click()
  await page.locator('.account-menu').waitFor()
}

(async () => {
  await new Promise(resolve => fixture.server.listen(0, '127.0.0.1', resolve))
  base = `http://127.0.0.1:${fixture.server.address().port}`
  browser = await chromium.launch({ headless: true })
  for (const role of ['user', 'teacher']) {
    const s = await scenario(role)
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
        await menu.locator('.menu-access-status').waitFor({ state: 'hidden' })
        check(await menu.locator('[aria-current="page"]').innerText() === (role === 'user' ? '学生站' : '教师站'), 'identity shows the current site')
        check(await menu.getByRole('navigation', { name: '切换站点' }).count() === 0, 'single-site menus omit the switcher')
        const bounds = await menu.boundingBox()
        check(bounds.x >= 0 && bounds.y >= 0 && bounds.x + bounds.width <= width + 1 && bounds.y + bounds.height <= height + 1, `${role}/${width}: menu fits`)
        check(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1 && document.querySelector('.portal-topbar').scrollWidth <= document.querySelector('.portal-topbar').clientWidth + 1), `${role}/${width}: no overflow`)
        check(await page.getByRole('button', { name: /进入(教师|学生)端/ }).count() === 0, 'single-role account has no portal switch')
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
      for (const [section, content] of [['.profile-students', '.student-grid'], ['.profile-account', '.account-list']]) {
        const gap = await page.locator(section).evaluate((root, selector) => {
          const heading = root.querySelector('.profile-section-head')
          const body = root.querySelector(selector)
          return body.getBoundingClientRect().top - heading.getBoundingClientRect().bottom
        }, content)
        check(gap >= 14, `${role}${section}: content keeps intentional space below its heading without helper copy`)
      }
      await open(page)
      await page.locator('.account-menu-overlay').click({ position: { x: 2, y: 2 } })
      await page.locator('.account-menu').waitFor({ state: 'detached' })
      const ownToken = await page.evaluate(key => localStorage.getItem(key), tokenKey(role))
      await page.evaluate(key => localStorage.setItem(key, 'unrelated-site-canary'), role === 'user' ? 'teacherAuthToken' : 'authToken')
      await open(page)
      await page.getByRole('button', { name: '退出登录', exact: true }).last().click()
      await page.locator('.login-landing').waitFor()
      check(ownToken && await page.evaluate(key => localStorage.getItem(key), tokenKey(role)) === null, 'logout clears current site')
      check(await page.evaluate(key => localStorage.getItem(key), role === 'user' ? 'teacherAuthToken' : 'authToken') === 'unrelated-site-canary', 'logout retains other site session')
      check(await page.locator('.account-menu').count() === 0, 'logout removes menu')
    } finally { await s.context.close() }
  }
  check(errors.length === 0, `no runtime or console errors: ${errors.join('; ')}`)
  check(external.length === 0, 'no external requests')
  console.log(JSON.stringify({ checks, responsiveCases: 12, errors, external }, null, 2))
})().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => {
  if (browser) await browser.close()
  await new Promise(resolve => fixture.server.close(resolve))
})
