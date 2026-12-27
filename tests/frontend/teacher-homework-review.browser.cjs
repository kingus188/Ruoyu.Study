// The whole review of submitted homework on the actual Teacher build: synthetic loopback responses, no real homework.
const assert = require('node:assert/strict')
const { chromium, webkit } = require('playwright')
const { server, students, token, identity } = require('./teacher-daily-roster-fixture.cjs')
const errors = [], external = []
const pixel = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64')
const make = (n, extra = {}) => ({ id: `33333333-3333-4333-8333-${String(n).padStart(12, '0')}`, studentId: students[0].id, subject: 3, title: `第 ${n} 份练习`, homeworkType: 'Normal', status: 2,
  canEdit: true, canDelete: true, canManage: true, canReview: true, hasSubmissions: true, createdAt: '2026-10-15T08:00:00Z', gradingType: 'Points', maxScore: 100, assignmentVersion: 1, attachments: [],
  detail: { imagePaths: [`p${n}.png`], submissionComments: `留言 ${n}`, submittedAt: '2026-10-16T08:00:00Z' }, ...extra })
const idOf = n => make(n).id

async function open(browser, base, viewport, rows, clock, subjects = [3]) {
  const mobile = viewport.width < 768
  const context = await browser.newContext({ viewport, locale: 'zh-CN', timezoneId: 'Asia/Shanghai', isMobile: mobile, hasTouch: mobile, reducedMotion: 'reduce' })
  const page = await context.newPage()
  page.setDefaultTimeout(8000)
  if (clock) await page.clock.install()
  const state = { rows, fault: {}, writes: [], lists: [], tokens: 0 }
  // WebKit reports a measurement put off to the next frame as an error; nothing is lost.
  page.on('pageerror', error => { if (!/^ResizeObserver loop/.test(error.message)) errors.push(error.message) })
  page.on('request', request => { if (!request.url().startsWith(base) && !/^(data:|blob:)/.test(request.url())) external.push(request.url()) })
  if (subjects.length > 1) {
    const amend = (path, change) => page.route(path, async route => { const response = await route.fetch(); await route.fulfill({ response, json: change(await response.json()) }) })
    await amend('**/api/auth/me', body => ({ ...body, userInfo: { ...body.userInfo, subjects } }))
    await amend('**/api/enum-options', body => ({ ...body, subjects: subjects.map(value => ({ value, name: `Subject ${value}`, displayName: ['', '语文', '数学', '英语'][value] })) }))
  }
  await page.route(/\/api\/homework(?:[/?].*)?$/, async route => {
    const request = route.request(), url = new URL(request.url()), parts = url.pathname.replace(/^\/teacher\/api\/homework\/?/, '').split('/').filter(Boolean)
    const ok = data => route.fulfill({ json: { success: true, data } })
    if (!parts.length) {
      const q = url.searchParams, size = Number(q.get('size')), page = Number(q.get('page'))
      state.lists.push({ status: q.get('status'), page })
      if (state.fault.list) return route.abort()
      if (state.fault.board && size > 1) await state.fault.board
      if (state.fault.lookup && size === 1) await state.fault.lookup
      const found = state.rows.filter(row => !q.get('status') || String(row.status) === q.get('status'))
      const statusCounts = state.rows.reduce((counts, row) => ({ ...counts, [row.status]: (counts[row.status] ?? 0) + 1 }), {})
      return ok({ items: found.slice((page - 1) * size, page * size).map(({ detail, ...row }) => row), statusCounts, pageMeta: { page, size, totalCount: found.length, totalPages: Math.ceil(found.length / size) } })
    }
    const row = state.rows.find(item => item.id === parts[0])
    if (!row) return route.fulfill({ contentType: 'image/png', body: pixel })
    if (parts[1] === 'review') {
      if (state.fault.review === 'drop') return route.abort()
      if (state.fault.review === 'conflict') { row.assignmentVersion++; state.fault = {}; return route.fulfill({ status: 409, json: { success: false, errorCode: 'HOMEWORK_CONFLICT' } }) }
      if (state.fault.hold) await state.fault.hold
      const body = request.postDataJSON()
      state.writes.push({ id: row.id, ...body })
      Object.assign(row, { status: 3 }); Object.assign(row.detail, { gradeValue: body.gradeValue, reviewComments: body.reviewComments, reviewedAt: '2026-10-17T08:00:00Z' })
      return state.fault.lost ? route.abort() : ok(null)
    }
    if (parts[1] === 'annotations') {
      const body = request.postDataJSON(), marks = row.detail.annotations ??= [], fault = state.fault.annotation
      const known = marks.find(item => item.sourceImagePath === body.sourceImagePath)
      if (fault === 'hold') { await state.fault.until; return route.fulfill({ status: 500, json: { success: false } }) }
      if (fault === 'late') await state.fault.until
      if ((known?.editToken ?? undefined) !== (body.baseEditToken ?? undefined)) return route.fulfill({ status: 409, json: { success: false, errorCode: 'HOMEWORK_ANNOTATION_CONFLICT' } })
      const saved = { id: 'n', sourceImagePath: body.sourceImagePath, documentJson: body.documentJson, editToken: `t${++state.tokens}`, updatedAt: '2026-10-17T08:00:00Z' }
      if (known) Object.assign(known, saved); else marks.push(saved)
      return fault === 'lose' ? route.abort() : ok(saved)
    }
    if (parts.length > 1) return route.fulfill({ contentType: 'image/png', body: pixel })
    if (request.method() === 'PUT') {
      if (state.fault.silent) return
      if (state.fault.save) return route.abort()
      const body = request.postDataJSON()
      if (body.expectedVersion !== row.assignmentVersion) return route.fulfill({ status: 409, json: { success: false, errorCode: 'HOMEWORK_CONFLICT' } })
      state.writes.push({ id: row.id, ...body })
      if (body.gradingType && body.gradingType !== row.gradingType) Object.assign(row, { gradingType: body.gradingType, status: 2 })
      Object.assign(row, { title: body.title, assignmentInstructions: body.assignmentInstructions, assignmentVersion: row.assignmentVersion + 1 })
      return ok(null)
    }
    if (state.fault.gone) return route.fulfill({ status: 404, json: { success: false, errorCode: 'HOMEWORK_NOT_FOUND' } })
    if (state.fault.detail) return route.abort()
    return ok(row)
  })
  await page.addInitScript(([token, students, identity, subjects]) => {
    localStorage.teacherAuthToken = token
    localStorage.teacherData = JSON.stringify({ userInfo: { ...identity, subjects }, students, isTeacher: true, hasStudent: true })
    localStorage.teacherSelectedSubject = '3'; localStorage.teacherSubjects = JSON.stringify(subjects); localStorage.teacherLastSelectedStudentId = students[0].id
  }, [token, students.map(({ isDefault, ...student }) => student), identity, subjects])
  await page.goto(base + '/teacher/')
  await page.locator('nav button:visible').filter({ hasText: '作业' }).first().click()
  await page.locator('.homework-card').first().waitFor()
  const drawer = page.locator('.homework-detail-drawer')
  return { page, context, state, drawer, dialog: page.locator('.teacher-action-confirm'),
    card: n => page.locator('.homework-card').filter({ hasText: `第 ${n} 份练习` }),
    submit: drawer.getByRole('button', { name: /完成批阅|按满分完成|更新批阅/ }), comment: drawer.locator('textarea'), grade: drawer.locator('.grade-input') }
}
const fits = async (page, drawer) => {
  assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), 'no page overflow')
  assert(await drawer.evaluate(el => el.scrollWidth <= el.clientWidth && [...el.querySelectorAll('.drawer-footer > *')].every(node => node.scrollWidth <= node.clientWidth + 1 && node.getBoundingClientRect().right <= el.getBoundingClientRect().right)), 'no drawer overflow')
}

