// Built portals with loopback fixtures. No real students, catalog data or credentials.
const assert = require('node:assert/strict')
const { spawn } = require('node:child_process')
const path = require('node:path')
const { chromium, webkit, devices } = require('playwright')
const { server: teacherFixture, students } = require('./teacher-daily-roster-fixture.cjs')

const root = path.resolve(__dirname, '../..')
const studentId = '11111111-1111-1111-1111-111111111111'
const otherSources = Array.from({ length: 20 }, (_, index) => ({
  wordKey: `source-${index + 1}`, word: `source-${index + 1}`, addableCount: 1,
}))
const existing = { id: 'existing', wordKey: 'happiness', meaningKey: '幸福', word: 'happiness', meaning: '幸福',
  status: 'ready', addedBy: 'student', addedAt: '2026-10-11T00:00:00Z', learned: false }
let browser, fixture
async function main() {
  fixture = spawn(process.execPath, ['tests/frontend/vocabulary-fixture.cjs'], { cwd: root, stdio: ['ignore', 'pipe', 'inherit'] })
  const base = await new Promise((resolve, reject) => {
    fixture.stdout.on('data', chunk => {
      const match = String(chunk).match(/http:\/\/127\.0\.0\.1:\d+/)
      if (match) resolve(match[0])
    })
    fixture.once('exit', code => reject(new Error(`Fixture exited ${code}`)))
  })
  await new Promise(resolve => teacherFixture.listen(0, '127.0.0.1', resolve))
  for (const width of [375, 1440]) {
    browser = await (width === 375 ? webkit : chromium).launch()
    await exercise(base, false, width)
    await exercise(`http://127.0.0.1:${teacherFixture.address().port}/teacher/`, true, width)
    await browser.close()
  }
}

async function checkPhotoDialog(page, mobile) {
  const opener = page.getByRole('button', { name: '拍照加词', exact: true })
  const dialog = page.getByRole('dialog', { name: '拍照加词' })
  const close = dialog.getByRole('button', { name: '关闭拍照加词' })
  const upload = dialog.getByLabel('拍照导入单词表')
  const outline = el => getComputedStyle(el).outlineStyle
  const isFocused = el => document.activeElement === el
  if (mobile) await opener.tap()
  else await opener.click()
  await close.waitFor()
  const heading = dialog.getByRole('heading', { name: '拍照加词' })
  const typography = await heading.evaluate(el => {
    const { fontFamily, fontSize, fontWeight } = getComputedStyle(el)
    return { fontFamily, fontSize, fontWeight }
  })
  assert.deepEqual([typography.fontSize, typography.fontWeight, await close.evaluate(outline)],
    [mobile ? '17px' : '18px', '600', 'none'])
  assert.match(typography.fontFamily, /Serif/i, 'the window title uses the display family of the page headings')
  const target = await close.boundingBox()
  assert.deepEqual([target.width, target.height], [44, 44])
  assert(await close.evaluate(isFocused))
  if (mobile) {
    const choosing = page.waitForEvent('filechooser')
    await upload.tap()
    await choosing
    assert.equal(await upload.locator('..').evaluate(outline), 'none')
    await close.tap()
    await dialog.waitFor({ state: 'hidden' })
    assert(await opener.evaluate(isFocused))
    assert.equal(await opener.evaluate(outline), 'none')
    await page.keyboard.press('Enter')
  }
  await page.keyboard.press('Tab')
  assert(await upload.evaluate(isFocused))
  assert.notEqual(await upload.locator('..').evaluate(outline), 'none')
  await page.keyboard.press('Shift+Tab')
  assert(await close.evaluate(isFocused))
  assert.notEqual(await close.evaluate(outline), 'none')
  await page.keyboard.press('Escape')
  await dialog.waitFor({ state: 'hidden' })
  assert(await opener.evaluate(isFocused))
  assert.notEqual(await opener.evaluate(outline), 'none')
  await page.keyboard.press('Enter')
  // The browser queues the close event; one that arrives after reopening must not replace the task list.
  await opener.evaluate(button => new Promise(resolve => {
    const element = document.querySelector('.photo-dialog')
    element.addEventListener('close', () => requestAnimationFrame(resolve), { once: true })
    element.close()
    button.click()
  }))
  await dialog.getByRole('button', { name: /课后词表/ }).click()
  await dialog.getByLabel('investigate 的释义').waitFor()
  assert(await dialog.locator('.photo-dialog-body').evaluate(el => el.scrollWidth <= el.clientWidth + 1))
  await close.click()
}

