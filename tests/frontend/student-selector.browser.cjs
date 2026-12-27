// Real production builds, synthetic two-student replies and an owned loopback browser.
const assert = require('node:assert/strict')
const { chromium } = require('playwright')
const { createFixture } = require('./login-fixture.cjs')
const fixture = createFixture()
const errors = [], external = []
let browser, base, checks = 0
const check = (value, label) => { assert.ok(value, label); checks++ }
const prefix = role => role === 'user' ? '/' : `/${role}/`
const students = [
  { id: 'fixture-student', name: '验收学生甲', grade: 7, gradeName: '七年级', isDefault: true },
  { id: 'fixture-student-b', name: '验收学生乙', grade: 8, gradeName: '八年级', isDefault: false },
]
const viewports = [{ width: 1440, height: 900 }, { width: 390, height: 844 }, { width: 320, height: 568 }]

async function scenario(role, viewport, roster = students, expectedFailure) {
  const context = await browser.newContext({ viewport })
  const page = await context.newPage()
  const defaults = []
  page.on('pageerror', error => errors.push(error.message))
  page.on('console', message => {
    if (message.type() !== 'error') return
    if (expectedFailure && expectedFailure.test(message.location().url) && message.text().startsWith('Failed to load resource')) return
    errors.push(message.text())
  })
  page.on('request', request => { if (!request.url().startsWith(base) && !/^(data:|blob:)/.test(request.url())) external.push(request.url()) })
  await page.route(/\/api\/auth\/(me|password-login|sms-login)$/, async route => {
    const response = await route.fetch()
    await route.fulfill({ response, json: { ...(await response.json()), students: roster, hasStudent: !!roster.length } })
  })
  await page.route('**/api/student/set-default', async route => {
    defaults.push(JSON.parse(route.request().postData() || '{}'))
    await route.fulfill({ json: { success: true } })
  })
  await page.goto(base + prefix(role))
  await page.locator('.login-landing-btn').click()
  await page.getByLabel('账号', { exact: true }).fill('fixture-account')
  await page.getByLabel('密码', { exact: true }).fill('fixture-only')
  await page.locator('.submit-btn').click()
  await (roster.length ? page.locator('.student-switch') : page.getByRole('button', { name: '我的', exact: true })).waitFor()
  return { context, page, defaults }
}

async function open(page) {
  const trigger = page.locator('.student-switch')
  await trigger.click()
  const dialog = page.getByRole('dialog', { name: '切换学生' })
  await dialog.waitFor()
  const dialogId = await dialog.getAttribute('id')
  check(dialogId && await trigger.getAttribute('aria-expanded') === 'true'
    && await trigger.getAttribute('aria-controls') === dialogId, 'the expanded switch points to the open dialog')
}

