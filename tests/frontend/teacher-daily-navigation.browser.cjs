// Run against the built Teacher portal with a cached English assignment and a fresh /me response.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const { chromium } = require('playwright')
const { server, token, students, identity } = require('./teacher-daily-roster-fixture.cjs')

test('Daily navigation requires a confirmed English assignment', async t => {
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  t.after(() => server.close())
  const browser = await chromium.launch()
  t.after(() => browser.close())

  for (const [width, subjects] of [[390, []], [1440, [2]], [390, [2, 3]], [1440, [3]]]) {
    await t.test(`${width}px with subjects ${JSON.stringify(subjects)}`, async t => {
      const page = await browser.newPage({ viewport: { width, height: 900 } })
      t.after(() => page.close())
      await page.addInitScript(({ token, students, identity }) => {
        localStorage.setItem('teacherAuthToken', token)
        localStorage.setItem('teacherData', JSON.stringify({ userInfo: identity, students, isTeacher: true }))
        localStorage.setItem('teacherSubjects', '[3]')
      }, { token, students, identity })

      const verification = Promise.withResolvers()
      await page.route('**/api/auth/me', async route => {
        await verification.promise
        await route.fulfill({ json: { success: true, userInfo: { ...identity, subjects }, students, isTeacher: true } })
      })
      await page.goto(`http://127.0.0.1:${server.address().port}/teacher/`)
      const nav = page.locator(width < 768 ? '.portal-tabbar' : '.rail-nav')
      const daily = nav.getByRole('button', { name: '日常', exact: true })
      try {
        await nav.waitFor()
        assert.equal(await daily.count(), 0)
      } finally {
        verification.resolve()
      }
      await page.waitForFunction(subjects =>
        localStorage.getItem('teacherSubjects') === JSON.stringify(subjects) &&
        JSON.parse(localStorage.getItem('teacherData')).hasStudent === true, subjects)
      if (subjects.includes(3)) {
        await daily.click()
        await page.getByText('每日学习 · 全班', { exact: true }).waitFor()
      } else {
        assert.equal(await daily.count(), 0)
        assert.match(await nav.locator('[aria-current="page"]').innerText(), /审核/)
      }
    })
  }
})
