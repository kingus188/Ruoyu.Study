// Run against both production builds with the existing loopback login fixture.
const assert = require('node:assert/strict')
const path = require('node:path')
const { chromium } = require('playwright')
const { createFixture } = require('./login-fixture.cjs')

async function run() {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const origin = 'http://127.0.0.1:' + server.address().port
  const browser = await chromium.launch()
  try {
    for (const scenario of ['teacher', 'mapped-teacher', 'dual', 'dual-unmapped', 'student-unavailable', 'teacher-unavailable', 'neither', 'sso-denied']) {
      const page = await browser.newPage({ viewport: { width: 1100, height: 700 }, locale: 'zh-CN' })
      let studentConfirmed = scenario !== 'student-unavailable'
      let teacherConfirmed = scenario !== 'teacher-unavailable'
      let exchanges = 0
      let studentPortalEnabled = ['dual', 'dual-unmapped'].includes(scenario)
      const teacherDefault = !['teacher', 'mapped-teacher'].includes(scenario)
      const preference = teacherDefault ? 'teacher' : 'student'
      const key = 'defaultPortal:fixture-id'
      const errors = []
      page.on('pageerror', e => errors.push(e.message))
      await page.route(/\/api\/auth\/(password-login|me|sso)$/, async route => {
        if (route.request().url().endsWith('/sso')) {
          exchanges++
          if (scenario === 'sso-denied') return route.fulfill({ status: 403, json: {} })
        }
        const response = await route.fetch()
        const data = await response.json()
        const mapped = ['mapped-teacher', 'dual'].includes(scenario)
        const isTeacher = teacherConfirmed && studentConfirmed && scenario !== 'neither'
        await route.fulfill({ response, json: { ...data, isTeacher: teacherConfirmed ? isTeacher : undefined,
          studentPortalEnabled, students: mapped ? data.students : [], hasStudent: mapped, studentLookupConfirmed: studentConfirmed } })
      })
      const capture = async name => {
        if (!process.env.PORTAL_SCREENSHOT_DIR) return
        await page.evaluate(() => document.fonts.ready)
        await page.screenshot({ path: path.join(process.env.PORTAL_SCREENSHOT_DIR, name + '.png'), animations: 'disabled' })
      }
      async function login() {
        await page.locator('.login-landing-btn').click()
        await page.getByLabel('账号', { exact: true }).fill('fixture-teacher')
        await page.getByLabel('密码', { exact: true }).fill('fixture-only')
        await page.locator('.submit-btn').click()
      }
      try {
        await page.goto(origin + (scenario === 'teacher' ? '/?go=homework' : '/'))
        if (scenario !== 'dual') await page.evaluate(([key, value]) => localStorage.setItem(key, value), [key, preference])
        await login()
        if (scenario === 'dual-unmapped') {
          await page.getByRole('heading', { name: '学生端已开通，尚未关联学生' }).waitFor()
          assert.equal(exchanges, 0)
          await page.getByRole('button', { name: '进入教师端' }).click()
          await page.waitForURL(origin + '/teacher/')
          assert.equal(exchanges, 1)
          continue
        }
        if (scenario === 'dual') {
          await page.locator('.topbar-account').waitFor()
          assert.equal(page.url(), origin + '/')
          async function switchSite(label, path, remember) {
            await page.locator('.topbar-account').click()
            if (remember) await page.getByRole('checkbox', { name: /下次登录时默认进入/ }).check()
            await page.getByRole('button', { name: label }).click()
            await page.waitForURL(origin + path)
            await page.locator('.topbar-account').waitFor()
          }
          async function signOut() {
            await page.locator('.topbar-account').click()
            await page.locator('.account-menu').getByRole('button', { name: '退出登录' }).click()
            await page.locator('.login-landing-btn').waitFor()
          }

          await switchSite('进入教师端', '/teacher/', true)
          await switchSite('进入学生端', '/', false)
          assert.equal(await page.evaluate(k => localStorage.getItem(k), key), 'teacher')
          await signOut()
          await login()
          await page.waitForURL(origin + '/teacher/')
          await switchSite('进入学生端', '/', true)
          assert.equal(await page.evaluate(k => localStorage.getItem(k), key), 'student')
          await signOut()
          await page.goto(origin + '/teacher/')
          await login()
          await page.waitForURL(origin + '/')
          assert.equal(exchanges, 5)
          studentPortalEnabled = false
          await page.reload()
          await page.waitForURL(origin + '/teacher/')
          await page.locator('.topbar-account').click()
          assert.equal(await page.getByRole('button', { name: '进入学生端' }).count(), 0)
          assert.equal(exchanges, 6)
          continue
        }
        if (!['teacher', 'mapped-teacher'].includes(scenario)) {
          const title = scenario === 'neither' ? '当前账号暂无可用站点'
            : scenario === 'sso-denied' ? '暂时无法进入教师站' : '暂时无法确认站点权限'
          await page.getByRole('heading', { name: title }).waitFor()
          assert.equal(page.url(), origin + '/')
          assert.equal(exchanges, scenario === 'sso-denied' ? 1 : 0)
          assert.ok(await page.evaluate(() => localStorage.getItem('authToken')))
          assert.equal(await page.evaluate(k => localStorage.getItem(k), key), preference)
          if (scenario === 'neither') {
            await capture('no-site-access')
            await page.getByRole('button', { name: '切换账号' }).click()
            await page.getByLabel('密码', { exact: true }).waitFor()
            assert.equal(await page.evaluate(() => localStorage.getItem('authToken')), null)
            continue
          }
          if (scenario === 'sso-denied') continue
          if (!studentConfirmed) await capture('access-lookup-unavailable')
          studentConfirmed = teacherConfirmed = true
          await page.getByRole('button', { name: '重试' }).click()
        }
        await page.waitForURL(origin + '/teacher/')
        assert.equal(await page.evaluate(() => localStorage.getItem('authToken')), null)
        await page.locator('.topbar-account').waitFor()
        assert.equal(exchanges, 1)
        assert.equal(await page.evaluate(k => localStorage.getItem(k), key), preference)
        assert.equal(await page.getByText('未找到关联的学生信息', { exact: false }).count(), 0)
        assert.equal(await page.getByRole('dialog').count(), 0)
        if (scenario === 'teacher') await capture('teacher-only-arrival')
      } finally {
        await page.close()
        assert.deepEqual(errors, [])
      }
    }
    console.log('Passed teacher-only handoff, one-time switching, both saved sign-in defaults and revocation, lookup failures and retry, no access, and destination denial.')
  } finally {
    await browser.close()
    await new Promise(resolve => server.close(resolve))
  }
}
run().catch(error => { console.error(error); process.exitCode = 1 })