/** A panel that has just appeared ignores presses for a moment. */
const rested = page => page.waitForTimeout(1050)

/** Review, correct and go on to the next one without leaving the drawer. */
async function flow(browser, base, viewport) {
  const t = await open(browser, base, viewport, [make(1), make(2), make(3, { gradingType: 'Percentage' }), make(4, { status: 1, hasSubmissions: false, detail: { imagePaths: [] } })])
  const { page, state, drawer } = t
  await t.card(2).click()
  await t.submit.waitFor(); await fits(page, drawer)
  assert.equal(await drawer.getAttribute('aria-label'), '第 2 份练习')
  assert(await drawer.evaluate(el => el.contains(document.activeElement)), 'the drawer takes the keyboard')

  // A rejected grade says why at every width.
  const stepperX = (await drawer.locator('.grade-stepper').boundingBox()).x
  await t.grade.fill('120')
  assert(await drawer.getByText('请填 0–100').isVisible())
  assert.equal((await drawer.locator('.grade-stepper').boundingBox()).x, stepperX, 'a rejected grade does not move the stepper')
  assert(await t.submit.isDisabled()); await fits(page, drawer)
  // Pressing the field and typing replaces the grade; the wheel leaves it alone.
  await t.grade.blur(); await t.grade.click(); await page.keyboard.type('80')
  assert.equal(await t.grade.inputValue(), '80')
  if (viewport.width >= 1000) { await t.grade.hover(); await page.mouse.wheel(0, 120); assert.equal(await t.grade.inputValue(), '80') }
  await t.grade.focus(); await page.keyboard.press('ArrowDown'); assert.equal(await t.grade.inputValue(), '79')
  await t.grade.fill('88.5'); await t.comment.fill('书写工整。')

  // Every way out asks first, and 继续批阅 keeps what was typed.
  await page.keyboard.press('Escape'); await t.dialog.waitFor()
  await t.dialog.getByRole('button', { name: '继续批阅' }).click(); await t.dialog.waitFor({ state: 'detached' })
  await drawer.getByRole('button', { name: '关闭作业详情' }).click(); await t.dialog.waitFor()
  await page.keyboard.press('Escape'); await t.dialog.waitFor({ state: 'detached' })
  assert.equal(await t.comment.inputValue(), '书写工整。')
  assert(await drawer.isVisible())

  // A lost connection unlocks the drawer; a changed homework is read again under the same review.
  state.fault = { review: 'drop' }; await t.submit.click()
  await drawer.getByText('没连上服务器').waitFor(); await fits(page, drawer)
  assert(await t.submit.isEnabled())
  state.fault = { review: 'conflict' }; await t.submit.click()
  await drawer.getByRole('button', { name: '读取最新内容' }).click()
  await drawer.locator('.submit-error').waitFor({ state: 'detached' })
  assert.deepEqual([await t.grade.inputValue(), await t.comment.inputValue()], ['88.5', '书写工整。'])
  const place = await t.submit.boundingBox(), press = () => page.mouse.click(place.x + place.width / 2, place.y + place.height / 2)
  await press(); await drawer.getByText('批阅完成').waitFor(); await press()
  assert(await drawer.getByText('批阅完成').isVisible(), 'a second press does not skip the result'); await fits(page, drawer)
  assert.deepEqual(state.writes, [{ id: idOf(2), gradeValue: 88.5, reviewComments: '书写工整。', expectedVersion: 2 }])
  assert.match(await drawer.innerText(), /88\.5[\s\S]*还有 2 份待批阅[\s\S]*下一份：第 3 份练习/)
  const next = drawer.getByRole('button', { name: '批下一份' })
  await page.waitForFunction(() => document.activeElement?.textContent.includes('批下一份'))
  assert.equal(await page.locator('.record-list-container .skeleton-card').count(), 0, 'the list behind keeps its rows')

  await rested(page); await next.click(); await drawer.getByText('留言 3').waitFor()
  assert(await drawer.evaluate(el => el.contains(document.activeElement)), 'the keyboard stays in the drawer')
  assert.equal(await t.comment.inputValue(), '', 'the last comment does not carry over')
  assert.equal(await t.submit.innerText(), '按满分完成')
  await rested(page); await t.submit.click(); await drawer.getByText('下一份：第 1 份练习').waitFor(); await rested(page)
  await drawer.getByRole('button', { name: '修改这次批阅' }).click(); await drawer.getByRole('button', { name: '更新批阅' }).waitFor()
  await t.grade.fill('90'); await t.submit.click(); await drawer.getByText('批阅已更新').waitFor(); await rested(page); await next.click(); await drawer.getByText('留言 1').waitFor()
  await rested(page); await t.submit.click()
  await drawer.waitFor({ state: 'detached' })
  await page.locator('.global-toast-text', { hasText: '批阅完成' }).waitFor()
  assert.equal(await page.locator('.board-summary').innerText(), '没有待批阅的作业')

  // The longest grade a scheme allows leaves the button whole.
  state.rows[0].maxScore = 10000; await t.card(1).click(); await t.grade.fill('9999.75'); await fits(page, drawer)
  await t.grade.fill('100'); await page.keyboard.press('Escape'); await drawer.waitFor({ state: 'detached' })

  // Nothing to read yet still says what comes next.
  await t.card(4).click(); await drawer.getByText('等学生提交后，就可以在这里批阅。').waitFor()
  await page.keyboard.press('Escape'); await drawer.waitFor({ state: 'detached' })
  assert(await page.evaluate(() => document.activeElement?.closest('.homework-card') !== null), 'the keyboard returns to the row')

  state.fault = { detail: true }; await t.card(1).click()
  await drawer.getByText('暂时读不到这份作业').waitFor(); await fits(page, drawer)
  state.fault = {}; await drawer.getByRole('button', { name: '重试' }).click(); await t.submit.waitFor()

  // Tab goes round the drawer, and a layer opened from it keeps its own keyboard.
  await drawer.getByRole('button', { name: '更新批阅' }).focus(); await page.keyboard.press('Tab')
  assert(await drawer.evaluate(el => el.contains(document.activeElement)), 'Tab stays in the drawer')
  await drawer.getByRole('button', { name: /作业操作/ }).click()
  await page.getByRole('menuitem', { name: /编辑/ }).click()
  const edit = page.locator('.drawer-container').last(); await edit.locator('input').first().waitFor()
  await edit.locator('input').first().focus(); await page.keyboard.press('Tab')
  assert(await edit.evaluate(el => el.contains(document.activeElement)), 'the review does not take Tab from the edit form above it')
  await edit.locator('button:enabled').last().focus(); await page.keyboard.press('Tab')
  assert(await edit.evaluate(el => el.contains(document.activeElement)), 'Tab wraps at the end of the edit form')
  await edit.locator('button:enabled').first().focus(); await page.keyboard.press('Shift+Tab')
  assert(await edit.evaluate(el => el.contains(document.activeElement)), 'and at its start')
  await edit.locator('input').first().fill('改了标题'); await page.keyboard.press('Escape'); await t.dialog.waitFor()
  await t.dialog.getByRole('button', { name: '继续编辑' }).click(); await t.dialog.waitFor({ state: 'detached' })
  assert.equal(await edit.locator('input').first().inputValue(), '改了标题')
  await page.keyboard.press('Escape'); await t.dialog.getByRole('button', { name: '放弃修改' }).click()
  await page.locator('.edit-homework-drawer').waitFor({ state: 'detached' }); assert(await drawer.isVisible())
  await t.context.close()
}

