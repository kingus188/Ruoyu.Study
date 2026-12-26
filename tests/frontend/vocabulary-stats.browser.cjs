// Real Student build with synthetic statistics: the error-prone list as a student uses it on a phone and a desktop.
// Covers the question-type filter, the 20-row steps, the opened record, paging, a failed refresh and the way to daily study.
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { spawn } = require('node:child_process')
const { chromium } = require('playwright')
const shots = process.env.VOCABULARY_STATS_SCREENSHOT_DIR
if (shots) fs.mkdirSync(shots, { recursive: true })

const NOW = '2026-10-11T06:00:00Z'
const counts = (attempts, errors) => ({ attempts, errors, correctRate: attempts ? (attempts - errors) / attempts : null })
const coverage = { stateCoverageStart: '2026-08-01T00:00:00Z', answerCoverageStart: '2026-08-02T00:00:00Z', knownStateLogCount: 9, unknownStateLogCount: 0, historyInsufficient: false }
// 45 meanings: every third one is only wrong in spelling, and word-0 is the only one with linked types.
const all = Array.from({ length: 45 }, (_, i) => {
  const english = counts(4, i % 3 ? 1 : 0), chinese = counts(3, i % 3 ? 2 : 0), fill = counts(5, i % 5 ? 3 : 5)
  const attemptCount = 12 + (i ? 0 : 2), errorCount = english.errors + chinese.errors + fill.errors + (i ? 0 : 1)
  return { ...coverage, wordKey: `word-${i}`, meaningKey: `释义 ${i}`, word: `word-${i}`, meaning: `n. 释义 ${i}`, snapshotIncomplete: false,
    attemptCount, errorCount, errorRate: errorCount / attemptCount, englishToChinese: english, chineseToEnglish: chinese, fillLetters: fill,
    ...(i ? {} : { formChoice: counts(2, 1) }), lastAnsweredAt: NOW, recordedForgetCount: i % 4 ? 0 : 2, forgetCount: i % 4 ? 0 : 2,
    reasons: i % 4 ? ['high-error-rate'] : ['high-error-rate', 'recorded-forgetting'] }
})

