// Student production UI with a local synthetic vocabulary API.
const assert = require('node:assert/strict')
const { spawn } = require('node:child_process')
const path = require('node:path')
const { chromium } = require('playwright')
const root = path.resolve(__dirname, '../..')
const screeningApi = '**/api/vocabulary/students/*/screening**'

const pickBook = (page, book) => page.getByRole('radio', { name: book.bookName, exact: true }).check()

// Opening a list moves focus to its heading, and its action bar rests on the foot of the scrolling page.
async function checkListView(page, title) {
  const state = await page.locator('.screening').evaluate(el => {
    const view = el.closest('.portal-view').getBoundingClientRect(), bar = el.querySelector('.bar').getBoundingClientRect()
    const heading = el.querySelector('h3'), top = heading.getBoundingClientRect().top
    return { focused: heading === document.activeElement && heading.textContent, seen: top >= view.top && top < view.bottom,
      gap: view.bottom - bar.bottom, tall: el.getBoundingClientRect().bottom > view.bottom }
  })
  assert.equal(state.focused, title)
  assert(state.seen, 'the heading is on screen')
  assert(state.tall && Math.abs(state.gap) < 2, 'the action bar is flush with the page foot: ' + JSON.stringify(state))
}

// Adding is one request per word: the button counts, a failure keeps the rest, and the result is announced.
async function checkAdding(page, task) {
  let left = ['wonderful', 'decide', 'enough'].map((word, index) => ({ taskId: task.id, questionId: 'add-' + index,
    bookName: task.bookName, word, meaning: '释义', meaningId: word, outcome: 'unknown', review: null }))
  let failing = true, release
  const held = new Promise(resolve => { release = resolve })
  const list = route => route.fulfill({ json: { success: true, data: new URL(route.request().url()).pathname.endsWith('/candidates')
    ? { total: left.length, reviewable: 0, items: left } : { task, pending: left.length } } })
  const add = async route => {
    const { meaningId } = route.request().postDataJSON()
    if (meaningId === 'decide') {
      await held
      if (failing) { failing = false; return route.fulfill({ status: 503, json: { success: false } }) }
    }
    left = left.filter(row => row.meaningId !== meaningId)
    return route.fulfill({ json: { success: true, data: {} } })
  }
  await page.route(screeningApi, list)
  await page.route('**/notebook/items?*', add)
  try {
    await page.reload()
    await page.getByRole('button', { name: '日常', exact: true }).click()
    await page.getByRole('tab', { name: '学习计划' }).click()
    await page.getByRole('button', { name: /查看待加入的 3 个词/ }).click()
    const all = page.getByRole('checkbox', { name: '全选', exact: true })
    assert(await all.isChecked())
    await all.uncheck()
    assert(await page.getByRole('button', { name: '先勾选要加入的词' }).isDisabled())
    await all.check()
    await page.getByRole('button', { name: '加入所选 3 个词' }).click()
    await page.getByRole('button', { name: '正在加入 1 / 3' }).waitFor()
    release()
    await page.getByText('已加入 1 个词', { exact: true }).waitFor()
    await page.getByRole('button', { name: '加入所选 2 个词' }).waitFor()
    await page.locator('.screening').getByRole('button', { name: '重试' }).click()
    await page.getByText('已加入 2 个词', { exact: true }).waitFor()
    await page.getByText('暂无待加入的词').waitFor()
  } finally {
    await page.unroute(screeningApi, list)
    await page.unroute('**/notebook/items?*', add)
  }
}

