// Real User Portal production build with loopback question and answer fixtures.
const assert = require('node:assert/strict')
const path = require('node:path')
const { spawn } = require('node:child_process')
const { chromium } = require('playwright')
const alternateClicks = require('./alternate-clicks.cjs')

const root = path.resolve(__dirname, '../..')
let fixture, browser

async function main() {
  fixture = spawn(process.execPath, ['tests/frontend/vocabulary-learning-fixture.cjs'], { cwd: root, stdio: ['ignore', 'pipe', 'inherit'] })
  const base = await new Promise((resolve, reject) => {
    fixture.stdout.on('data', chunk => {
      const address = String(chunk).match(/http:\/\/127\.0\.0\.1:\d+/)
      if (address) resolve(address[0])
    })
    fixture.once('exit', code => reject(new Error(`Fixture exited ${code}`)))
  })
  browser = await chromium.launch({ headless: true })
  for (const free of [false, true]) {
    for (const direction of ['FormChoice', 'RelationChoice', 'FormFill']) await exercise(base, direction, free)
  }
  for (const width of [390, 1280]) await continuousDay(base, width)
  for (const width of [375, 1280]) await studyControls(base, width)
  for (const width of [375, 1280]) await keyboardThroughFailures(base, width)
  await forcedColours(base)
  await repeatedTapsAndBack(base)
  await longMeaning(base)
  await sidewaysTablet(base)
  console.log('Repeated taps answered nothing and Back closed the layer at 390 px.')
  console.log('Failures, retries, pronunciation and the summary kept the keyboard; reduced motion and forced colours passed.')
  console.log('Keyboard focus, held Enter and one-line long words passed at 375 px and 1280 px.')
  console.log('Continuous 50-word session passed, including resume and the transition into assigned review.')
  console.log('Six 375 px daily/free review flows passed: linked prompts, keyboard answers, audio and no horizontal overflow.')
}

async function openToday(page, base) {
  await page.addInitScript(() => {
    const token = `eyJhbGciOiJub25lIn0.${btoa(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 }))}.fixture`
    const students = [{ id: '11111111-1111-1111-1111-111111111111', name: 'Fixture learner', isDefault: true }]
    localStorage.setItem('authToken', token)
    localStorage.setItem('userData', JSON.stringify({ userInfo: { userId: 'fixture-account', username: 'fixture-account' }, students, hasStudent: true }))
    localStorage.setItem('lastSelectedStudentId', students[0].id)
  })
  await page.goto(base)
  await page.getByRole('button', { name: '日常', exact: true }).click()
}