async function checkSearch(role, viewport) {
  const roster = [...students, ...Array.from({ length: 10 }, (_, i) => ({
    id: 'extra-' + i, name: '测试学生' + i, gradeName: '九年级',
    school: i === 9 ? '北京市海淀区实验中学国际交流部春季英语项目班' : undefined,
  }))]
  const { context, page, defaults } = await scenario(role, viewport, roster)
  try {
    await open(page)
    const field = page.getByRole('searchbox', { name: '搜索学生姓名' })
    const confirm = page.locator('.confirm-btn')
    const rows = page.locator('.student-card')
    if (viewport.width === 320) {
      await field.focus()
      await page.evaluate(() => {
        Object.defineProperty(visualViewport, 'height', { configurable: true, value: 336 })
        visualViewport.dispatchEvent(new Event('resize'))
      })
      const footer = await confirm.boundingBox()
      check(footer.y + footer.height <= 336, 'confirm stays above the simulated keyboard')
      check((await page.locator('.student-list').boundingBox()).height >= 72, 'a result fits above the keyboard')
    }
    if (viewport.width === 390) {
      await field.fill('测试')
      for (let i = 0; i < 5; i++) await page.keyboard.press('ArrowDown')
      await page.setViewportSize({ width: 390, height: 455 })
      await page.waitForFunction(() => document.querySelector('.student-menu.compact'))
      check(await rows.nth(4).evaluate(el => {
        const row = el.getBoundingClientRect(), list = el.parentElement.getBoundingClientRect()
        return document.activeElement === el && row.top >= list.top - 1 && row.bottom <= list.bottom + 1
      }), 'resizing keeps the focused result visible before selection')
      await page.keyboard.press('End')
      await page.keyboard.press('Space')
      check(await rows.last().evaluate(el => {
        const row = el.getBoundingClientRect(), list = el.parentElement.getBoundingClientRect()
        return document.activeElement === el && row.bottom <= list.bottom + 1
      }), 'a wrapping summary does not obscure the selected row')
      await page.keyboard.press('Tab')
      await page.keyboard.press('Tab')
      check(await confirm.evaluate(el => {
        const style = getComputedStyle(el)
        return el.matches(':focus-visible') && style.outlineStyle !== 'none' && parseFloat(style.outlineOffset) > 0
      }), 'the primary action has a visible outer focus ring')
      await page.keyboard.press('Escape')
      await page.setViewportSize(viewport)
      await open(page)
    }
    await field.fill(' 学生9 ')
    check(await rows.count() === 1 && await confirm.isDisabled(), 'a filtered-out selection cannot be confirmed')
    check(await rows.locator('mark').innerText() === '学生9' && await rows.locator('.student-name').innerText() === '测试学生9', 'the matching fragment is highlighted in the original name')
    await rows.click()
    check(await confirm.isEnabled() && await page.locator('.secondary-btn').isVisible(), 'both actions target the visible choice')
    const pending = page.locator('#pending-student')
    check(await pending.innerText() === '测试学生9', 'confirmation identifies the pending student')
    if (viewport.width === 390) {
      await page.setViewportSize({ width: 390, height: 310 })
      await field.fill('测试')
      await page.waitForFunction(() => document.querySelector('.student-menu.short'))
      check(await pending.isVisible() && await rows.filter({ hasText: '测试学生9' }).evaluate(el => {
        const row = el.getBoundingClientRect(), list = el.parentElement.getBoundingClientRect()
        return row.top >= list.top - 1 && row.bottom <= list.bottom + 1
      }), 'broadening the query on a short screen keeps the pending student visible')
      await page.setViewportSize(viewport)
    }
    await field.fill('无匹配')
    check(await rows.count() === 0 && await page.getByText('未找到匹配的学生').isVisible(), 'empty search feedback')
    check(await confirm.isDisabled() && await pending.count() === 0 && await page.locator('.secondary-btn').count() === 0, 'hidden choice is absent from the footer')
    await page.getByRole('button', { name: '查看全部学生' }).click()
    check(await field.inputValue() === '' && await pending.innerText() === '测试学生9', 'showing the roster restores the pending name')
    check(await field.evaluate(el => el === document.activeElement), 'showing the roster returns focus to search')
    await field.fill('学生甲')
    await page.getByRole('button', { name: '清空搜索' }).click()
    check(await field.evaluate(el => el === document.activeElement), 'clear returns focus to the search field')
    check(await rows.count() === roster.length && await confirm.isEnabled(), 'clear restores the pending choice')
    await page.getByRole('button', { name: '确认选择', exact: true }).click()
    await page.locator('.student-switch').filter({ hasText: '测试学生9' }).waitFor()
    await open(page)
    check(await field.inputValue() === '' && defaults.length === 0, 'reopening resets search and keeps the default')
    check(await page.locator('.student-card.active').evaluate(el => {
      const row = el.getBoundingClientRect(), list = el.parentElement.getBoundingClientRect()
      return row.top >= list.top - 1 && row.bottom <= list.bottom + 1
    }), 'reopening reveals the current student at the end of the roster')
    await field.fill('测试')
    await page.keyboard.press('Escape')
    await page.locator('.student-menu').waitFor({ state: 'detached' })
    await open(page)
    check(await field.inputValue() === '', 'dismissal discards an unfinished search')
    await page.keyboard.press('Escape')
    await page.locator('.student-menu').waitFor({ state: 'detached' })
    await page.getByRole('button', { name: '我的', exact: true }).click()
    const profile = page.locator('.profile-panel')
    const cards = profile.locator('.student-card')
    const toggle = profile.locator('.profile-expand')
    await toggle.waitFor()
    check(await cards.count() === 4 && await toggle.getAttribute('aria-expanded') === 'false', 'a long profile list starts collapsed')
    check(await profile.locator('[aria-current="true"]').innerText().then(text => text.includes('测试学生9')), 'the preview includes the active student even at the end of the list')
    check(await profile.locator('.profile-count').innerText() === String(roster.length), 'the heading shows the full count')
    await toggle.press('Enter')
    check(await cards.count() === roster.length && await toggle.getAttribute('aria-expanded') === 'true', 'all linked students are available')
    await profile.getByRole('button', { name: '切换到测试学生8' }).click()
    await toggle.click()
    check(await cards.count() === 4 && await profile.locator('[aria-current="true"]').innerText().then(text => text.includes('测试学生8')), 'collapsing retains the new selection')
    check(await profile.locator('.student-default').count() === 1 && !defaults.length, 'switching keeps the original default')
    check(await profile.evaluate(el => el.scrollWidth <= el.clientWidth), 'profile fits its container')
    await profile.getByRole('button', { name: '更换当前学生' }).click()
    await field.waitFor()
  } finally { await context.close() }
}

