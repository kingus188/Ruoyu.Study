// Run against the student production build with synthetic data on loopback.
const assert = require('node:assert/strict')
const { spawn } = require('node:child_process')
const path = require('node:path')
const { chromium, webkit } = require('playwright')

async function check(browser, url, width) {
  const page = await browser.newPage({
    viewport: { width, height: 844 }, isMobile: width < 768, hasTouch: width < 768,
    locale: 'zh-CN', reducedMotion: 'reduce',
  })
  page.setDefaultTimeout(5000)
  const errors = []
  page.on('pageerror', error => errors.push(error.message))
  const stats = page.locator('.statistics')
  const first = stats.locator('article').first()
  const button = name => stats.getByRole('button', { name, exact: true })
  const control = async statsScenario => {
    const result = await page.request.post(url + '/__control', { data: { statsScenario } })
    assert.ok(result.ok())
  }
  await control('normal')
  const pages = []
  await page.route('**/error-prone?*', async route => {
    pages.push(Number(new URL(route.request().url()).searchParams.get('page')))
    const response = await route.fetch()
    const json = await response.json()
    const row = json.data?.items?.[0]
    if (row) {
      json.data.items.push({
        ...row, word: 'electroencephalographically', wordKey: 'long', meaning: '较长的中文释义'.repeat(8),
        formFill: row.fillLetters, relationChoice: row.fillLetters, formChoice: row.fillLetters,
        partOfSpeechChoice: row.chineseToEnglish,
      })
    }
    await route.fulfill({ response, json })
  })
  await page.goto(url)
  await page.locator('.login-landing-btn').click()
  await page.getByLabel('账号', { exact: true }).fill('student')
  await page.getByLabel('密码', { exact: true }).fill('example')
  await page.locator('button[type=submit]').click()
  await page.getByText('日常', { exact: true }).filter({ visible: true }).first().click()
  await page.getByRole('tab', { name: '统计' }).click()
  await first.waitFor()
  const description = stats.getByText('数据说明', { exact: true })
  await page.evaluate(() => document.fonts.ready)
  const before = await description.boundingBox()
  await description.click()
  await stats.getByText(/新词仅统计/).waitFor()
  const after = await description.boundingBox()
  assert.ok(Math.abs(before.x - after.x) < 2 && Math.abs(before.y - after.y) < 2, 'the disclosure stays under the pointer')
  await description.click()
  await button('隐藏释义').click()
  assert.equal(await stats.locator('.meaning').count(), 0)
  await button('hello 查看释义').press('Enter')
  assert.equal(await first.locator('.reveal').textContent(), '你好')
  assert.equal(await stats.locator('.reveal').last().textContent(), '查看释义')
  await button('hello 详细记录').click()
  await first.locator('.detail').waitFor()
  await button('hello 详细记录').press('Space')
  assert.equal(await first.locator('.detail').isVisible(), false)
  await button('显示释义').click()
  await page.evaluate(() => document.fonts.ready)
  const overflow = await stats.evaluate(root =>
    [root, ...root.querySelectorAll('article, .word, .directions, .distribution, .metrics')]
      .filter(el => el.scrollWidth > el.clientWidth + 1).map(el => el.className))
  assert.deepEqual(overflow, [])
  await button('隐藏释义').click()
  await button('hello 查看释义').click()
  await control('failure')
  await button('下一页').click()
  await button('重试易错词').waitFor()
  assert.match(await stats.locator('.pagination').textContent(), /第 1 页/)
  assert.equal(await first.locator('.reveal').textContent(), '你好')
  await control('normal')
  await button('重试易错词').click()
  await stats.getByText(/当前页没有符合条件/).waitFor()
  assert.deepEqual(pages, [1, 2, 2])
  await button('上一页').click()
  await button('hello 查看释义').waitFor()
  assert.equal(await first.locator('.reveal').textContent(), '查看释义')
  await control('failure')
  await button('刷新').click()
  await button('重试概览').waitFor()
  await button('重试易错词').waitFor()
  assert.equal(await stats.getByText(/已显示的数据未刷新/).count(), 2)
  await control('insufficient')
  await button('刷新').click()
  await stats.locator('.warning-box').waitFor()
  assert.equal(await stats.locator('.ip-alert').count(), 0)
  assert.equal(await first.locator('.has-rate').count(), 0)
  assert.deepEqual(errors, [])
  await page.close()
  console.log(browser.browserType().name(), width, 'passed')
}

async function run() {
  const fixture = spawn(process.execPath, [path.join(__dirname, 'vocabulary-stats-fixture.cjs')], { stdio: ['ignore', 'pipe', 'inherit'] })
  try {
    const url = await new Promise((resolve, reject) => {
      fixture.stdout.on('data', data => {
        const match = String(data).match(/http:\/\/127\.0\.0\.1:\d+/)
        if (match) resolve(match[0])
      })
      fixture.once('exit', code => reject(new Error('Fixture exited ' + code)))
    })
    for (const engine of [chromium, webkit]) {
      const browser = await engine.launch()
      try {
        for (const width of [320, 390, 768, 1440]) await check(browser, url, width)
      } finally { await browser.close() }
    }
  } finally { fixture.kill() }
}
run().catch(error => { console.error(error); process.exitCode = 1 })
