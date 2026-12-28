// Real student build: choosing, checking, ordering and sending homework pictures. Synthetic data only.
const assert = require('node:assert/strict')
const { chromium, webkit } = require('playwright')
const { createHomeworkFixture } = require('./homework-fixture.cjs')

const student = '11111111-1111-1111-1111-111111111111'
const today = '2026-12-08', now = `${today}T19:30:00+08:00`
const errors = [], unexpected = []

// Each picture is its own solid colour, so an upload can be matched to the tile it came from.
const colours = { red: [200, 40, 40], green: [40, 160, 60], blue: [40, 70, 200], gold: [210, 160, 30] }

/** Uploads reach the server itself: WebKit does not show a multipart file to request interception. */
async function serve() {
  const fixture = { ...createHomeworkFixture(), upload: () => null }
  const [original] = fixture.server.listeners('request')
  fixture.server.removeListener('request', original)
  fixture.server.on('request', async (request, response) => {
    if (request.url !== '/api/image/upload-part') return original(request, response)
    const chunks = []
    for await (const chunk of request) chunks.push(chunk)
    const result = await fixture.upload(Buffer.concat(chunks))
    response.writeHead(result ? 200 : 500, { 'Content-Type': 'application/json' }).end(JSON.stringify(result ?? {}))
  })
  await new Promise(resolve => fixture.server.listen(0, '127.0.0.1', resolve))
  return Object.assign(fixture, { base: `http://127.0.0.1:${fixture.server.address().port}` })
}

async function pictures(browser) {
  const page = await browser.newPage()
  const files = {}
  for (const [name, rgb] of Object.entries(colours)) {
    const url = await page.evaluate(rgb => {
      const canvas = Object.assign(document.createElement('canvas'), { width: 60, height: 80 })
      const context = canvas.getContext('2d')
      context.fillStyle = `rgb(${rgb})`
      context.fillRect(0, 0, 60, 80)
      return canvas.toDataURL('image/png')
    }, rgb)
    files[name] = { name: `${name}.png`, mimeType: 'image/png', buffer: Buffer.from(url.split(',')[1], 'base64') }
  }
  await page.close()
  return files
}