async function checkBatchReview(page, task) {
  const candidates = Array.from({ length: 52 }, (_, index) => ({
    taskId: index === 51 ? 'paused-task' : task.id, questionId: 'word-' + index,
    bookName: index === 51 ? '常用短语' : task.bookName, word: ['maintain', 'keep up'][index - 50] ?? 'sample-' + index,
    meaning: '保持', meaningId: 'meaning-' + index, outcome: index < 50 ? 'unknown' : 'wrong', review: null,
  }))
  const reviews = []
  let failNext = false, failAnswer = true
  const handler = async route => {
    const req = route.request(), url = new URL(req.url()), body = req.postDataJSON()
    const pending = candidates.filter(row => row.review !== 'correct')
    const wrong = pending.filter(row => row.outcome === 'wrong' && !row.review)
    const ok = data => route.fulfill({ json: { success: true, data } })
    if (url.pathname.endsWith('/candidates')) {
      const start = (Number(url.searchParams.get('page')) - 1) * 50
      return ok({ total: pending.length, reviewable: wrong.length, items: pending.slice(start, start + 50) })
    }
    if (url.pathname.endsWith('/reviews/next')) {
      if (failNext) { failNext = false; return route.fulfill({ status: 503, json: { success: false } }) }
      const row = wrong[0]
      return ok(row ? { remaining: wrong.length, task: { ...task, id: row.taskId, bookName: row.bookName }, question: {
        questionId: 'retry-' + row.questionId, word: row.word, position: 1,
        options: [{ optionId: 'yes', text: '保持' }, { optionId: 'no', text: '移动' }],
      } } : { remaining: 0, question: null })
    }
    if (url.pathname.endsWith('/answers')) {
      if (failAnswer) { failAnswer = false; return route.fulfill({ status: 503, json: { success: false } }) }
      const row = candidates.find(r => 'retry-' + r.questionId === body.questionId)
      assert(url.pathname.endsWith('/' + row.taskId + '/answers'))
      if (!row.review) {
        row.review = body.optionId === 'yes' ? 'correct' : 'wrong'
        reviews.push(row.word)
        if (reviews.length === 1) failNext = true
      }
      return ok(task)
    }
    return ok({ task, pending: pending.length })
  }
  await page.route(screeningApi, handler)
  try {
    await page.reload()
    await page.getByRole('button', { name: '日常', exact: true }).click()
    await page.getByRole('tab', { name: '学习计划' }).click()
    await page.getByRole('button', { name: /查看待加入的 52 个词/ }).click()
    await page.getByRole('checkbox', { name: /sample-0.*保持.*想不起来/ }).waitFor()
    await checkListView(page, '待加入生词本 · 52')
    await page.getByRole('checkbox', { name: /sample-1 / }).uncheck()
    await page.getByRole('button', { name: '下一页' }).click()
    await page.getByRole('checkbox', { name: /maintain.*待复核/ }).waitFor()
    assert(!(await page.locator('.screening').textContent()).includes('保持'))
    assert.equal(await page.getByRole('checkbox', { name: /保持/ }).count(), 0)
    await page.getByRole('button', { name: '上一页' }).click()
    // A word the learner unticked stays unticked after turning pages.
    await page.getByRole('checkbox', { name: /sample-0 / }).waitFor()
    assert(await page.getByRole('checkbox', { name: /sample-0 / }).isChecked())
    assert(!(await page.getByRole('checkbox', { name: /sample-1 / }).isChecked()))
    const start = count => page.getByRole('button', { name: '复核全部错词（' + count + '）' })
    await start(2).click()
    await page.getByRole('heading', { name: 'maintain' }).waitFor()
    await page.getByRole('button', { name: '保持', exact: true }).click()
    await page.getByRole('button', { name: '重试' }).waitFor()
    assert.match(await page.locator('.options button.selected').innerText(), /保持/, 'the choice that 重试 sends stays marked')
    // The first retry saves the answer but cannot read the next mistake; the second one can.
    await page.getByRole('button', { name: '重试' }).click()
    await page.locator('.options').waitFor({ state: 'detached' })
    // 重试 stays where it was, and a second click at once would count as a double tap.
    await page.waitForTimeout(500)
    await page.getByRole('button', { name: '重试' }).click()
    await page.getByRole('heading', { name: 'keep up' }).waitFor()
    await page.getByRole('button', { name: '退出复核' }).click()
    await start(1).click()
    await page.getByRole('heading', { name: 'keep up' }).waitFor()
    await page.getByRole('button', { name: '移动', exact: true }).click()
    await page.getByText('待加入生词本 · 51').waitFor()
    assert.equal(await page.getByRole('button', { name: /复核/ }).count(), 0)
    await page.getByRole('button', { name: '下一页' }).click()
    assert(await page.getByRole('checkbox', { name: /keep up.*保持.*复核仍答错/ }).isChecked())
    assert.deepEqual(reviews, ['maintain', 'keep up'])
  } finally { await page.unroute(screeningApi, handler) }
}