const gate = () => { let open; const promise = new Promise(resolve => { open = resolve }); return { promise, open } }

/** Slow answers, other people's changes and failed reads never lose what the teacher wrote or record what they did not decide. */
async function interruptions(browser, base, viewport) {
  const file = [{ id: 'a1', kind: 'image', imagePath: 'task.png' }]
  const t = await open(browser, base, viewport, [make(1), make(2), make(3), make(5, { attachments: file })])
  const { page, state, drawer } = t
  // While a review is on its way nothing can be added to it, and the pictures stay closed.
  await t.card(1).click(); await t.grade.fill('70'); await t.comment.fill('原来的评语')
  let held = gate(); state.fault = { hold: held.promise }; await t.submit.click()
  await drawer.getByText('提交中').waitFor()
  assert(!await t.comment.isEditable(), 'the comment is fixed while it is sent')
  await drawer.locator('.homework-thumbnail').first().click(); assert.equal(await page.locator('.annotation-overlay').count(), 0)
  // The list fails to load again: the reviewed homework is still not offered once more.
  state.fault = { list: true }; held.open(); await drawer.getByText('还有 3 份待批阅').waitFor()
  assert(!/第 1 份/.test(await drawer.locator('.next-note').innerText()))
  assert.equal(state.writes.at(-1).reviewComments, '原来的评语')
  state.fault = {}; await rested(page); await drawer.getByRole('button', { name: '批下一份' }).click(); await drawer.getByText('留言 2').waitFor()

  // Someone else has reviewed it: the full marks it opened with are not submitted over that grade.
  await t.comment.fill('我的评语'); Object.assign(state.rows[1], { status: 3 }); Object.assign(state.rows[1].detail, { gradeValue: 61, reviewComments: '别人的评语' })
  state.fault = { review: 'conflict' }; await rested(page); await t.submit.click()
  await drawer.getByRole('button', { name: '读取最新内容' }).click(); await drawer.getByText('已经有批阅结果（得分 61 / 100 分，评语“别人的评语”）').waitFor()
  assert.deepEqual([await t.grade.inputValue(), await t.comment.inputValue(), await t.submit.isDisabled()], ['', '我的评语', true])
  assert(await drawer.evaluate(el => el.contains(document.activeElement)), 'the keyboard stays when the button is gone'); await fits(page, drawer)
  await page.keyboard.press('Escape'); await t.dialog.getByRole('button', { name: '放弃并关闭' }).click(); await drawer.waitFor({ state: 'detached' })

  // An edit that lost to another change reads it and keeps what was typed here.
  await t.card(3).click(); await t.submit.waitFor(); Object.assign(state.rows[2], { assignmentVersion: 5, assignmentInstructions: '别人写的要求' })
  await drawer.getByRole('button', { name: /作业操作/ }).click(); await page.getByRole('menuitem', { name: /编辑/ }).click()
  const edit = page.locator('.edit-homework-drawer'); await edit.getByLabel('作业标题').fill('我改的标题')
  await edit.getByRole('button', { name: '保存修改' }).click(); await edit.getByRole('button', { name: '读取最新内容' }).click()
  await edit.getByText('你改过的地方保留着').waitFor(); await fits(page, edit)
  assert.deepEqual([await edit.getByLabel('作业标题').inputValue(), await edit.locator('textarea').inputValue()], ['我改的标题', '别人写的要求'])
  await edit.getByRole('button', { name: '保存修改' }).click(); await edit.waitFor({ state: 'detached' })
  assert.deepEqual([state.rows[2].title, state.rows[2].assignmentInstructions], ['我改的标题', '别人写的要求'])
  await page.keyboard.press('Escape'); await drawer.waitFor({ state: 'detached' })

  // A picture covers the page and has the keyboard until it closes.
  await t.card(5).click(); await t.submit.waitFor(); await drawer.locator('button:has(img)').first().click()
  const preview = page.locator('.image-preview-overlay'); await preview.waitFor()
  for (let i = 0; i < 6; i++) { await page.keyboard.press(i % 2 ? 'Tab' : 'Shift+Tab'); assert(await preview.evaluate(el => el.contains(document.activeElement)), 'the preview keeps Tab') }
  await page.keyboard.press('Escape'); await preview.waitFor({ state: 'detached' })
  assert(await drawer.evaluate(el => el.contains(document.activeElement) && document.activeElement !== el), 'the keyboard returns to the picture')
  await page.keyboard.press('Escape'); await drawer.waitFor({ state: 'detached' })

  // Deleted meanwhile: said in those words, and the list is read again on leaving.
  state.fault = { gone: true }; await t.card(5).click(); await drawer.getByText('这份作业已被删除').waitFor()
  state.rows.splice(3, 1); state.fault = {}; await page.keyboard.press('Escape'); await t.card(5).waitFor({ state: 'detached' })
  await t.context.close()
}

