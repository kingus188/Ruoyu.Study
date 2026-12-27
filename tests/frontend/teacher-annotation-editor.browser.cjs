const assert = require('node:assert/strict')
const path = require('node:path')
const { test } = require('node:test')
const { chromium } = require('playwright')
const { createFixture } = require('./login-fixture.cjs')

test('homework markup keeps keyboard focus, retries failed saves and handles narrow screens', async t => {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  t.after(() => server.close())
  const browser = await chromium.launch()
  t.after(() => browser.close())
  const page = await browser.newPage({ viewport: { width: 1280, height: 800 } })
  page.setDefaultTimeout(5000)
  await page.addInitScript(() => localStorage.setItem('teacherAuthToken',
    'e30.' + btoa(JSON.stringify({ sub: 'fixture-id', exp: 4102444800 })) + '.fixture'))
  const task = { id: '11111111-1111-4111-8111-111111111111', studentId: 'fixture-student',
    title: '批改练习', subject: 2, createdAt: new Date().toISOString(), homeworkType: 'Normal',
    canManage: true, canReview: true, status: 2, gradingType: 'Points', maxScore: 100,
    detail: { imagePaths: ['worksheet.png', 'second.png'], submittedAt: new Date().toISOString() } }
  const photo = path.resolve(__dirname, '../e2e/fixtures/worksheet-review/worksheet-page-1.png')
  await page.route('**/api/enum-options', route => route.fulfill({ json: {
    subjects: [{ value: 2, displayName: '数学' }], grades: [], uploadStatuses: [], reviewStatuses: [],
  } }))
  await page.route('**/api/homework?*', route => route.fulfill({ json: { success: true, data: {
    items: [task], pageMeta: { totalCount: 1, totalPages: 1, page: 1, size: 20 },
  } } }))
  await page.route('**/api/homework/' + task.id, route => route.fulfill({ json: { success: true, data: task } }))
  await page.route('**/api/image?*', route => route.fulfill({ path: photo }))
  let failLoad = true
  await page.route('**/annotation-source?*', route => failLoad ? route.fulfill({ status: 404 }) : route.fulfill({ path: photo }))
  const writes = []
  let failSave = true
  let conflict = false
  await page.route('**/api/homework/*/annotations', route => {
    const body = route.request().postDataJSON()
    writes.push(body)
    if (conflict) return route.fulfill({ status: 400, json: { success: false, errorCode: 'HOMEWORK_ANNOTATION_CONFLICT' } })
    return route.fulfill({ json: failSave ? { success: false, message: '保存批注失败' } : {
      success: true, data: { ...body, id: 'annotation-1', editToken: 'token-' + writes.length },
    } })
  })
  await page.goto('http://127.0.0.1:' + server.address().port + '/teacher/')
  await page.locator('.rail-nav-item').filter({ hasText: '作业' }).click()
  await page.locator('.homework-card').filter({ hasText: task.title }).click()
  const thumbnail = page.getByRole('button', { name: '在线批改第 1 张' })
  const comments = page.getByLabel(/评语（选填/)
  await comments.fill('保留评语')
  await thumbnail.focus()
  await thumbnail.press('Enter')
  const dialog = page.locator('.editor-overlay')
  const canvas = dialog.locator('canvas')
  const button = name => dialog.getByRole('button', { name, exact: true })
  await dialog.getByText('原图加载失败').waitFor()
  assert(await button('画笔').isDisabled())
  failLoad = false
  await page.keyboard.press('ArrowRight')
  await canvas.waitFor()
  await dialog.getByText('第 2 / 2 张').waitFor()
  await page.keyboard.press('Tab')
  assert(await dialog.evaluate(el => el.contains(document.activeElement)))
  await page.keyboard.press('c')
  await dialog.locator('.style-button').click()
  await dialog.getByRole('radio', { name: '蓝色' }).click()
  await canvas.click()
  assert.equal(await dialog.locator('.style-panel').count(), 0)
  assert.equal(writes.length, 0)
  await canvas.click()
  await button('重试').waitFor()
  assert.equal(writes.length, 1)
  assert.equal(writes[0].sourceImagePath, 'second.png')
  assert.equal(JSON.parse(writes[0].documentJson).marks[0].color, '#1d4ed8')
  failSave = false
  await button('重试').click()
  await dialog.getByText('已自动保存').waitFor()
  assert.equal(writes[1].documentJson, writes[0].documentJson)
  await page.keyboard.press('t')
  await canvas.click()
  const input = dialog.getByLabel('批注文字')
  await input.fill('不要保存')
  await page.keyboard.press('Escape')
  await input.waitFor({ state: 'detached' })
  assert.equal(writes.length, 2)
  for (const width of [390, 320]) {
    await page.setViewportSize({ width, height: 740 })
    await dialog.locator('.style-button').click()
    const panel = await dialog.locator('.style-panel').boundingBox()
    assert(panel.x >= 0 && panel.x + panel.width <= width)
    await page.keyboard.press('Escape')
    const picture = await canvas.boundingBox()
    const pager = await dialog.locator('.image-navigation').boundingBox()
    assert(picture.y + picture.height <= pager.y)
    await canvas.click({ position: { x: picture.width - 3, y: picture.height - 4 } })
    await input.fill('边角')
    for (const control of [input, button('添加文字批注'), button('取消文字批注')]) {
      const box = await control.boundingBox()
      assert(box.width >= 32 && box.x >= 0 && box.x + box.width <= width)
      assert(box.y >= picture.y && box.y + box.height <= pager.y)
    }
    // A longer note moves left, then takes more lines, and never leaves the picture.
    await input.fill('这里要用一般过去时，注意时间状语')
    // The field's frame stands 3px around the words.
    const inside = box => box.x >= picture.x - 3 && box.x + box.width <= picture.x + picture.width + 3 && box.y >= picture.y - 3 && box.y + box.height <= picture.y + picture.height + 3
    assert(inside(await input.boundingBox()), 'a note near the edge stays on the picture')
    const oneLine = (await input.boundingBox()).height
    await input.fill('作文写得很生动，尤其是海边那一段；下次注意每段开头空两格，时态也要前后一致，写完自己再读一遍。')
    const wrapped = await input.boundingBox()
    assert(wrapped.height > oneLine * 1.4 && inside(wrapped), 'a note wider than the picture takes more lines')
    await button('取消文字批注').click()
  }
  await canvas.click()
  await input.fill('订正')
  await button('上一张').click()
  await dialog.getByText('第 1 / 2 张').waitFor()
  assert.equal(writes.length, 3)
  assert.equal(writes[2].sourceImagePath, 'second.png')
  assert.equal(writes[2].baseEditToken, 'token-2')
  assert.equal(JSON.parse(writes[2].documentJson).marks[1].text, '订正')
  await canvas.waitFor()
  conflict = true
  await button('打勾').click()
  await canvas.click()
  await button('放弃本地修改并重新加载').click()
  await button('取消').click()
  assert.equal(await dialog.locator('.save-retry').count(), 0)
  await button('放弃本地修改并重新加载').click()
  conflict = false
  task.detail.annotations = [{ sourceImagePath: 'worksheet.png', editToken: 'fresh',
    documentJson: JSON.stringify({ version: 1, marks: [JSON.parse(writes[2].documentJson).marks[1]] }) }]
  await button('确认放弃并重新加载').click()
  await canvas.waitFor()
  await button('打勾').click()
  await canvas.click()
  await dialog.getByText('已自动保存').waitFor()
  assert.equal(writes.length, 5)
  assert.equal(writes[4].baseEditToken, 'fresh')
  const notes = dialog.getByRole('button', { name: /本页批注/ })
  await notes.click()
  assert.deepEqual(await dialog.locator('.page-notes li').allTextContents(), ['订正'])
  await page.keyboard.press('Escape')
  await dialog.locator('.page-notes').waitFor({ state: 'hidden' })
  assert(await canvas.isVisible(), 'Escape dismisses the notes without closing the editor')
  assert.equal(writes.length, 5, 'reading notes never writes annotations')
  assert.equal(JSON.parse(writes[4].documentJson).marks[0].text, '订正')
  await page.keyboard.press('Escape')
  await dialog.waitFor({ state: 'detached' })
  assert(await thumbnail.evaluate(el => document.activeElement === el))
  await page.getByLabel('关闭作业详情').waitFor()
  assert.equal(await comments.inputValue(), '保留评语')
})