async function continuousDay(base, width) {
  const configure = body => fetch(base + '/__control', { method: 'POST', body: JSON.stringify(body) })
  await configure({ reset: true })
  await configure({ dailyTarget: 25, learned: 24 })
  const mobile = width < 1024
  const page = await browser.newPage({ viewport: { width, height: mobile ? 844 : 720 }, isMobile: mobile, hasTouch: mobile, reducedMotion: 'reduce' })
  alternateClicks(page)
  await openToday(page, base)
  const actions = page.locator('.modes-row button')
  await page.getByText('新词 25 个 · 复习 25 个').waitFor()
  assert.deepEqual(await actions.allTextContents(), ['继续学习'])
  const capture = async name => {
    if (!process.env.VOCABULARY_SCREENSHOTS) return
    await page.evaluate(() => document.fonts.ready.then(() => new Promise(resolve => requestAnimationFrame(resolve))))
    const filename = (mobile ? '' : 'desktop-') + name + '.png'
    await page.screenshot({ animations: 'disabled', path: path.join(process.env.VOCABULARY_SCREENSHOTS, filename) })
  }
  await actions.first().scrollIntoViewIfNeeded()
  await page.getByText('从今天开始积累', { exact: true }).waitFor()
  if (!mobile) assert(await page.locator('.portal-view').evaluate(el => el.scrollHeight <= el.clientHeight + 1))
  await capture('daily-entry')
  const layer = page.locator('.study')
  const meter = layer.locator('.study-progress-text b')
  await actions.first().click()
  await layer.locator('.options button').first().waitFor()
  assert.equal(await meter.textContent(), '24 / 50')
  await layer.locator('.options button').first().click()
  const next = layer.getByRole('button', { name: '下一题', exact: true })
  await next.waitFor()
  const issued = page.waitForRequest(req => req.url().includes('/questions/next?'))
  await next.click()
  assert.equal((await issued).postDataJSON().mode, 'review')
  await layer.locator('h3').filter({ hasText: 'greet' }).waitFor()
  assert.equal(await meter.textContent(), '25 / 50')
  await capture('daily-review')
  await layer.getByRole('button', { name: '退出背单词' }).click()
  const resumed = page.waitForRequest(req => req.url().includes('/questions/next?'))
  await actions.first().click()
  assert.equal((await resumed).postDataJSON().mode, 'review')
  await layer.locator('h3').filter({ hasText: 'greet' }).waitFor()
  assert.equal(await meter.textContent(), '25 / 50')
  for (let i = 0; i < 25; i++) {
    await layer.locator('.options button').first().click()
    // The last word of the day leads to the summary instead of another question.
    await layer.getByRole('button', { name: i < 24 ? '下一题' : '查看小结', exact: true }).click()
  }
  await layer.getByRole('heading', { name: '今日学习已完成' }).waitFor()
  assert.equal(await meter.textContent(), '50 / 50')
  await layer.getByRole('button', { name: '返回今日' }).click()
  await page.getByText('今天已打卡', { exact: false }).waitFor()
  await page.getByText('累计已打卡 1 天', { exact: true }).waitFor()
  await page.getByRole('button', { name: '再来一组', exact: true, disabled: false }).waitFor()
  assert.deepEqual(await actions.allTextContents(), ['再来一组'])
  const evidence = (await (await fetch(base + '/__evidence')).json()).data
  assert.equal(evidence.requests.some(request => request.mode === 'extra-review'), false)
  await page.getByText('今天的任务都做完了。再来一组，最多可复习 50 个词。', { exact: true }).waitFor()
  await capture('daily-complete')
  const progressReads = []
  page.on('request', request => { if (new URL(request.url()).pathname.endsWith('/today')) progressReads.push(request) })
  const extraRequest = page.waitForRequest(req => req.url().includes('/questions/next?'))
  await actions.first().click()
  assert.equal((await extraRequest).postDataJSON().mode, 'extra-review')
  await layer.getByText('本组复习进度', { exact: true }).waitFor()
  await layer.locator('.options button').first().click()
  await next.click()
  await layer.locator('h3').filter({ hasText: 'greet' }).waitFor()
  assert.equal(await meter.textContent(), '1 / 50')
  assert.equal(progressReads.length, 0, 'use issued and scored batch progress until exiting')
  await capture('extra-review-50')
  await layer.getByRole('button', { name: '退出背单词' }).click()
  await page.getByText('上次复习到 1 / 50，可以接着做完。', { exact: true }).waitFor()
  assert.match(await page.locator('.meter-label').innerText(), /50 \/ 50/)
  await actions.first().click()
  await layer.locator('h3').filter({ hasText: 'greet' }).waitFor()
  assert.equal(await meter.textContent(), '1 / 50')
  await page.close()
}