const png = async page => Buffer.from(await page.evaluate(() => { const c = document.createElement('canvas'); c.width = 600; c.height = 800; const x = c.getContext('2d'); x.fillStyle = '#fff'; x.fillRect(0, 0, 600, 800); return c.toDataURL().split(',')[1] }), 'base64')

/** Marks on a weak connection: what the page says about them is what the server holds. */
async function weakMarks(browser, base, viewport) {
  const t = await open(browser, base, viewport, [make(1), make(2)])
  const { page, state, drawer } = t, picture = await png(page)
  await page.route('**/annotation-source**', route => route.fulfill({ contentType: 'image/png', body: picture }))
  const editor = page.locator('.annotation-overlay, .editor-overlay').first(), canvas = editor.locator('.image-surface canvas')
  const start = async () => { await drawer.locator('.homework-thumbnail').first().click(); await editor.getByRole('button', { name: '画笔' }).and(page.locator(':enabled')).waitFor() }
  const at = async (x, y) => { const box = await canvas.boundingBox(); return [box.x + box.width * x, box.y + box.height * y] }
  const check = async (x, y) => { await editor.getByRole('button', { name: '打勾' }).click(); await page.mouse.click(...await at(x, y)) }
  const saved = async () => { await page.waitForFunction(() => /已保存|已自动保存/.test(document.querySelector('.editor-overlay, .annotation-overlay')?.innerText ?? '')) }
  await t.card(1).click(); await start()

  // A tap of the pen draws nothing, so it saves nothing.
  await editor.getByRole('button', { name: '画笔' }).click(); await page.mouse.click(...await at(.5, .5)); await page.waitForTimeout(200)
  assert.equal(state.tokens, 0); assert(await editor.getByRole('button', { name: '撤销' }).isDisabled())

  // The answer to a save is lost, though the mark is stored: undoing it takes it off the server too.
  const lose = async () => { state.fault = { annotation: 'lose' }; await check(.3, .3); await editor.getByRole('button', { name: '重试' }).waitFor(); state.fault = {} }
  await lose(); await editor.getByRole('button', { name: '撤销' }).click(); await saved()
  assert.deepEqual(JSON.parse(state.rows[0].detail.annotations[0].documentJson).marks, [])

  // Trying again is not taken for someone else's change.
  await lose()
  await check(.5, .5); await saved()
  assert.equal(await editor.getByText('已在别处修改').count(), 0)
  assert.equal(JSON.parse(state.rows[0].detail.annotations[0].documentJson).marks.length, 2)

  // Left before the answer, which then is a failure: the teacher hears of it, and nothing claims the marks are saved.
  const held = gate(); state.fault = { annotation: 'hold', until: held.promise }; await check(.7, .7)
  await editor.getByRole('button', { name: '关闭', exact: true }).first().click(); await editor.getByText('最后几处可能存不上').waitFor()
  await editor.getByRole('button', { name: /不等了/ }).click(); await editor.waitFor({ state: 'detached' })
  held.open(); await page.locator('.global-toast-text', { hasText: '第 1 张有批注没存上' }).waitFor()
  await t.comment.fill('评语'); await page.keyboard.press('Escape'); await t.dialog.getByText('第 1 张的批注可能没存全').waitFor()
  await t.dialog.getByRole('button', { name: '继续批阅' }).click(); await t.dialog.waitFor({ state: 'detached' })
  state.fault = {}; await start(); await check(.7, .7); await saved()

  // Left before an answer that then is a success: opening the picture again waits for it, so its marks are there and its token is known.
  const count = () => JSON.parse(state.rows[0].detail.annotations[0].documentJson).marks.length, before = count()
  const late = gate(); state.fault = { annotation: 'late', until: late.promise }; await check(.3, .7)
  await editor.getByRole('button', { name: '关闭', exact: true }).first().click(); await editor.getByRole('button', { name: /不等了/ }).click(); await editor.waitFor({ state: 'detached' })
  await drawer.locator('.homework-thumbnail').first().click(); await editor.waitFor(); await page.waitForTimeout(300)
  assert(await editor.getByRole('button', { name: '画笔' }).isDisabled(), 'the tools wait for the save still on its way')
  state.fault = {}; late.open(); await editor.getByRole('button', { name: '画笔' }).and(page.locator(':enabled')).waitFor()
  await check(.6, .3); await saved(); assert.equal(await editor.getByText('已在别处修改').count(), 0); assert.equal(count(), before + 2)

  // A check at the very edge stays whole on the page.
  await check(.995, .9); await saved()
  const edge = JSON.parse(state.rows[0].detail.annotations[0].documentJson).marks.at(-1); assert(edge.x + edge.size * .55 <= 1.0001, 'the check does not run off the page')

  // A long note on an enlarged page: the page follows the caret, and neither the controls nor the two buttons leave the view.
  const shell = editor.locator('.canvas-shell'), controls = editor.locator('.viewport-controls'), home = await controls.boundingBox()
  for (let i = 0; i < 6; i++) await editor.getByRole('button', { name: '放大' }).click()
  await page.waitForTimeout(300); await editor.getByRole('button', { name: '文字批注' }).or(editor.locator('.mark-tools button').nth(2)).first().click()
  const area = await shell.boundingBox(); await page.mouse.click(area.x + area.width * .6, area.y + area.height * .5)
  await editor.getByLabel('批注文字').fill('这里时态不对请改成过去式，注意从句也要跟着变，下次先圈出时间状语再动笔'); await page.waitForTimeout(300)
  assert.equal(await shell.evaluate(el => el.scrollLeft + el.scrollTop), 0); assert.deepEqual(await controls.boundingBox(), home)
  for (const name of ['取消文字批注', '添加文字批注']) {
    const button = editor.getByRole('button', { name }), box = await button.boundingBox()
    assert(box.x >= area.x && box.x + box.width <= area.x + area.width && box.y >= area.y && box.y + box.height <= area.y + area.height, `${name} is in view`)
  }
  await editor.getByRole('button', { name: '添加文字批注' }).click(); await saved()
  await editor.getByRole('button', { name: '关闭', exact: true }).first().click(); await editor.waitFor({ state: 'detached' })
  await page.keyboard.press('Escape'); await t.dialog.getByText('已自动保存').waitFor()
  await t.dialog.getByRole('button', { name: '放弃并关闭' }).click(); await drawer.waitFor({ state: 'detached' })
  await t.context.close()
}

