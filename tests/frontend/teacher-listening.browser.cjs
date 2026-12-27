const { test } = require('node:test')
const assert = require('node:assert/strict')
const { chromium } = require('playwright')
const { server, token, students, identity } = require('./teacher-daily-roster-fixture.cjs')

test('teachers can review the filtered listening roster and recover a failed day', async t => {
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  t.after(() => server.close())
  const browser = await chromium.launch()
  t.after(() => browser.close())
  for (const [width, skin] of [[390, 'paper'], [768, 'rizhi'], [1280, 'mingchuang']]) {
    await t.test(`${width}px ${skin}`, async t => {
      const page = await browser.newPage({ viewport: { width, height: 844 }, reducedMotion: 'reduce', timezoneId: 'America/Los_Angeles' })
      t.after(() => page.close())
      page.setDefaultTimeout(5000)
      await page.addInitScript(({ token, students, identity, skin }) => {
        localStorage.setItem('teacherAuthToken', token)
        localStorage.setItem('teacherData', JSON.stringify({ userInfo: identity, students, isTeacher: true }))
        localStorage.setItem('portalSkin', skin)
      }, { token, students, identity, skin })
      let attempts = 0
      let rosterRequests = 0
      await page.route('**/textbook-audio/roster', async route => {
        const json = await (await route.fetch()).json()
        if (++rosterRequests === 1) {
          json.data.students[0] = { studentId: students[0].id, available: false }
          json.data.unavailableCount = 1
        }
        const learner = json.data.students.find(row => row.studentId === students[2].id)
        learner.days.find(day => day.date === '2026-10-16').listenedMs = 35000
        await route.fulfill({ json })
      })
      await page.route('**/days/2026-10-15?*', async route => {
        if (++attempts === 1) return route.fulfill({ status: 503, json: { success: false } })
        if (route.request().url().includes('page=2')) return route.fulfill({ status: 503, json: { success: false } })
        const { data } = await (await route.fetch()).json()
        const item = { id: 'pass', fileName: 'Lesson'.repeat(24) + '.mp3', startedAt: '2026-10-15T01:30:00Z',
          listenedMs: 60000, documentTitle: 'English', scopePath: 'Unit 1', nodePath: 'Unit 1 > A' }
        const items = Array.from({ length: 50 }, (_, index) => ({ ...item, id: String(index) }))
        await route.fulfill({ json: { success: true, data: { ...data, listenedMs: 3120000, completed: true, totalCount: 52, items } } })
      })
      await page.route('**/days/2026-10-17?*', async route => {
        const { data } = await (await route.fetch()).json()
        const item = { id: 'today', fileName: 'Reading.mp3', startedAt: '2026-10-17T01:30:00Z',
          listenedMs: 601000, documentTitle: 'English', scopePath: 'Unit 1', nodePath: 'Unit 1 > B' }
        await route.fulfill({ json: { success: true, data: { ...data, listenedMs: item.listenedMs, completed: true, totalCount: 1, items: [item] } } })
      })
      await page.goto(`http://127.0.0.1:${server.address().port}/teacher/`)
      await page.locator('.portal-tabbar button:visible, .rail-nav button:visible').filter({ hasText: '日常' }).click()
      await page.getByRole('tab', { name: /听课文/ }).click()
      const warning = page.getByRole('alert').filter({ hasText: /1 位学生/ })
      if (width === 390) {
        const date = page.locator('.dz-report-date')
        await date.waitFor()
        assert.equal(await date.getAttribute('datetime'), '2026-10-16')
        assert.match(await date.innerText(), /10月16日 周五/)
        const unavailable = page.locator('.rr--link').filter({ hasText: '陈语' })
        await unavailable.getByText('读取失败').waitFor()
        await unavailable.locator('.listen-open').click()
        await page.getByText('Reading', { exact: true }).waitFor()
        await page.keyboard.press('Escape')
        await page.getByRole('dialog').waitFor({ state: 'hidden' })
        assert.doesNotMatch(await unavailable.innerText(), /读取失败/)
        assert.equal(await unavailable.locator('.nudge-chip').count(), 0)
      } else {
        await warning.getByRole('button', { name: '重试' }).click()
      }
      await warning.waitFor({ state: 'hidden' })
      if (skin === 'rizhi') {
        assert.equal(await page.locator('.rizhi-head-date').isVisible(), false)
        assert.match(await page.locator('.dz-asof').innerText(), /2026年10月17日/)
      }
      await page.getByRole('button', { name: '查看名单' }).click()
      const trigger = page.getByRole('button', { name: /查看 张昊然 的收听明细/ })
      const row = page.locator('.rr--link').filter({ has: trigger })
      assert.match(await row.textContent(), /<1分/)
      assert.match(await row.getByRole('img').getAttribute('aria-label'), /不足 1 分钟/)
      assert.match(await row.ariaSnapshot(), /近 7 天达标.*本月达标/s)
      if (width === 1280) await page.clock.install()
      await trigger.press('Enter')
      const dialog = page.getByRole('dialog', { name: /听课文/ })
      await dialog.getByRole('heading', { name: /10月16日.*昨天/ }).waitFor()
      if (width === 390) {
        await page.setViewportSize({ width, height: 650 })
        // The base day fixture always returns zero. Match the calendar's 14 minutes on October 2.
        await page.route('**/days/2026-10-02?*', async route => {
          const { data } = await (await route.fetch()).json()
          const item = { id: 'short-screen', fileName: 'Dialogue.mp3', startedAt: '2026-10-02T01:30:00Z',
            listenedMs: 840000, documentTitle: 'English', scopePath: 'Unit 1', nodePath: 'Unit 1 > C' }
          await route.fulfill({ json: { success: true, data: { ...data, listenedMs: item.listenedMs, completed: true, totalCount: 1, items: [item] } } })
        })
        await dialog.locator('[data-date="2026-10-02"]').click()
        await dialog.getByText('Dialogue', { exact: true }).waitFor()
        await page.waitForFunction(() => document.querySelector('.day-summary').getBoundingClientRect().bottom <= document.querySelector('.drawer-body').getBoundingClientRect().bottom)
        await page.setViewportSize({ width, height: 844 })
        await dialog.locator('[data-date="2026-10-16"]').click()
      }
      if (width === 1280) {
        const refresh = dialog.getByRole('button', { name: '刷新' })
        await refresh.focus()
        const response = page.waitForResponse(r => r.url().includes('/days/2026-10-16'))
        await page.clock.fastForward(61000)
        await response
        assert.ok(await refresh.evaluate(el => el === document.activeElement))
        await page.route('**/calendar?*', route => route.fulfill({ status: 503, json: { success: false } }), { times: 1 })
        await dialog.getByRole('button', { name: '刷新' }).press('Enter')
        await dialog.locator('.summary-alert button:focus').waitFor()
        await page.keyboard.press('Enter')
        await dialog.getByRole('heading', { name: /10月16日.*昨天/ }).waitFor()
      }
      const selected = dialog.locator('.day[aria-pressed="true"]')
      assert.equal(await dialog.locator('.day[tabindex="0"]').count(), 1)
      await selected.press('ArrowLeft')
      await page.keyboard.press('Enter')
      await dialog.getByRole('alert').getByRole('button', { name: '重试' }).click()
      await dialog.getByText('09:30:00').first().waitFor()
      assert.equal(attempts, 2)
      assert.equal(await selected.getAttribute('data-date'), '2026-10-15')
      assert.match(await selected.getAttribute('aria-label'), /已打卡.*52分/)
      assert.match(await dialog.locator('.summary-total').innerText(), /已打卡\s*5\s*天/)
      assert.doesNotMatch(await dialog.locator('.sd-title').innerText(), /近 7 天没听/)
      assert.ok(await dialog.locator('.drawer-body').evaluate(el => el.scrollWidth <= el.clientWidth))
      if (width === 1280) {
        const body = dialog.locator('.drawer-body')
        await body.evaluate(el => { el.scrollTop = 1200 })
        await page.route('**/calendar?*', route => route.fulfill({ status: 503, json: { success: false } }), { times: 1 })
        await page.clock.fastForward(61000)
        await dialog.locator('.summary-alert button:focus').waitFor()
        await page.keyboard.press('Enter')
        await dialog.locator('.passes').waitFor()
        await page.waitForFunction(() => document.querySelector('.drawer-body')?.scrollTop === 1200)
        assert.equal(await selected.getAttribute('data-date'), '2026-10-15')
      }
      if (width === 768) {
        await page.setViewportSize({ width, height: 600 })
        await dialog.locator('.passes li').last().scrollIntoViewIfNeeded()
        await dialog.getByRole('button', { name: '返回日历' }).click()
        assert.ok(await selected.evaluate(el => el.matches(':focus') && el.getBoundingClientRect().top > 0))
      }
      await dialog.getByRole('button', { name: '下一页' }).click()
      await dialog.locator('.ip-alert button:focus').waitFor()
      await dialog.locator('.day.today').click()
      await dialog.getByText('Reading', { exact: true }).waitFor()
      assert.match(await selected.getAttribute('aria-label'), /已打卡.*10分1秒/)
      assert.equal(await row.locator('.nudge-chip').count(), 0)
      await dialog.getByRole('button', { name: '下一位学生' }).click()
      await dialog.getByText('赵子舟', { exact: true }).waitFor()
      await dialog.locator('button[aria-label="上一位学生"]:focus').waitFor()
      await dialog.getByRole('heading', { name: /10月16日.*昨天/ }).waitFor()
      assert.equal(await dialog.getByText('09:30:00').count(), 0)
      await page.keyboard.press('Escape')
      await dialog.waitFor({ state: 'hidden' })
      assert.ok(await trigger.evaluate(el => el === document.activeElement && el.getBoundingClientRect().top >= 0 && el.getBoundingClientRect().bottom <= innerHeight))
      assert.equal(await page.locator('.rr--link').count(), 3)
      if (width === 768) {
        let reads = 0
        await page.route('**/textbook-audio/roster', async route => {
          const json = await (await route.fetch()).json()
          reads++
          json.data.students[0].today = '2026-10-16'
          await route.fulfill({ json })
        })
        await page.getByRole('tab', { name: /背单词/ }).click()
        await page.getByRole('tab', { name: /听课文/ }).click()
        await page.getByRole('alert').filter({ hasText: '日期不一致' }).getByRole('button', { disabled: false }).waitFor()
        assert.equal(reads, 2)
        assert.match(await page.locator('.dz-asof').innerText(), /10月17日/)
        assert.match(await page.locator('.rr--link').filter({ hasText: '陈语' }).innerText(), /读取失败/)
        assert.match(await page.locator('.dz-big').innerText(), /5/)
      }
      if (width === 390) {
        await page.route('**/textbook-audio/roster', async route => {
          const json = await (await route.fetch()).json()
          json.data.students.forEach((student, index) => {
            student.trackingFrom = index === 0 ? '2026-10-12' : '2026-10-13'
            for (const day of student.days) {
              const missing = day.date < student.trackingFrom
              const done = !missing && index < (day.date === '2026-10-13' ? 3 : day.date === '2026-10-14' ? 0 : 1)
              Object.assign(day, { completed: done, listenedMs: missing ? null : done ? 660000 : 0,
                state: missing ? 'noData' : done ? 'checkedIn' : 'missed' })
            }
          })
          await route.fulfill({ json })
        })
        await page.getByRole('tab', { name: /背单词/ }).click()
        await page.getByRole('tab', { name: /听课文/ }).click()
        await page.locator('.dz-tb b').filter({ hasText: '—' }).first().waitFor()
        const bars = await page.locator('.dz-tb').evaluateAll(items => items.map(el => ({
          text: el.querySelector('b').textContent, height: el.querySelector('i').getBoundingClientRect().height,
        })))
        assert.deepEqual(bars.slice(0, 5).map(bar => bar.text), ['—', '1', '3', '0', '1'])
        assert.equal(bars[1].height, bars[4].height)
        assert.ok(bars[2].height > bars[1].height)
        assert.equal(bars[3].height, 0)
      }
    })
  }
})
