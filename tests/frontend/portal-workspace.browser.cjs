// Real builds of both Portals: what the sign-in page downloads, and what happens when the signed-in chunk is missing.
const assert = require('node:assert/strict')
const { test } = require('node:test')
const { chromium } = require('playwright')
const { createFixture } = require('./login-fixture.cjs')

test('the sign-in page loads without the signed-in chunk', async t => {
  const browser = await chromium.launch()
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const base = 'http://127.0.0.1:' + server.address().port
  t.after(async () => { await browser.close(); server.close() })
  const chunk = /\/assets\/js\/workspace-[^/]+\.js$/

  async function signIn(page) {
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号', { exact: true }).fill('fixture-account')
    await page.getByLabel('密码', { exact: true }).fill('fictional-login')
    await page.keyboard.press('Enter')
  }

  for (const [portal, prefix] of [['user', '/'], ['teacher', '/teacher/']]) {
    for (const [device, viewport, picture] of [['phone', { width: 390, height: 844 }, /river-cranes-small-/], ['desktop', { width: 1280, height: 800 }, /river-cranes-(?!small)/]]) {
      await t.test(`${portal} ${device}: first paint, then the chunk, then the pages`, async t => {
        const page = await browser.newPage({ viewport })
        t.after(() => page.close())
        page.setDefaultTimeout(8000)
        const errors = [], paths = []
        page.on('pageerror', error => errors.push(error.message))
        page.on('request', request => paths.push(new URL(request.url()).pathname))
        let release
        const held = new Promise(resolve => { release = resolve })
        await page.route(chunk, async route => { await held; await route.continue() })

        await page.goto(base + prefix)
        await page.locator('.login-landing-btn').waitFor()
        await page.waitForFunction(() => document.fonts.size > 0)
        const pictures = paths.filter(path => path.includes('river-cranes'))
        assert.equal(pictures.length, 1, 'one landscape')
        assert.match(pictures[0], picture)

        // Signing in before the chunk arrives says so, then opens the page without another action.
        await signIn(page)
        await page.locator('.workspace-loading').waitFor()
        release()
        await page.locator('.collection-header, .ip-page .mistake-book, .mistake-book').first().waitFor()
        assert.equal(await page.locator('.workspace-loading').count(), 0)
        const { loaded, requested } = await page.evaluate(() => ({
          loaded: performance.getEntriesByType('navigation')[0].loadEventStart,
          requested: performance.getEntriesByType('resource').filter(entry => entry.name.includes('/workspace-')).map(entry => entry.startTime),
        }))
        assert.ok(requested.length > 0 && Math.min(...requested) >= loaded, `chunk asked for at ${requested}, page loaded at ${loaded}`)
        assert.deepEqual(errors, [])
      })
    }

    await t.test(`${portal}: a stylesheet lost behind the sign-in page never opens unstyled pages`, async t => {
      const page = await browser.newPage({ viewport: { width: 390, height: 844 } })
      t.after(() => page.close())
      page.setDefaultTimeout(8000)
      const styles = /\/workspace-[^/]+\.css$/
      await page.route(styles, route => route.abort())
      const lost = page.waitForEvent('requestfailed', request => styles.test(request.url()))
      await page.goto(base + prefix)
      await lost
      await page.unroute(styles)
      await signIn(page)
      await page.getByRole('button', { name: '刷新页面' }).click()
      await page.locator('.mistake-book').first().waitFor()
      assert.ok(await page.evaluate(() => [...document.styleSheets].some(sheet => /\/workspace-/.test(sheet.href || ''))), 'styled after the reload')
    })

    await t.test(`${portal}: a missing chunk offers a reload that keeps the session`, async t => {
      const page = await browser.newPage({ viewport: { width: 390, height: 844 } })
      t.after(() => page.close())
      page.setDefaultTimeout(8000)
      await page.route(chunk, route => route.fulfill({ status: 404, body: '' }))
      await page.goto(base + prefix)
      await signIn(page)
      await page.getByRole('heading', { name: '页面内容加载失败' }).waitFor()
      if (portal === 'user') {
        await page.locator('.portal-tabbar').getByRole('button', { name: '答疑' }).click()
        assert.equal(await page.locator('.workspace-failed').evaluate(panel => !!panel.closest('[inert]')), false)
      }
      await page.unroute(chunk)
      await page.getByRole('button', { name: '刷新页面' }).click()
      await page.locator('.mistake-book').first().waitFor()
      assert.equal(await page.locator('.login-landing').count(), 0, 'still signed in')
    })
  }
})