async function checkSave(role) {
  const roster = [...students, ...Array.from({ length: 50 }, (_, i) => ({
    id: 'student-' + i, name: '陈雨桐', gradeName: i === 49 ? '九年级' : '八年级',
  }))]
  const { context, page, defaults } = await scenario(role, viewports[1], roster)
  try {
    await open(page)
    const search = page.getByRole('searchbox')
    await search.fill('陈')
    await search.press('ArrowDown')
    await page.keyboard.press('ArrowDown')
    for (const key of ['Tab', 'Tab', 'Tab', 'Shift+Tab']) {
      await page.keyboard.press(key)
      check(await page.locator('.student-menu :focus').count() === 1, 'unselected search results keep focus inside the dialog')
    }
    await search.press('ArrowDown')
    await page.keyboard.press('End')
    await page.keyboard.press('Space')
    const summary = page.locator('#student-summary')
    check((await summary.innerText()).includes('九年级'), 'the pending name includes the grade before confirmation')
    const save = page.locator('.secondary-btn')
    let release
    const gate = new Promise(resolve => { release = resolve })
    let attempts = 0
    await page.route('**/api/student/set-default', async route => {
      attempts++
      await gate
      await route.fulfill({ json: { success: false } })
    }, { times: 1 })
    await save.click()
    check(await search.isDisabled(), 'saving disables the search field')
    await search.click({ force: true })
    await page.keyboard.press('Shift+Tab')
    check(await save.evaluate(el => el === document.activeElement), 'focus cannot move to a background action during a write')
    await page.keyboard.press('Enter')
    await page.keyboard.press('Escape')
    check(await save.getAttribute('aria-disabled') === 'true' && await page.locator('.confirm-btn').isDisabled(),
      'the pending write cannot be duplicated or mistaken for success')
    release()
    await page.locator('.student-menu [role=alert]').waitFor()
    check(attempts === 1 && defaults.length === 0 && await search.inputValue() === '陈', 'failure preserves the query without duplicate requests')
    check((await page.locator('.student-switch').innerText()).includes(students[0].name), 'a failed save keeps the active student')
    check((await summary.innerText()).includes('九年级') && await save.isEnabled(), 'the same candidate can be retried')
    await save.click()
    await page.locator('.student-menu').waitFor({ state: 'detached' })
    check(defaults.length === 1 && defaults[0].studentId === 'student-49', 'retry uses the selected id even for duplicate names')
    check((await page.locator('.global-toast-live').innerText()).includes('九年级'), 'success announces the new student and grade')
    await open(page)
    check((await page.locator('.student-card.active .student-default').count()) === 1, 'the saved student is current and default')
    await search.fill('学生乙')
    await page.locator('.student-card').click()
    await page.route('**/api/student/set-default', route => route.fulfill({ status: 200, body: 'invalid' }), { times: 1 })
    await save.click()
    await page.locator('.student-menu [role=alert]').waitFor()
    await page.locator('.confirm-btn').click()
    await open(page)
    check((await page.locator('.student-card.active').innerText()).includes(students[1].name)
      && (await page.locator('.student-card').first().innerText()).includes('九年级'), 'switching after failure preserves the previous default')
  } finally { await context.close() }
}

