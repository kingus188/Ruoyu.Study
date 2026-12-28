// Actual student production build and local synthetic API; no external services or credentials.
const assert = require('node:assert/strict')
const path = require('node:path')
const { spawn } = require('node:child_process')
const { chromium, webkit, devices } = require('playwright')
const root = path.resolve(__dirname, '../..')
let fixture, browser

async function checkPhotoTask(page, width) {
  const started = Date.now()
  const rows = [
    { id: 'failed', fileName: 'Unit 4 · 自然与科学.jpg', state: 'failed', message: '照片文字不够清晰，请重新拍摄。', startedAt: new Date(started - 76000).toISOString() },
  ]
  let removedId
  let uploads = 0
  let failNextRead = false
  const longMeaning = '观察；仔细留意事物的变化，尤其是在一段时间内通过记录和比较来了解自然现象'
  const meanings = ['观察；留意', longMeaning, '观察；注视'].map((meaning, i) => ({
    meaningId: 'observe-' + i, word: 'observe', wordKey: 'observe', meaningKey: meaning, meaning,
    partOfSpeech: 'v.', bookName: '初中英语拓展阅读 · 自然科学与日常观察',
  }))
  const candidates = [
    { key: 0, word: 'observe', recognized: 'obserue', state: 'matched', meaningId: 'observe-1', meanings },
    { key: 1, word: 'curiosity', meaning: '好奇心', partOfSpeech: 'n.', state: 'new', meanings: [] },
    { key: 2, word: 'electroencephalographically', state: 'new', meanings: [] },
  ]
  let acceptUpload
  const firstUpload = new Promise(resolve => { acceptUpload = resolve })
  const photo = '**/api/vocabulary/notebook/photo**'
  await page.route(photo, async route => {
    const request = route.request(), url = new URL(request.url()), id = url.searchParams.get('importId')
    if (url.pathname.endsWith('/tasks')) return route.fulfill({ json: { success: true, data: { items: rows } } })
    if (request.method() === 'POST' && url.pathname.endsWith('/confirm')) {
      const index = rows.findIndex(row => url.pathname.endsWith('/' + row.id + '/confirm'))
      assert.notEqual(index, -1)
      const finished = rows[index]
      const selection = request.postDataJSON()
      assert.equal(selection.version, finished.version)
      if (selection.version === 0) {
        assert.deepEqual(selection.rows, [{ key: 0, word: 'observe', meaningId: 'observe-0' }])
        rows[index] = { ...finished, version: 1, candidates: candidates.slice(1), remaining: 2, added: 1, addedTotal: 1,
          addedWords: [{ key: 0, word: 'observe', meaning: meanings[0].meaning }] }
        return route.fulfill({ json: { success: true, data: { ...finished, candidates: null, total: 1, processed: 0, state: 'adding', version: 1 } } })
      }
      rows.splice(index, 1)
      removedId = finished.id
      assert.deepEqual(selection.rows.map(row => [row.key, row.meaning]), [[1, '求知欲'], [2, '用脑电图记录的方法']])
      return route.fulfill({ json: { success: true, data: { ...finished, candidates: null, total: 2, processed: 1, state: 'adding', version: 2 } } })
    }
    if (removedId && id === removedId) return route.fulfill({ status: 410, json: {
      success: false, code: 'PHOTO_TASK_REMOVED', message: '已加入 3 个词条，任务已移除。' } })
    if (request.method() === 'DELETE') {
      rows.splice(rows.findIndex(row => url.pathname.endsWith('/' + row.id)), 1)
      return route.fulfill({ json: { success: true, data: null } })
    }
    if (request.method() === 'GET' && failNextRead) {
      failNextRead = false
      return route.fulfill({ status: 503, json: { success: false, message: '暂时无法读取进度，请重试。' } })
    }
    if (request.method() === 'PUT') {
      uploads++
      if (uploads === 1) await firstUpload
      rows.unshift({ id, fileName: uploads === 1 ? '英语课本第六课.png' : '复习卡片.png', version: 0, state: 'recognizing', added: 0, failed: 0,
        startedAt: new Date(started - 18000).toISOString() })
    }
    return route.fulfill({ json: { success: true, data: rows.find(row => row.id === id) ?? null } })
  })
  try {
    const activate = control => width === 390 ? control.tap() : control.click()
    const open = page.getByRole('button', { name: /^拍照加词/ })
    const dialog = page.getByRole('dialog', { name: '拍照加词' })
    const capture = async state => {
      assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
      if (process.env.VOCABULARY_SCREENSHOTS) {
        await page.evaluate(() => document.fonts.ready)
        await page.screenshot({ path: path.join(process.env.VOCABULARY_SCREENSHOTS, `photo-${page.viewportSize().width}-${state}.png`), scale: 'css', animations: 'disabled' })
      }
      const overflowing = await dialog.evaluate(el => {
        const body = el.querySelector('.photo-dialog-body')
        const bounds = body.getBoundingClientRect()
        return [el, body, ...body.querySelectorAll('li, label, button, select, input, textarea')].filter(node => {
          const rect = node.getBoundingClientRect()
          if (node === el || node === body) return node.scrollWidth > node.clientWidth + 1
          return rect.width && (rect.left < bounds.left - 1 || rect.right > bounds.right + 1)
        }).map(node => [node.tagName, node.className, node.clientWidth, node.scrollWidth])
      })
      assert.deepEqual(overflowing, [], state + ' exceeds the dialog at ' + page.viewportSize().width + 'px')
      const add = dialog.getByRole('button', { name: /^加入所选/ })
      if (await add.count()) {
        assert(await add.evaluate(el => {
          const rect = el.getBoundingClientRect()
          return el.contains(document.elementFromPoint(rect.x + rect.width / 2, rect.y + rect.height / 2))
        }), 'confirmation stays in view while the candidate list scrolls')
      }
    }
    await activate(open)
    await dialog.getByLabel('拍照导入单词表').waitFor()
    await dialog.getByText('Unit 4 · 自然与科学.jpg').waitFor()
    await activate(dialog.getByRole('button', { name: /自然与科学/ }))
    await dialog.getByText('照片文字不够清晰，请重新拍摄。').waitFor()
    await capture('failed')
    await activate(dialog.getByRole('button', { name: '清除', exact: true }))
    await dialog.getByText(/当前没有待处理的任务/).waitFor()
    await capture('empty')
    await dialog.getByLabel('拍照导入单词表').setInputFiles({ name: 'words.txt', mimeType: 'text/plain', buffer: Buffer.from('observe') })
    await dialog.getByRole('alert').filter({ hasText: 'JPG 或 PNG' }).waitFor()
    await capture('invalid')
    await dialog.getByLabel('拍照导入单词表').setInputFiles({ name: '英语课本第六课.png', mimeType: 'image/png',
      buffer: Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jC04AAAAASUVORK5CYII=', 'base64') })
    await dialog.getByText('正在上传照片').waitFor()
    await capture('upload')
    acceptUpload()
    await dialog.getByText('可以离开此页，回来后查看识别结果。').waitFor()
    await capture('recognizing')
    await activate(dialog.getByRole('button', { name: '关闭拍照加词' }))
    await page.getByRole('button', { name: '作业', exact: true }).click()
    await page.getByRole('button', { name: '日常', exact: true }).click()
    await page.getByRole('tab', { name: '学习计划', exact: true }).click()
    await activate(open)
    await dialog.getByText('英语课本第六课.png', { exact: true }).waitFor()
    failNextRead = true
    await activate(dialog.getByRole('button', { name: /英语课本第六课/ }))
    await dialog.getByText('暂时无法读取进度，请重试。').waitFor()
    await capture('retry')
    await activate(dialog.getByRole('button', { name: '重查进度' }))
    await dialog.getByText(/已等待.*秒/).waitFor()
    rows[0] = { ...rows[0], state: 'ready', remaining: candidates.length, candidates }
    await dialog.getByRole('button', { name: '加入所选 2 个' }).waitFor()
    assert(await dialog.getByRole('button', { name: '加入 electroencephalographically' }).isDisabled())
    await capture('preview')
    if (width === 390) {
      await page.setViewportSize({ width: 320, height: 568 })
      await capture('preview')
      const body = dialog.locator('.photo-dialog-body')
      const scroll = await body.evaluate(el => {
        el.scrollTo({ left: el.scrollWidth, top: el.scrollHeight, behavior: 'instant' })
        return { left: el.scrollLeft, top: el.scrollTop }
      })
      assert.equal(scroll.left, 0)
      assert(scroll.top > 0)
      await capture('preview-bottom')
      await page.setViewportSize({ width, height: 844 })
    }
    await page.keyboard.press('Escape')
    await dialog.waitFor({ state: 'hidden' })
    await activate(open)
    await activate(dialog.getByRole('button', { name: /英语课本第六课/ }))
    await dialog.getByRole('button', { name: '加入所选 2 个' }).waitFor()
    assert.equal(uploads, 1)
    const firstId = rows[0].id
    await activate(dialog.getByRole('button', { name: /任务列表/ }))
    await dialog.getByLabel('拍照导入单词表').setInputFiles({ name: '复习卡片.png', mimeType: 'image/png',
      buffer: Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jC04AAAAASUVORK5CYII=', 'base64') })
    await dialog.getByText('可以离开此页，回来后查看识别结果。').waitFor()
    assert.equal(uploads, 2)
    assert.notEqual(firstId, rows[0].id)
    await activate(dialog.getByRole('button', { name: /任务列表/ }))
    await dialog.getByRole('button', { name: /复习卡片.*识别中/ }).waitFor()
    await capture('tasks')
    await activate(dialog.getByRole('button', { name: /英语课本第六课.*待确认/ }))
    await dialog.getByRole('button', { name: '加入所选 2 个' }).waitFor()
    const savedObserve = dialog.locator('details').filter({ has: page.locator('summary', { hasText: 'observe' }) })
    await dialog.getByLabel('observe 的释义').selectOption('observe-2')
    await savedObserve.locator('summary', { hasText: '已在生词本' }).waitFor()
    assert.equal(await dialog.getByLabel('observe 的释义').isVisible(), false)
    await capture('already-in-notebook')
    await activate(savedObserve.locator('summary'))
    await dialog.getByLabel('observe 的释义').selectOption('observe-0')
    await dialog.getByLabel('curiosity 的中文释义').fill('求知欲')
    await dialog.getByLabel('electroencephalographically 的中文释义').fill('用脑电图记录的方法')
    await dialog.getByRole('checkbox', { name: '选择 electroencephalographically' }).uncheck()
    await dialog.getByRole('button', { name: '加入所选 2 个' }).waitFor()
    await dialog.getByRole('checkbox', { name: '选择 observe' }).uncheck()
    await dialog.locator('.photo-footer .primary:enabled').waitFor()
    await capture('single')
    await activate(dialog.getByRole('button', { name: '加入 observe' }))
    await dialog.getByText('加入中…', { exact: true }).waitFor()
    assert(await dialog.getByRole('button', { name: '加入 curiosity' }).isDisabled())
    assert(await dialog.locator('.photo-footer .primary').isDisabled())
    await dialog.getByRole('button', { name: '加入 observe' }).waitFor({ state: 'detached' })
    await savedObserve.locator('summary', { hasText: '已加入' }).waitFor()
    assert.equal(await savedObserve.getAttribute('open'), null)
    assert.equal(await savedObserve.locator('.saved-definition').isVisible(), false)
    assert.equal(await savedObserve.locator('input, select, textarea, button').count(), 0)
    await dialog.getByText('已将「observe」加入生词本。').waitFor()
    assert.equal(await dialog.getByLabel('curiosity 的中文释义').inputValue(), '求知欲')
    assert(await dialog.getByRole('checkbox', { name: '选择 curiosity' }).isChecked())
    assert.equal(await dialog.getByRole('checkbox', { name: '选择 electroencephalographically' }).isChecked(), false)
    await dialog.locator('.photo-footer .primary:enabled').waitFor()
    await capture('single-result')
    if (width === 390) {
      await page.setViewportSize({ width: 320, height: 568 })
      await capture('single-result')
      await page.setViewportSize({ width, height: 844 })
      await savedObserve.locator('summary').tap()
    } else {
      await savedObserve.locator('summary').focus()
      await page.keyboard.press('Enter')
    }
    await savedObserve.getByText('观察；留意', { exact: true }).waitFor()
    await capture('saved-expanded')
    await activate(savedObserve.locator('summary'))
    await dialog.getByRole('checkbox', { name: '选择 electroencephalographically' }).check()
    await activate(dialog.getByRole('button', { name: '加入所选 2 个' }))
    await dialog.getByText('已处理 1/2 个词条').waitFor()
    await capture('adding')
    await dialog.getByText('已加入 3 个词条，任务已移除。').waitFor()
    await dialog.getByRole('button', { name: /复习卡片.*识别中/ }).waitFor()
    assert.equal(await dialog.getByRole('button', { name: /英语课本第六课/ }).count(), 0)
    await capture('removed')
    await activate(dialog.getByRole('button', { name: /复习卡片.*识别中/ }))
    await activate(dialog.getByRole('button', { name: '取消识别' }))
    await dialog.getByText(/当前没有待处理的任务/).waitFor()
  } finally { acceptUpload(); await page.unroute(photo) }
}

async function main() {
  fixture = spawn(process.execPath, ['tests/frontend/vocabulary-fixture.cjs'], { cwd: root, stdio: ['ignore', 'pipe', 'inherit'] })
  const base = await new Promise((resolve, reject) => {
    fixture.stdout.on('data', chunk => { const match = String(chunk).match(/http:\/\/127\.0\.0\.1:\d+/); if (match) resolve(match[0]) })
    fixture.once('exit', code => reject(new Error(`Fixture exited ${code}`)))
  })
  for (const width of [390, 1280]) {
    browser = await (width === 390 ? webkit : chromium).launch()
    await fetch(base + '/__control', { method: 'POST', body: JSON.stringify({ reset: true, largeNotebook: true }) })
    const page = await browser.newPage({ ...(width === 390 ? devices['iPhone 13'] : {}), viewport: { width, height: width === 390 ? 844 : 900 } })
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
    await page.getByText('还没有背单词计划，也暂无到期复习。设置词书后，每天会安排新词和复习。', { exact: true }).waitFor()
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
    for (const half of ['新词 25 个', '复习 25 个']) await page.locator('.plan-count').getByText(half, { exact: true }).waitFor()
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
    for (const icon of await notebook.locator('.search-field svg, .tile-icon svg').all())
      assert.equal(await icon.evaluate(el => getComputedStyle(el).fill), 'none', 'notebook icons are drawn as outlines')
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
    await browser.close()
  }
  console.log('Daily vocabulary browser checks passed at mobile and desktop sizes.')
}
main().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => {
  if (browser) await browser.close()
  if (fixture) fixture.kill('SIGTERM')
})
