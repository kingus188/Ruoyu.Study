// Real student build with synthetic homework/images. No live services or writes.
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { chromium, webkit } = require('playwright')
const { createFixture } = require('./login-fixture.cjs')
const fixture = createFixture()
const screenshots = process.env.STUDENT_HOMEWORK_SCREENSHOT_DIR
if (screenshots) fs.mkdirSync(screenshots, { recursive: true })
const today = '2026-12-01'
const now = today + 'T12:00:00+08:00'
const image = `<svg xmlns="http://www.w3.org/2000/svg" width="300" height="420"><rect width="300" height="420" fill="#fffdf8"/><text x="28" y="52" font-family="serif" font-size="22" fill="#38576b">Practice / Fractions</text><path d="M28 76h244M28 170h244M28 250h244M28 330h244" stroke="#d9d4c8"/><g font-family="sans-serif" font-size="20" fill="#555"><text x="28" y="120">1. 1/2 + 1/4 = ?</text><text x="28" y="210">2. 3/5 - 1/5 = ?</text><text x="28" y="290">3. 2/3 + 1/6 = ?</text></g></svg>`
const attachments = [
  ...[1, 2, 3].map(n => ({ kind: 'image', imagePath: `fixture/reference-${n}.svg` })),
  { kind: 'link', url: 'https://example.org/fractions', displayName: '分数计算参考讲解' },
  { kind: 'link', url: `https://example.org/resources/${'long-reference-'.repeat(14)}?lesson=fractions` },
  { kind: 'link', url: 'javascript:alert(1)' },
  { kind: 'link', url: 'https://user:password@example.org/private' },
]
const worksheet = { kind: 'worksheet', id: 'fixture-sheet', displayName: '分数加减练习与计算步骤说明.pdf' }
const rows = [
  { title: '分数加减练习：完成课本第 26 页并写出每一步计算过程', attachments: [worksheet, ...attachments], assignmentInstructions: '完成第 1—5 题，写出计算过程。\n遇到困难可以先查看附件和相关链接。', maxScore: 120 },
  { title: '阅读理解', status: 3, gradingType: 'Percentage', detail: { imagePaths: ['fixture/submission.svg'],
    annotations: [{ sourceImagePath: 'fixture/submission.svg', documentJson: JSON.stringify({ version: 1, marks: [
      { id: 'note', type: 'text', x: .5, y: .2, fontSize: .02, text: '检查分母', color: '#a11', width: 0 },
      { id: 'tick', type: 'check', x: .3, y: .7, width: .003, color: '#a11' },
    ] }) }], gradeValue: 0, reviewComments: '请订正第 1 题。' } },
  { title: '朗读反馈', status: 3, gradingType: 'CommentOnly', attachments: [attachments[3]], detail: { imagePaths: [], submittedAt: '2026-11-17T16:15:00Z', reviewComments: '停顿自然，继续保持。' } },
  { title: '历史作业', gradingType: null, maxScore: null, attachments: null, detail: { imagePaths: [], assignmentInstructions: '旧版要求仍然显示。' } },
  { title: '图片已满的作业', status: 3, detail: { imagePaths: Array.from({ length: 30 }, (_, n) => `fixture/submitted-${n}.svg`), gradeValue: null } },
  { title: '每日练字', homeworkType: 'PeriodicCheckIn', attachments, assignmentInstructions: '每天完成一页练习。' },
  { title: '今日朗读', homeworkType: 'PeriodicCheckIn', attachments: [attachments[3]], checkedToday: true },
  { title: '分数加减法练习', status: 2, deadline: '2026-11-18T12:00:00Z', assignmentInstructions: '完成课本第 26 页的分数加减题，并写出计算过程。', detail: { imagePaths: ['fixture/submission.svg'], submittedAt: '2026-11-18T07:24:36Z', comments: '计算过程已写在练习纸上。' } },
].map((row, index) => ({
  id: `11111111-1111-4111-8111-${String(index + 1).padStart(12, '0')}`, studentId: 'fixture-student',
  subject: 2, homeworkType: 'Normal', status: 1, gradingType: 'Points', maxScore: 100,
  createdAt: now, deadline: '2027-02-01T15:59:59.999Z', detail: null, ...row,
}))
const errors = [], unexpected = []