async function checkGuideSharing(guide, browser, base, width) {
  const expected = base + '/guides/book-screening.html'
  await guide.goto(expected + '?source=example#walkthrough')
  await guide.bringToFront()
  await guide.context().grantPermissions(['clipboard-read', 'clipboard-write'], { origin: base })
  const copy = guide.getByRole('button', { name: '复制分享链接' })
  await copy.click()
  await guide.getByText('分享链接已复制', { exact: true }).waitFor()
  const shared = await guide.evaluate(() => navigator.clipboard.readText())
  assert.equal(shared, expected)

  await guide.evaluate(() => {
    document.execCommand = () => false
    Object.defineProperty(navigator, 'clipboard', { value: undefined })
  })
  await copy.click()
  const manual = guide.getByRole('textbox', { name: '请长按或选中下方链接复制' })
  assert.equal(await manual.inputValue(), shared)
  assert(await manual.evaluate(input => input.selectionStart === 0 && input.selectionEnd === input.value.length))

  const guest = await browser.newPage({ viewport: { width, height: 844 } })
  try {
    if (width >= 1024) {
      // A teacher opening the article stays here through both sign-in and session restoration.
      await guest.route(/\/api\/auth\/(?:[^/]+-login|me)$/, async route => {
        const response = await route.fetch()
        const account = await response.json()
        await route.fulfill({ json: { ...account, isTeacher: true, studentPortalEnabled: false, students: [], hasStudent: false } })
      })
    }
    await guest.goto(shared)
    const invitation = guest.getByText('登录后将打开《用单词筛查整理生词本》。')
    await invitation.waitFor()
    const article = guest.getByRole('heading', { name: '用单词筛查整理生词本', exact: true })
    assert.equal(await article.count(), 0)
    await guest.reload()
    await guest.locator('.login-landing-btn').click()
    await guest.getByLabel('账号', { exact: true }).fill('fixture-account')
    await guest.getByLabel('密码', { exact: true }).fill('fixture-password')
    await guest.getByLabel('密码', { exact: true }).press('Enter')
    await article.waitFor()
    assert.equal(guest.url(), shared)
    await guest.reload()
    await article.waitFor()
    assert.equal(guest.url(), shared)
  } finally {
    await guest.context().close()
  }
}

async function openScreeningFromGuide(page, base, section, action) {
  await page.goto(base + '/guides/book-screening.html')
  const shortcut = page.locator(section).getByRole('link', { name: '去单词筛查', exact: true })
  await page.locator('#walkthrough img').first().evaluate(img => img.decode())
  await shortcut.click()
  const card = page.getByRole('region', { name: '单词筛查', exact: true })
  await card.getByRole('button', { name: action, exact: true }).waitFor()
  assert.equal(await page.getByRole('tab', { name: '学习计划' }).getAttribute('aria-selected'), 'true')
  assert(await card.evaluate(el => {
    const bounds = el.getBoundingClientRect()
    return el === document.activeElement && bounds.top >= 0 && bounds.bottom <= window.innerHeight
  }))
}

