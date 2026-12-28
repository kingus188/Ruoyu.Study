/* Real User Portal build with local daily/free-review fixtures only. */
const assert = require('node:assert/strict')
const fs = require('node:fs/promises'), path = require('node:path')
const { spawn } = require('node:child_process')
const { chromium } = require('playwright')
const alternateClicks = require('./alternate-clicks.cjs')
const motionSettled = require('./motion-settled.cjs')
const root = path.resolve(__dirname, '../..'), errors = [], external = []
const examples = { phrase: 3, five: 5, apostrophe: 3, hyphen: 2, long: 2, single: 1, unicode: 2 }
let browser, fixture, base, flows = 0
async function control(body) { const response = await fetch(base + '/__control', { method: 'POST', body: JSON.stringify(body) }); assert.equal(response.status, 200) }
async function rows(page) { return page.locator('.letter-group').evaluateAll(groups => new Set(groups.map(group => Math.round(group.getBoundingClientRect().top))).size) }
async function settleLayout(page) { await page.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))) }
async function layout(page) {
  assert.deepEqual(await page.evaluate(() => {
    const issues = [], layer = document.querySelector('.study'), main = layer.querySelector('.study-main'), row = layer.querySelector('.letter-word')
    const footer = layer.querySelector('.study-foot').getBoundingClientRect(), bounds = layer.getBoundingClientRect()
    if (document.documentElement.scrollWidth > innerWidth + 1 || row.scrollWidth > row.clientWidth + 1) issues.push('horizontal overflow')
    if (footer.bottom > bounds.bottom + 1 || footer.top < bounds.top) issues.push('footer outside visible layer')
    if (visualViewport.height >= 667 && main.scrollHeight > main.clientHeight + 1) issues.push('normal-height question needs scroll')
    for (const group of row.children) {
      const children = Array.from(group.children, element => element.getBoundingClientRect())
      if (children.some(element => Math.abs(element.top - children[0].top) > 1)) issues.push('split word')
      const known = group.querySelector('.visible-letter')
      if (getComputedStyle(group).backgroundColor === 'rgba(0, 0, 0, 0)') issues.push('word is not its own chip')
      for (const input of group.querySelectorAll('.letter-input')) {
        const style = getComputedStyle(input)
        if (known && ['fontSize', 'fontFamily', 'fontWeight', 'lineHeight'].some(property =>
          style[property] !== getComputedStyle(known)[property])) issues.push('input typography differs from known letters')
        if (!/^Inter\b/.test(style.fontFamily)) issues.push('letters do not use the Latin sans typeface')
        if (style.backgroundColor === 'rgba(0, 0, 0, 0)' || style.boxShadow === 'none') issues.push('blank is not a tile')
        if (input.scrollWidth > input.clientWidth + 1) issues.push('letter clipped in its tile')
        const next = input.nextElementSibling
        if (next?.classList.contains('letter-input') && next.getBoundingClientRect().left - input.getBoundingClientRect().right < 2) issues.push('adjacent blanks touch')
      }
    }
    if (layer.querySelector('.study-dir') || /每组是一个词|短语 ·/.test(layer.textContent)) issues.push('redundant question instructions')
    if (innerWidth >= 1024) {
      // Desktop studies in the page beside the navigation rail; phones and tablets use the full-screen layer.
      const view = document.querySelector('.portal-view').getBoundingClientRect()
      if (!layer.classList.contains('is-inline') || !layer.closest('.portal-view') || getComputedStyle(document.querySelector('.portal-rail')).display === 'none') issues.push('desktop study left the page')
      if (bounds.bottom > view.bottom + 1 || getComputedStyle(document.querySelector('.vocabulary-tabs')).display !== 'none') issues.push('desktop study does not fill the content area')
    } else if (layer.classList.contains('is-inline') || layer.closest('.portal-view')) issues.push('mobile study is not full-screen')
    return issues
  }), [])
}
async function open(width, height, free, example, direction = 'FillLetters') {
  await control({ reset: true }); await control({ direction, noPlan: free, fillExample: example, reviewRepeat: true })
  const page = await browser.newPage({ viewport: { width, height }, reducedMotion: 'reduce' })
  alternateClicks(page)
  if (example === 'long-choice') await page.route('**/next?*', async route => {
    const response = await route.fetch(), body = await response.json()
    for (const option of body.data.question.options) option.text = direction === 'EnglishToChinese'
      ? '这是用于检查选项换行的较长中文释义，包含多个含义和一段补充说明。'
      : 'a longer English definition with several meanings and an additional explanation'
    await route.fulfill({ response, json: body })
  })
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
    // Keyboard-only visual viewport changes must not alter layout-viewport media queries.
    const viewport = window.visualViewport
    const nativeHeight = Object.getOwnPropertyDescriptor(VisualViewport.prototype, 'height').get.bind(viewport)
    const nativeTop = Object.getOwnPropertyDescriptor(VisualViewport.prototype, 'offsetTop').get.bind(viewport)
    let keyboard = null
    Object.defineProperty(viewport, 'height', { get: () => keyboard ? keyboard.height : nativeHeight() })
    Object.defineProperty(viewport, 'offsetTop', { get: () => keyboard ? keyboard.offsetTop : nativeTop() })
    window.__setVisualViewport = value => { keyboard = value; viewport.dispatchEvent(new Event('resize')); viewport.dispatchEvent(new Event('scroll')) }
  })
  await page.goto(base)
  await page.getByRole('button', { name: '日常', exact: true }).click()
  await page.getByRole('button', { name: /^(开始|继续)(学习|复习)$/ }).click()
  if (direction === 'FillLetters') {
    await page.locator('.letter-group').first().waitFor()
    await page.waitForFunction(count => {
      const groups = document.querySelectorAll('.letter-group')
      return groups.length === count && (count === 1 || document.querySelector('.letter-word').classList.contains('stacked'))
    }, examples[example])
  } else await page.locator('.options button').last().waitFor()
  return page
}
async function choiceLayout(page, fits) {
  assert.deepEqual(await page.evaluate(fits => {
    const issues = [], main = document.querySelector('.study-main'), saved = main.scrollTop
    const bounds = main.getBoundingClientRect(), footer = document.querySelector('.study-foot').getBoundingClientRect()
    const last = document.querySelector('.options button:last-child')
    main.scrollTop = 0
    if (fits && main.scrollHeight > main.clientHeight + 1) issues.push('normal choice question needs scrolling')
    if (document.querySelector('.study-prompt').getBoundingClientRect().top < bounds.top) issues.push('prompt beginning unreachable')
    if (main.scrollHeight <= main.clientHeight + 1 && last.getBoundingClientRect().bottom > bounds.bottom - 4) issues.push('fourth option clipped without scrolling')
    main.scrollTop = main.scrollHeight
    const option = last.getBoundingClientRect()
    if (option.bottom > bounds.bottom - 4 || option.bottom > footer.top - 4) issues.push('fourth option border clipped at scroll end')
    const hit = document.elementFromPoint(option.x + option.width / 2, option.bottom - 0.5)
    if (!last.contains(hit)) issues.push('fourth option bottom border covered')
    if (footer.bottom > document.querySelector('.study').getBoundingClientRect().bottom + 1) issues.push('footer outside study layer')
    if (document.documentElement.scrollWidth > innerWidth + 1) issues.push('horizontal overflow')
    if (/选择对应的(中文释义|英文单词)/.test(document.querySelector('.study-prompt').textContent)) issues.push('redundant choice instruction')
    main.scrollTop = saved
    return issues
  }, fits), [])
}
async function screenshot(page, name, options = {}) {
  if (!process.env.PROTOTYPE_SCREENSHOT_DIR) return
  await fs.mkdir(process.env.PROTOTYPE_SCREENSHOT_DIR, { recursive: true })
  await page.screenshot({ path: path.join(process.env.PROTOTYPE_SCREENSHOT_DIR, name), animations: 'disabled', ...options })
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
    for (const free of [false, true]) {
      const page = await open(375, 667, free, 'single', 'PartOfSpeechChoice')
      assert.equal(await page.locator('.study .link-word').innerText(), 'happiness')
      assert.equal(await page.locator('.study .link-tag').innerText(), 'adverb')
      assert.match(await page.locator('.study .link-slot').innerText(), /快乐地\s*\?/)
      assert.equal(await page.getByRole('button', { name: '播放英音' }).count(), 0)
      await choiceLayout(page, true)
      await page.keyboard.press('1')
      await page.getByRole('button', { name: /^(下一题|查看小结)$/ }).waitFor()
      assert.match(await page.locator('.options button.correct').innerText(), /happily/)
      assert.match(await page.locator('.study .link-tag').innerText(), /adverb\s*副词/)
      assert.match(await page.locator('.study .link-slot').innerText(), /快乐地\s*happily/)
      assert.equal(await page.getByRole('button', { name: '播放英音' }).isVisible(), true)
      await choiceLayout(page, true)
      await page.close()
    }
    console.log('PASS: daily/free part-of-speech choice at phone width')
    let choiceFlows = 0
    for (const [width, height] of [[1280, 720], [1280, 667], [375, 667], [390, 844], [375, 400], [1440, 900]]) {
      for (const free of [false, true]) for (const direction of ['EnglishToChinese', 'ChineseToEnglish']) for (const example of ['single', 'long-choice']) {
        const page = await open(width, height, free, example, direction)
        const fits = example === 'single' && height >= 667
        await choiceLayout(page, fits)
        for (const action of ['fourth', 'correct', 'unknown']) {
          if (action === 'unknown') await page.getByRole('button', { name: '不认识', exact: true }).click()
          else await page.locator('.options button').nth(action === 'fourth' ? 3 : 0).click()
          await page.getByRole('button', { name: /^(下一题|查看小结)$/ }).waitFor()
          if (action === 'fourth') assert.equal(await page.locator('.options button').last().evaluate(option =>
            option.getBoundingClientRect().bottom <= document.querySelector('.study-main').getBoundingClientRect().bottom - 4), true, 'scored fourth option retains space below its border')
          await choiceLayout(page, fits)
          if (action !== 'unknown') {
            if (!free) await control({ reviewRepeat: true })
            await page.getByRole('button', { name: /^(下一题|查看小结)$/ }).click()
            await page.getByRole('button', { name: '不认识', exact: true }).waitFor()
          }
        }
        if (width === 1280 && !free && direction === 'EnglishToChinese' && example === 'single') await screenshot(page, 'implemented-choice-short-desktop.png')
        await page.close(); choiceFlows++
      }
    }
    console.log(`PASS: ${choiceFlows} daily/free choice layouts, both directions, wrapped options and correct/wrong/unknown feedback; fourth borders remain reachable above fixed actions`)
    for (const [width, height] of [[320, 667], [375, 667], [390, 844], [1440, 900]]) {
      for (const free of [false, true]) for (const [example, count] of Object.entries(examples)) {
        const page = await open(width, height, free, example)
        await layout(page); assert.equal(await rows(page), count, `${example}: one word per row`)
        await page.getByRole('button', { name: '不认识', exact: true }).click()
        await page.getByRole('button', { name: /^(下一题|查看小结)$/ }).waitFor()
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
    await inputs.last().press('Enter'); await page.getByRole('button', { name: /^(下一题|查看小结)$/ }).waitFor()
    assert.equal(await page.locator('.letter-input.correct').count(), 6)
    assert.equal(await page.locator('.correct-word strong').innerText(), 'look forward to')
    await layout(page); assert.equal(await rows(page), 3)
    await page.close()

    for (const [typed, wrongCount] of [['nesto', 0], ['xesto', 1]]) {
      const word = await open(390, 844, false, 'single'), blanks = word.locator('.letter-input')
      await word.keyboard.type('n')
      assert.equal(await blanks.first().evaluate(input => input.classList.contains('filled')), true)
      await word.keyboard.press('Backspace')
      assert.equal(await blanks.first().inputValue(), '')
      assert.equal(await blanks.first().evaluate(input => input.classList.contains('filled')), false)
      await word.keyboard.type(typed)
      assert.deepEqual(await blanks.evaluateAll(inputs => inputs.map(input => input.value)), Array.from(typed))
      await layout(word)
      await word.getByRole('button', { name: '提交', exact: true }).click()
      await word.getByRole('button', { name: /^(下一题|查看小结)$/ }).waitFor()
      assert.equal(await word.locator('.letter-input.wrong').count(), wrongCount)
      assert.equal(await word.locator('.letter-input.correct').count(), 5 - wrongCount)
      // An exact spelling is already on the tiles; only a wrong answer repeats the word.
      if (wrongCount) assert.equal(await word.locator('.correct-word strong').innerText(), 'conversation')
      else assert.equal(await word.locator('.correct-word strong').count(), 0)
      assert.equal(await blanks.evaluateAll(inputs => inputs.every(input => input.disabled)), true)
      if (wrongCount) {
        const wrong = word.locator('.letter-input.wrong'), correct = word.locator('.letter-input.correct').first()
        // Both tiles fade from the same filled colour, so compare them once the fade ends.
        await motionSettled(wrong); await motionSettled(correct)
        assert.notEqual(await wrong.evaluate(input => getComputedStyle(input).backgroundColor), await correct.evaluate(input => getComputedStyle(input).backgroundColor))
      }
      await layout(word); await word.close()
    }
    console.log('PASS: shared Inter typography, separate blank tiles and word chips before/after correct and wrong answers; clearing restores empty blanks')

    const resizing = await open(390, 844, true, 'five')
    await resizing.setViewportSize({ width: 390, height: 355 })
    await resizing.waitForFunction(() => document.querySelector('.study').clientHeight === innerHeight && !document.querySelector('.letter-word').classList.contains('stacked'))
    assert.ok(await rows(resizing) < 5); await layout(resizing)
    await resizing.setViewportSize({ width: 390, height: 844 })
    await resizing.waitForFunction(() => document.querySelector('.letter-word').classList.contains('stacked'))
    assert.equal(await rows(resizing), 5); await layout(resizing); await resizing.close()
    for (const free of [false, true]) for (const example of ['phrase', 'five']) {
      const keyboard = await open(390, 844, free, example), blanks = keyboard.locator('.letter-input')
      for (const blank of [0, Math.floor(await blanks.count() / 2), await blanks.count() - 1]) {
        await blanks.nth(blank).focus()
        for (const box of [{ height: 380, offsetTop: 0 }, { height: 320, offsetTop: 120 }, { height: 260, offsetTop: 80 }]) {
          await keyboard.evaluate(box => window.__setVisualViewport(box), box)
          await keyboard.waitForFunction(height => document.querySelector('.study').clientHeight === height, box.height)
          await settleLayout(keyboard)
          await keyboard.waitForFunction(() => {
            const main = document.querySelector('.study-main').getBoundingClientRect(), active = document.activeElement.getBoundingClientRect()
            return active.top >= main.top && active.bottom <= main.bottom
          })
          assert.equal(await keyboard.evaluate(() => innerHeight), 844, 'keyboard leaves layout viewport unchanged')
          // The browser can pan the visual viewport before its event moves the layer; the page below must stay hidden.
          assert.deepEqual(await keyboard.evaluate(() => {
            const layer = document.querySelector('.study').getBoundingClientRect()
            return [layer.top / 2, (layer.bottom + innerHeight) / 2].filter(y => y < layer.top || y > layer.bottom)
              .map(y => document.elementFromPoint(innerWidth / 2, y)?.className)
          }), box.offsetTop ? ['study-backdrop', 'study-backdrop'] : ['study-backdrop'], 'area outside the keyboard-sized layer shows the backdrop, not the page')
          if (example === 'five' || box.height <= 320) assert.ok(await rows(keyboard) < examples[example], 'insufficient keyboard height compacts whole words')
          else assert.equal(await rows(keyboard), examples[example], 'spare keyboard height still prefers one word per row')
          await layout(keyboard)
          assert.deepEqual(await keyboard.evaluate(() => {
            const issues = [], main = document.querySelector('.study-main'), layer = document.querySelector('.study').getBoundingClientRect()
            const footer = document.querySelector('.study-foot').getBoundingClientRect()
            if (Math.abs(layer.top - visualViewport.offsetTop) > 1 || Math.abs(layer.bottom - visualViewport.offsetTop - visualViewport.height) > 1) issues.push('layer outside visual viewport')
            if (footer.bottom > layer.bottom + 1 || footer.top < layer.top) issues.push('footer obscured')
            if (scrollY !== 0) issues.push('background page scrolled')
            main.scrollTop = 0
            if (document.querySelector('.study-prompt h3').getBoundingClientRect().top < main.getBoundingClientRect().top) issues.push('prompt beginning unreachable')
            main.scrollTop = main.scrollHeight
            const blanks = Array.from(document.querySelectorAll('.letter-input'))
            if (blanks.at(-1).getBoundingClientRect().bottom > main.getBoundingClientRect().bottom + 1) issues.push('last blank unreachable')
            return issues
          }), [], 'visual-viewport keyboard layout remains reachable')
          await keyboard.evaluate(() => window.__setVisualViewport(null))
          await keyboard.waitForFunction(() => document.querySelector('.study').clientHeight === 844 && document.querySelector('.letter-word').classList.contains('stacked'))
          assert.equal(await rows(keyboard), examples[example], 'keyboard dismissal restores separate rows')
        }
      }
      if (!free && example === 'five') {
        await blanks.last().focus()
        await keyboard.evaluate(() => window.__setVisualViewport({ height: 320, offsetTop: 120 }))
        await keyboard.waitForFunction(() => document.querySelector('.study').clientHeight === 320)
        await screenshot(keyboard, 'implemented-phrase-keyboard.png', { clip: { x: 0, y: 120, width: 390, height: 320 } })
      }
      await keyboard.evaluate(() => window.__setVisualViewport({ height: 320, offsetTop: 120 }))
      await keyboard.waitForFunction(() => document.querySelector('.study').clientHeight === 320)
      await keyboard.getByRole('button', { name: '不认识', exact: true }).click()
      await keyboard.getByRole('button', { name: /^(下一题|查看小结)$/ }).waitFor()
      await settleLayout(keyboard); await layout(keyboard)
      assert.equal(await keyboard.getByLabel('播放英音').isVisible(), true, 'compact result retains unlocked audio')
      assert.equal(await keyboard.locator('.correct-word strong').isVisible(), true, 'compact result retains complete correct answer')
      assert.equal(await keyboard.locator('.study-main').evaluate(main => { main.scrollTop = 0; return main.querySelector('h3').getBoundingClientRect().top >= main.getBoundingClientRect().top }), true, 'scored compact prompt remains reachable')
      await keyboard.close()
    }
    console.log('PASS: 36 keyboard visual-viewport cases, focused blanks, reachable prompt, fixed actions and dismissal recovery')
    const preview = await open(390, 844, false, 'phrase')
    await screenshot(preview, 'implemented-phrase-mobile.png'); await preview.close()
    assert.deepEqual(errors, [], 'no browser errors'); assert.deepEqual(external, [], 'no external requests')
    console.log('PASS: cross-word typing/backspace/paste/scoring, compact-height fallback and resize recovery')
  } finally {
    if (browser) await browser.close()
    if (fixture && fixture.exitCode === null) { const stopped = new Promise(resolve => fixture.once('exit', resolve)); fixture.kill(); await stopped }
  }
})().catch(error => { console.error(error); process.exitCode = 1 })
