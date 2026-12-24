// Real student build: a teacher reminder link (?go=...) lands on its page once, also after signing in,
// and clears its parameters from the address. Synthetic homework only; no live services or writes.
const assert = require('node:assert/strict')
const { chromium } = require('playwright')
const { createFixture } = require('./login-fixture.cjs')
const fixture = createFixture()
const row = { id: '11111111-1111-4111-8111-000000000001', studentId: 'fixture-student', subject: 2, homeworkType: 'Normal', status: 1, gradingType: 'Points', maxScore: 100,
  createdAt: new Date().toISOString(), deadline: '2027-02-01T15:59:59.999Z', detail: null, title: '提醒链接作业', attachments: [] }
const errors = []

async function scenario(browser, base, query, signInFirst, account) {
  const context = await browser.newContext({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true, locale: 'zh-CN', timezoneId: 'Asia/Shanghai' })
  const page = await context.newPage()
  page.on('pageerror', error => errors.push(error.message))
  await page.route('**/api/**', async route => {
    const url = new URL(route.request().url())
    if (account && /^\/api\/auth\/(login|me)$/.test(url.pathname)) return account(route, url.pathname)
    if (url.pathname === '/api/homework') return route.fulfill({ json: { success: true, data: { items: [row], pageMeta: { page: 1, size: 20, totalCount: 1, totalPages: 1 } } } })
    if (url.pathname === '/api/homework/' + row.id) return route.fulfill({ json: { success: true, data: row } })
    return route.continue()
  })
  const signIn = async () => {
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号', { exact: true }).fill('fixture-account')
    await page.getByLabel('密码', { exact: true }).fill('fixture-password')
    await page.locator('button[type=submit]').click()
  }
  if (signInFirst) {
    await page.goto(base + '/')
    await signIn()
    await page.locator('.portal-tabbar [aria-current=page]').waitFor()
  }
  if (query) await page.goto(base + '/' + query)
  assert.equal(new URL(page.url()).search, '', 'the link parameters are removed at once')
  if (!signInFirst) await signIn()
  return { page, context }
}

;(async () => {
  await new Promise(resolve => fixture.server.listen(0, '127.0.0.1', resolve))
  const base = `http://127.0.0.1:${fixture.server.address().port}`
  const browser = await chromium.launch()
  try {
    for (const changeAccount of [false, true]) {
      const { page, context } = await scenario(browser, base, '', true)
      const chunk = '**/assets/js/workspace-*.js'
      await page.route(chunk, route => route.abort())
      await page.goto(base + '/?go=homework&student=fixture-student&id=' + row.id)
      const retry = page.getByRole('button', { name: '刷新页面' })
      await retry.waitFor()
      assert.equal(new URL(page.url()).search, '')
      await page.unroute(chunk)
      if (changeAccount) {
        await page.route('**/api/auth/me', async route => {
          const response = await route.fetch()
          const data = await response.json()
          data.userInfo.userId = 'another-account'
          await route.fulfill({ response, json: data })
        })
      }
      await retry.click()
      const drawer = page.locator('.drawer-container').filter({ hasText: row.title })
      if (!changeAccount) {
        await drawer.getByText('提交作业').waitFor()
        await page.reload()
      }
      await page.locator('.mistake-book').first().waitFor()
      assert.equal(await drawer.count(), 0, 'the reminder opens once and only for its original account')
      assert.equal(await page.evaluate(() => history.state?.workspaceLink), undefined)
      await context.close()
    }
    {
      const { page, context } = await scenario(browser, base, `?go=homework&student=fixture-student&id=${row.id}`, false)
      const drawer = page.locator('.drawer-container').filter({ hasText: row.title })
      await drawer.getByText('提交作业').waitFor()
      assert.match(await page.locator('.portal-tabbar [aria-current=page]').innerText(), /作业/, 'lands on 作业 after signing in')
      await page.reload()
      await page.locator('.portal-tabbar [aria-current=page]').waitFor()
      await page.waitForTimeout(500)
      assert.equal(await drawer.count(), 0, 'a reload does not open the homework again')
      await context.close()
    }
    {
      // Two students, the other one is the default, and a slow /me: restoring the session re-reads the
      // account and picks the default again, which must not undo the link's student or close its homework.
      const second = { id: 'second-student', name: '第二学生', grade: 8, gradeName: '八年级', isDefault: false }
      const account = async (route, pathname) => {
        const response = await route.fetch()
        const data = await response.json()
        data.students = [...data.students, second]
        if (pathname === '/api/auth/me') await new Promise(resolve => setTimeout(resolve, 800))
        return route.fulfill({ response, json: data })
      }
      const { page, context } = await scenario(browser, base, `?go=homework&student=${second.id}&id=${row.id}`, true, account)
      const drawer = page.locator('.drawer-container').filter({ hasText: row.title })
      await drawer.getByText('提交作业').waitFor()
      await page.waitForTimeout(300)
      assert.equal(await drawer.getByText('提交作业').count(), 1, 'the homework stays open after /me answers')
      assert.equal(await page.getByText(second.name).count() > 0, true, 'the linked student stays selected')
      await context.close()
    }
    {
      const { page, context } = await scenario(browser, base, '?go=listening&student=fixture-student', true)
      await page.locator('.listening-area').waitFor()
      assert.match(await page.locator('.portal-tabbar [aria-current=page]').innerText(), /日常/)
      await context.close()
    }
    {
      const { page, context } = await scenario(browser, base, '?go=vocabulary&student=unknown-student', true)
      await page.locator('.portal-tabbar [aria-current=page]', { hasText: '日常' }).waitFor()
      assert.equal(await page.locator('.listening-area').count(), 0, '背单词, not 听课文')
      await context.close()
    }
    assert.deepEqual(errors, [])
    console.log('student reminder links: ok')
  } finally {
    await browser.close()
  }
})().catch(error => { console.error(error); process.exitCode = 1 }).finally(() => fixture.server.close())
