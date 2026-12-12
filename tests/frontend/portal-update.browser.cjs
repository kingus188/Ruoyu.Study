const assert = require('node:assert/strict')
const { readFileSync } = require('node:fs')
const path = require('node:path')
const { test } = require('node:test')
const { chromium } = require('playwright')
const { createFixture } = require('./login-fixture.cjs')

test('portal release discovery and safe presentation', async t => {
  const browser = await chromium.launch()
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const base = 'http://127.0.0.1:' + server.address().port
  t.after(async () => { await browser.close(); server.close() })

  for (const role of ['user', 'teacher']) {
    const prefix = role === 'teacher' ? '/teacher/' : '/'
    const dist = path.resolve(__dirname, '../../src', role + '_portal/frontend/dist')
    const { buildId } = JSON.parse(readFileSync(path.join(dist, 'version.json')))
    assert.ok(buildId)
    for (const consoleEntry of [false, true]) {
      await t.test(role + (consoleEntry ? ' console' : ' portal'), async t => {
        const page = await browser.newPage({ viewport: { width: 390, height: 844 } })
        t.after(() => page.close())
        page.setDefaultTimeout(5000)
        const banner = page.locator('.release-notice')
        const endpoint = prefix + 'version.json'
        let deployed = buildId
        if (consoleEntry) {
          await page.route('**/api/console/**', route => {
            const session = route.request().url().endsWith('/auth/session')
            const data = session ? { authenticated: true, displayName: '管理员' } : { items: [], total: 0 }
            return route.fulfill({ json: { success: true, data } })
          })
        }
        await page.route('**/version.json', route => {
          assert.equal(new URL(route.request().url()).pathname, endpoint)
          return route.fulfill({ json: { buildId: deployed } })
        })
        async function check(event) {
          const response = page.waitForResponse(r => new URL(r.url()).pathname === endpoint)
          await page.evaluate(name => window.dispatchEvent(new Event(name)), event)
          await response
          await page.waitForTimeout(800)
        }
        await page.goto(base + prefix + (consoleEntry ? 'console/index.html' : ''))
        await check('pageshow')
        assert.equal(await banner.count(), 0, 'current build')

        if (!consoleEntry) {
          await page.locator('.login-landing-btn').click()
          await page.getByLabel('账号', { exact: true }).fill('release-fixture')
          deployed = 'next-build'
          await check('vite:preloadError')
          assert.equal(await banner.count(), 0, 'active login drawer')
          await page.getByLabel('关闭登录').click()
        } else {
          await page.getByRole('navigation', { name: '管理功能' }).getByText('激励语').click()
          const input = page.getByLabel('激励语', { exact: true })
          await input.fill('未提交的草稿')
          deployed = 'next-build'
          await check('pageshow')
          assert.equal(await banner.count(), 0)
          await input.blur()
          await check('pageshow')
          assert.equal(await banner.count(), 0, 'unsaved inline draft survives blur')
          await page.locator('.cx-tab').first().click()
        }
        await banner.waitFor()
        assert.equal(await banner.locator('strong').textContent(), '发现新版本')
        assert.equal(await banner.evaluate(el => getComputedStyle(el).position), 'static')
        assert.ok(await banner.evaluate(el => el.getBoundingClientRect().width <= 360))
        await banner.getByRole('button', { name: '稍后' }).click()
        await page.reload()
        await check('pageshow')
        assert.equal(await banner.count(), 0, 'same build remains dismissed')
        deployed = 'another-build'
        await check('pageshow')
        const navigation = page.waitForEvent('domcontentloaded')
        deployed = buildId
        await banner.getByRole('button', { name: '更新' }).click()
        await navigation
        await check('pageshow')
        assert.equal(await banner.count(), 0, 'reload lands on current build')
      })
    }
  }
})