async function checkExpired(role) {
  const { context, page } = await scenario(role, viewports[1], students, /\/api\/(auth\/refresh|student\/set-default)$/)
  try {
    const reject = route => route.fulfill({ status: 401, json: { success: false } })
    await page.route('**/api/student/set-default', reject)
    await page.route('**/api/auth/refresh', reject)
    await page.getByRole('button', { name: '我的', exact: true }).click()
    await page.locator('.profile-current-switch').click()
    await page.locator('.student-menu .student-card').nth(1).click()
    await page.locator('.secondary-btn').click()
    await page.locator('.login-landing-btn').waitFor()
    check(!await page.locator('.student-menu, .student-switch, .global-toast').count(), 'expired session hides student information')
  } finally { await context.close() }
}

async function checkEmptyRoster() {
  const { page, context } = await scenario('teacher', viewports[1], [])
  try {
    await page.locator('.empty-title').filter({ hasText: '暂无可选学生' }).waitFor()
    await page.getByRole('button', { name: '作业', exact: true }).click()
    await page.getByRole('heading', { name: '作业与批阅' }).waitFor()
    check(!await page.getByRole('button', { name: '新建任务' }).count(), 'no task creation without a student')
    await page.getByRole('button', { name: '如何关联' }).click()
    await page.getByRole('dialog', { name: '如何关联学生' }).waitFor()
    await page.route('**/api/auth/me', async route => {
      const response = await route.fetch()
      await route.fulfill({ response, json: { ...(await response.json()), students, hasStudent: true } })
    })
    await page.getByRole('button', { name: '刷新页面' }).click()
    await page.locator('.student-switch').waitFor()
    check(!await page.locator('.student-menu').count(), 'reloading restores an available roster')
  } finally { await context.close() }
}

