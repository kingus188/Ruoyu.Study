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
      const teacherInfo = { displayName: '唐老师', username: '13900001234', subjects: [2, 4, 5], subjectsName: '数学, 物理, 化学' }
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
          userInfo: route.request().url().includes('/teacher/') ? { ...data.userInfo, ...teacherInfo } : data.userInfo,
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
            const dialog = page.getByRole('dialog')
            const sites = dialog.getByRole('navigation', { name: '切换站点' })
            const destination = sites.getByRole('button', { name: new RegExp(label) })
            await destination.waitFor()
            assert.equal(await sites.locator('[aria-current="page"]').count(), 1)
            if (exchanges === 0) await capture('site-switch-list')
            if (exchanges === 1) await capture('site-switch-from-teacher')
            await destination.click()
            const checkbox = page.getByRole('checkbox', { name: /下次登录时默认进入/ })
            assert.equal(await checkbox.isChecked(), false)
            const choice = page.locator('.default-portal-choice')
            assert((await choice.boundingBox()).height >= 44, 'the default site option has a full touch target')
            const background = () => choice.evaluate(el => getComputedStyle(el).backgroundColor)
            const unchecked = await background()
            await choice.click()
            assert(await checkbox.isChecked() && await background() !== unchecked, 'the whole row toggles and highlights the saved preference')
            await choice.click()
            assert.equal(await checkbox.isChecked(), false)
            if (exchanges === 1) await capture('site-switch-to-student')
            if (exchanges === 0) {
              await capture('site-switch-once')
              await page.getByRole('button', { name: '取消', exact: true }).click()
              assert.equal(exchanges, 0)
              await page.locator('.rail-nav-item').filter({ hasText: '我的' }).click()
              await page.getByRole('button', { name: /进入教师端/ }).click()
            }
            if (remember) await checkbox.check()
            if (exchanges === 0) await capture('site-switch-default')
            await page.getByRole('button', { name: remember ? '设为默认并切换' : '仅本次切换' }).click()
            await page.waitForURL(origin + path)
            await page.locator('.topbar-account').waitFor()
          }
          async function signOut() {
            await page.locator('.topbar-account').click()
            await page.locator('.account-menu').getByRole('button', { name: '退出登录' }).click()
            await page.locator('.login-landing-btn').waitFor()
          }

          await switchSite('教师', '/teacher/', true)
          const header = page.locator('.topbar-account')
          await header.getByText('唐老师', { exact: true }).waitFor()
          assert.equal(await header.locator('.account-avatar').innerText(), '唐')
          assert.equal(await header.locator('small:visible').innerText(), '数学、物理 等 3 科')
          assert.equal(await page.locator('.rail-account-copy b').innerText(), '唐老师')
          await page.locator('.rail-nav-item').filter({ hasText: '我的' }).click()
          await page.getByRole('heading', { name: '唐老师' }).waitFor()
          await capture('teacher-identity-desktop')
          await page.setViewportSize({ width: 390, height: 844 })
          assert.equal(await page.locator('.student-switch').isVisible(), true)
          assert.equal(await header.locator('.teacher-identity').isVisible(), false)
          assert.equal(await header.getAttribute('aria-label'), '账号菜单，唐老师，数学、物理 等 3 科')
          await capture('teacher-identity-mobile')
          await header.click()
          assert.equal(await page.locator('#portal-account-title').innerText(), '唐老师')
          assert.deepEqual(await page.locator('.menu-subjects .subject-tag').allTextContents(), ['数学', '物理', '化学'])
          await capture('teacher-identity-menu')
          await page.getByRole('button', { name: '关闭账号菜单' }).click()
          await page.setViewportSize({ width: 1100, height: 700 })
          await switchSite('学生', '/', false)
          assert.equal(await page.evaluate(k => localStorage.getItem(k), key), 'teacher')
          await signOut()
          await login()
          await page.waitForURL(origin + '/teacher/')
          await switchSite('学生', '/', true)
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
          await page.locator('.menu-access-status').waitFor({ state: 'hidden' })
          assert.equal(await page.locator('.menu-site.is-current').count(), 1)
          assert.equal(await page.locator('button.menu-site').count(), 0)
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
        if (scenario === 'teacher') {
          await capture('teacher-only-arrival')
          teacherInfo.displayName = null
          await page.setViewportSize({ width: 320, height: 640 })
          for (const [subjects, names, expected] of [
            [[2, 4], '数学, 物理', '数学、物理'], [[2], '数学', '数学'], [[], '', '未分配学科'],
          ]) {
            Object.assign(teacherInfo, { subjects, subjectsName: names })
            await page.reload()
            const header = page.locator('.topbar-account')
            await header.getByText('教师 · 1234', { exact: true }).waitFor()
            await header.getByText(expected, { exact: true }).waitFor()
            assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true)
          }
        }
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