;(async () => {
  const fixture = spawn(process.execPath, [path.join(__dirname, 'vocabulary-stats-fixture.cjs')], { stdio: ['ignore', 'pipe', 'inherit'] })
  const base = await new Promise(resolve => fixture.stdout.on('data', data => { const match = String(data).match(/http:\/\/127\.0\.0\.1:\d+/); if (match) resolve(match[0]) }))
  const browser = await chromium.launch()
  try {
    await Promise.all([[390, 844], [1280, 800]].map(async ([width, height]) => {
      const phone = width < 768
      const context = await browser.newContext({ viewport: { width, height }, isMobile: phone, hasTouch: phone, locale: 'zh-CN', timezoneId: 'Asia/Shanghai', reducedMotion: 'reduce' })
      const page = await context.newPage()
      page.setDefaultTimeout(8000)
      const errors = []
      page.on('pageerror', error => errors.push(error.message))
      let fail = false, served = 45, size = 0
      await page.route('**/error-prone?*', route => {
        const query = new URL(route.request().url()).searchParams, number = Number(query.get('page'))
        size = Number(query.get('size'))
        if (fail) return route.fulfill({ status: 503, json: { success: false } })
        const step = served
        return route.fulfill({ json: { success: true, data: { ...coverage, studentId: 'x', requestNow: NOW, windowStart: '2026-09-11T06:00:00Z', windowEnd: NOW, page: number, size: step, total: all.length,
          thresholds: { windowDays: 30, minimumAttempts: 3, errorRateThreshold: 0.4, minimumForgetCount: 2 }, items: all.slice((number - 1) * step, number * step) } } })
      })
      await page.addInitScript(() => {
        const id = '11111111-1111-1111-1111-111111111111'
        localStorage.setItem('authToken', 'eyJhbGciOiJub25lIn0.' + btoa(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 })) + '.x')
        localStorage.setItem('userData', JSON.stringify({ userInfo: { userId: 'fixture-account' }, students: [{ id, name: 'Fixture', isDefault: true }], hasStudent: true }))
      })
      await page.goto(base)
      await page.getByRole('button', { name: '日常', exact: true }).click()
      const open = () => page.getByRole('tab', { name: '统计', exact: true }).click()
      await open()
      const words = page.locator('.word'), first = words.first()
      await first.waitFor()
      const names = () => page.locator('.word-text > b').allTextContents()
      const shot = async name => { if (shots) await page.screenshot({ path: path.join(shots, `${width}-${name}.png`) }) }
      await shot('overview')

      assert.equal(size, 100, 'one read brings the whole list')
      assert.equal(await words.count(), 20)
      await page.getByRole('button', { name: /^再看 20 条/ }).click()
      assert.equal(await words.count(), 40)
      assert.equal(await page.evaluate(() => document.activeElement.querySelector('b')?.textContent), 'word-20', 'focus moves to the first added row')
      await page.getByRole('button', { name: /^再看 5 条/ }).click()
      assert.equal(await words.count(), 45)
      assert.equal(await page.getByRole('button', { name: /^再看/ }).count(), 0)

      // The long list scrolls inside the page area, and its column names stay in view.
      const layout = await page.evaluate(() => {
        const view = document.querySelector('.portal-view'), head = document.querySelector('.words-head')
        document.querySelectorAll('.word')[30].scrollIntoView({ block: 'center' })
        return { page: document.documentElement.scrollHeight - innerHeight, side: view.scrollWidth - view.clientWidth, head: Math.round(head.getBoundingClientRect().top - view.getBoundingClientRect().top) }
      })
      assert.deepEqual(layout, { page: 0, side: 0, head: 0 }, `${width}px: only the page area scrolls and the column names stick to its top`)
      await shot('scrolled')

      const type = name => page.getByRole('button', { name: new RegExp(`^${name}`) })
      await type('填字母').click()
      assert.equal(await type('填字母').getAttribute('aria-pressed'), 'true')
      assert.deepEqual((await names()).slice(0, 10), ['word-0', 'word-5', 'word-10', 'word-15', 'word-20', 'word-25', 'word-30', 'word-35', 'word-40', 'word-1'], 'most spelling errors first')
      assert.equal(await words.count(), 20, 'a new filter starts from its first rows')
      await type('英→中').click()
      await page.getByText('答错过的 30 条', { exact: false }).waitFor()
      assert.ok((await names()).every(name => Number(name.slice(5)) % 3), 'only words answered wrong in this type')
      await shot('filtered')
      await type('词形词性').click()
      assert.deepEqual(await names(), ['word-0'])
      await page.getByRole('button', { name: '看全部' }).click()
      assert.equal(await words.count(), 20)

      // A word opens from the keyboard and shows its record.
      await first.locator('summary').focus()
      await page.keyboard.press('Enter')
      await page.getByRole('group', { name: '变形选择：作答 2 次，错误 1 次，正确率 50%' }).waitFor()
      assert.match(await first.locator('.facts').innerText(), /经常答错、反复忘记/)
      await shot('record')

      // A failed refresh keeps the list; the retry clears the message.
      fail = true
      await page.getByRole('button', { name: '刷新', exact: true }).click()
      await page.getByText('已显示的数据未刷新', { exact: false }).waitFor()
      assert.equal(await words.count(), 20)
      fail = false; served = 30
      await page.getByRole('button', { name: '重试易错词' }).click()
      await page.getByText('第 1 / 2 页').waitFor()
      await page.getByRole('button', { name: '下一页' }).click()
      await page.getByText('第 2 / 2 页').waitFor()
      assert.equal((await names())[0], 'word-30')

      await page.getByRole('button', { name: '去今日学习' }).click()
      assert.equal(await page.getByRole('tab', { name: '今日', exact: true }).getAttribute('aria-selected'), 'true')
      assert.deepEqual(errors, [])
      await context.close()
    }))
    console.log('vocabulary statistics: phone and desktop passed')
  } finally {
    await browser.close()
    fixture.kill()
  }
})().catch(error => { console.error(error); process.exitCode = 1 })