async function checkRestoration(order) {
  const renamed = order === 'rename'
  const searchable = renamed || ['removed', 'unlinked', 'shrink'].includes(order)
  const roster = searchable ? [...students, ...Array.from({ length: 4 }, (_, i) => ({
    name: '学生' + i, id: 'student-' + i,
  }))] : students
  const { context, page } = await scenario('teacher', viewports[1], roster, /\/api\/auth\/me$/)
  let resume, complete
  const refresh = new Promise(resolve => { resume = resolve })
  const save = new Promise(resolve => { complete = resolve })
  try {
    const fresh = roster.filter(s => !['removed', 'unlinked'].includes(order) || s.id !== students[1].id)
      .map(student => ({
        ...student,
        name: renamed && student.id === students[1].id ? '新姓名' : student.name + '新',
        isDefault: ['untouched', 'already', 'twice', 'account'].includes(order) ? !student.isDefault : student.isDefault,
      }))
    if (order === 'shrink') fresh.pop()
    if (order === 'empty') fresh.length = 0
    await page.route('**/api/auth/me', async route => {
      const response = await route.fetch()
      await refresh
      const data = await response.json()
      if (order === 'account') data.userInfo.userId = 'another-teacher'
      await route.fulfill({ response, json: { ...data, students: fresh, hasStudent: !!fresh.length } })
    })
    await page.route('**/api/student/set-default', async route => {
      await save
      await route.fulfill({ json: { success: order !== 'already' } })
    })
    await page.reload({ waitUntil: 'domcontentloaded' })
    await open(page)
    if (order === 'shrink') {
      const search = page.getByRole('searchbox')
      await search.fill('乙')
      resume()
      await page.locator('.student-card').filter({ hasText: '乙新' }).waitFor()
      check(await search.inputValue() === '乙' && await search.evaluate(el => el === document.activeElement),
        'refreshing a filtered list to five students retains input and focus')
      await page.keyboard.press('ArrowDown')
      check(await page.locator('.student-card:focus').count() === 1, 'keyboard selection still works after refresh')
      return
    }
    if (order === 'untouched') {
      resume()
      await page.locator('.student-switch').filter({ hasText: '乙新' }).waitFor()
      check(!await page.locator('.secondary-btn').count() && (await page.locator('.confirm-btn').innerText()) === '完成',
        'a refreshed default never turns Done into a write action')
      return
    }
    if (searchable) {
      await page.getByRole('searchbox').fill('乙')
      await page.locator('.student-menu .student-card').click()
    } else await page.locator('.student-card').nth(1).click()
    const plain = ['switch', 'unlinked', 'empty'].includes(order)
    await page.locator(plain ? '.confirm-btn' : '.secondary-btn').click()
    if (order === 'empty') {
      resume()
      const warning = await page.locator('.global-toast.warning').innerText()
      check(warning.includes('刷新页面') && !warning.includes('已不在名单'), 'an empty response does not assert unlinking')
      check(!await page.locator('.student-switch').count(), 'unavailable students cannot be selected from cache')
      return
    }
    if (order === 'account') {
      resume()
      await page.locator('.student-switch').filter({ hasText: '乙新' }).waitFor()
      await open(page)
      check(await page.locator('.confirm-btn').isEnabled(), 'a different account starts with an unlocked dialog')
      const response = page.waitForResponse('**/api/student/set-default')
      complete()
      await (await response).finished()
      await page.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve))))
      check(await page.locator('.student-menu').isVisible() && !await page.locator('.global-toast').count(),
        'an earlier account cannot close or announce a choice in the new dialog')
      return
    }
    if (order === 'already') {
      resume()
      await page.locator('.student-switch').filter({ hasText: '乙新' }).waitFor()
      complete()
      await page.locator('.student-menu').waitFor({ state: 'detached' })
      check((await page.locator('.global-toast').innerText()).includes('当前默认学生')
        && await page.locator('.student-switch:focus').count(), 'an already confirmed default needs no retry and restores focus')
      return
    }
    if (searchable) {
      resume()
      await page.locator('.student-switch').filter({ hasText: '甲新' }).waitFor()
      complete()
      if (order === 'unlinked') {
        const warning = await page.locator('.global-toast.warning').innerText()
        check(warning.includes('已不在名单') && warning.includes('甲新'), 'link removal names the new active student')
        return
      }
      if (order === 'removed') {
        await page.locator('.save-error').waitFor()
        check(!await page.locator('.student-card.active').count(), 'a removed student cannot be selected')
        return
      }
      await page.locator('.student-menu').waitFor({ state: 'detached' })
      check((await page.locator('.student-switch').innerText()).includes('新姓名'), 'submitted ID survives a rename outside the filter')
      return
    }
    if (order === 'refresh-first') {
      resume()
      await page.locator('.student-card.active').filter({ hasText: '乙新' }).waitFor()
    }
    complete()
    await page.locator('.student-menu').waitFor({ state: 'detached' })
    if (order === 'twice') {
      await open(page)
      await page.locator('.student-card').filter({ hasText: '学生甲' }).click()
      await page.locator('.secondary-btn').click()
      await page.locator('.student-menu').waitFor({ state: 'detached' })
      resume()
      await page.locator('.student-switch').filter({ hasText: '新' }).waitFor()
      await open(page)
      check((await page.locator('.student-card.active').innerText()).includes('甲新')
        && await page.locator('.student-card.active .student-default').count() === 1, 'saving the original default again beats a late refresh')
      return
    }
    resume()
    await page.locator('.student-switch').filter({ hasText: '新' }).waitFor()
    check((await page.locator('.student-switch').innerText()).includes('乙新'), 'fresh roster retains the chosen student')
    await page.locator('.global-toast').filter({ hasText: /乙 ·/ }).waitFor({ state: 'detached', timeout: 1200 })
    check(!(await page.locator('.global-toast-live').textContent()).includes('乙 ·'), 'renaming clears the old announcement')
    if (order !== 'switch') {
      await page.route('**/api/auth/me', route => route.fulfill({ status: 503, json: { success: false } }))
      await page.reload({ waitUntil: 'domcontentloaded' })
      await open(page)
      check((await page.locator('.student-card.active').innerText()).includes('乙新')
        && await page.locator('.student-card.active .student-default').count() === 1, 'cached roster restores the saved default')
    }
  } finally {
    resume()
    complete()
    await context.close()
  }
}