test('student worksheet upload, list scrolling and tutor defer a pending update', async t => {
  const { server } = require('./emenda-fixture.cjs').createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  t.after(() => server.close())
  const browser = await chromium.launch()
  t.after(() => browser.close())
  const page = await browser.newPage({ viewport: { width: 390, height: 640 } })
  page.setDefaultTimeout(5000)
  await page.addInitScript(() => localStorage.setItem('authToken',
    'e30.' + btoa(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 })) + '.fixture'))
  let deployed
  await page.route('**/version.json', route => route.fulfill({ json: { buildId: deployed } }))
  await page.goto('http://127.0.0.1:' + server.address().port + '/')
  const banner = page.locator('.release-notice')
  const photo = path.resolve(__dirname, '../e2e/fixtures/worksheet-review/worksheet-page-1.png')
  await page.locator('.mistake-capture input[type=file]').setInputFiles(photo)
  deployed = 'next'
  await page.evaluate(() => document.dispatchEvent(new Event('visibilitychange')))
  await page.waitForTimeout(900)
  assert.equal(await banner.count(), 0, 'worksheet draft')
  let finishUpload
  const submitted = new Promise(resolve => { finishUpload = resolve })
  await page.route('**/api/emenda/extractions*', async route => {
    if (route.request().method() === 'POST') await submitted
    await route.continue()
  })
  await page.locator('.capture-actions .submit').click()
  await page.locator('.transfer').waitFor()
  const nav = page.getByRole('navigation', { name: '底部导航' })
  await nav.getByRole('button', { name: '我的' }).click()
  await page.waitForTimeout(800)
  assert.equal(await banner.count(), 0, 'upload still pending on another tab')
  finishUpload()
  await banner.waitFor()
  await nav.getByRole('button', { name: '答疑' }).click()
  await page.locator('.ai-tutor').waitFor()
  // The tutor mounts while the release notice finishes its leave transition.
  await banner.waitFor({ state: 'detached', timeout: 1000 })
  assert.equal(await banner.count(), 0)
  await page.locator('.tutor-bar button').first().click()
  await banner.waitFor()
  await page.setViewportSize({ width: 390, height: 440 })
  await nav.getByRole('button', { name: '收录' }).click()
  const main = page.locator('.portal-view')
  await banner.getByText('稍后').click()
  await main.evaluate(el => { el.scrollTop = 250 })
  assert.ok(await main.evaluate(el => el.scrollTop > 1))
  deployed = 'next-again'
  await page.evaluate(() => window.dispatchEvent(new Event('pageshow')))
  await page.waitForTimeout(900)
  assert.equal(await banner.count(), 0, 'reading further down the list')
  await main.evaluate(el => { el.scrollTop = 0 })
  await banner.waitFor()
})

test('teacher annotation waits for both the editor and review drawer to close', async t => {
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
    detail: { imagePaths: ['worksheet.png'], submittedAt: new Date().toISOString() } }
  const photo = path.resolve(__dirname, '../e2e/fixtures/worksheet-review/worksheet-page-1.png')
  await page.route('**/api/enum-options', route => route.fulfill({ json: {
    subjects: [{ value: 2, displayName: '数学' }], grades: [], uploadStatuses: [], reviewStatuses: [],
  } }))
  await page.route('**/api/homework?*', route => route.fulfill({ json: { success: true, data: {
    items: [task], pageMeta: { totalCount: 1, totalPages: 1, page: 1, size: 20 },
  } } }))
  await page.route('**/api/homework/' + task.id, route => route.fulfill({ json: { success: true, data: task } }))
  await page.route('**/api/image?*', route => route.fulfill({ path: photo }))
  await page.route('**/annotation-source?*', route => route.fulfill({ path: photo }))
  let deployed
  await page.route('**/version.json', route => route.fulfill({ json: { buildId: deployed } }))
  await page.goto('http://127.0.0.1:' + server.address().port + '/teacher/')
  await page.locator('.rail-nav-item').filter({ hasText: '作业' }).click()
  await page.locator('.homework-card').filter({ hasText: task.title }).click()
  await page.getByRole('button', { name: '在线批改第 1 张' }).click()
  await page.locator('.editor-overlay canvas').waitFor()
  deployed = 'next'
  await page.evaluate(() => window.dispatchEvent(new Event('pageshow')))
  await page.waitForTimeout(900)
  const notice = page.locator('.release-notice')
  assert.equal(await notice.count(), 0)
  await page.locator('.editor-overlay').getByLabel('关闭', { exact: true }).click()
  await page.waitForTimeout(800)
  assert.equal(await notice.count(), 0, 'review still open')
  await page.getByLabel('关闭作业详情').click()
  await notice.waitFor()
})
