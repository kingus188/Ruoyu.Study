const assert = require('node:assert/strict')
const { chromium, webkit, devices } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

// The picture, its caption, the numbered step and the step's own button always name the same screen.
async function shown(page, number, step) {
  const demo = page.getByRole('region', { name: '操作演示' })
  await demo.getByText(`${number}/5`, { exact: true }).waitFor()
  await page.waitForFunction(index => {
    const strip = document.querySelector('#walkthrough .strip')
    return Math.abs(strip.scrollLeft - index * strip.clientWidth) < 2
  }, number - 1)
  assert.deepEqual(await demo.locator('.screen').evaluateAll(all => all.map((el, i) => el.inert ? 0 : i + 1).filter(Boolean)), [number])
  assert.equal(await page.locator('.guide-step.active .step-number').innerText(), String(step))
  assert.equal(await page.getByRole('button', { name: `图示 ${number}`, exact: true }).getAttribute('aria-pressed'), 'true')
}

async function checkWalkthrough(page) {
  const demo = page.getByRole('region', { name: '操作演示' })
  const button = name => demo.getByRole('button', { name, exact: true })
  await shown(page, 1, 1)
  assert(await button('上一张').isDisabled())
  // Every screen loads: the later ones are fetched lazily.
  for (const image of await demo.locator('img').all())
    assert(await image.evaluate(async img => { img.loading = 'eager'; await img.decode(); return img.naturalWidth === 780 }))
  await button('点「上传错题」，看下一张').click()
  await shown(page, 2, 2)
  await page.getByRole('button', { name: '图示 4', exact: true }).click()
  await shown(page, 4, 3)
  assert(await button('下一张').isVisible())
  const inView = await demo.evaluate(el => { const { top } = el.getBoundingClientRect(); return top >= -1 && top < innerHeight / 2 })
  assert(inView, 'a step brings the demo on screen')
  await button('下一张').click()
  await shown(page, 5, 3)
  assert(await button('下一张').isDisabled())
  assert.equal(await demo.locator('.screen').nth(4).getByRole('button').count(), 0)
  // Playing again starts over and moves on by itself until the reader takes over.
  await button('重新播放').click()
  await shown(page, 1, 1)
  await shown(page, 2, 2)
  await button('暂停').click()
  await button('自动播放').waitFor()
  await button('第 1 张：点「上传错题」').click()
  await shown(page, 1, 1)
  // The arrow keys keep working after the pressed control's screen has gone, and at either end.
  await button('点「上传错题」，看下一张').focus()
  await page.keyboard.press('Enter')
  await shown(page, 2, 2)
  await page.keyboard.press('ArrowLeft')
  await shown(page, 1, 1)
  await button('上一张').focus()
  await page.keyboard.press('Enter')
  await shown(page, 1, 1)
  // Alt+Left stays the browser's Back.
  assert.equal(await button('上一张').evaluate(el => el.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft', altKey: true, bubbles: true, cancelable: true }))), true)
  await page.keyboard.press('ArrowRight')
  await shown(page, 2, 2)
  await page.locator('#walkthrough .strip').evaluate(strip => strip.scrollTo({ left: strip.clientWidth * 2 }))
  await shown(page, 3, 3)
  const gif = demo.getByRole('link', { name: '保存 GIF' })
  assert.equal(await gif.getAttribute('download'), '')
  assert.equal(await gif.evaluate(async link => (await fetch(link.href)).status), 200)
}

async function check(browserType, mobile, base) {
  const browser = await browserType.launch()
  try {
    const page = await browser.newPage(mobile ? devices['iPhone 13'] : { viewport: { width: 1280, height: 900 } })
    await page.goto(base + '/guides/index.html')
    assert.equal(await page.locator('.guide-card').count(), 2)
    await page.getByRole('link', { name: /上传错题并收录到错题本/ }).click()
    await page.getByText('登录后将打开《上传错题并收录到错题本》。').waitFor()
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号', { exact: true }).fill('fixture-account')
    await page.getByLabel('密码', { exact: true }).fill('fixture-password')
    await page.locator('button[type=submit]').click()
    const title = page.getByRole('heading', { name: '上传错题并收录到错题本', exact: true })
    await title.waitFor()
    await page.reload()
    await title.waitFor()
    await checkWalkthrough(page)
    assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))

    await page.locator('footer').getByRole('link', { name: '去上传错题' }).click()
    const opened = page.waitForEvent('popup')
    await page.locator('.mistake-capture').getByRole('link', { name: '上传错题使用说明' }).click()
    const guide = await opened
    await guide.getByRole('heading', { name: '上传错题并收录到错题本', exact: true }).waitFor()
  } finally {
    await browser.close()
  }
}

async function main() {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const base = 'http://127.0.0.1:' + server.address().port
  try {
    await check(chromium, false, base)
    await check(webkit, true, base)
  } finally {
    await new Promise(resolve => server.close(resolve))
  }
}

main().catch(error => { console.error(error); process.exitCode = 1 })