async function checkRenewalDeadline(role) {
  const { page, context } = await scenario(role, viewports[1], students, /\/api\/student\/set-default$/)
  let release
  const renewal = new Promise(resolve => { release = resolve })
  try {
    await page.clock.install()
    await page.route('**/api/student/set-default', route => route.fulfill({ status: 401, json: {} }))
    await page.route('**/api/auth/refresh', async route => {
      await renewal
      await route.fulfill({ json: { success: false } })
    })
    await open(page)
    await page.locator('.student-card').nth(1).click()
    const pending = page.waitForRequest('**/api/auth/refresh')
    await page.locator('.secondary-btn').click()
    await pending
    await page.clock.fastForward(10001)
    check(await page.locator('.save-error').isVisible(), 'the save deadline includes shared renewal')
    await page.keyboard.press('Escape')
    check(!await page.locator('.student-menu').count(), 'timeout allows dismissal')
  } finally {
    release()
    await context.close()
  }
}

async function checkIdentity(role) {
  const roster = [{ ...students[0], name: '𠮷子涵' }, students[1], ...['1abbbccc', '2abbbccc', '2abbbccb', '3abbbccc'].map(id => ({
    id: 'fixture-' + id, name: '陈雨桐', gradeName: '八年级',
  }))]
  const { context, page } = await scenario(role, viewports[1], roster)
  try {
    await open(page)
    const search = page.getByRole('searchbox')
    await search.fill('陈')
    const rows = page.locator('.student-menu .student-card')
    check(new Set(await rows.allInnerTexts()).size === 4, 'even colliding ID suffixes are distinguishable')
    await rows.nth(1).click()
    check((await page.locator('#student-summary').innerText()).includes('…2abbbccc'), 'the short identifier is visible before switching')
    await page.locator('.confirm-btn').click()
    check((await page.locator('.student-switch').innerText()).includes('…2abbbccc'), 'the top bar reflects the same student')
    check(await page.locator('.student-copy small').evaluate(el => el.scrollWidth <= el.clientWidth && el.scrollHeight <= el.clientHeight),
      'the top bar keeps the entire distinguishing suffix visible')
    await page.getByRole('button', { name: '我的', exact: true }).click()
    const profile = page.locator('.profile-panel')
    await profile.locator('.profile-expand').click()
    check((await profile.locator('.student-initial').allInnerTexts()).includes('𠮷'), 'avatar keeps the entire Han character')
    const quick = profile.getByRole('button', { name: /切换到陈雨桐.*…1abbbccc/ })
    await quick.press('Enter')
    await page.locator('.global-toast-live').filter({ hasText: '…1abbbccc' }).waitFor({ state: 'attached' })
    check(await profile.locator('[aria-current="true"]').evaluate(el => el === document.activeElement),
      'quick switching replaces the previous announcement and keeps focus on the selected card')
    await page.locator('.profile-current-switch').click()
    await page.setViewportSize({ width: 844, height: 200 })
    await search.fill('陈')
    check((await page.locator('.student-list').boundingBox()).height >= 60, 'one row remains usable in a short landscape viewport')
    await rows.first().click()
    await page.locator('.confirm-btn').click()
    await page.locator('.student-menu').waitFor({ state: 'detached' })
  } finally { await context.close() }
}

