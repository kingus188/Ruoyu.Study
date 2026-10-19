/* Real User Portal build with local daily/free-review fixtures only. */
const assert = require('node:assert/strict')
const fs = require('node:fs/promises'), path = require('node:path')
const { spawn } = require('node:child_process')
const { chromium } = require('playwright')
const root = path.resolve(__dirname, '../..'), errors = [], external = []
const examples = { phrase: 3, five: 5, apostrophe: 3, hyphen: 2, long: 2, single: 1, unicode: 2 }
let browser, fixture, base, flows = 0
async function control(body) { const response = await fetch(base + '/__control', { method: 'POST', body: JSON.stringify(body) }); assert.equal(response.status, 200) }
async function rows(page) { return page.locator('.letter-group').evaluateAll(groups => new Set(groups.map(group => Math.round(group.getBoundingClientRect().top))).size) }
async function layout(page) {
  assert.deepEqual(await page.evaluate(() => {
    const issues = [], layer = document.querySelector('.study'), main = layer.querySelector('.study-main'), row = layer.querySelector('.letter-word')
    const footer = layer.querySelector('.study-foot').getBoundingClientRect(), bounds = layer.getBoundingClientRect()
    if (document.documentElement.scrollWidth > innerWidth + 1 || row.scrollWidth > row.clientWidth + 1) issues.push('horizontal overflow')
    if (footer.bottom > bounds.bottom + 1 || footer.top < bounds.top) issues.push('footer outside visible layer')
    if (innerHeight >= 667 && main.scrollHeight > main.clientHeight + 1) issues.push('normal-height question needs scroll')
    for (const group of row.children) {
      const children = Array.from(group.children, element => element.getBoundingClientRect())
      if (children.some(element => Math.abs(element.top - children[0].top) > 1)) issues.push('split word')
    }
    if (layer.querySelector('.study-dir') || /每组是一个词|短语 ·/.test(layer.textContent)) issues.push('redundant question instructions')
    return issues
  }), [])
}
async function open(width, height, free, example) {
  await control({ reset: true }); await control({ direction: 'FillLetters', noPlan: free, fillExample: example })
  const page = await browser.newPage({ viewport: { width, height } })
  page.on('pageerror', error => errors.push(error.message))
  page.on('console', message => {
    if (message.type() !== 'error') return
    // Free-review discovery intentionally returns this documented 404 before loading reviews.
    if (message.text().includes('404 (Not Found)') && /\/api\/vocabulary\/students\/[^/]+\/today\?/.test(message.location().url)) return
    errors.push(`${message.text()} ${message.location().url}`)
  })
  page.on('request', request => { if (!request.url().startsWith(base) && !/^(data:|blob:)/.test(request.url())) external.push(request.url()) })
  await page.addInitScript(() => {
    const token = `eyJhbGciOiJub25lIn0.${btoa(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 }))}.fixture`
    const students = [{ id: '11111111-1111-1111-1111-111111111111', name: '验收学生甲', isDefault: true }]
    localStorage.setItem('authToken', token)
    localStorage.setItem('userData', JSON.stringify({ userInfo: { userId: 'fixture-account', username: 'fixture-account' }, students, hasStudent: true }))
    localStorage.setItem('lastSelectedStudentId', students[0].id)
  })
  await page.goto(base)
  await page.getByRole('button', { name: '单词', exact: true }).click()
  await page.getByRole('button', { name: free ? '开始复习' : '复习到期词', exact: true }).click()
  await page.locator('.letter-group').first().waitFor()
  await page.waitForFunction(count => {
    const groups = document.querySelectorAll('.letter-group')
    return groups.length === count && (count === 1 || document.querySelector('.letter-word').classList.contains('stacked'))
  }, examples[example])
  return page
}
async function screenshot(page, name) {
  if (!process.env.PROTOTYPE_SCREENSHOT_DIR) return
  await fs.mkdir(process.env.PROTOTYPE_SCREENSHOT_DIR, { recursive: true })
  await page.screenshot({ path: path.join(process.env.PROTOTYPE_SCREENSHOT_DIR, name), animations: 'disabled' })
}
(async () => {
  try {
    fixture = spawn(process.execPath, [path.join(__dirname, 'vocabulary-learning-fixture.cjs')], { cwd: root, stdio: ['ignore', 'pipe', 'pipe'] })
    base = await new Promise((resolve, reject) => {
      const timer = setTimeout(() => reject(Error('Fixture startup timed out')), 10000)
      fixture.stdout.on('data', data => { const match = String(data).match(/http:\/\/127\.0\.0\.1:\d+/); if (match) { clearTimeout(timer); resolve(match[0]) } })
      fixture.once('error', reject); fixture.once('exit', code => { clearTimeout(timer); reject(Error(`Fixture exited: ${code}`)) })
    })
    browser = await chromium.launch({ headless: true })
    for (const [width, height] of [[320, 667], [375, 667], [390, 844], [1440, 900]]) {
      for (const free of [false, true]) for (const [example, count] of Object.entries(examples)) {
        const page = await open(width, height, free, example)
        await layout(page); assert.equal(await rows(page), count, `${example}: one word per row`)
        await page.getByRole('button', { name: '不认识', exact: true }).click()
        await page.getByRole('button', { name: '下一题', exact: true }).waitFor()
        await layout(page)
        await page.close(); flows++
      }
    }
    console.log(`PASS: ${flows} real-build daily/free-review flows, word integrity, separate rows and answer feedback`)
    const page = await open(390, 844, false, 'phrase'), inputs = page.locator('.letter-input')
    await page.keyboard.type('oo')
    assert.equal(await inputs.nth(2).evaluate(element => element === document.activeElement), true)
    await page.keyboard.press('Backspace')
    assert.equal(await inputs.nth(1).inputValue(), '')
    await inputs.nth(0).evaluate(element => {
      const clipboardData = new DataTransfer(); clipboardData.setData('text/plain', 'OoOwRo')
      element.dispatchEvent(new ClipboardEvent('paste', { bubbles: true, cancelable: true, clipboardData }))
    })
    await inputs.last().press('Enter'); await page.getByRole('button', { name: '下一题', exact: true }).waitFor()
    assert.equal(await page.locator('.letter-input.correct').count(), 6)
    assert.equal(await page.locator('.correct-word strong').innerText(), 'look forward to')
    await layout(page); assert.equal(await rows(page), 3)
    await page.close()

    const resizing = await open(390, 844, true, 'five')
    await resizing.setViewportSize({ width: 390, height: 355 })
    await resizing.waitForFunction(() => document.querySelector('.study').clientHeight === innerHeight && !document.querySelector('.letter-word').classList.contains('stacked'))
    assert.ok(await rows(resizing) < 5); await layout(resizing)
    await resizing.setViewportSize({ width: 390, height: 844 })
    await resizing.waitForFunction(() => document.querySelector('.letter-word').classList.contains('stacked'))
    assert.equal(await rows(resizing), 5); await layout(resizing); await resizing.close()
    const preview = await open(390, 844, false, 'phrase')
    await screenshot(preview, 'implemented-phrase-mobile.png'); await preview.close()
    assert.deepEqual(errors, [], 'no browser errors'); assert.deepEqual(external, [], 'no external requests')
    console.log('PASS: cross-word typing/backspace/paste/scoring, compact-height fallback and resize recovery')
  } finally {
    if (browser) await browser.close()
    if (fixture && fixture.exitCode === null) { const stopped = new Promise(resolve => fixture.once('exit', resolve)); fixture.kill(); await stopped }
  }
})().catch(error => { console.error(error); process.exitCode = 1 })