// Scoring disables the pressed option, so focus moves to the next step and stays inside the layer.
async function repeatedTapsAndBack(base) {
  await fetch(base + '/__control', { method: 'POST', body: JSON.stringify({ reset: true }) })
  await fetch(base + '/__control', { method: 'POST', body: JSON.stringify({ dailyTarget: 25, learned: 3, audioScenario: 'missing' }) })
  const page = await browser.newPage({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true, reducedMotion: 'reduce' })
  const answers = []
  page.on('request', request => { if (request.url().includes('/answer?')) answers.push(request.postDataJSON()) })
  await openToday(page, base)
  const layer = page.locator('.study'), start = page.getByRole('button', { name: /^(开始|继续)学习$/ })
  const center = async locator => { const box = await locator.boundingBox(); return [box.x + box.width / 2, box.y + box.height / 2] }
  // The second tap of a pair lands on whatever took the button's place.
  const twice = async (locator, appeared) => {
    const [x, y] = await center(locator)
    await page.mouse.click(x, y); await appeared.waitFor(); await page.mouse.click(x, y)
    await page.waitForTimeout(500)
  }
  await start.waitFor(); await page.waitForTimeout(500)
  await twice(start, layer.locator('.options button').first())
  assert.equal(answers.length, 0, 'opening twice does not answer the first question')
  // A slow answer keeps the keyboard in the layer and is announced once it takes longer than a moment.
  await page.route('**/answer?*', async route => { await new Promise(resolve => setTimeout(resolve, 1500)); await route.continue() }, { times: 1 })
  await layer.locator('.options button').first().press('Enter')
  await layer.getByRole('status').filter({ hasText: '正在提交…' }).waitFor({ state: 'attached' })
  assert.equal(await page.evaluate(() => !!document.activeElement.closest('.study')), true)
  const next = layer.getByRole('button', { name: '下一题', exact: true }), unknown = layer.getByRole('button', { name: '不认识', exact: true })
  await next.waitFor(); await page.waitForTimeout(500)
  await twice(next, unknown)
  assert.equal(answers.length, 1, 'the second tap on 下一题 does not give up the new question')
  // After a pause the same spot answers again.
  await page.waitForTimeout(700)
  await page.mouse.click(...await center(unknown)); await next.waitFor()
  assert.deepEqual([answers.length, answers[1].unknown], [2, true])
  // Back closes the layer and stays in the portal; ✕ leaves no extra history entry behind.
  await page.goBack(); await layer.waitFor({ state: 'detached' }); await start.waitFor()
  await page.waitForFunction(() => /^(开始|继续)学习$/.test(document.activeElement?.textContent.trim()))
  // The calendar opens below the fold and comes into view.
  await page.setViewportSize({ width: 375, height: 667 }); await page.locator('.strip').click()
  await page.locator('.calendar-legend').waitFor()
  await page.waitForFunction(() => { const box = document.querySelector('.calendar').getBoundingClientRect(), hit = document.elementFromPoint(box.x + 20, box.bottom - 4); return !!hit?.closest('.calendar') })
  await page.locator('.strip').click(); await page.setViewportSize({ width: 390, height: 844 })
  await page.waitForTimeout(500); await start.press('Enter'); await layer.waitFor()
  assert.equal(await page.evaluate(() => !!history.state?.studyLayer), true)
  await layer.getByRole('button', { name: '退出背单词' }).click(); await layer.waitFor({ state: 'detached' })
  await page.waitForFunction(() => !history.state?.studyLayer)
  // Tapping on while the next question loads never answers it, until the learner pauses.
  await page.waitForTimeout(500); await start.press('Enter'); await layer.locator('.options button').first().press('Enter'); await next.waitFor(); await page.waitForTimeout(500)
  const given = answers.length, spot = await center(next)
  await page.route('**/questions/next?*', async route => { await new Promise(resolve => setTimeout(resolve, 1200)); await route.continue() }, { times: 1 })
  for (let tap = 0; tap < 6; tap++) { await page.mouse.click(...spot); await page.waitForTimeout(350) }
  await unknown.waitFor()
  assert.equal(answers.length, given, 'impatient taps do not give up the new question')
  await page.waitForTimeout(1100); await page.mouse.click(...spot); await next.waitFor()
  assert.equal(answers.length, given + 1)
  await layer.getByRole('button', { name: '退出背单词' }).click(); await layer.waitFor({ state: 'detached' })
  // Steady quick tapping still gets through now and then, so the buttons never seem dead.
  await page.waitForTimeout(500); await start.press('Enter'); await unknown.waitFor(); await page.waitForTimeout(500)
  const before = answers.length, [x, y] = await center(unknown)
  for (let tap = 0; tap < 24; tap++) { await page.mouse.click(x, y); await page.waitForTimeout(200) }
  assert.ok(answers.length >= before + 2, 'tapping every 200 ms goes on answering')
  await layer.getByRole('button', { name: '退出背单词' }).click(); await layer.waitFor({ state: 'detached' })
  // A reload closes the layer, so its history entry must not swallow the next Back.
  await page.waitForTimeout(500); await start.press('Enter'); await layer.waitFor()
  await page.reload(); await page.waitForFunction(() => !history.state?.studyLayer)
  await page.close()
}

