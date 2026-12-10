// Real User Portal production build with loopback question and answer fixtures.
const assert = require('node:assert/strict')
const path = require('node:path')
const { spawn } = require('node:child_process')
const { chromium } = require('playwright')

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
  await openToday(page, base)
  const actions = page.locator('.modes-row button')
  await page.getByText('新词 25 个 · 复习 25 个').waitFor()
  assert.deepEqual(await actions.allTextContents(), ['开始学习', '再来一组'])
  assert.equal(await actions.nth(1).isDisabled(), true)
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
    await next.click()
  }
  await layer.getByRole('heading', { name: '今日学习已完成' }).waitFor()
  assert.equal(await meter.textContent(), '50 / 50')
  await layer.getByRole('button', { name: '返回今日' }).click()
  await page.getByText('今天已打卡', { exact: false }).waitFor()
  await page.getByText('累计已打卡 1 天', { exact: true }).waitFor()
  assert.equal(await actions.first().isDisabled(), true)
  await page.getByRole('button', { name: '再来一组', exact: true, disabled: false }).waitFor()
  const evidence = (await (await fetch(base + '/__evidence')).json()).data
  assert.equal(evidence.requests.some(request => request.mode === 'extra-review'), false)
  await page.getByText('再来一组可复习最多 50 个已学词。', { exact: true }).waitFor()
  await capture('daily-complete')
  const progressReads = []
  page.on('request', request => { if (new URL(request.url()).pathname.endsWith('/today')) progressReads.push(request) })
  const extraRequest = page.waitForRequest(req => req.url().includes('/questions/next?'))
  await actions.nth(1).click()
  assert.equal((await extraRequest).postDataJSON().mode, 'extra-review')
  await layer.getByText('本组复习进度', { exact: true }).waitFor()
  await layer.locator('.options button').first().click()
  await next.click()
  await layer.locator('h3').filter({ hasText: 'greet' }).waitFor()
  assert.equal(await meter.textContent(), '1 / 50')
  assert.equal(progressReads.length, 0, 'use issued and scored batch progress until exiting')
  await capture('extra-review-50')
  await layer.getByRole('button', { name: '退出背单词' }).click()
  await page.getByText('上次复习到 1 / 50，点「再来一组」继续。', { exact: true }).waitFor()
  assert.match(await page.locator('.meter-label').innerText(), /50 \/ 50/)
  await actions.nth(1).click()
  await layer.locator('h3').filter({ hasText: 'greet' }).waitFor()
  assert.equal(await meter.textContent(), '1 / 50')
  await page.close()
}

async function exercise(base, direction, free) {
  const control = async body => (await fetch(base + '/__control', { method: 'POST', body: JSON.stringify(body) })).json()
  await control({ reset: true })
  await control({ direction, noPlan: free, learned: free ? 0 : 1, audioScenario: 'missing' })
  const page = await browser.newPage({ viewport: { width: 375, height: 667 }, isMobile: true, hasTouch: true })
  const errors = []
  page.on('pageerror', error => errors.push(error.message))
  await openToday(page, base)
  const issued = page.waitForRequest(req => req.url().includes(free ? '/reviews/next?' : '/questions/next?'))
  await page.getByRole('button', { name: '开始学习', exact: true }).click()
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
  await layer.getByRole('button', { name: '下一题', exact: true }).waitFor()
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