async function settled(drawer) {
  await drawer.evaluate(el => Promise.all(el.getAnimations({subtree:true}).filter(a => a.effect.getTiming().iterations !== Infinity).map(a => a.finished.catch(() => {}))))
}
async function geometry(page, drawer, viewport) {
  await settled(drawer)
  const box = await drawer.boundingBox()
  assert(box.x >= -1 && box.y >= -1 && box.x + box.width <= viewport.width + 1 && box.y + box.height <= viewport.height + 1, 'drawer stays within the viewport')
  assert(await drawer.evaluate(el => el.scrollWidth <= el.clientWidth), 'no horizontal drawer overflow')
  assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), 'no horizontal page overflow')
  for (const selector of ['> .drawer-header', '> .drawer-footer', '> .drawer-header .close-btn']) {
    const rect = await drawer.locator(selector).boundingBox()
    assert(rect && rect.y >= box.y && rect.y + rect.height <= box.y + box.height + 1, `${selector} stays visible`)
  }
  const body = drawer.locator('> .drawer-body')
  assert(await body.evaluate(el => el.scrollWidth <= el.clientWidth), 'long titles, links and comments do not widen the body')
  const before = await drawer.locator('> .drawer-header').boundingBox()
  const footer = await drawer.locator('> .drawer-footer').boundingBox()
  await body.evaluate(el => { el.scrollTop = el.scrollHeight })
  assert.deepEqual(await drawer.locator('> .drawer-header').boundingBox(), before, 'header stays fixed while scrolling')
  assert.deepEqual(await drawer.locator('> .drawer-footer').boundingBox(), footer, 'actions stay fixed while scrolling')
  await body.evaluate(el => { el.scrollTop = 0 })
}

