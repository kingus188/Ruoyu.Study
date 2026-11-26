// Actual student production build and local synthetic API; no external services or credentials.
const assert = require('node:assert/strict')
const path = require('node:path')
const { spawn } = require('node:child_process')
const { chromium } = require('playwright')
const root = path.resolve(__dirname, '../..')
let fixture, browser

async function checkPhotoTask(page, width) {
  const started = Date.now()
  const rows = [
    { id: 'ready', fileName: 'Unit 4 · 自然与科学.jpg', state: 'ready', remaining: 12, startedAt: new Date(started - 76000).toISOString() },
  ]
  let removedId
  let uploads = 0
  const candidates = [
    { key: 0, word: 'observe', meaning: '观察', partOfSpeech: 'v.', state: 'new', meanings: [] },
    { key: 1, word: 'curiosity', meaning: '好奇心', partOfSpeech: 'n.', state: 'new', meanings: [] },
  ]
  const photo = '**/api/vocabulary/notebook/photo**'
  await page.route(photo, async route => {
    const request = route.request(), url = new URL(request.url()), id = url.searchParams.get('importId')
    if (url.pathname.endsWith('/tasks')) return route.fulfill({ json: { success: true, data: { items: rows } } })
    if (request.method() === 'POST' && url.pathname.endsWith('/confirm')) {
      const index = rows.findIndex(row => url.pathname.endsWith('/' + row.id + '/confirm'))
      assert.notEqual(index, -1)
      const [finished] = rows.splice(index, 1)
      removedId = finished.id
      return route.fulfill({ json: { success: true, data: { ...finished, state: 'adding', version: 1 } } })
    }
    if (removedId && id === removedId) return route.fulfill({ status: 410, json: {
      success: false, code: 'PHOTO_TASK_REMOVED', message: '已加入 2 个词条，任务已移除。' } })
    if (request.method() === 'PUT') {
      uploads++
      rows.unshift({ id, fileName: uploads === 1 ? '英语课本第六课.jpg' : '复习卡片.png', version: 0, state: 'recognizing', added: 0, failed: 0,
        startedAt: new Date(started - 18000).toISOString() })
    }
    return route.fulfill({ json: { success: true, data: rows.find(row => row.id === id) ?? null } })
  })
  try {
    const open = page.getByRole('button', { name: /^拍照加词/ })
    const dialog = page.getByRole('dialog', { name: '拍照加词' })
    const capture = async state => {
      assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
      if (process.env.VOCABULARY_SCREENSHOTS) {
        await page.evaluate(() => document.fonts.ready)
        await page.screenshot({ path: path.join(process.env.VOCABULARY_SCREENSHOTS, `photo-${width}-${state}.png`) })
      }
    }
    await open.click()
    await dialog.getByLabel('拍照导入单词表').waitFor()
    await dialog.getByText('Unit 4 · 自然与科学.jpg').waitFor()
    await dialog.getByLabel('拍照导入单词表').setInputFiles({ name: 'words.png', mimeType: 'image/png',
      buffer: Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jC04AAAAASUVORK5CYII=', 'base64') })
    await dialog.getByText('可以离开此页，回来后查看识别结果。').waitFor()
    await dialog.getByRole('button', { name: '关闭拍照加词' }).click()
    await page.getByRole('button', { name: '作业', exact: true }).click()
    await page.getByRole('button', { name: '日常', exact: true }).click()
    await page.getByRole('tab', { name: '学习计划', exact: true }).click()
    await open.click()
    await dialog.getByText('英语课本第六课.jpg', { exact: true }).waitFor()
    await capture('tasks')
    await dialog.getByRole('button', { name: /英语课本第六课/ }).click()
    await dialog.getByText(/已等待.*秒/).waitFor()
    rows[0] = { ...rows[0], state: 'ready', remaining: 2, candidates }
    await dialog.getByRole('button', { name: '加入 2 个' }).waitFor()
    await capture('preview')
    await page.keyboard.press('Escape')
    await dialog.waitFor({ state: 'hidden' })
    await open.click()
    await dialog.getByRole('button', { name: /英语课本第六课/ }).click()
    await dialog.getByRole('button', { name: '加入 2 个' }).waitFor()
    assert.equal(uploads, 1)
    const firstId = rows[0].id
    await dialog.getByRole('button', { name: /任务列表/ }).click()
    await dialog.getByLabel('拍照导入单词表').setInputFiles({ name: '复习卡片.png', mimeType: 'image/png',
      buffer: Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jC04AAAAASUVORK5CYII=', 'base64') })
    await dialog.getByText('可以离开此页，回来后查看识别结果。').waitFor()
    assert.equal(uploads, 2)
    assert.notEqual(firstId, rows[0].id)
    await dialog.getByRole('button', { name: /任务列表/ }).click()
    await dialog.getByRole('button', { name: /复习卡片.*识别中/ }).waitFor()
    await dialog.getByRole('button', { name: /英语课本第六课.*待确认/ }).click()
    await dialog.getByRole('button', { name: '加入 2 个' }).waitFor()
    await dialog.getByRole('button', { name: '加入 2 个' }).click()
    await dialog.getByText('已加入 2 个词条，任务已移除。').waitFor()
    await dialog.getByRole('button', { name: /复习卡片.*识别中/ }).waitFor()
    assert.equal(await dialog.getByRole('button', { name: /英语课本第六课/ }).count(), 0)
    await capture('removed')
  } finally { await page.unroute(photo) }
}

async function main() {
  fixture = spawn(process.execPath, ['tests/frontend/vocabulary-fixture.cjs'], { cwd: root, stdio: ['ignore', 'pipe', 'inherit'] })
  const base = await new Promise((resolve, reject) => {
    fixture.stdout.on('data', chunk => { const match = String(chunk).match(/http:\/\/127\.0\.0\.1:\d+/); if (match) resolve(match[0]) })
    fixture.once('exit', code => reject(new Error(`Fixture exited ${code}`)))
  })
  browser = await chromium.launch({ headless: true })
  for (const width of [390, 1280]) {
    await fetch(base + '/__control', { method: 'POST', body: JSON.stringify({ reset: true, largeNotebook: true }) })
    const page = await browser.newPage({ viewport: { width, height: width === 390 ? 844 : 900 }, isMobile: width === 390, hasTouch: width === 390 })
    const errors = [], external = []
    page.on('pageerror', error => errors.push(error.message))
    page.on('request', request => { if (!request.url().startsWith(base) && !/^(blob:|data:)/.test(request.url())) external.push(request.url()) })
    await page.addInitScript(() => {
      const token = `eyJhbGciOiJub25lIn0.${btoa(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 }))}.fixture`
      const students = [{ id: '11111111-1111-1111-1111-111111111111', name: 'Routine learner', isDefault: true }]
      localStorage.setItem('authToken', token)
      localStorage.setItem('userData', JSON.stringify({ userInfo: { userId: 'fixture-account', username: 'fixture-account' }, students, hasStudent: true }))
      localStorage.setItem('lastSelectedStudentId', students[0].id)
    })
    await page.goto(base)
    await page.getByRole('button', { name: '日常', exact: true }).click()
    await page.getByText('还没有背单词计划。可以先复习到期词，也可以在「学习计划」设置词书。', { exact: true }).waitFor()
    await page.getByRole('tab', { name: '学习计划', exact: true }).click()
    await page.getByText('选择词书和单元，开始日常背单词。', { exact: true }).waitFor()
    await page.getByRole('button', { name: '选择词书', exact: true }).click()
    assert.equal(await page.getByText('暂不学习新词', { exact: false }).count(), 0)
    assert.equal(await page.getByRole('button', { name: '结束计划', exact: true }).count(), 0)
    assert.equal(await page.getByRole('button', { name: '保存教材', exact: true }).isDisabled(), true)
    await page.getByRole('button', { name: '验收词书甲', exact: true }).click()
    await page.getByRole('button', { name: '调整单元', exact: true }).click()
    await page.getByText('问候', { exact: true }).click()
    await page.getByRole('button', { name: '调整词数', exact: true }).click()
    await page.getByRole('button', { name: '50', exact: true }).click()
    assert.equal(await page.getByRole('spinbutton', { name: '每日总词数' }).inputValue(), '50')
    await page.getByText('新词 25 个，复习 25 个', { exact: true }).waitFor()
    if (width === 390 && process.env.VOCABULARY_SCREENSHOTS) {
      await page.locator('.plan-count').screenshot({ path: path.join(process.env.VOCABULARY_SCREENSHOTS, 'daily-setting.png') })
    }
    await page.getByRole('button', { name: '确定词数', exact: true }).click()
    const saved = page.waitForResponse(response => response.request().method() === 'POST' && response.url().includes('/plans'))
    await page.getByRole('button', { name: '保存教材', exact: true }).click()
    assert.equal((await saved).status(), 200)
    await page.getByText('计划已创建', { exact: true }).waitFor()
    await page.getByRole('button', { name: '调整范围', exact: true }).waitFor()
    assert.equal(await page.getByRole('tab', { name: '学习计划' }).getAttribute('aria-selected'), 'true')
    const notebook = page.locator('.notebook-page')
    await notebook.getByText('1,000', { exact: true }).waitFor()
    await notebook.getByText('1,048', { exact: true }).waitFor()
    const materials = page.getByRole('region', { name: '教材', exact: true })
    await materials.getByRole('heading', { name: '教材', exact: true }).waitFor()
    for (const panel of [materials, notebook]) {
      const borders = await panel.evaluate(el => {
        const style = getComputedStyle(el)
        return [style.borderTop, style.borderBottom]
      })
      assert.equal(borders[0], borders[1], 'plan cards use the same border on every edge')
    }
    const reads = async () => (await (await fetch(base + '/__evidence')).json()).data.requests
      .filter(request => request.path.includes('/notebook')).map(request => request.path)
    await notebook.getByRole('searchbox', { name: '搜索单词' }).waitFor()
    await notebook.getByRole('button', { name: /^拍照加词/ }).waitFor()
    await notebook.getByRole('button', { name: '词形与派生词' }).waitFor()
    assert.deepEqual((await reads()).sort(), ['/api/vocabulary/notebook/summary'])
    const capture = async name => {
      if (process.env.NOTEBOOK_SCREENSHOTS) {
        await page.evaluate(() => document.fonts.ready)
        await page.screenshot({ path: path.join(process.env.NOTEBOOK_SCREENSHOTS, `notebook-${name}-${width}.png`) })
      }
    }
    await page.locator('.plan-count').evaluate(el => el.scrollIntoView({ block: 'start', behavior: 'instant' }))
    await capture('plan')
    await notebook.scrollIntoViewIfNeeded()
    await capture('summary')
    await notebook.getByRole('button', { name: /^拍照加词/ }).click()
    const chooser = page.waitForEvent('filechooser')
    await notebook.getByLabel('拍照导入单词表').click()
    assert.equal((await chooser).isMultiple(), false)
    await page.getByRole('button', { name: '关闭拍照加词' }).click()
    await notebook.getByRole('button', { name: /老师加入/ }).click()
    await notebook.getByText('找到 182 条释义').waitFor()
    await notebook.getByRole('button', { name: '下一页' }).click()
    await notebook.getByText('2 / 10').waitFor()
    await notebook.getByRole('button', { name: /近 7 天加入/ }).click()
    await notebook.getByText('找到 24 条释义').waitFor()
    await notebook.getByRole('searchbox', { name: '查询已收录的词', exact: true }).fill('观察')
    await notebook.getByText('找到 3 条释义').waitFor()
    await capture('query')
    await notebook.getByRole('button', { name: '清空' }).click()
    await notebook.getByRole('searchbox', { name: '查询已收录的词', exact: true }).fill('apple')
    await notebook.getByText('没有符合条件的释义').waitFor()
    await notebook.getByRole('button', { name: /去词库查并加入/ }).click()
    await page.getByRole('button', { name: /^拍照加词/ }).waitFor()
    await page.getByRole('button', { name: '加入', exact: true }).first().click()
    await notebook.getByText('已在生词本', { exact: true }).waitFor()
    await capture('catalog')
    await page.getByRole('list', { name: '生词本里的词' }).getByText('apple', { exact: true }).waitFor()
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth > innerWidth + 1), false)
    assert(!(await reads()).includes('/api/vocabulary/notebook'))
    await notebook.getByRole('button', { name: '移除 apple' }).click()
    await notebook.getByText('没有符合条件的释义').waitFor()
    await notebook.getByRole('button', { name: '加入', exact: true }).nth(1).waitFor()
    assert.equal(await notebook.getByText('已加入「apple」', { exact: true }).count(), 0)
    await notebook.getByRole('searchbox', { name: '搜索单词' }).fill('wander')
    await notebook.getByRole('button', { name: '查词库', exact: true }).click()
    const submission = notebook.locator('form.submit')
    const partOfSpeech = submission.getByRole('combobox', { name: '词性', exact: true })
    await partOfSpeech.waitFor()
    assert.equal(await partOfSpeech.inputValue(), '')
    assert.equal(await partOfSpeech.locator('option').count(), 12)
    await partOfSpeech.selectOption({ label: '动词（v.）' })
    await submission.getByLabel('中文释义').fill('漫步')
    await submission.locator('button[type=submit]:enabled').waitFor()
    await submission.scrollIntoViewIfNeeded()
    await capture('part-of-speech')
    const submissionRequest = page.waitForRequest(request => request.method() === 'POST' && request.url().includes('/notebook/items?'))
    await submission.getByRole('button', { name: '提交并加入' }).click()
    assert.deepEqual((await submissionRequest).postDataJSON(), { word: 'wander', meaning: '漫步', partOfSpeech: 'v.' })
    const evidence = (await (await fetch(base + '/__evidence')).json()).data
    const plan = evidence.states['11111111-1111-1111-1111-111111111111'].active
    assert.equal(plan.bookId, 'book-a')
    assert.deepEqual(plan.unitIds, ['unit-a'])
    assert.equal(plan.dailyNewWords, 25)
    assert.equal(plan.status, 'Active')
    assert.equal(evidence.requests.some(request => request.path.endsWith('/end')), false)
    await page.getByRole('button', { name: '作业', exact: true }).click()
    await page.getByText('当前条件下没有作业', { exact: true }).waitFor()
    assert.equal(await page.locator('.homework-card').count(), 0)
    await page.getByRole('button', { name: '日常', exact: true }).click()
    await page.getByRole('tab', { name: '学习计划', exact: true }).click()
    await checkPhotoTask(page, width)
    assert.deepEqual(errors, [])
    assert.deepEqual(external, [])
    await page.close()
  }
  console.log('Daily vocabulary browser checks passed at mobile and desktop sizes.')
}
main().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => {
  if (browser) await browser.close()
  if (fixture) fixture.kill('SIGTERM')
})
