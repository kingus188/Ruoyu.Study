// Real Teacher build with the synthetic class-roster fixture: 催一下 copies on a computer, opens a copy-only
// panel inside WeChat and the sending panel in phone browsers (iOS 发信息 / Android 发短信), marks 今天已催, keeps the roster
// table inside its columns, and appears on pending homework and on a check-in not done today.
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { chromium } = require('playwright')
const { server, students } = require('./teacher-daily-roster-fixture.cjs')
const screenshots = process.env.TEACHER_NUDGE_SCREENSHOT_DIR
if (screenshots) fs.mkdirSync(screenshots, { recursive: true })
const shot = async (page, name) => { if (screenshots) await page.screenshot({ path: path.join(screenshots, name + '.png') }) }
const UA = {
  iphone: 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1',
  android: 'Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Mobile Safari/537.36',
  wechat: 'Mozilla/5.0 (Linux; Android 14; 23127PN0CC) AppleWebKit/537.36 (KHTML, like Gecko) Version/4.0 Chrome/122.0 Mobile Safari/537.36 XWEB/1220133 MicroMessenger/8.0.49.2600(0x28003133) WeChat/arm64 Weixin NetType/WIFI Language/zh_CN',
}
const errors = []
const pad = n => String(n).padStart(2, '0')
const ymd = d => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`

async function open(browser, base, viewport, userAgent, section) {
  const phone = viewport.width < 768
  const context = await browser.newContext({ viewport, userAgent, locale: 'zh-CN', timezoneId: 'Asia/Shanghai', isMobile: phone, hasTouch: phone })
  await context.grantPermissions(['clipboard-read', 'clipboard-write'], { origin: base })
  const page = await context.newPage()
  page.on('pageerror', error => errors.push(error.message))
  return { page, context, go: async () => {
    await page.goto(base + '/teacher/')
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号', { exact: true }).fill('fixture-account')
    await page.getByLabel('密码', { exact: true }).fill('fixture-password')
    await page.locator('button[type=submit]').click()
    await page.locator(phone ? '.portal-tabbar button' : '.rail-nav button').filter({ hasText: section }).first().click()
  } }
}

async function rosterFits(page) {
  return page.evaluate(() => [...document.querySelectorAll('.rr:not(.rr--head)')].flatMap(row => {
    const go = row.querySelector('.rr-go').getBoundingClientRect(), box = row.getBoundingClientRect()
    return [...row.querySelectorAll('.rr-go > *')].filter(el => {
      const rect = el.getBoundingClientRect()
      return rect.width && (rect.left < go.left - 1 || rect.right > box.right + 1)
    }).map(el => el.textContent.trim())
  }).concat(document.documentElement.scrollWidth > innerWidth ? ['page overflow'] : []))
}

;(async () => {
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const base = `http://127.0.0.1:${server.address().port}`
  const browser = await chromium.launch()
  try {
    // Computer: copy, toast and 今天已催; the table keeps 催一下 and 管理 in their column.
    for (const width of [1280, 1366, 1440, 1920]) {
      const { page, context, go } = await open(browser, base, { width, height: 900 }, undefined, '日常')
      await go()
      const chips = page.locator('.rr .nudge-chip')
      await chips.first().waitFor()
      assert.equal(await chips.count(), 3, 'only students with a plan who have not finished today')
      assert.deepEqual(await rosterFits(page), [], `${width}px: nothing leaves the action column`)
      await page.getByRole('tab', { name: /听课文/ }).click()
      await page.locator('.roster--listen .nudge-chip').first().waitFor()
      assert.deepEqual(await rosterFits(page), [], `${width}px listening`)
      const sameLine = await page.locator('.roster--listen .rr:not(.rr--head) .rr-go').first().evaluate(go => {
        const [chip, arrow] = [...go.children].map(el => el.getBoundingClientRect())
        return Math.abs((chip.top + chip.bottom) / 2 - (arrow.top + arrow.bottom) / 2) < 4
      })
      assert(sameLine, `${width}px: 催一下 and the arrow share a line`)
      await shot(page, `roster-listening-${width}`)
      await page.getByRole('tab', { name: /背单词/ }).click()
      await page.locator('.rr .nudge-chip').first().waitFor()
      if (width === 1366) {
        await chips.first().click()
        await page.locator('.global-toast', { hasText: '已复制，切到微信粘贴即可' }).waitFor()
        const text = await page.evaluate(() => navigator.clipboard.readText())
        assert.match(text, /^张昊然，昨天的背单词没完成（还有 96 个单词待复习），今天记得完成哦：http:\/\/127\.0\.0\.1:\d+\/\?go=vocabulary&student=[\w-]+$/)
        assert.equal(await chips.first().innerText(), '今天已催')
        await page.reload()
        await page.locator('.rail-nav button').filter({ hasText: '日常' }).first().click()
        await page.locator('.rr .nudge-chip').first().waitFor()
        assert.equal(await page.locator('.rr .nudge-chip').first().innerText(), '今天已催', 'the mark survives a reload in this browser')
        await page.getByRole('tab', { name: /听课文/ }).click()
        await page.locator('.roster--listen .nudge-chip').first().waitFor()
        assert.deepEqual(await rosterFits(page), [])
      }
      await shot(page, `roster-${width}`)
      await context.close()
    }

    // Phone browsers open the panel; WeChat only copies.
    for (const [name, labels] of [['iphone', ['发微信', '发信息', '复制文案']], ['android', ['发微信', '发短信', '复制文案']]]) {
      const { page, context, go } = await open(browser, base, { width: 390, height: 844 }, UA[name], '日常')
      await go()
      await page.locator('.nudge-chip').first().click()
      const sheet = page.locator('.nudge-sheet')
      await sheet.waitFor()
      // Headless Chromium has no navigator.share, so 更多 is absent here; real Safari/Chrome add it.
      assert.deepEqual(await sheet.locator('.nudge-action').allInnerTexts(), labels)
      const close = await sheet.locator('.close-btn').boundingBox(), panel = await sheet.boundingBox()
      assert(close.y >= panel.y && close.x + close.width <= panel.x + panel.width, 'close sits inside the panel')
      // The link reads on one shortened line, yet the bubble still holds the whole text for a long-press copy.
      const bubble = await sheet.locator('.nudge-text').evaluate(el => ({ text: el.textContent.replace(/\s+/g, ''), url: el.querySelector('.nudge-url').getBoundingClientRect().height }))
      assert.match(bubble.text, /^张昊然，昨天的背单词没完成（还有96个单词待复习），今天记得完成哦：http:\/\/127\.0\.0\.1:\d+\/\?go=vocabulary&student=[\w-]+$/)
      assert(bubble.url < 24, `the link stays on one line: ${bubble.url}`)
      assert.equal(await sheet.locator('.nudge-title p').innerText(), '背单词提醒')
      const tiles = await sheet.locator('.nudge-action:not(.primary)').evaluateAll(els => els.map(el => Math.round(el.getBoundingClientRect().top)))
      assert.equal(new Set(tiles).size, 1, 'the other ways to send share one row under 发微信')
      await shot(page, `sheet-${name}`)
      await sheet.getByRole('button', { name: '复制文案' }).click()
      await page.locator('.global-toast:not(.global-toast-leave-active)', { hasText: '已复制' }).waitFor()
      assert.equal(await page.locator('.nudge-chip').first().innerText(), '今天已催')
      await context.close()
    }
    {
      const { page, context, go } = await open(browser, base, { width: 390, height: 844 }, UA.wechat, '日常')
      await go()
      await page.locator('.nudge-chip').first().click()
      // WeChat blocks jumps to other apps: the panel shows the text with copying as the only action.
      const sheet = page.locator('.nudge-sheet')
      await sheet.waitFor()
      assert.deepEqual(await sheet.locator('.nudge-action').allInnerTexts(), ['复制文案'])
      await sheet.locator('.nudge-hint').waitFor()
      await shot(page, 'sheet-wechat')
      await sheet.getByRole('button', { name: '复制文案' }).click()
      const toast = page.locator('.global-toast', { hasText: '已复制，回到聊天粘贴即可' })
      await toast.waitFor()
      await page.waitForTimeout(400)
      const box = await toast.boundingBox()
      assert(box.height < 48 && box.x >= 0 && box.x + box.width <= 390, `the toast reads on one line inside the screen: ${JSON.stringify(box)}`)
      assert.equal(await page.locator('.nudge-sheet').count(), 0)
      assert.equal(await page.locator('.nudge-chip').first().innerText(), '今天已催')
      await context.close()
    }

    // Homework: a pending normal homework (card and detail footer) and a check-in not done today.
    const today = new Date(), start = new Date(today), end = new Date(today)
    start.setDate(start.getDate() - 5); end.setDate(end.getDate() + 4)
    const student = students[0]
    const normal = { id: '33333333-3333-4333-8333-333333333333', studentId: student.id, subject: 3, title: 'Unit 3 阅读练习', homeworkType: 'Normal', taskType: 'Normal', status: 1,
      deadline: new Date(today.getFullYear(), today.getMonth(), today.getDate() + 1, 20, 0).toISOString(), canEdit: true, canDelete: true, canManage: true, canReview: true,
      hasSubmissions: false, createdAt: today.toISOString(), gradingType: 'Points', maxScore: 100, assignmentVersion: 1, attachments: [], detail: { imagePaths: [] } }
    const checkin = { id: '44444444-4444-4444-8444-444444444444', studentId: student.id, subject: 3, title: '每日朗读打卡', homeworkType: 'PeriodicCheckIn', taskType: 'PeriodicCheckIn',
      startDate: ymd(start), periodDays: 10, studentCount: 1, createdAt: start.toISOString(), canEdit: true, canDelete: true, canManage: true, attachments: [] }
    const { page, context, go } = await open(browser, base, { width: 1366, height: 900 }, undefined, '作业')
    await page.route(/\/api\/(admin\/)?homework(?:[/?].*)?$/, route => {
      const pathname = new URL(route.request().url()).pathname.replace(/^\/teacher/, '')
      if (pathname === '/api/homework') return route.fulfill({ json: { success: true, data: { items: [normal, checkin], pageMeta: { page: 1, size: 20, totalCount: 2, totalPages: 1 } } } })
      if (pathname.includes('students-progress')) return route.fulfill({ json: { success: true, data: [{ studentId: student.id, studentName: student.name, actualDays: 4, requiredDays: 10, completionRate: 0.4, lastSubmittedOn: null }] } })
      if (pathname.includes('student-calendar')) return route.fulfill({ json: { requiredDays: 10, windowStart: ymd(start), windowEnd: ymd(end), submissions: [] } })
      if (pathname.endsWith(checkin.id)) return route.fulfill({ json: { success: true, data: checkin } })
      if (route.request().method() !== 'GET') return route.fulfill({ status: 405 })
      return route.fulfill({ json: { success: true, data: normal } })
    })
    await go()
    const card = page.locator('.homework-card-shell').filter({ hasText: normal.title })
    await card.locator('.nudge-chip').waitFor()
    const [chipBox, slotBox, linkBox] = await Promise.all([card.locator('.nudge-chip').boundingBox(), card.locator('.hw-nudge-slot').boundingBox(), card.locator('.hw-link').boundingBox()])
    assert(chipBox.x >= slotBox.x - 1 && chipBox.x + chipBox.width <= linkBox.x + 1, 'the row chip sits in its reserved slot, left of 查看详情')
    assert(Math.abs((chipBox.y + chipBox.height / 2) - (linkBox.y + linkBox.height / 2)) <= 2, 'the chip lines up with the row action')
    assert.equal(await page.locator('.homework-card-shell').filter({ hasText: checkin.title }).locator('.nudge-chip').count(), 0, 'check-ins remind from their detail')
    await card.locator('.homework-card').click()
    await page.locator('.homework-detail-drawer .drawer-footer .nudge-task').click()
    await page.locator('.global-toast:not(.global-toast-leave-active)', { hasText: '已复制' }).waitFor()
    assert.match(await page.evaluate(() => navigator.clipboard.readText()), new RegExp(`^${student.name}，作业《Unit 3 阅读练习》还没提交，截止时间是明天 20:00，记得按时提交哦：.+go=homework&student=${student.id}&id=${normal.id}$`))
    await page.locator('.homework-detail-drawer .drawer-header .close-btn').click()
    assert.equal(await card.locator('.nudge-chip').innerText(), '今天已催', 'the card shares the detail’s mark')
    await page.locator('.homework-card').filter({ hasText: checkin.title }).click()
    await page.locator('.task-progress-drawer .section-nudge').click()
    await page.locator('.global-toast:not(.global-toast-leave-active)', { hasText: '已复制' }).waitFor()
    assert.match(await page.evaluate(() => navigator.clipboard.readText()), new RegExp(`^${student.name}，今天的《每日朗读打卡》打卡还没完成（已打卡 4/10 天），记得完成哦：.+go=homework&student=${student.id}$`))
    await shot(page, 'checkin-drawer')
    // 打卡详情 opens pictures too, so Back closes it like the other drawers instead of leaving the portal.
    const address = page.url()
    await page.evaluate(() => history.back())
    await page.locator('.task-progress-drawer').waitFor({ state: 'detached' })
    assert.equal(page.url(), address)
    assert(await page.locator('.homework-card').first().isVisible())
    await context.close()

    assert.deepEqual(errors, [])
    console.log('teacher nudge: ok')
  } finally {
    await browser.close()
  }
})().catch(error => { console.error(error); process.exitCode = 1 }).finally(() => server.close())