async function scenario(browser, base, engine, viewport) {
  const context = await browser.newContext({ viewport, timezoneId: 'Asia/Shanghai', locale: 'zh-CN', isMobile: viewport.width < 768, hasTouch: viewport.width < 768 })
  // Opening a reference link is intercepted before any external network access.
  await context.route('https://example.org/**', route => route.fulfill({ contentType: 'text/html', body: '<title>Fixture reference</title>' }))
  const page = await context.newPage()
  const practice = { id: 'paper', title: '分数错题重练', state: 'review', assignedAt: now, subject: 2, pageCount: 1, total: 1, todo: true }
  let sheetRequests = 0
  await page.clock.setFixedTime(new Date(now))
  page.on('pageerror', error => errors.push(error.message))
  page.on('request', request => { if (!request.url().startsWith(base) && !/^(blob:|data:)/.test(request.url())) unexpected.push(request.url()) })
  await page.route('**/api/**', route => {
    const url = new URL(route.request().url()), json = value => route.fulfill({ json: value })
    if (url.pathname.startsWith('/api/homework/repractice/fixture-student/')) {
      switch (url.pathname.split('/').pop()) {
        case 'tasks': return json([practice])
        case 'detail': return json({ summary: practice, pages: [], items: [] })
        case 'confirm':
          assert.equal(route.request().postDataJSON().id, practice.id)
          Object.assign(practice, { state: 'completed', correct: 1, wrong: 0, blank: 0, todo: false, confirmedAt: now })
          return json({})
      }
    }
    if (url.pathname === '/api/image') return route.fulfill({ contentType: 'image/svg+xml', body: image })
    if (url.pathname === '/api/homework/fixture-sheet/worksheet') {
      assert.equal(url.searchParams.get('studentId'), 'fixture-student')
      assert.ok(route.request().headers().authorization)
      if (++sheetRequests === 1) return json({ success: false })
      return route.fulfill({ contentType: 'application/pdf', body: '%PDF-1.7 synthetic' })
    }
    if (url.pathname === '/api/homework') return json({ success: true, data: { items: rows, pageMeta: { page: 1, size: 20, totalCount: rows.length, totalPages: 1 } } })
    const row = rows.find(item => url.pathname === '/api/homework/' + item.id || url.pathname === '/api/student/homework/' + item.id + '/calendar')
    if (row) {
      assert.equal(route.request().method(), 'GET', 'presentation checks do not write homework')
      if (url.pathname.endsWith('/calendar')) return json({ requiredDays: 1, windowStart: today, windowEnd: today, submissions: [{ date: today, status: row.checkedToday ? 'submitted' : 'absent', imageCount: row.checkedToday ? 1 : 0, imagePaths: row.checkedToday ? ['fixture/daily.svg'] : [] }] })
      return json({ success: true, data: row })
    }
    return route.continue()
  })
  const snapshot = async name => {
    if (!screenshots) return
    await page.evaluate(() => Promise.all(document.getAnimations().filter(a => a.effect.getTiming().iterations !== Infinity).map(a => a.finished.catch(() => {}))))
    await page.screenshot({ path: path.join(screenshots, `${engine}-${viewport.width}-${name}.png`) })
  }
  try {
    await page.goto(base)
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号', {exact:true}).fill('fixture-account')
    await page.getByLabel('密码', {exact:true}).fill('fixture-password')
    await page.locator('button[type=submit]').click()
    await page.getByRole('button').filter({ has: page.getByText('作业', { exact: true }) }).first().click()
    await page.locator('.homework-card').first().waitFor()
    await page.evaluate(() => document.fonts.ready)
    await snapshot('list')
    for (const [index, row] of rows.entries()) {
      const card = page.locator('.homework-card').filter({ hasText: row.title })
      const expectedBadge = row.gradingType === 'Percentage' ? '正确率' : row.gradingType === 'CommentOnly' ? '不计分' : `${row.maxScore ?? 100} 分制`
      if (row.detail?.gradeValue != null) {
        assert.equal(await card.locator('.hw-score b').innerText(), '0%')
        assert.equal(await card.locator('.hw-score small').innerText(), expectedBadge)
      } else if (row.homeworkType === 'Normal') assert.equal(await card.locator('.grading-badge').innerText(), expectedBadge)
      await card.click()
      const drawer = page.locator('.homework-detail-drawer')
      await drawer.getByRole('heading', {name:row.title,exact:true}).waitFor()
      try { await geometry(page, drawer, viewport) }
      catch (error) {
        await snapshot(`failed-${index}`)
        throw new Error(`${engine} ${viewport.width}: ${row.title}`, { cause: error })
      }
      assert.equal(await drawer.getByRole('heading', {name:'批阅方式',exact:true}).count(), 0, 'grading no longer occupies a separate section')
      assert(!(await drawer.innerText()).includes('作业附件'))
      const submissionTime = drawer.locator('.submission-time time')
      if (row.detail?.submittedAt) {
        assert.equal(await submissionTime.getAttribute('datetime'), row.detail.submittedAt)
        assert.equal(await submissionTime.innerText(), index === 2 ? '11月18日 00:15' : '11月18日 15:24')
      } else assert.equal(await submissionTime.count(), 0)
      if (row.homeworkType === 'Normal') {
        assert.equal(await drawer.locator('.grading-badge').innerText(), expectedBadge)
        assert((await drawer.locator('.grading-badge').boundingBox()).height <= 28, 'grading stays a compact badge')
      } else assert.equal(await drawer.locator('.grading-badge').count(), 0, 'check-ins do not invent a grading scheme')
      const images = (row.attachments ?? []).filter(a => a.kind === 'image')
      const links = (row.attachments ?? []).filter(a => a.kind === 'link' && a.url.startsWith('https://example.org/'))
      assert.equal(await drawer.getByRole('region', {name:'附件',exact:true}).count(), images.length ? 1 : 0)
      assert.equal(await drawer.getByRole('region', {name:'相关链接',exact:true}).count(), links.length ? 1 : 0)
      assert.equal(await drawer.locator('.attachment-links a').count(), links.length)
      for (const [n, anchor] of (await drawer.locator('.attachment-links a').all()).entries()) {
        assert.equal(await anchor.getAttribute('href'), links[n].url)
        assert.equal(await anchor.getAttribute('title'), links[n].url)
        const url = new URL(links[n].url)
        assert.equal(await anchor.locator('.link-title').textContent(), links[n].displayName || url.host)
        assert.equal(await anchor.locator('.link-subtitle').textContent(), links[n].displayName ? url.host : url.pathname + url.search)
        assert.equal(await anchor.getAttribute('rel'), 'noopener noreferrer')
        assert.equal(await anchor.getAttribute('target'), '_blank')
      }
      if (!images.length && !links.length) assert.equal(await drawer.locator('.assignment-attachments').count(), 0, 'legacy empty data leaves no blank section')
      if (index === 0) {
        await snapshot('assignment')
        const tiles = drawer.locator('.attachment-images button')
        assert.equal(await tiles.count(), 3)
        const tops = await tiles.evaluateAll(nodes => nodes.map(node => node.getBoundingClientRect().top))
        assert.equal(new Set(tops).size, 1, 'all three thumbnails share a row, even on narrow phones')
        for (const tile of await tiles.all()) {
          const image = await tile.locator('img').boundingBox()
          const caption = await tile.locator('.image-caption').boundingBox()
          assert.ok(caption.y >= image.y + image.height, 'controls never cover the reference image')
        }
        const download = drawer.getByRole('button', { name: '下载题单 PDF' })
        await download.scrollIntoViewIfNeeded()
        const row = await drawer.locator('.file-row').boundingBox()
        await page.mouse.click(row.x + 12, row.y + row.height / 2)
        await drawer.getByRole('alert').filter({ hasText: '题单下载失败' }).waitFor()
        await download.focus()
        const saved = page.waitForEvent('download')
        await page.keyboard.press('Enter')
        assert.equal((await saved).suggestedFilename(), worksheet.displayName)
        assert.equal(sheetRequests, 2)
        assert.equal(await drawer.locator('.worksheet-download [role="alert"]').count(), 0)
        const previewButton = drawer.getByRole('button', {name:'查看附件图片 2',exact:true})
        await previewButton.focus(); await page.keyboard.press('Enter')
        const preview = page.locator('.image-preview-overlay')
        await preview.waitFor()
        assert((await preview.locator('.is-current .preview-image-highres').getAttribute('src')).includes('reference-2.svg'))
        await page.locator('.image-preview-overlay.preview-enter-active').waitFor({ state: 'detached' })
        await settled(preview)
        const zoom = preview.locator('.zoom-level')
        assert(await zoom.isVisible())
        assert.equal(await zoom.innerText(), '100%')
        const photo = await preview.locator('.is-current .preview-image-highres').boundingBox()
        const nav = await preview.locator('.preview-nav').boundingBox()
        assert(photo.y + photo.height < nav.y, 'the page controls clear the fitted image')
        await preview.getByRole('button', {name:'放大', exact:true}).click()
        assert.equal(await zoom.innerText(), '125%')
        const pager = preview.locator('.preview-nav')
        const background = await pager.evaluate(el => getComputedStyle(el).backgroundColor)
        assert.match(background, /^rgba\(.*, 0\.[4-6]\d*\)$/, 'only the pager background is translucent over the picture')
        await page.mouse.move(photo.x + photo.width / 2, photo.y + photo.height / 2)
        await page.mouse.down()
        await settled(preview)
        assert.equal(await pager.evaluate(el => getComputedStyle(el).opacity), '0', 'holding the photo reveals the content behind the pager')
        await page.mouse.up()
        await settled(preview)
        assert.equal(await pager.evaluate(el => getComputedStyle(el).opacity), '1')
        await preview.getByRole('button', {name:'下一张'}).click()
        assert.equal(await zoom.innerText(), '100%')
        assert.equal(await preview.locator('.nav-counter').innerText(), '3 / 3')
        // The pictures follow the pointer, the arrow keys turn them, and Back leaves the page underneath open.
        await settled(preview)
        await page.keyboard.press('ArrowLeft')
        assert.equal(await preview.locator('.nav-counter').innerText(), '2 / 3')
        await settled(preview)
        const middle = { x: photo.x + photo.width / 2, y: photo.y + photo.height / 2 }
        const left = () => preview.locator('.is-current .preview-stage').evaluate(el => el.getBoundingClientRect().left)
        const rest = await left()
        await page.mouse.move(middle.x, middle.y)
        await page.mouse.down()
        await page.mouse.move(middle.x - 90, middle.y + 4, { steps: 6 })
        await page.waitForTimeout(60)
        assert(Math.abs(rest - 90 - await left()) < 2, 'the picture stays under the pointer')
        assert(await preview.locator('.preview-slide').last().isVisible(), 'and the next one comes in beside it')
        await page.mouse.up()
        assert.equal(await preview.locator('.nav-counter').innerText(), '3 / 3')
        await page.goBack()
        await preview.waitFor({ state: 'hidden' })
        assert(await drawer.isVisible(), 'Back closes the picture only')
        await previewButton.click()
        await preview.waitFor()
        const dismiss = preview.getByRole('button', { name: '关闭大图' })
        assert.match(await dismiss.evaluate(el => getComputedStyle(el).backgroundImage), /radial-gradient/, 'the close glyph retains its backing over bright photos')
        await dismiss.click(); await preview.waitFor({state:'hidden'})
        const opened = context.waitForEvent('page')
        await drawer.locator('.attachment-links a').first().focus(); await page.keyboard.press('Enter')
        // The detached tab is still created with noopener; inspect it through the browser context.
        const reference = await opened
        await reference.waitForLoadState(); assert.equal(await reference.title(), 'Fixture reference'); await reference.close()
      }
      if (index === 1) {
        assert.equal(await drawer.locator('.review-result').innerText(), '正确率：0%')
        const thumb = drawer.locator('.homework-thumbnail')
        assert.equal(await thumb.locator('img').evaluate(el => getComputedStyle(el).objectFit), 'contain')
        await thumb.click()
        const preview = page.locator('.image-preview-overlay')
        await preview.locator('.homework-annotation-overlay').waitFor()
        await preview.getByRole('button', { name: /本页批注/ }).click()
        assert.deepEqual(await preview.locator('dialog[open] li').allTextContents(), ['检查分母'])
        await page.keyboard.press('Escape')
        await preview.locator('dialog').waitFor({ state: 'hidden' })
        await preview.getByRole('button', { name: '关闭大图' }).click()
        await preview.waitFor({ state: 'hidden' })
      }
      if (index === 2) {
        assert.equal(await drawer.locator('.review-result').count(), 0)
        assert.equal(await drawer.locator('.review-comments').innerText(), '停顿自然，继续保持。')
        await snapshot('review')
      }
      if (index === 3) assert.equal(await drawer.locator('.requirements-text').innerText(), '旧版要求仍然显示。')
      if (index === 4) {
        assert.equal(await drawer.locator('.review-result').count(), 0, 'null results do not become a zero score')
        assert.equal(await drawer.locator('.review-section').count(), 0, 'missing feedback leaves no empty review card')
        assert.equal(await drawer.getByRole('button', {name:'继续上传',exact:true}).count(), 0)
        assert((await drawer.locator('.image-limit-tip').innerText()).includes('30'))
      } else if (row.homeworkType === 'Normal' || !row.checkedToday) {
        const label = row.homeworkType === 'PeriodicCheckIn' ? '今日签到' : row.status === 1 ? '提交作业' : '继续上传'
        // Submitting expands a panel inside this drawer; no second drawer opens.
        const panel = drawer.locator('.composer')
        await drawer.getByRole('button', {name:label,exact:true}).click(); await panel.waitFor()
        assert.equal(await page.locator('.drawer-container').count(), 1, 'the submit panel stays inside the detail drawer')
        assert.equal(await panel.locator('.composer-title').innerText(), label)
        await drawer.locator('.drawer-footer .composer-cancel').click(); await panel.waitFor({state:'hidden'})
      } else {
        await drawer.getByRole('button', {name:'查看今日打卡',exact:true}).click()
        await page.locator('.image-preview-overlay').waitFor()
        await page.locator('.image-preview-overlay .close-btn').click()
        await page.locator('.image-preview-overlay').waitFor({state:'hidden'})
      }
      if (index === 5) { await drawer.locator('.drawer-body').evaluate(el => { el.scrollTop = el.scrollHeight }); await snapshot('checkin') }
      if (index === 7) {
        assert.equal(await drawer.locator('.submitted-comments').innerText(), row.detail.comments)
        await snapshot('submission')
      }
      await drawer.getByRole('button', {name:'关闭作业详情',exact:true}).click(); await drawer.waitFor({state:'hidden'})
    }
    // Confirming moves the card from submitted to completed. The result must stay open.
    const card = page.locator('.rp-homework').filter({ hasText: practice.title })
    await card.click()
    const dialog = page.getByRole('dialog', { name: practice.title })
    await dialog.getByRole('button', { name: '确认整卷' }).click()
    await page.getByRole('button', { name: '确认结果' }).click()
    await card.locator('[data-state="completed"]').waitFor({ state: 'attached' })
    await dialog.getByText('正确 1', { exact: true }).waitFor({ timeout: 5000 })
    await dialog.locator('.rp-back').click()
    await dialog.waitFor({ state: 'detached' })
    console.log(`PASS ${engine} ${viewport.width}x${viewport.height}: compact grading, image/link sections, previews, fixed actions, legacy data, review results, check-ins and re-practice regrouping`)
  } finally { await context.close() }
}

;(async () => {
  await new Promise(resolve => fixture.server.listen(0, '127.0.0.1', resolve))
  const base = `http://127.0.0.1:${fixture.server.address().port}`
  for (const [engine, launcher] of [['chromium', chromium], ['webkit', webkit]]) {
    const browser = await launcher.launch({ headless: true })
    try { for (const viewport of [{width:320,height:568},{width:390,height:844},{width:1280,height:900}]) await scenario(browser, base, engine, viewport) }
    finally { await browser.close() }
  }
  assert.deepEqual(errors, [])
  assert.deepEqual(unexpected, [])
  assert.deepEqual(fixture.clientErrors, [])
})().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => { await new Promise(resolve => fixture.server.close(resolve)) })
