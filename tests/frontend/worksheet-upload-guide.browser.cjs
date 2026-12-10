const assert = require('node:assert/strict')
const { chromium, webkit, devices } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

async function check(browserType, mobile, base) {
  const browser = await browserType.launch()
  try {
    const page = await browser.newPage(mobile ? devices['iPhone 13'] : { viewport: { width: 1280, height: 900 } })
    await page.goto(base + '/guides/index.html')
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
    const demo = page.locator('#demo')
    assert(await demo.evaluate(img => img.src.endsWith('worksheet-preview.png')))
    await page.getByRole('button', { name: '播放动图' }).click()
    await demo.evaluate(img => img.decode())
    assert(await demo.evaluate(img => img.src.endsWith('worksheet-demo.gif') && img.naturalWidth > 0))
    await page.getByRole('button', { name: '停止动图' }).click()
    assert(await demo.evaluate(img => img.src.endsWith('worksheet-preview.png')))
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
