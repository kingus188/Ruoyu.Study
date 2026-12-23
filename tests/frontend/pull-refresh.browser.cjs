// Run against both built portals. CDP sends real touch sequences to the mobile scroll surface.
const assert = require('node:assert/strict')
const { test } = require('node:test')
const fs = require('node:fs')
const path = require('node:path')
const { chromium } = require('playwright')
const { createFixture, mockAnalyzedWorksheet } = require('./emenda-fixture.cjs')
const { server: teacher } = require('./teacher-daily-roster-fixture.cjs')
const motionSettled = require('./motion-settled.cjs')

test('mobile page refresh runs once on release and stays outside dialogs', async t => {
  const browser = await chromium.launch()
  t.after(() => browser.close())
  const folder = process.env.PULL_REFRESH_SCREENSHOTS
  if (folder) fs.mkdirSync(folder, { recursive: true })

  for (const [role, server] of [['student', createFixture().server], ['teacher', teacher]]) {
    await t.test(role, async t => {
      await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
      t.after(() => server.close())
      const page = await browser.newPage({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true, locale: 'zh-CN',
        reducedMotion: role === 'student' ? 'reduce' : 'no-preference' })
      page.setDefaultTimeout(8000)
      t.after(() => page.close())
      const cdp = await page.context().newCDPSession(page)
      const errors = []
      page.on('pageerror', error => errors.push(error.message))
      const touch = (type, points = []) => cdp.send('Input.dispatchTouchEvent', { type, touchPoints: points })
      async function drag(dy = 112, y = 100, dx = 0) {
        await touch('touchStart', [{ x: 34, y }])
        for (const part of [.25, .5, .75, 1]) {
          await touch('touchMove', [{ x: 34 + dx * part, y: y + dy * part }])
        }
      }
      const capture = async name => {
        if (folder) await page.screenshot({ animations: 'disabled', path: path.join(folder, role + '-' + name + '.png') })
      }
      let gate, fail = false, failArchivePage = false
      const reads = []
      const observed = /\/api\/(homework|mistake\/list|pending\/list|emenda\/extractions|admin\/(?:vocabulary|textbook-audio)\/roster)(?:\?|$)/
      await page.route(observed, async route => {
        const url = new URL(route.request().url())
        const endpoint = url.pathname.split('/api/')[1]
        reads.push(endpoint)
        if (gate) await gate.promise
        if (endpoint === 'homework') {
          if (fail) return route.fulfill({ status: 503, json: { success: false } })
          const items = Array.from({ length: 8 }, (_, i) => ({
            id: 'task-' + i, subject: 3, subjectName: '英语', homeworkType: 'Normal', status: 1,
            title: ['阅读理解练习', '单元词汇巩固', '课文朗读记录'][i % 3], gradingType: 'Points', maxScore: 100,
            createdAt: new Date().toISOString(), assignedAt: new Date().toISOString(), studentCount: 1,
          }))
          return route.fulfill({ json: { success: true, data: { items, pageMeta: { page: 1, size: 20, totalCount: 8, totalPages: 1 }, statusCounts: { 0: 8, 1: 8 } } } })
        }
        if (endpoint === 'mistake/list') {
          const second = url.searchParams.get('page') === '2'
          if (second && failArchivePage) return route.fulfill({ status: 503, json: { success: false } })
          const record = { id: second ? 'record-2' : 'record-1', subject: 3, subjectName: '英语', gradeName: '八年级',
            description: second ? '比较级的用法' : '一般过去时与时间状语的搭配', createdAt: new Date().toISOString() }
          return route.fulfill({ json: { success: true, data: [record], total: 21, totalPages: 2 } })
        }
        return route.continue()
      })
      await page.goto('http://127.0.0.1:' + server.address().port + (role === 'teacher' ? '/teacher/' : '/'))
      await page.locator('.login-landing-btn').click()
      await page.getByLabel('账号', { exact: true }).fill('fixture')
      await page.getByLabel('密码', { exact: true }).fill('fixture')
      await page.locator('button[type=submit]').click()
      const nav = page.locator('.portal-tabbar')
      const status = page.locator('.pull-status')
      const view = page.locator('.portal-view')
      const top = () => view.evaluate(el => { el.scrollTop = 0 })
      const idle = () => page.waitForLoadState('networkidle')
      async function verify(name, expected) {
        await idle()
        await top()
        reads.length = 0
        gate = Promise.withResolvers()
        try {
          await drag()
          await status.filter({ hasText: '松手刷新' }).waitFor()
          assert.deepEqual(reads, [])
          await capture(name + '-release')
          await touch('touchEnd')
          await page.getByText('正在刷新…', { exact: true }).waitFor()
          await capture(name + '-loading')
          await drag()
          await touch('touchEnd')
        } finally { gate.resolve(); gate = undefined }
        await status.waitFor({ state: 'detached' })
        await idle()
        assert.deepEqual(reads.toSorted(), expected.toSorted())
      }
      await page.locator('.record-card').first().waitFor()
      await idle()
      await top()
      reads.length = 0
      const firstCard = page.locator('.record-card').first()
      const cardTop = () => firstCard.evaluate(card => card.getBoundingClientRect().top)
      // The list still fades up into place here; the pull is measured from where it comes to rest.
      await motionSettled(firstCard)
      const restingTop = await cardTop()
      await drag(100)
      await status.filter({ hasText: '松手刷新' }).waitFor()
      const readyTop = await cardTop()
      await touch('touchMove', [{ x: 34, y: 350 }])
      const stretchedTop = await cardTop()
      await touch('touchMove', [{ x: 34, y: 500 }])
      const farTop = await cardTop()
      assert.ok(readyTop > restingTop && stretchedTop > readyTop && farTop > stretchedTop)
      assert.ok(farTop - restingTop >= 150, 'a 400px pull moves the content at least 150px')
      assert.ok(farTop - stretchedTop < stretchedTop - readyTop, 'equal extra pulls move the page progressively less')
      await touch('touchMove', [{ x: 34, y: 140 }])
      await status.filter({ hasText: '下拉刷新' }).waitFor()
      await touch('touchEnd')
      await status.waitFor({ state: 'detached' })
      assert.equal(await cardTop(), restingTop)
      assert.deepEqual(reads, [], 'pulling back below the threshold cancels the refresh')
      await verify('mistakes', role === 'teacher' ? ['mistake/list'] : ['emenda/extractions', 'pending/list', 'mistake/list'])
      if (role === 'student') {
        // A visibility refresh can already be reading the same upload list.
        gate = Promise.withResolvers()
        reads.length = 0
        try {
          await Promise.all([page.waitForRequest(/\/emenda\/extractions\?/),
            page.evaluate(() => document.dispatchEvent(new Event('visibilitychange')))])
          await drag()
          await touch('touchEnd')
          await status.filter({ hasText: '正在刷新' }).waitFor()
        } finally { gate.resolve(); gate = undefined }
        await status.waitFor({ state: 'detached' })
        assert.deepEqual(reads.toSorted(), ['emenda/extractions', 'mistake/list', 'pending/list'])
        // The current detail dialog opens from the worksheet archive.
        await mockAnalyzedWorksheet(page)
        await page.reload()
        await page.locator('.sheet-row').filter({ hasText: '待审核' }).click()
        await page.locator('dialog[open]').waitFor()
        await idle()
        reads.length = 0
        await drag(100, 240)
        await touch('touchEnd')
        assert.equal(await status.count(), 0)
        assert.deepEqual(reads, [])
        await page.getByRole('button', { name: '← 返回上传记录' }).click()
        const archive = page.getByRole('region', { name: '错题本', exact: true })
        failArchivePage = true
        await archive.getByRole('button', { name: '第 2 页', exact: true }).click()
        const listError = archive.getByRole('alert').filter({ hasText: '列表暂不可用' })
        await listError.waitFor()
        await archive.locator('.record-card').waitFor({ state: 'detached' })
        failArchivePage = false
        await listError.getByRole('button', { name: '重试', exact: true }).click()
        await archive.getByText('比较级的用法').waitFor()
      }
      await nav.getByRole('button', { name: /作业/ }).click()
      await page.getByText('阅读理解练习', { exact: true }).first().waitFor()
      const filter = role === 'student' ? page.getByRole('button', { name: /待提交/ }).first()
        : page.locator('.status-filter').getByRole('button', { name: /进行中/ })
      if (role === 'student') {
        await Promise.all([page.waitForResponse(/\/api\/homework\?.*status=1/), filter.click()])
      } else await filter.click()
      await page.getByText('阅读理解练习', { exact: true }).first().waitFor()
      if (role === 'student') await page.waitForFunction(() => {
        const groups = document.querySelector('.list-groups')
        return groups?.className === 'list-groups' && getComputedStyle(groups).opacity === '1'
      })
      await verify('homework', ['homework'])
      assert.match(await filter.getAttribute('class'), /active/)
      await top()
      reads.length = 0
      await drag(35)
      await touch('touchEnd')
      await drag(25, 100, 100)
      await touch('touchEnd')
      await drag()
      await touch('touchCancel')
      await view.evaluate(el => { el.scrollTop = 65 })
      assert.ok(await view.evaluate(el => el.scrollTop > 0))
      await drag()
      await touch('touchEnd')
      await idle()
      assert.deepEqual(reads, [])
      if (role === 'teacher') {
        await top()
        await page.getByRole('button', { name: '新建任务' }).click()
        await page.locator('.drawer-overlay').waitFor()
        await drag(100, 350)
        await touch('touchEnd')
        await capture('drawer')
        assert.equal(await status.count(), 0)
        assert.deepEqual(reads, [])
        await page.locator('.drawer-overlay').getByRole('button', { name: /关闭|取消/ }).first().click()
        await nav.getByRole('button', { name: '日常' }).click()
        await page.locator('.daily-board .rr-name').first().waitFor()
        await verify('daily', ['admin/vocabulary/roster'])
        await page.getByRole('tab', { name: /听课文/ }).click()
        await verify('listening', ['admin/textbook-audio/roster'])
      } else {
        fail = true
        await top()
        // Let Chromium commit the scroll reset before dispatching the next touch.
        await view.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve))))
        await drag()
        await status.filter({ hasText: '松手刷新' }).waitFor()
        await touch('touchEnd')
        await page.getByText('获取作业列表失败', { exact: false }).waitFor()
        assert.ok(await page.getByText('阅读理解练习', { exact: true }).first().isVisible())
        fail = false
        await verify('homework-retry', ['homework'])
      }
      await nav.getByRole('button', { name: '我的' }).click()
      reads.length = 0
      await drag()
      await touch('touchEnd')
      assert.equal(await status.count(), 0)
      assert.deepEqual(reads, [])
      assert.deepEqual(errors, [])
    })
  }
})