/** A request that is never answered gives the form back, and a result shows from its head on a low screen. */
async function silence(browser, base) {
  const t = await open(browser, base, { width: 844, height: 390 }, [make(1), make(2)], true)
  const { page, state, drawer } = t
  await t.card(1).click(); await t.submit.waitFor()
  await drawer.getByRole('button', { name: /作业操作/ }).click(); await page.getByRole('menuitem', { name: /编辑/ }).click()
  const edit = page.locator('.edit-homework-drawer'); await edit.getByLabel('作业标题').fill('改了标题')
  state.fault = { silent: true }; await edit.getByRole('button', { name: '保存修改' }).click(); await edit.getByText('保存中').waitFor()
  await page.clock.fastForward(31_000); await edit.getByText('修改可能没有保存').waitFor()
  assert.equal(await edit.getByLabel('作业标题').inputValue(), '改了标题')
  state.fault = {}; await edit.getByRole('button', { name: '保存修改' }).click(); await edit.waitFor({ state: 'detached' })
  await t.comment.scrollIntoViewIfNeeded(); await t.submit.click(); await drawer.getByText('批阅完成').waitFor()
  assert.equal(await drawer.locator('.drawer-body').evaluate(el => el.scrollTop), 0, 'the result starts at its head')
  // Going back to the list hands the keyboard to the row, though it has moved.
  await page.waitForTimeout(1050); await drawer.getByRole('button', { name: '返回列表' }).click(); await drawer.waitFor({ state: 'detached' })
  await page.waitForFunction(id => document.activeElement?.dataset.homeworkId === id, idOf(1))
  await t.context.close()
}