async function main() {
  const fixture = spawn(process.execPath, ['tests/frontend/vocabulary-fixture.cjs'], { cwd: root, stdio: ['ignore', 'pipe', 'inherit'] })
  let browser
  try {
    const base = await new Promise((resolve, reject) => {
      fixture.stdout.on('data', b => { const url = String(b).match(/http:\/\/127\.0\.0\.1:\d+/); if (url) resolve(url[0]) })
      fixture.once('exit', () => reject(Error('Fixture exited')))
    })
    browser = await chromium.launch()
    for (const width of [390, 1280]) {
      const page = await browser.newPage({ viewport: { width, height: 844 } })
      const studentId = '11111111-1111-1111-1111-111111111111'
      await page.addInitScript(id => {
        localStorage.setItem('authToken', 'eyJhbGciOiJub25lIn0.' + btoa(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 })) + '.fixture')
        localStorage.setItem('userData', JSON.stringify({ userInfo: { userId: 'fixture-account', username: 'fixture' },
          students: [{ id, name: 'Fixture', isDefault: true }], hasStudent: true }))
        localStorage.setItem('lastSelectedStudentId', id)
      }, studentId)
      const book = { id: 'gaokao', bookName: '高考必考词汇 3500' }
      const other = { id: 'phrases', bookName: '常用短语' }
      const saved = new Map()
      let task, pending = 0, added = false, starts = 0
      await page.route('**/catalog/books/unit-practice?*', route => route.fulfill({ json: { success: true, data: { books: [book, other] } } }))
      const audioRequests = []
      await page.route('**/questions/*/audio?*', route => {
        const url = new URL(route.request().url())
        assert.equal(url.searchParams.get('studentId'), studentId)
        const locale = url.searchParams.get('locale')
        audioRequests.push({ path: url.pathname, locale })
        return route.fulfill({ json: { success: true, data: { locale, status: 'missing' } } })
      })
      await page.route(screeningApi, async route => {
        const req = route.request()
        const url = new URL(req.url())
        const body = req.postDataJSON()
        const ok = data => route.fulfill({ json: { success: true, data } })
        if (url.pathname.endsWith('/candidates')) return ok({ total: pending, items: pending ? [
          { taskId: task.id, questionId: 'q1', bookName: book.bookName, word: 'observe', meaning: '观察', meaningId: 'observe-1', outcome: 'unknown' }] : [] })
        if (url.pathname.endsWith('/answers')) {
          assert.equal(body.questionId, 'q' + (task.answered + 1))
          if (body.unknown) pending++
          task.answered++
          return ok(task)
        }
        if (url.pathname.endsWith('/next')) return ok({ task, question: task.answered >= task.total ? null : {
          questionId: 'q' + (task.answered + 1), word: task.bookId === other.id ? 'keep up' : task.answered === 0 ? 'observe' : 'maintain', position: task.answered + 1,
          options: ['观察','保持','预测','扩大'].map((text,i) => ({ optionId: 'o'+i, text })) } })
        if (req.method() === 'POST') {
          assert.equal(body.previousTaskId, task?.id)
          task = saved.get(body.bookId)
          if (!task) {
            starts++
            const chosen = [book, other].find(b => b.id === body.bookId)
            task = { id: body.taskId, bookId: chosen.id, bookName: chosen.bookName, total: 2, answered: 0, skipped: 0 }
            saved.set(chosen.id, task)
          }
          return ok(task)
        }
        return ok({ task: task ?? null, pending })
      })
      await page.route('**/notebook/items?*', async route => {
        assert.equal(route.request().postDataJSON().meaningId, 'observe-1')
        added = true; pending = 0
        await route.fulfill({ json: { success: true, data: {} } })
      })
      async function notebook() {
        await page.goto(base)
        await page.getByRole('button', { name: '日常', exact: true }).click()
        await page.getByRole('tab', { name: '学习计划' }).click()
      }
      await notebook()
      const guideOpened = page.waitForEvent('popup')
      const help = page.getByRole('link', { name: '单词筛查使用说明', exact: true })
      assert.equal(await help.innerText(), '?')
      await help.click()
      const guide = await guideOpened
      await guide.getByRole('heading', { name: '用单词筛查整理生词本' }).waitFor()
      await guide.getByRole('button', { name: '图示 3', exact: true }).click()
      await guide.getByText('3/5判断词义', { exact: true }).waitFor()
      assert.equal(await guide.locator('.guide-step.active .step-number').innerText(), '2')
      assert(await guide.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
      await checkGuideSharing(guide, browser, base, width)
      await guide.close()
      await openScreeningFromGuide(page, base, 'header', '选择词书，开始筛查')
      await page.getByRole('button', { name: '选择词书，开始筛查' }).click()
      await pickBook(page, book)
      await page.getByRole('button', { name: '开始筛查', exact: true }).click()
      await page.getByRole('heading', { name: 'observe' }).waitFor()
      if (width >= 1024) assert(!(await page.getByRole('heading', { name: '添加生词' }).isVisible()))
      else assert(await page.getByRole('dialog', { name: '单词筛查答题' }).evaluate(el => el.matches(':modal')))
      assert.equal(await page.locator('.study-main.choice .options button').count(), 4)
      await page.getByRole('button', { name: '播放英音' }).click()
      await page.getByText('暂无发音').waitFor()
      assert(audioRequests.some(r => r.path.endsWith('/q1/audio') && r.locale === 'en-GB'))
      await page.getByRole('button', { name: '想不起来' }).click()
      await page.getByRole('heading', { name: 'maintain' }).waitFor()
      await page.getByRole('button', { name: '更换词书' }).click()
      await pickBook(page, other)
      await page.getByRole('button', { name: '切换并继续' }).click()
      await page.getByRole('heading', { name: 'keep up' }).waitFor()
      await notebook()
      await page.getByRole('heading', { name: other.bookName }).waitFor()
      await page.getByRole('button', { name: '更换词书' }).click()
      await pickBook(page, book)
      await page.getByRole('button', { name: '切换并继续' }).click()
      await page.getByRole('heading', { name: 'maintain' }).waitFor()
      await page.getByRole('button', { name: '退出筛查' }).click()
      await openScreeningFromGuide(page, base, 'footer', '继续筛查 →')
      assert.equal(await page.getByRole('button', { name: '选择词书，开始筛查' }).count(), 0)
      await page.getByRole('button', { name: '查看待加入的 1 个词' }).click()
      assert(await page.getByRole('checkbox', { name: /observe/ }).isChecked())
      await page.getByRole('button', { name: '加入所选 1 个词' }).click()
      await page.getByText('暂无待加入的词').waitFor()
      assert(added)
      await page.getByRole('button', { name: '返回', exact: true }).click()
      await page.getByRole('button', { name: '继续筛查 →' }).click()
      await page.getByRole('heading', { name: 'maintain' }).waitFor()
      assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
      await page.keyboard.press('2')
      await page.getByText('本书筛查完成').waitFor()
      assert.equal(starts, 2)
      if (process.env.VOCABULARY_SCREENSHOTS) {
        // A larger saved example makes the progress visible at both viewport sizes.
        task.total = 3500
        task.answered = 126
        pending = 1
        await notebook()
        const card = page.getByRole('region', { name: '单词筛查', exact: true })
        await card.getByRole('button', { name: '继续筛查 →' }).waitFor()
        const capture = async (name, target) => {
          await page.evaluate(() => document.fonts.ready)
          const options = { path: path.join(process.env.VOCABULARY_SCREENSHOTS, name + '-' + width + '.png'), animations: 'disabled' }
          if (target) await target.screenshot(options)
          else await page.screenshot(options)
        }
        await capture('screening-card', page.locator('.notebook-page'))
        await card.getByRole('button', { name: '更换词书' }).click()
        await pickBook(page, other)
        await capture('switch-book', page.locator('.notebook-page'))
        await page.getByRole('button', { name: '返回', exact: true }).click()
        await card.getByRole('button', { name: '继续筛查 →' }).click()
        await page.getByRole('heading', { name: 'maintain' }).waitFor()
        await capture('screening-question')
      }
      await checkBatchReview(page, task)
      await checkAdding(page, task)
      await page.getByRole('button', { name: '我的', exact: true }).click()
      const directoryOpened = page.waitForEvent('popup')
      await page.getByRole('link', { name: '使用指南' }).click()
      const directory = await directoryOpened
      await directory.getByRole('heading', { name: '使用指南' }).waitFor()
      await directory.getByRole('link', { name: /用单词筛查整理生词本/ }).click()
      await directory.getByRole('heading', { name: '用单词筛查整理生词本' }).waitFor()
      await directory.close()
      await page.close()
    }
  } finally { await browser?.close(); fixture.kill() }
}
main().catch(e => { console.error(e); process.exitCode = 1 })
