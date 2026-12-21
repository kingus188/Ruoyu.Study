// Exercise the shipped portals with a synthetic login and unavailable optional Chat features.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const { chromium } = require('playwright')
const { createFixture } = require('./login-fixture.cjs')

test('optional Chat features do not interrupt portal login, restoration or navigation', async t => {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  t.after(() => server.close())
  const browser = await chromium.launch()
  t.after(() => browser.close())
  const base = 'http://127.0.0.1:' + server.address().port

  for (const portal of ['student', 'teacher']) {
    const failures = ['blocked', 'quota', 'remove', 'channel', 'network', 'post', 'marker']
    if (portal === 'student') failures.push('switch')
    for (const failure of failures) {
      await t.test(portal + ' / ' + failure, async t => {
        const page = await browser.newPage()
        t.after(() => page.close())
        page.setDefaultTimeout(8000)
        const errors = [], selections = []
        page.on('pageerror', e => errors.push(e.name))
        await page.addInitScript(failure => {
          if (failure === 'blocked' || failure === 'switch') {
            Object.defineProperty(window, 'sessionStorage', {
              get() { throw new DOMException('Storage unavailable', 'SecurityError') },
            })
          } else if (failure === 'quota' || failure === 'remove') {
            const method = failure === 'quota' ? 'setItem' : 'removeItem'
            const original = sessionStorage[method].bind(sessionStorage)
            Object.defineProperty(sessionStorage, method, { value(key, ...args) {
              if (key === 'agent-source') throw new DOMException('Cannot update marker', 'QuotaExceededError')
              return original(key, ...args)
            } })
          } else if (failure === 'marker') {
            const original = localStorage.setItem.bind(localStorage)
            Object.defineProperty(localStorage, 'setItem', { value(key, value) {
              if (key === 'browser-session-enabled') throw new DOMException('Quota', 'QuotaExceededError')
              return original(key, value)
            } })
          } else if (failure === 'post') {
            BroadcastChannel.prototype.postMessage = () => { throw new DOMException('Unavailable', 'SecurityError') }
          } else if (failure === 'channel') {
            window.BroadcastChannel = class {
              constructor() { throw new DOMException('Channel unavailable', 'SecurityError') }
            }
          }
        }, failure)
        await page.route('**/api/auth/password-login', async route => {
          const response = await route.fetch()
          const json = await response.json()
          if (failure === 'switch') json.isTeacher = true
          await route.fulfill({ response, json, headers: { ...response.headers(), 'X-Browser-Session': '1' } })
        })
        await page.route('**/oauth2/session/bootstrap**', route => route.fulfill({ status: 204 }))
        await page.route('**/api/agent-questions/selection', route => {
          selections.push(route.request().postDataJSON().prefer)
          return failure === 'network' ? route.abort('failed') : route.fulfill({ status: 503 })
        })
        await page.goto(base + (portal === 'student' ? '/' : '/teacher/'))
        await page.locator('.login-landing-btn').click()
        await page.getByLabel('账号', { exact: true }).fill('fixture-account')
        await page.getByLabel('密码', { exact: true }).fill('fixture-password')
        const published = failure === 'marker' ? null : page.waitForRequest(
          failure === 'switch' ? '**/teacher/api/agent-questions/selection' : '**/api/agent-questions/selection')
        await page.locator('button[type=submit]').click()
        await published
        if (failure === 'switch') {
          await page.waitForURL(base + '/teacher/')
          assert.equal(await page.evaluate(() => !!localStorage.teacherAuthToken && !localStorage.authToken), true)
        }
        const homework = page.locator('.rail-nav-item').filter({ hasText: '作业' })
        await homework.click()
        if (failure === 'marker') assert.deepEqual(selections, [])
        else assert.equal(selections[0], ['channel', 'network', 'post'].includes(failure))
        await page.reload()
        await homework.click()
        assert.equal(await page.locator('a[href*="/chat/#context="]').count(), 0)
        await page.locator('.topbar-account').click()
        await page.getByRole('button', { name: '退出登录', exact: true }).last().click()
        await page.locator('.login-landing-btn').waitFor()
        assert.deepEqual(errors, [])
      })
    }
  }
})