async function scenario(browser, fixture, engine, { touch, width, height }) {
  const label = `${engine} ${width}x${height}`, base = fixture.base
  const files = await pictures(browser)
  const context = await browser.newContext({ viewport: { width, height }, locale: 'zh-CN', timezoneId: 'Asia/Shanghai', isMobile: touch, hasTouch: touch })
  const page = await context.newPage()
  page.setDefaultTimeout(8000)
  await page.clock.setFixedTime(new Date(now))
  page.on('pageerror', error => errors.push(`${label}: ${error.message}`))
  page.on('request', request => { if (!request.url().startsWith(base) && !/^(blob:|data:)/.test(request.url())) unexpected.push(request.url()) })

  const row = (n, extra) => ({ id: `33333333-3333-4333-8333-${String(n).padStart(12, '0')}`, studentId: student, subject: 2, homeworkType: 'Normal', status: 1,
    gradingType: 'Points', maxScore: 100, createdAt: now, deadline: '2026-12-10T14:00:00Z', detail: { imagePaths: [] }, ...extra })
  const homework = row(1, { title: '分数应用题', assignmentInstructions: '完成第 26 页。' })
  const checkIn = row(2, { title: '每日口算', homeworkType: 'PeriodicCheckIn' })
  const day = { date: today, status: 'absent', imageCount: 0, imagePaths: [] }
  const parts = [], submitted = [], signedIn = []
  let failUpload = () => false, holdUpload = null, holdCalendar = null
  fixture.upload = async body => {
    const name = Object.keys(files).find(key => body.includes(files[key].buffer))
    parts.push(name)
    if (holdUpload) await holdUpload.promise
    return failUpload(name) ? null : { partId: `${name}-${parts.length}` }
  }
  await page.route('**/api/**', async route => {
    const url = new URL(route.request().url()), json = (value, status = 200) => route.fulfill({ status, json: value })
    if (url.pathname === '/api/image') return route.fulfill({ contentType: 'image/png', body: files.red.buffer })
    if (url.pathname === '/api/homework') return json({ success: true, data: { items: [homework, checkIn], pageMeta: { page: 1, size: 20, totalCount: 2, totalPages: 1 } } })
    if (url.pathname.endsWith('/calendar')) {
      if (holdCalendar) await holdCalendar.promise
      return json({ requiredDays: 1, windowStart: today, windowEnd: today, submissions: [day] })
    }
    if (url.pathname.endsWith('/daily-submit')) {
      signedIn.push(route.request().postDataJSON())
      Object.assign(day, { status: 'submitted', imageCount: 1, imagePaths: ['fixture/day.png'] })
      return json({ success: true, data: { submissionId: 'fixture' } })
    }
    if (url.pathname === `/api/homework/${homework.id}/submit`) {
      const body = route.request().postDataJSON()
      submitted.push(body)
      homework.status = 2
      homework.detail = { imagePaths: [...homework.detail.imagePaths, ...body.partIds.map(id => `fixture/${id}.png`)], submittedAt: now, submissionComments: body.comments }
      return json({ success: true, data: null })
    }
    const read = [homework, checkIn].find(item => url.pathname === `/api/homework/${item.id}`)
    return read ? json({ success: true, data: read }) : route.continue()
  })

  try {
    await page.goto(base)
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号', { exact: true }).fill('fixture-account')
    await page.getByLabel('密码', { exact: true }).fill('fixture-password')
    await page.locator('button[type=submit]').click()
    await page.getByRole('button').filter({ has: page.getByText('作业', { exact: true }) }).first().click()

    const drawer = page.locator('.homework-detail-drawer'), panel = drawer.locator('.composer')
    const submit = drawer.locator('.composer-submit'), tiles = drawer.locator('.upload-thumb:not(.page-leave-active)')
    const order = () => tiles.locator('img').evaluateAll(async (images, colours) => {
      await Promise.all(images.map(image => image.decode()))
      return images.map(image => {
        const canvas = Object.assign(document.createElement('canvas'), { width: 1, height: 1 }), context = canvas.getContext('2d')
        context.drawImage(image, 0, 0, 1, 1)
        const seen = context.getImageData(0, 0, 1, 1).data
        return Object.keys(colours).find(name => colours[name].every((value, i) => Math.abs(value - seen[i]) < 24))
      })
    }, colours)
    const choose = async (button, chosen) => {
      const chooser = page.waitForEvent('filechooser')
      await button.click()
      await (await chooser).setFiles(chosen)
    }

    // ----- Choosing -----
    await page.locator('.homework-card').filter({ hasText: homework.title }).click()
    await drawer.getByRole('button', { name: '提交作业', exact: true }).click()
    assert.equal(await submit.isDisabled(), true)
    assert.equal(await panel.locator('.dropzone').isVisible(), !touch, 'a mouse gets the drop zone')
    assert.equal(await panel.getByRole('button', { name: '拍照', exact: true }).isVisible(), touch, 'a finger gets the camera button')
    await choose(panel.getByRole('button', { name: touch ? '从相册选' : /^选择图片/ }), [files.red, files.green])
    await choose(panel.getByRole('button', { name: touch ? '从相册选' : '继续添加' }), [files.blue])
    assert.deepEqual(await order(), ['red', 'green', 'blue'])
    assert.equal(parts.length, 0, 'homework pictures wait for the submit button')
    const [frame, picture] = [await tiles.first().boundingBox(), await tiles.first().locator('img').boundingBox()]
    assert.ok(picture.width <= frame.width && await tiles.first().locator('img').evaluate(el => getComputedStyle(el).objectFit) === 'contain', 'a tile shows the whole page')
    assert.equal(await drawer.evaluate(el => el.scrollWidth <= el.clientWidth), true, 'the tiles never widen the drawer')

    // ----- Ordering by button, with the keyboard kept on the moved tile -----
    await panel.getByRole('button', { name: '第 3 张前移' }).focus()
    await page.keyboard.press('Enter')
    assert.deepEqual(await order(), ['red', 'blue', 'green'])
    await page.waitForFunction(() => document.activeElement?.getAttribute('aria-label') === '第 2 张前移')
    await page.keyboard.press('Enter')
    assert.deepEqual(await order(), ['blue', 'red', 'green'])
    await page.waitForFunction(() => document.activeElement?.getAttribute('aria-label') === '第 1 张后移')
    assert.match(await panel.locator('.photo-picker > [role=status]').textContent(), /第 2 张已移到第 1 张/)

    if (!touch) {
      await tiles.nth(2).dragTo(tiles.nth(0))
      assert.deepEqual(await order(), ['green', 'blue', 'red'], 'a tile can be dragged to a new place')
      await tiles.nth(0).dragTo(tiles.nth(2))
      assert.deepEqual(await order(), ['blue', 'red', 'green'], 'dropping on the last tile moves it to the end')

      await tiles.nth(1).dragTo(panel.locator('textarea'))
      assert.equal(await panel.locator('textarea').inputValue(), '', 'a tile dropped on the note leaves no text in it')
      assert.deepEqual(await order(), ['blue', 'red', 'green'])

      // Dragging a picture of the page itself also carries a file; it is not a chosen picture.
      const added = await page.evaluate(bytes => {
        const image = document.querySelector('.homework-detail-drawer .detail-facts').appendChild(new Image())
        const transfer = new DataTransfer()
        transfer.items.add(new File([new Uint8Array(bytes)], 'page.png', { type: 'image/png' }))
        for (const type of ['dragstart', 'dragenter', 'dragover', 'drop', 'dragend']) image.dispatchEvent(new DragEvent(type, { bubbles: true, cancelable: true, dataTransfer: transfer }))
        image.remove()
        return new Promise(resolve => setTimeout(() => resolve(document.querySelectorAll('.upload-thumb').length), 50))
      }, [...files.gold.buffer])
      assert.equal(added, 3, 'a picture of the page is not added when it is dragged by accident')

      // A file dropped beside the panel is added; the browser must not open it in place of the page.
      const dropped = await page.evaluate(bytes => {
        const transfer = new DataTransfer()
        transfer.items.add(new File([new Uint8Array(bytes)], 'gold.png', { type: 'image/png' }))
        const target = document.querySelector('.detail-facts')
        const fire = type => { const event = new DragEvent(type, { bubbles: true, cancelable: true, dataTransfer: transfer }); target.dispatchEvent(event); return event.defaultPrevented }
        fire('dragenter')
        return [fire('dragover'), fire('drop')]
      }, [...files.gold.buffer])
      assert.deepEqual(dropped, [true, true])
      await page.waitForFunction(() => document.querySelectorAll('.upload-thumb').length === 4)
      assert.equal(await panel.locator('.drop-veil').count(), 0)
      await panel.getByRole('button', { name: '移除第 4 张' }).click()
    }
    assert.deepEqual(await order(), ['blue', 'red', 'green'])

    // ----- Checking one at full size, replacing it, and removing another -----
    await panel.getByRole('button', { name: '放大查看第 2 张' }).click()
    const preview = page.locator('.image-preview-overlay')
    await preview.locator('.is-current .preview-image-highres').waitFor()
    assert.equal(await preview.locator('.nav-counter').innerText(), '2 / 3')
    await choose(preview.getByRole('button', { name: '换掉第 2 张' }), files.gold)
    assert.deepEqual(await order(), ['blue', 'gold', 'green'], 'the new picture takes the same place')
    await preview.getByRole('button', { name: '下一张' }).click()
    await preview.getByRole('button', { name: '移除第 3 张' }).click()
    assert.equal(await preview.locator('.nav-counter').innerText(), '3 / 3', 'the bin beside the zoom buttons asks once more')
    await page.waitForTimeout(400)
    await preview.getByRole('button', { name: '确认移除第 3 张' }).click()
    assert.equal(await preview.locator('.nav-counter').innerText(), '2 / 2', 'removing the last picture shows the one before it')
    await page.keyboard.press('Escape')
    await preview.waitFor({ state: 'hidden' })
    assert.equal(await panel.isVisible(), true, 'Escape closes the picture only')
    assert.deepEqual(await order(), ['blue', 'gold'])

    // ----- Pasting: a picture is added, text stays with the note -----
    await panel.locator('textarea').fill('第 5 题不确定')
    await page.evaluate(bytes => {
      const send = (target, fill) => { const clipboardData = new DataTransfer(); fill(clipboardData); target.dispatchEvent(Object.defineProperty(new Event('paste', { bubbles: true, cancelable: true }), 'clipboardData', { value: clipboardData })) }
      send(document.querySelector('.composer textarea'), data => data.setData('text/plain', 'only text'))
      send(document.body, data => data.items.add(new File([new Uint8Array(bytes)], 'red.png', { type: 'image/png' })))
    }, [...files.red.buffer])
    await page.waitForFunction(() => document.querySelectorAll('.upload-thumb').length === 3)
    assert.deepEqual(await order(), ['blue', 'gold', 'red'])

    // ----- One failure keeps the draft; sending again uploads only that one -----
    failUpload = name => name === 'gold'
    await submit.click()
    await panel.locator('.thumb-status.error').waitFor()
    await page.waitForFunction(() => document.querySelector('.composer-submit')?.textContent.trim() === '重试并提交')
    assert.deepEqual(parts, ['blue', 'gold', 'red'])
    assert.equal(submitted.length, 0)
    failUpload = () => false
    await submit.click()
    const receipt = drawer.locator('.submit-receipt')
    await receipt.waitFor()
    assert.deepEqual(parts, ['blue', 'gold', 'red', 'gold'], 'pictures already sent are not sent again')
    assert.deepEqual(submitted, [{ studentId: student, partIds: ['blue-1', 'gold-4', 'red-3'], comments: '第 5 题不确定' }], 'the order on screen is the order submitted')

    // ----- The receipt replaces the panel, in view, with the refreshed submission below -----
    assert.equal(await receipt.locator('strong').innerText(), '作业已交给老师')
    assert.match(await receipt.innerText(), /3 张图片和留言/)
    await panel.waitFor({ state: 'hidden' })
    await drawer.locator('.image-item').nth(2).waitFor()
    await page.waitForFunction(() => {
      const body = document.querySelector('.homework-detail-drawer > .drawer-body').getBoundingClientRect(), box = document.querySelector('.submit-receipt').getBoundingClientRect()
      return box.top >= body.top - 1 && box.bottom <= body.bottom + 1
    })
    await drawer.getByRole('button', { name: '继续上传', exact: true }).click()
    await panel.waitFor()
    assert.equal(await receipt.count(), 0, 'the receipt leaves once the next upload starts')
    await drawer.locator('.composer-cancel').click()
    await drawer.locator('.drawer-header .close-btn').click()
    await drawer.waitFor({ state: 'hidden' })

    // ----- Check-in photos use the same picker and are sent as soon as they are chosen -----
    await page.locator('.homework-card').filter({ hasText: checkIn.title }).click()
    await drawer.getByRole('button', { name: '今日签到', exact: true }).click()
    holdUpload = Promise.withResolvers()
    await choose(panel.getByRole('button', { name: touch ? '从相册选' : /^选择照片/ }), [files.red, files.blue])
    await panel.getByRole('button', { name: '放大查看第 2 张' }).click()
    // The second photo starts uploading while its replacement is still being chosen.
    const replacing = page.waitForEvent('filechooser')
    await preview.getByRole('button', { name: '换掉第 2 张' }).click()
    const chooser = await replacing
    const first = holdUpload
    holdUpload = Promise.withResolvers()
    first.resolve()
    await tiles.nth(1).locator('.uploading').waitFor()
    await chooser.setFiles(files.green)
    await page.waitForTimeout(100)
    assert.deepEqual(await order(), ['red', 'green'], 'a photo that began uploading meanwhile is still replaced')
    holdUpload.resolve()
    holdUpload = null
    await page.keyboard.press('Escape')
    await preview.waitFor({ state: 'hidden' })
    await page.waitForFunction(() => document.querySelectorAll('.thumb-done').length === 2)
    assert.equal(parts.at(-1), 'green')
    const sent = parts.length
    holdCalendar = Promise.withResolvers()
    await submit.click()
    await receipt.waitFor()
    assert.equal(await drawer.getByRole('button', { name: '今日签到', exact: true }).isDisabled(), true, 'no second check-in while the calendar is re-read')
    holdCalendar.resolve()
    assert.equal(await receipt.locator('strong').innerText(), '今日签到完成')
    assert.deepEqual(signedIn.map(body => body.partIds), [[`red-${sent - 2}`, `green-${sent}`]])
    await drawer.getByRole('button', { name: '查看今日打卡' }).waitFor()
    console.log(`PASS ${label}: choose, order, replace, paste, drop, retry, receipt and check-in`)
  } catch (error) {
    throw new Error(label, { cause: error })
  } finally { await context.close() }
}

;(async () => {
  await Promise.all([chromium, webkit].map(async launcher => {
    const fixture = await serve()
    const browser = await launcher.launch({ headless: true })
    try {
      for (const view of [{ width: 1280, height: 900, touch: false }, { width: 390, height: 844, touch: true }]) await scenario(browser, fixture, launcher.name(), view)
      assert.deepEqual(fixture.clientErrors, [])
    } finally {
      await browser.close()
      await new Promise(resolve => fixture.server.close(resolve))
    }
  }))
  assert.deepEqual(errors, [])
  assert.deepEqual(unexpected, [])
})().catch(error => { console.error(error); process.exitCode = 1 })