async function exercise(base, teacher, width) {
  const mobile = width < 760
  const page = await browser.newPage({
    ...(mobile ? devices['iPhone 13'] : {}),
    viewport: { width, height: mobile ? 667 : 900 },
  })
  const errors = []
  const requests = []
  let linked = false, added = false
  page.on('pageerror', error => errors.push(error.message))
  if (!teacher) await page.addInitScript(id => {
    const token = `eyJhbGciOiJub25lIn0.${btoa(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 }))}.fixture`
    const students = [{ id, name: 'Family learner', isDefault: true }]
    localStorage.setItem('authToken', token)
    localStorage.setItem('userData', JSON.stringify({ userInfo: { userId: 'fixture-account', username: 'fixture-account' }, students, hasStudent: true }))
    localStorage.setItem('lastSelectedStudentId', id)
  }, studentId)
  const notebookPath = teacher ? `/api/admin/vocabulary/students/${students[0].id}/notebook` : '/api/vocabulary/notebook'
  await page.route(`**${notebookPath}**`, async route => {
    const request = route.request()
    const url = new URL(request.url())
    if (!teacher) assert.equal(url.searchParams.get('studentId'), studentId)
    requests.push(url.pathname)
    const last = url.pathname.split('/').at(-1)
    let data
    if (last === 'sources') {
      const page = Number(url.searchParams.get('page'))
      const sources = added ? otherSources : [...otherSources, { wordKey: 'happy', word: 'happy', addableCount: linked ? 1 : 2 }]
      data = { page, size: 20, total: sources.length, items: sources.slice((page - 1) * 20, page * 20) }
    } else if (last === 'candidates' && url.searchParams.get('wordKey') !== 'happy') {
      data = { derivedWords: [], wordForms: [] }
    } else if (last === 'candidates') {
      assert.equal(url.searchParams.get('wordKey'), 'happy')
      data = {
        derivedWords: [{ relationId: 'noun-link', word: 'happiness', wordKey: 'happiness', type: 'derived_noun', direction: 'outgoing',
          status: 'in-notebook', meanings: [
            { meaningId: 'meaning-a', partOfSpeech: 'n.', meaning: '幸福', bookName: 'Test', inNotebook: true, canSelect: !linked },
            { meaningId: 'meaning-b', partOfSpeech: 'n.', meaning: '快乐', bookName: 'Test', inNotebook: false, canSelect: !linked },
          ] }],
        wordForms: [...['past_tense', 'past_participle'].map((type, i) => ({ relationId: 'eased-' + i, word: 'eased', wordKey: 'eased', type, direction: 'outgoing',
          status: added ? 'in-notebook' : 'addable', matchesLearnedMeaning: true, preselectedMeaningId: 'eased-meaning', meanings: [
            { meaningId: 'eased-meaning', partOfSpeech: 'v.', meaning: '减轻、缓解', bookName: 'Test', inNotebook: added, canSelect: !added },
          ] })), { relationId: 'form', word: 'happier', wordKey: 'happier', type: 'comparative', direction: 'outgoing',
          status: added ? 'in-notebook' : 'addable', matchesLearnedMeaning: teacher, preselectedMeaningId: 'meaning-c', meanings: [
            { meaningId: 'meaning-c', partOfSpeech: 'adj.', meaning: '更快乐的', bookName: 'Test', inNotebook: added, canSelect: !added },
          ] }],
      }
    } else if (last === 'items') {
      const submitted = request.postDataJSON()
      assert.equal(submitted.sourceWordKey, 'happy')
      if (submitted.items[0].relationId === 'noun-link') {
        assert.deepEqual(submitted.items, [{ relationId: 'noun-link', meaningId: 'meaning-a' }])
        linked = true
        data = { items: [{ relationId: 'noun-link', meaningId: 'meaning-a', status: 'linked' }] }
      } else {
        assert.deepEqual(submitted.items, [{ relationId: 'eased-0', meaningId: 'eased-meaning' }, { relationId: 'eased-1', meaningId: 'eased-meaning' }, { relationId: 'form', meaningId: 'meaning-c' }])
        added = true
        data = { items: [{ relationId: 'eased-0', meaningId: 'eased-meaning', status: 'added' }, { relationId: 'eased-1', meaningId: 'eased-meaning', status: 'linked' }, { relationId: 'form', meaningId: 'meaning-c', status: 'added' }] }
      }
    } else if (last === 'tasks') data = { items: [{ id: 'photo-1', state: 'ready', remaining: 1,
      fileName: '课后词表.png', startedAt: '2026-11-01T08:00:00Z' }] }
    else if (last === 'photo') {
      const meaning = '研究；调查事情发生的原因并通过记录和比较来检验推测是否成立'
      data = { id: 'photo-1', fileName: '课后词表.png', state: 'ready', version: 0, candidates: [
        { key: 0, word: 'investigate', state: 'matched', meaningId: 'investigate-1', meanings: [
          { word: 'investigate', wordKey: 'investigate', meaningId: 'investigate-1', meaning, meaningKey: meaning, bookName: '英语拓展阅读' },
        ] },
      ] }
    } else if (last === 'membership') data = { included: [] }
    else if (last === 'summary') {
      const count = added ? 3 : 1
      data = { words: count, meanings: count, teacher: 0, recent: count, rejected: 0 }
    } else data = { items: [{ ...existing, familySource: linked ? { word: 'happy', relationType: 'derived_noun', direction: 'outgoing' } : null }] }
    if ((last === 'notebook' || last === 'query') && added) data.items.push({ ...existing, id: 'form', wordKey: 'happier', word: 'happier',
      meaning: '更快乐的', meaningKey: '更快乐的',
      familySource: teacher ? { word: 'happy', relationType: 'comparative', direction: 'outgoing' } : null })
    if ((last === 'notebook' || last === 'query') && added) data.items.push({ ...existing, id: 'eased', word: 'eased', wordKey: 'eased', familySources: [
      { word: 'ease', relationType: 'past_tense', direction: 'outgoing' }, { word: 'ease', relationType: 'past_participle', direction: 'outgoing' },
    ] })
    if (last === 'query') data = { ...data, page: 1, pageSize: 20, total: data.items.length }
    await route.fulfill({ json: { success: true, data } })
  })

  await page.goto(base)
  if (teacher) {
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号', { exact: true }).fill('fixture-account')
    await page.getByLabel('密码', { exact: true }).fill('fixture-password')
    await page.locator('button[type=submit]').click()
  }
  await page.getByRole('button', { name: '日常', exact: true }).first().click()
  const area = teacher ? page.locator('.vocab-settings-drawer') : page
  if (teacher) await page.locator('.rr').filter({ hasText: students[0].name }).getByRole('button', { name: '管理', exact: true }).click()
  await area.getByRole('tab', { name: '学习计划', exact: true }).click()
  const wordList = area.getByRole('list', { name: '生词本里的词' })
  assert.equal(await wordList.isVisible(), false)
  if (teacher) await area.locator('summary').filter({ hasText: '查看生词本' }).click()
  else await area.getByRole('button', { name: /近 7 天加入/ }).click()
  await wordList.getByText('happiness').waitFor()
  assert.equal(requests.some(request => request.endsWith('/sources')), false)
  await checkPhotoDialog(page, mobile)
  const trigger = page.getByRole('button', { name: '词形与派生词', exact: true })
  await trigger.click()
  const dialog = page.getByRole('dialog', { name: '词形与派生词' })
  await dialog.waitFor()
  await dialog.getByRole('button', { name: '下一页', exact: true }).click()
  await page.getByRole('button', { name: /happy.*个可加/ }).click()
  await page.getByText('happier', { exact: true }).waitFor()
  assert.equal(await page.getByRole('checkbox', { name: 'happiness · 名词形式 · 幸福' }).count(), 0)
  await page.getByRole('checkbox', { name: /happier/ }).check()
  assert.equal(await page.getByRole('checkbox', { name: 'happiness · 名词形式 · 快乐' }).isChecked(), false)
  if (mobile) {
    await dialog.getByRole('button', { name: '返回已学词' }).click()
  } else {
    await dialog.getByRole('button', { name: '上一页' }).click()
    await dialog.getByRole('heading', { name: 'source-1', exact: true }).waitFor()
    await dialog.getByRole('button', { name: '下一页' }).click()
  }
  await dialog.getByRole('button', { name: /happy.*个可加/ }).click()
  assert(await dialog.getByRole('checkbox', { name: /happier/ }).isChecked())
  await dialog.getByRole('button', { name: /^派生词/ }).click()
  assert.equal(await dialog.getByRole('checkbox', { name: /happier/ }).count(), 0)
  assert.match(await dialog.locator('.actions').innerText(), /已选\s*1\s*项/)
  await page.getByRole('button', { name: '补充关系' }).click()
  await page.getByText('已补充 1 条词形关系').waitFor()
  await dialog.getByRole('button', { name: /^词形变化/ }).click()
  assert(await page.getByRole('checkbox', { name: /happier/ }).isChecked())
  await page.getByRole('checkbox', { name: 'eased · 过去式 · 减轻、缓解', exact: true }).check()
  await page.getByRole('checkbox', { name: 'eased · 过去分词 · 减轻、缓解', exact: true }).check()
  assert.match(await dialog.locator('.actions').innerText(), /已选\s*3\s*项/)
  const add = dialog.getByRole('button', { name: '加入生词本' })
  const bounds = await add.boundingBox()
  assert(bounds && bounds.y >= 0 && bounds.y + bounds.height <= page.viewportSize().height)
  assert(await add.evaluate(el => {
    const rect = el.getBoundingClientRect()
    return el.contains(document.elementFromPoint(rect.x + rect.width / 2, rect.y + rect.height / 2))
  }))
  await add.click()
  await dialog.getByText('已加入 2 个词义，已补充 1 条词形关系').waitFor()
  if (mobile) await dialog.getByRole('button', { name: '返回已学词', exact: true }).click()
  await dialog.getByRole('button', { name: /^source-1\s*1 个可加$/ }).waitFor()
  assert.equal(await dialog.getByRole('button', { name: /happy.*个可加/ }).count(), 0)
  await page.keyboard.press('Escape')
  await dialog.waitFor({ state: 'detached' })
  assert(await trigger.evaluate(el => el === document.activeElement))
  await wordList.getByText(/来自.*happy.*名词形式/).waitFor()
  await wordList.getByText('happier', { exact: true }).waitFor()
  assert.equal(await wordList.getByText(/来自.*happy.*比较级/).count(), teacher ? 1 : 0)
  assert.equal(await wordList.getByRole('listitem').count(), 3)
  const eased = wordList.getByRole('listitem').filter({ hasText: 'eased' })
  assert.equal(await eased.count(), 1)
  await eased.getByText(/来自.*ease.*过去式/).waitFor()
  await eased.getByText(/来自.*ease.*过去分词/).waitFor()
  assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1), true)
  assert.deepEqual(errors, [])
  console.log(`${teacher ? 'Teacher' : 'Student'} photo and word-family notebook dialogs at ${width}px passed.`)
  await page.close()
}

main().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => {
  if (browser) await browser.close()
  if (fixture) fixture.kill('SIGTERM')
  if (teacherFixture.listening) teacherFixture.close()
})