/** Back closes what is on top and never leaves the portal while something is open. */
async function back(browser, base) {
  const t = await open(browser, base, { width: 390, height: 844 }, [make(1), make(2)])
  const { page, drawer, dialog } = t, start = await page.evaluate(() => history.length), entry = () => page.evaluate(() => history.state?.layers ?? 0)
  const at = async depth => { await page.waitForFunction(n => (history.state?.layers ?? 0) === n, depth); assert(page.url().startsWith(base)) }
  const goBack = () => page.evaluate(() => history.back())
  await t.card(1).click(); await t.submit.waitFor(); await at(1)
  await drawer.locator('.homework-thumbnail').first().click(); const editor = page.locator('.editor-overlay'); await editor.waitFor(); await at(2)
  await goBack(); await editor.waitFor({ state: 'detached' }); assert(await drawer.isVisible()); await at(1)
  await drawer.getByRole('button', { name: /作业操作/ }).click(); await at(2)
  await page.getByRole('menuitem', { name: /编辑/ }).click(); const edit = page.locator('.edit-homework-drawer'); await edit.waitFor(); await at(2)
  await goBack(); await edit.waitFor({ state: 'detached' }); await at(1)
  // With something typed it asks; back again takes the question away, not the review.
  await t.comment.fill('评语'); await goBack(); await dialog.waitFor(); await at(2)
  await goBack(); await dialog.waitFor({ state: 'detached' }); assert.equal(await t.comment.inputValue(), '评语'); await at(1)
  await goBack(); await dialog.getByRole('button', { name: '放弃并关闭' }).click(); await drawer.waitFor({ state: 'detached' }); await at(0)
  // An assignment's own picture is a layer too: only it closes.
  t.state.rows[1].attachments = [{ id: 'a', kind: 'image', imagePath: 'task.png', sortOrder: 0 }]
  await t.card(2).click(); await t.comment.fill('评语'); await drawer.getByRole('button', { name: '查看附件图片 1' }).click()
  const picture = page.locator('.image-preview-overlay'); await picture.waitFor(); await at(2)
  await goBack(); await picture.waitFor({ state: 'detached' }); await at(1); assert.equal(await dialog.count(), 0); assert.equal(await t.comment.inputValue(), '评语')
  // Escape that ends an input method's composition is not a wish to close.
  await t.comment.evaluate(el => el.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', isComposing: true, bubbles: true }))); await page.waitForTimeout(100); assert.equal(await dialog.count(), 0)
  await page.keyboard.press('Escape'); await dialog.getByRole('button', { name: '放弃并关闭' }).click(); await drawer.waitFor({ state: 'detached' }); await at(0)
  // Closed in the page, it leaves no entry behind that would swallow the next step back.
  await t.card(1).click(); await t.submit.waitFor(); await at(1); await page.keyboard.press('Escape'); await drawer.waitFor({ state: 'detached' }); await at(0)
  assert(await page.evaluate(() => history.length) <= start + 3); assert.equal(await entry(), 0)
  await t.context.close()
}

/** The edit form says why it cannot save and what became of a save, in view, wherever it is scrolled. */
async function editing(browser, base, viewport) {
  const t = await open(browser, base, viewport, [make(1), make(2)])
  const { page, state, drawer } = t
  await t.card(1).click(); await t.submit.waitFor()
  await drawer.getByRole('button', { name: /作业操作/ }).click(); await page.getByRole('menuitem', { name: /编辑/ }).click()
  const edit = page.locator('.edit-homework-drawer'), save = edit.getByRole('button', { name: '保存修改' }), title = edit.getByLabel('作业标题')
  const inView = async text => { const box = await edit.getByText(text).boundingBox(); assert(box.y >= 0 && box.y + box.height <= viewport.height, `${text} is in view`) }
  await edit.getByRole('button', { name: '添加链接' }).click(); await inView('参考链接还空着，请填写或移除'); assert(await save.isDisabled())
  await edit.getByLabel('参考链接 1', { exact: true }).fill('www.example.com'); await inView('参考链接要以 http:// 或 https:// 开头')
  await edit.getByRole('button', { name: '移除参考链接 1' }).click(); await title.fill(''); await inView('请填写作业标题')
  await title.fill('改了标题'); assert.equal(await edit.locator('.hw-edit-blocker').count(), 0)
  await edit.locator('.drawer-body').evaluate(el => { el.scrollTop = 0 })
  state.fault = { save: true }; await save.click(); await edit.getByText('修改可能没有保存').waitFor(); await inView('修改可能没有保存'); assert(await edit.getByRole('button', { name: '读取最新内容' }).isVisible())
  if (viewport.width >= 768) {
    // Selecting text and letting go outside the panel is not a press on the backdrop.
    const box = await title.boundingBox(); await page.mouse.move(box.x + 60, box.y + 10); await page.mouse.down(); await page.mouse.move(4, box.y + 10, { steps: 4 }); await page.mouse.up()
    assert(await edit.isVisible()); assert.equal(await t.dialog.count(), 0)
  }
  await t.context.close()
}

/** A press on the grade selects it, also in Safari's engine: what is typed replaces it and is what gets recorded. */
async function typing(browser, base, viewport) {
  const t = await open(browser, base, viewport, [make(1), make(2)])
  const press = locator => viewport.width < 768 ? locator.tap() : locator.click()
  await t.card(1).click(); await t.submit.waitFor(); await rested(t.page)
  for (const grade of ['95', '6', '8']) {
    await press(t.grade); await t.page.waitForTimeout(60); await t.page.keyboard.type(grade); assert.equal(await t.grade.inputValue(), grade)
    await press(t.comment)
  }
  await t.submit.click(); await t.drawer.getByText('批阅完成').waitFor(); assert.equal(t.state.writes.at(-1).gradeValue, 8)
  await t.context.close()
}

/** Another way of grading puts reviewed work back among the waiting; reviewed again, it counts so though the list cannot be read. */
async function regraded(browser, base) {
  const t = await open(browser, base, { width: 1280, height: 860 }, [make(1, { status: 3, detail: { ...make(1).detail, gradeValue: 81 } }), make(2)])
  const { page, state, drawer } = t, count = (name, n) => page.locator('.status-filter-btn').filter({ hasText: name }).getByText(n, { exact: true }).waitFor()
  await t.card(1).click(); await drawer.getByRole('button', { name: /作业操作/ }).click(); await page.getByRole('menuitem', { name: /编辑/ }).click()
  const edit = page.locator('.edit-homework-drawer')
  await edit.locator('.grading-option').first().click(); await edit.getByRole('button', { name: '保存修改' }).click(); await page.getByRole('button', { name: '确认修改' }).click()
  await edit.waitFor({ state: 'detached' }); await count('待批阅', '2')
  state.fault = { list: true }; await t.submit.click(); await drawer.getByText('还有 1 份待批阅').waitFor()
  await rested(page); await drawer.getByRole('button', { name: '返回列表' }).click(); await drawer.waitFor({ state: 'detached' })
  await count('待批阅', '1'); await count('已批阅', '1'); assert.match(await t.card(1).innerText(), /查看批阅/)
  await t.context.close()
}

/** A review whose answer was lost shows in the list once the panel is closed; one someone else reviewed meanwhile still leads on. */
async function settled(browser, base) {
  const t = await open(browser, base, { width: 844, height: 390 }, [make(1), make(2), make(3, { title: `第 3 份练习${'，含听力原文跟读与语法填空'.repeat(4)}` })])
  const { state, drawer } = t
  await t.card(1).click(); state.fault = { lost: true }; await t.submit.click(); await drawer.getByText('批阅可能没有提交').waitFor(); state.fault = {}
  await t.page.keyboard.press('Escape'); await drawer.waitFor({ state: 'detached' })
  await t.page.waitForFunction(id => /查看批阅/.test(document.querySelector(`[data-homework-id="${id}"]`)?.innerText ?? ''), idOf(1))
  await t.card(2).click(); await t.submit.waitFor()
  Object.assign(state.rows[1], { status: 3, assignmentVersion: 9 }); Object.assign(state.rows[1].detail, { gradeValue: 66, reviewComments: '同事的评语' }); await t.comment.fill('我的评语'); state.fault = { review: 'conflict' }
  await t.grade.fill('70'); await t.submit.click(); await drawer.getByRole('button', { name: '读取最新内容' }).click(); await drawer.getByText('评语“同事的评语”').waitFor(); assert.equal(await t.comment.inputValue(), '我的评语')
  await t.submit.click(); await drawer.getByText('批阅已更新').waitFor(); await drawer.getByText('下一份：第 3 份练习').waitFor()
  const tops = await drawer.locator('.drawer-footer button').evaluateAll(buttons => buttons.map(el => Math.round(el.getBoundingClientRect().top)))
  assert.equal(new Set(tops).size, 1, 'a long next title is shortened, not the buttons parted')
  // The list cannot be read again: the rows stay, the message says so, and every count agrees.
  await rested(t.page); await drawer.getByRole('button', { name: '批下一份' }).click(); await drawer.getByText('留言 3').waitFor(); await rested(t.page)
  state.fault = { list: true }; await t.submit.click(); await drawer.waitFor({ state: 'detached' }); await t.page.getByText('列表没有刷新，请重试').waitFor()
  assert.equal(await t.page.locator('nav button:visible').filter({ hasText: '作业' }).first().innerText().then(text => /\d/.test(text)), false, 'the badge counts no homework that was just reviewed')
  await t.context.close()
}

/** 待批阅 on a board longer than one page is a server page of its own; work on a later page is still offered next. */
/** With several subjects the filters stand still while another subject is read, and when it has no work. */
async function severalSubjects(browser, base, viewport) {
  const t = await open(browser, base, viewport, [make(1), make(2, { status: 1, deadline: '2026-01-05T12:00:00Z' })], undefined, [3, 1, 2])
  await t.page.getByText('1 份待批阅 · 1 份已过截止未提交').waitFor()
  const tops = () => t.page.evaluate(() => ['.board-type', '.status-filter-btn'].map(s => Math.round(document.querySelector(s).getBoundingClientRect().top)))
  const before = await tops(), held = gate(); t.state.fault = { board: held.promise }
  await t.page.locator('.subject-tag-btn').nth(1).click(); await t.card(1).waitFor({ state: 'detached' })
  assert.deepEqual(await tops(), before, 'nothing moves while the list is read')
  t.state.rows.length = 0; held.open(); t.state.fault = {}; await t.page.waitForTimeout(400)
  assert.equal(await t.page.locator('.homework-card').count(), 0); assert.deepEqual(await tops(), before, 'nor when it has nothing to say')
  await t.context.close()
}

async function longBoard(browser, base, viewport) {
  const rows = Array.from({ length: 45 }, (_, i) => make(i + 1, { status: i === 3 || i === 40 ? 2 : 3 }))
  const t = await open(browser, base, viewport, rows)
  await t.page.locator('.status-filter-btn').filter({ hasText: '待批阅' }).getByText('2', { exact: true }).waitFor()
  await t.card(4).click(); await t.submit.click()
  await t.drawer.getByText('还有 1 份待批阅').waitFor(); await rested(t.page)
  // Leaving while the next one is still looked up is final.
  const held = gate(); t.state.fault = { lookup: held.promise }
  await t.drawer.getByRole('button', { name: '批下一份' }).click(); await t.drawer.getByText('正在打开').waitFor()
  await t.drawer.getByRole('button', { name: '返回列表' }).click(); await t.drawer.waitFor({ state: 'detached' })
  held.open(); t.state.fault = {}; await t.page.waitForTimeout(400); assert.equal(await t.drawer.count(), 0, 'the drawer does not come back')
  t.state.rows[3].status = 2; await t.page.reload(); await t.page.locator('nav button:visible').filter({ hasText: '作业' }).first().click()
  await t.card(4).click(); await t.submit.click(); await t.drawer.getByText('还有 1 份待批阅').waitFor(); await rested(t.page)
  await t.drawer.getByRole('button', { name: '批下一份' }).click(); await t.drawer.getByText('留言 41').waitFor()
  // It came from another page and is the last one: nothing further is offered, though the list has not been read again.
  await rested(t.page); const slow = gate(); t.state.fault = { board: slow.promise }; await t.submit.click(); await t.drawer.waitFor({ state: 'detached' })
  slow.open(); t.state.fault = {}; t.state.rows[40].status = 2; await t.page.reload(); await t.page.locator('nav button:visible').filter({ hasText: '作业' }).first().click(); await t.card(1).waitFor()
  // A page begins at its head, and 进行中 starts from the first page.
  await t.page.getByRole('button', { name: '第 2 页' }).or(t.page.locator('.ip-pagination button, .list-pagination button').last()).first().click()
  await t.card(21).waitFor(); assert(await t.card(21).evaluate(el => el.getBoundingClientRect().top >= 0 && el.getBoundingClientRect().top < innerHeight), 'the new page starts in view')
  await t.page.locator('.status-filter-btn').filter({ hasText: '待批阅' }).click()
  await t.card(41).waitFor()
  assert.equal(await t.page.locator('.homework-card').count(), 1)
  assert.deepEqual(t.state.lists.at(-1), { status: '2', page: 1 })
  // A page that cannot be read: the pager keeps naming the one on screen, and 重试 asks for the other again.
  await t.page.locator('.status-filter-btn').filter({ hasText: '全部' }).click(); await t.card(1).waitFor()
  const pager = t.page.locator('.ip-pagination, .list-pagination').first(), second = t.page.getByRole('button', { name: '第 2 页' }).or(pager.locator('button').last()).first(), first = await pager.innerText()
  t.state.fault = { list: true }; await second.click(); await t.page.getByText('列表没有刷新，请重试').waitFor(); await t.card(1).waitFor()
  assert.equal(await pager.innerText(), first)
  t.state.fault = {}; await t.page.getByRole('button', { name: '重试列表' }).click(); await t.card(21).waitFor(); assert.notEqual(await pager.innerText(), first)
  await t.context.close()
}

;(async () => {
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const base = `http://127.0.0.1:${server.address().port}`, browser = await chromium.launch(), safari = await webkit.launch()
  try {
    await Promise.all([
      ...[[320, 640], [390, 844], [768, 1024], [1280, 860]].map(([width, height]) => flow(browser, base, { width, height })),
      interruptions(browser, base, { width: 390, height: 844 }), interruptions(browser, base, { width: 1280, height: 860 }),
      weakMarks(browser, base, { width: 390, height: 844 }), weakMarks(browser, base, { width: 1280, height: 860 }), silence(browser, base), back(browser, base), settled(browser, base), editing(browser, base, { width: 390, height: 844 }), editing(browser, base, { width: 1280, height: 860 }),
      typing(browser, base, { width: 390, height: 844 }), typing(safari, base, { width: 390, height: 844 }), typing(safari, base, { width: 1280, height: 860 }), regraded(browser, base),
      severalSubjects(browser, base, { width: 320, height: 640 }), severalSubjects(browser, base, { width: 390, height: 844 }), severalSubjects(browser, base, { width: 1280, height: 860 }),
      longBoard(browser, base, { width: 390, height: 844 }), longBoard(browser, base, { width: 1280, height: 860 }),
    ])
    assert.deepEqual(errors, []); assert.deepEqual(external, [])
    console.log('Teacher homework review: passed at 320, 390, 768 and 1280px')
  } finally { await browser.close(); await safari.close(); server.close() }
})().catch(error => { console.error(error); process.exit(1) })
