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
  console.log('Six 375 px daily/free review flows passed: linked prompts, keyboard answers, audio and no horizontal overflow.')
}

async function exercise(base, direction, free) {
  const control = async body => (await fetch(base + '/__control', { method: 'POST', body: JSON.stringify(body) })).json()
  await control({ reset: true })
  await control({ direction, noPlan: free, audioScenario: 'missing' })
  const page = await browser.newPage({ viewport: { width: 375, height: 667 }, isMobile: true, hasTouch: true })
  const errors = []
  page.on('pageerror', error => errors.push(error.message))
  await page.addInitScript(() => {
    const token = `eyJhbGciOiJub25lIn0.${btoa(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 }))}.fixture`
    const students = [{ id: '11111111-1111-1111-1111-111111111111', name: 'Fixture learner', isDefault: true }]
    localStorage.setItem('authToken', token)
    localStorage.setItem('userData', JSON.stringify({ userInfo: { userId: 'fixture-account', username: 'fixture-account' }, students, hasStudent: true }))
    localStorage.setItem('lastSelectedStudentId', students[0].id)
  })
  await page.goto(base)
  await page.getByRole('button', { name: '日常', exact: true }).click()
  await page.getByRole('button', { name: '开始复习', exact: true }).click()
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
    const todayProgress = page.locator('.meter-label').filter({ hasText: '今日复习' }).locator('b')
    const studyProgress = layer.locator('.study-progress-text b')
    assert.equal(await studyProgress.textContent(), '0 / 1')
    assert.deepEqual(await studyProgress.evaluate(readTypography), await todayProgress.evaluate(readTypography))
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