(async () => {
  await new Promise(resolve => fixture.server.listen(0, '127.0.0.1', resolve))
  base = `http://127.0.0.1:${fixture.server.address().port}`
  browser = await chromium.launch({ headless: true })
  for (const role of ['user', 'teacher']) {
    await checkRenewalDeadline(role)
    await checkExpired(role)
    await checkSave(role)
    await checkIdentity(role)
    for (const viewport of viewports) await checkSearch(role, viewport)
    for (const viewport of viewports) {
      const label = `${role} ${viewport.width}x${viewport.height}`
      const { context, page, defaults } = await scenario(role, viewport)
      try {
        await open(page)
        const panel = page.locator('.student-menu')
        check(await panel.getByRole('searchbox').count() === 0, 'short rosters need no search field')
        const box = await panel.boundingBox()
        if (viewport.width === 1440) {
          await page.evaluate(() => { document.documentElement.dataset.skin = 'mingchuang' })
          check(await page.locator('.student-copy small').evaluate(el => getComputedStyle(el).opacity === '1'),
            'desktop grade and identity labels retain full contrast')
          await page.evaluate(() => { document.documentElement.dataset.skin = 'paper' })
        }
        const trigger = await page.locator('.student-switch').boundingBox()
        if (viewport.width >= 1024) {
          check(box.y >= trigger.y + trigger.height && box.y - (trigger.y + trigger.height) <= 16 && Math.abs(box.x - trigger.x) <= 1, `${label}: popover sits below the student switch`)
          check(await page.locator('.student-menu-overlay').evaluate(el => getComputedStyle(el).backgroundColor === 'rgba(0, 0, 0, 0)'), `${label}: desktop popover keeps the page visible`)
        } else {
          check(Math.abs(box.y + box.height - viewport.height) <= 1 && box.width === viewport.width, `${label}: bottom sheet spans the viewport`)
        }
        check(box.y >= 0 && box.y + box.height <= viewport.height, `${label}: panel stays within the viewport`)
        check(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), `${label}: no horizontal overflow`)
        check(await page.evaluate(() => document.body.style.overflow === 'hidden'), `${label}: background scroll is locked`)
        const current = page.locator('.student-card').filter({ hasText: '验收学生甲' })
        check(await current.getAttribute('aria-pressed') === 'true' && await current.locator('.student-tag--current').count() === 1, `${label}: current student is selected and marked`)
        check(await page.locator('.secondary-btn').count() === 0, `${label}: current default student hides set default`)

        await page.keyboard.press('Shift+Tab')
        check(await page.evaluate(() => document.activeElement?.classList.contains('confirm-btn')), `${label}: focus wraps inside the panel`)
        await page.keyboard.press('Escape')
        await panel.waitFor({ state: 'detached' })
        check(await page.evaluate(() => document.activeElement?.classList.contains('student-switch') && document.body.style.overflow === ''), `${label}: Escape restores focus and scrolling`)
        check(await page.locator('.student-switch').getAttribute('aria-expanded') === 'false', `${label}: the switch reports dismissal`)

        await open(page)
        await page.mouse.click(viewport.width - 4, viewport.width >= 1024 ? viewport.height - 4 : 4)
        await panel.waitFor({ state: 'detached' })
        check(true, `${label}: outside click closes`)

        await open(page)
        await page.locator('.student-card').filter({ hasText: '验收学生乙' }).click()
        check(await page.locator('.student-card').filter({ hasText: '验收学生乙' }).getAttribute('aria-pressed') === 'true', `${label}: selection moves before confirmation`)
        check(await page.locator('.student-switch').innerText().then(text => text.includes('验收学生甲')), `${label}: selection alone does not switch`)
        if (viewport.width === 1440) {
          await page.locator('.secondary-btn').click()
          await panel.waitFor({ state: 'detached' })
          check(defaults.some(body => body.studentId === 'fixture-student-b'), `${label}: set default persists the chosen student`)
        } else {
          await page.locator('.confirm-btn').click()
          await panel.waitFor({ state: 'detached' })
        }
        await page.locator('.student-switch').filter({ hasText: '验收学生乙' }).waitFor()
        check(true, `${label}: confirmation switches the student`)
      } finally { await context.close() }
    }
  }
  await checkEmptyRoster()
  for (const order of ['account', 'empty', 'switch', 'refresh-first', 'save-first', 'untouched', 'rename', 'removed', 'already', 'unlinked', 'twice', 'shrink']) await checkRestoration(order)
  check(errors.length === 0, `no runtime or console errors: ${errors.join('; ')}`)
  check(external.length === 0, 'no external requests')
  console.log(JSON.stringify({ checks, cases: 33, errors, external }, null, 2))
})().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => {
  if (browser) await browser.close()
  await new Promise(resolve => fixture.server.close(resolve))
})