// At the desktop layout's width a tablet still types on the screen, so the session ends above the keyboard.
async function sidewaysTablet(base) {
  await fetch(base + '/__control', { method: 'POST', body: JSON.stringify({ reset: true }) })
  await fetch(base + '/__control', { method: 'POST', body: JSON.stringify({ direction: 'FormFill', learned: 1, audioScenario: 'missing' }) })
  const page = await browser.newPage({ viewport: { width: 1180, height: 820 }, hasTouch: true, reducedMotion: 'reduce' })
  await openToday(page, base)
  // The tabs of the page follow the arrow keys.
  const tabs = page.locator('.vocabulary-tabs [role="tab"]')
  await tabs.first().focus(); await page.keyboard.press('ArrowRight')
  assert.deepEqual([await tabs.nth(1).getAttribute('aria-selected'), await page.evaluate(() => document.activeElement.textContent)], ['true', '学习计划'])
  // With a modifier the key stays the browser's, such as Alt+Left for Back.
  const free = (locator, modifier) => locator.evaluate((element, modifier) => element.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft', [modifier]: true, bubbles: true, cancelable: true })), modifier)
  for (const modifier of ['altKey', 'ctrlKey', 'metaKey']) assert.equal(await free(tabs.nth(1), modifier), true, `the tabs leave ${modifier} alone`)
  assert.equal(await tabs.nth(1).getAttribute('aria-selected'), 'true')
  await page.keyboard.press('Home'); assert.equal(await tabs.first().getAttribute('aria-selected'), 'true')
  await page.getByRole('button', { name: /^(开始|继续)学习$/ }).click()
  await page.locator('.study .letter-input').first().waitFor()
  const letters = page.locator('.study .letter-input')
  await letters.last().focus()
  for (const modifier of ['altKey', 'ctrlKey', 'metaKey']) assert.equal(await free(letters.last(), modifier), true, `a blank leaves ${modifier} alone`)
  assert.equal(await letters.last().evaluate(element => element === document.activeElement), true)
  await page.keyboard.press('ArrowLeft'); assert.equal(await letters.last().evaluate(element => element === document.activeElement), false)
  const visible = height => page.evaluate(height => {
    Object.defineProperty(visualViewport, 'height', { value: height, configurable: true }); visualViewport.dispatchEvent(new Event('resize'))
  }, height)
  const bottom = selector => page.locator(selector).last().evaluate(element => element.getBoundingClientRect().bottom)
  await visible(420); await page.waitForTimeout(100)
  assert.ok(await bottom('.study .letter-input') < await bottom('.study-foot button') && await bottom('.study-foot button') <= 420, 'letters and buttons stay above the keyboard')
  // With less room the word and its relation stay in sight while the last blank is filled.
  await visible(330); await page.locator('.study .letter-input').last().focus(); await page.waitForTimeout(100)
  assert.equal(await page.evaluate(() => { const area = document.querySelector('.study-main').getBoundingClientRect(), seen = element => { const box = element.getBoundingClientRect(); return box.top >= area.top - 1 && box.bottom <= area.bottom + 1 }
    return [...document.querySelectorAll('.study .link-word, .study .link-tag, .study .link-meaning'), document.activeElement].every(seen) }), true, 'the prompt stays above the letters')
  await visible(820); await page.waitForTimeout(100)
  assert.ok(await bottom('.study-foot button') > 600, 'the session grows back without the keyboard')
  // Leaving for the tutor keeps the note that brings the student back there after a reload.
  await page.getByRole('button', { name: '答疑', exact: true }).first().click()
  await page.waitForFunction(() => !history.state?.studyLayer && !!history.state?.tutorSession)
  await page.close()
}

async function studyControls(base, width) {
  await fetch(base + '/__control', { method: 'POST', body: JSON.stringify({ reset: true }) })
  await fetch(base + '/__control', { method: 'POST', body: JSON.stringify({ dailyTarget: 25, learned: 3, audioScenario: 'missing' }) })
  const page = await browser.newPage({ viewport: { width, height: 667 }, reducedMotion: 'reduce' })
  alternateClicks(page)
  let issued = 0
  await page.route('**/questions/next?*', async route => {
    issued++
    const reply = await route.fetch(), body = await reply.json()
    if (body.data?.question?.direction === 'EnglishToChinese') body.data.question.prompt = 'telecommunications'
    await route.fulfill({ response: reply, json: body })
  })
  await openToday(page, base)
  await page.getByRole('button', { name: /^(开始|继续)学习$/ }).click()
  const layer = page.locator('.study'), word = layer.locator('h3')
  await word.filter({ hasText: 'telecommunications' }).waitFor()
  const lines = await word.evaluate(element => { const range = document.createRange(); range.selectNodeContents(element); return new Set([...range.getClientRects()].map(rect => rect.top)).size })
  assert.equal(lines, 1, 'a long word is never broken between letters')
  assert.equal(await word.evaluate(element => element.scrollWidth <= element.clientWidth + 1), true)
  const focused = () => page.evaluate(() => document.activeElement.textContent.trim())
  await layer.locator('.options button').first().click()
  await page.waitForFunction(() => document.activeElement?.textContent.trim() === '下一题')
  if (width < 1024) {
    for (let i = 0; i < 6; i++) { await page.keyboard.press('Tab'); assert.equal(await page.evaluate(() => !!document.activeElement.closest('.study')), true) }
    await layer.getByRole('button', { name: '下一题', exact: true }).focus()
  }
  // A held key repeats keydown; only the first press moves on.
  await page.keyboard.down('Enter'); await page.keyboard.down('Enter'); await page.keyboard.down('Enter'); await page.keyboard.up('Enter')
  await layer.getByRole('button', { name: '不认识', exact: true }).waitFor()
  assert.equal(issued, 2)
  assert.equal(await focused() === '下一题', false)
  assert.equal(await page.evaluate(() => document.activeElement.classList.contains('study')), true)
  await page.close()
}

// A long meaning takes smaller type instead of pushing the last option off a small phone.
async function longMeaning(base) {
  await fetch(base + '/__control', { method: 'POST', body: JSON.stringify({ reset: true }) })
  await fetch(base + '/__control', { method: 'POST', body: JSON.stringify({ dailyTarget: 25, learned: 3, audioScenario: 'missing' }) })
  const page = await browser.newPage({ viewport: { width: 375, height: 553 }, reducedMotion: 'reduce' })
  await page.route('**/questions/next?*', async route => {
    const reply = await route.fetch(), body = await reply.json()
    Object.assign(body.data.question, { direction: 'ChineseToEnglish', prompt: '（尤指在困难、危险或令人不快的情况下所表现出来的）勇气；胆量；魄力；（使）感到有信心；鼓起勇气去做某事' })
    await route.fulfill({ response: reply, json: body })
  })
  await openToday(page, base)
  await page.getByRole('button', { name: /^(开始|继续)学习$/ }).click()
  await page.locator('.study h3').filter({ hasText: '勇气' }).waitFor()
  for (const [width, height] of [[375, 553], [320, 568], [375, 667], [390, 664], [667, 375], [1280, 600]]) {
    await page.setViewportSize({ width, height }); await page.waitForTimeout(100)
    const layout = await page.evaluate(() => {
      const area = document.querySelector('.study-main'), word = document.querySelector('.study h3'), tag = document.querySelector('.study-kind'), range = document.createRange()
      range.selectNodeContents(word)
      const label = tag.getBoundingClientRect(), covered = label.width > 0 && [...range.getClientRects()].some(line => line.top < label.bottom && line.left < label.right && line.bottom > label.top)
      return { hidden: area.scrollHeight - area.clientHeight, covered, size: parseFloat(getComputedStyle(word).fontSize) }
    })
    assert.ok(layout.hidden <= 1 && !layout.covered && layout.size >= 16, `${width}x${height} shows the whole question: ${JSON.stringify(layout)}`)
  }
  await page.close()
}

// The keyboard always has somewhere to go on: after a failure, a retry, a pronunciation and the last question.
async function keyboardThroughFailures(base, width) {
  await fetch(base + '/__control', { method: 'POST', body: JSON.stringify({ reset: true }) })
  await fetch(base + '/__control', { method: 'POST', body: JSON.stringify({ dailyTarget: 25, learned: 3, audioScenario: 'missing' }) })
  const page = await browser.newPage({ viewport: { width, height: 667 }, reducedMotion: 'reduce' })
  let failing = '', issued = 0, ending = false, slowNext = 0
  const refuse = status => route => route.fulfill({ status, contentType: 'application/json', body: JSON.stringify({ success: false, errorCode: 'VOCAB_INVALID_REQUEST' }) })
  await page.route('**/today?*', route => failing === 'today' ? refuse(503)(route) : route.continue())
  await page.route('**/answer?*', route => failing === 'answer' ? refuse(503)(route) : failing === 'refused' ? refuse(400)(route) : route.continue())
  await page.route('**/audio?*', async route => { await new Promise(resolve => setTimeout(resolve, 400)); await route.continue() })
  await page.route('**/questions/next?*', async route => { issued++; if (slowNext) await new Promise(resolve => setTimeout(resolve, slowNext)); return ending ? route.fulfill({ contentType: 'application/json', body: JSON.stringify({ success: true, data: { status: 'done', reason: 'scope-exhausted' } }) }) : route.continue() })
  const focused = label => page.waitForFunction(text => document.activeElement?.textContent.trim() === text, label)
  failing = 'today'; await openToday(page, base)
  const retry = page.getByRole('button', { name: '重试', exact: true }).first()
  await retry.waitFor(); await retry.focus(); await page.keyboard.press('Enter')
  await page.waitForTimeout(300); await focused('重试')
  failing = ''; await page.keyboard.press('Enter')
  await page.waitForFunction(() => /^(开始|继续)学习$/.test(document.activeElement?.textContent.trim()))
  await page.keyboard.press('Enter')
  const layer = page.locator('.study'), option = layer.locator('.options button').first()
  await option.waitFor()
  assert.equal(await page.evaluate(() => document.getElementById(document.querySelector('.study').getAttribute('aria-describedby'))?.textContent.trim().length > 0), true)
  failing = 'answer'; await page.keyboard.press('1'); await focused('重试')
  failing = ''; await page.keyboard.press('Enter'); await focused('下一题')
  assert.equal(issued, 1)
  // Enter twice on the pronunciation button plays it; it never leaves the question.
  const audio = layer.getByRole('button', { name: /^播放.音$/ }).first()
  await audio.focus(); await page.keyboard.press('Enter'); await page.keyboard.press('Enter')
  await page.waitForTimeout(300)
  assert.equal(issued, 1); assert.match(await page.evaluate(() => document.activeElement.getAttribute('aria-label') ?? ''), /^播放.音$/)
  // A slow next question keeps the focus in the layer and is announced as well.
  slowNext = 2500
  await layer.getByRole('button', { name: '下一题', exact: true }).focus(); await page.keyboard.press('Enter')
  await layer.getByRole('status').filter({ hasText: '正在读取…' }).waitFor({ state: 'attached' })
  assert.equal(await page.evaluate(() => !!document.activeElement.closest('.study')), true)
  slowNext = 0
  await layer.getByRole('button', { name: '不认识', exact: true }).waitFor()
  failing = 'refused'; await page.keyboard.press('1'); await focused('下一题')
  assert.equal(await layer.getByRole('button', { name: '重试' }).count(), 0)
  assert.equal(await page.evaluate(() => document.querySelector('.options .wrong, .options .selected')?.getAnimations().length ?? 0), 0, 'reduced motion does not shake')
  failing = ''; ending = true; await page.keyboard.press('Enter'); await layer.locator('h2').waitFor()
  await page.waitForFunction(() => document.activeElement?.tagName === 'H2')
  assert.match(await layer.locator('.spoken').textContent(), /本轮正确率/)
  await page.close()
}

// Forced colours remove backgrounds and shadows; borders must still show the blanks and tell right from wrong.
async function forcedColours(base) {
  await fetch(base + '/__control', { method: 'POST', body: JSON.stringify({ reset: true }) })
  await fetch(base + '/__control', { method: 'POST', body: JSON.stringify({ direction: 'FormFill', learned: 1, audioScenario: 'missing' }) })
  const page = await browser.newPage({ viewport: { width: 390, height: 844 }, forcedColors: 'active', reducedMotion: 'reduce' })
  await openToday(page, base)
  await page.getByRole('button', { name: /^(开始|继续)学习$/ }).click()
  const blank = page.locator('.study .letter-input').first(); await blank.waitFor()
  assert.equal(await blank.evaluate(element => getComputedStyle(element).borderTopStyle), 'solid')
  for (const input of await page.locator('.study .letter-input').all()) await input.fill('z')
  await page.locator('.study').getByRole('button', { name: '提交', exact: true }).click()
  await page.locator('.study .letter-input.wrong').first().waitFor()
  assert.equal(await page.locator('.study .letter-input.wrong').first().evaluate(element => getComputedStyle(element).borderTopStyle), 'dashed')
  await page.close()
}

async function exercise(base, direction, free) {
  const control = async body => (await fetch(base + '/__control', { method: 'POST', body: JSON.stringify(body) })).json()
  await control({ reset: true })
  await control({ direction, noPlan: free, learned: free ? 0 : 1, audioScenario: 'missing' })
  const page = await browser.newPage({ viewport: { width: 375, height: 667 }, isMobile: true, hasTouch: true })
  alternateClicks(page)
  const errors = []
  page.on('pageerror', error => errors.push(error.message))
  await openToday(page, base)
  const issued = page.waitForRequest(req => req.url().includes(free ? '/reviews/next?' : '/questions/next?'))
  await page.getByRole('button', { name: free ? '开始复习' : '继续学习', exact: true }).click()
  if (!free) assert.equal((await issued).postDataJSON().mode, 'review')
  const layer = page.locator('.study')
  const diagram = layer.locator('.link')
  const tag = diagram.locator('.link-tag')
  await diagram.waitFor()
  // Relation names stay English until the answer is scored.
  assert.doesNotMatch(await layer.innerText(), /过去式|过去分词/)
  if (!free) {
    const readTypography = element => {
      const { fontFamily, fontSize, fontWeight, fontVariantNumeric } = getComputedStyle(element)
      return { fontFamily, fontSize, fontWeight, fontVariantNumeric }
    }
    const todayProgress = page.locator('.meter-label').filter({ hasText: '今日学习进度' }).locator('b')
    const studyProgress = layer.locator('.study-progress-text b')
    assert.equal(await studyProgress.textContent(), '1 / 2')
    const card = await todayProgress.evaluate(readTypography)
    assert.equal(card.fontSize, '15px')
    assert.deepEqual(await studyProgress.evaluate(readTypography), { ...card, fontSize: '13px' })
  }
  const audio = layer.getByRole('button', { name: '播放英音' })
  assert.equal(await audio.count(), direction === 'RelationChoice' ? 1 : 0)
  const post = page.waitForRequest(request => /\/answer\?/.test(request.url()))
  if (direction === 'FormFill') {
    assert.equal(await diagram.locator('.link-word').innerText(), 'go')
    assert.equal(await tag.innerText(), 'past tense')
    assert.equal(await diagram.locator('.link-meaning').innerText(), '去了')
    const blanks = layer.locator('.letter-input')
    assert.equal(await blanks.count(), 3)
    await blanks.first().focus()
    await page.keyboard.type('ent')
    await page.keyboard.press('Enter')
    assert.deepEqual((await post).postDataJSON().letters, ['e', 'n', 't'])
    await layer.locator('.letter-input.correct').nth(2).waitFor()
    assert.equal(await layer.locator('.correct-word strong').count(), 0)
    assert.match(await tag.innerText(), /past tense\s*过去式/)
  } else {
    if (direction === 'FormChoice') {
      assert.equal(await diagram.locator('.link-word').innerText(), 'go')
      assert.equal(await tag.innerText(), 'past tense')
      assert.equal(await diagram.locator('.link-slot').innerText(), '?')
    } else {
      assert.deepEqual(await diagram.locator('.link-word').allInnerTexts(), ['go', 'went'])
      assert.equal(await tag.innerText(), '?')
      assert.deepEqual(await layer.locator('.options .text').allInnerTexts(),
        ['past tense', 'past participle', '-ing form', 'third-person singular'])
    }
    await page.keyboard.press('1')
    assert.equal((await post).postDataJSON().optionId, 'a')
    await layer.locator('.options button.correct').waitFor()
    assert.match(await tag.innerText(), /past tense\s*过去式/)
    if (direction === 'FormChoice') assert.equal(await diagram.locator('.link-slot').innerText(), 'went')
    else assert.match(await layer.locator('.options button.correct .text').innerText(), /past tense\s*过去式/)
  }
  await layer.getByRole('button', { name: /^(下一题|查看小结)$/ }).waitFor()
  assert.equal(await audio.isVisible(), true)
  assert.equal(await page.evaluate(() => document.documentElement.scrollWidth > innerWidth + 1), false)
  assert.equal(await layer.locator('.study-main').evaluate(element => element.scrollWidth > element.clientWidth + 1), false)
  assert.deepEqual(errors, [])
  await page.close()
}

main().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => {
  if (browser) await browser.close()
  if (fixture) fixture.kill('SIGTERM')
})
