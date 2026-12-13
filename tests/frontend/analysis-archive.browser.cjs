const { test } = require('node:test')
const assert = require('node:assert/strict')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

for (const teacher of [false, true]) {
  test('read-only analysis versions and materials in the ' + (teacher ? 'teacher' : 'student') + ' portal', async t => {
    const { server } = createFixture()
    await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
    t.after(() => server.close())
    const browser = await chromium.launch()
    t.after(() => browser.close())
    const page = await browser.newPage({ viewport: { width: 360, height: 800 } })
    page.setDefaultTimeout(7000)
    const report = { revision: 2, subject: 3, id: 'test', analysisDate: '2026-12-13', term: '九上', title: '英语阅读', summary: '查看指定段落的依据' }
    let revoked = false
    let unavailable = true
    await page.route('**/api/students/*/analysis-reports**', route => {
      const req = route.request()
      const url = new URL(req.url())
      assert.equal(req.method(), 'GET')
      if (teacher) assert.equal(url.searchParams.get('subject'), '3')
      if (revoked) return route.fulfill({ status: 403 })
      if (url.pathname.endsWith('/analysis-reports')) {
        return route.fulfill({ json: { items: [report], hasMore: false } })
      }
      if (url.pathname.includes('/files/')) return route.fulfill({ body: '%PDF-1.7' })
      const revision = Number(url.pathname.split('/').at(-1))
      if (revision === 1 && unavailable) {
        unavailable = false
        return route.fulfill({ status: 503 })
      }
      return route.fulfill({ json: {
        ...report, revision, versions: [{ revision: 2, reason: '结合课堂观察' }, { revision: 1, reason: '首次分析' }],
        body: { title: report.title, summary: report.summary, scope: '九上阅读',
          findings: [{ title: '信息选择', assessment: '需要复查', facts: '第一段与第二段', nextQuestion: '是否找到原文？' }] },
        files: [{ id: 'doc', purpose: 'report', name: 'reading.pdf' }]
      } })
    })
    await page.goto('http://127.0.0.1:' + server.address().port + (teacher ? '/teacher/' : '/'))
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号', { exact: true }).fill('fixture-account')
    await page.getByLabel('密码', { exact: true }).fill('fixture-password')
    await page.locator('button[type=submit]').click()
    await page.getByRole('button', { name: '学情分析', exact: true }).click()
    await page.locator('.analysis-archive .report').click()
    await page.getByText('结合课堂观察', { exact: true }).waitFor()
    await page.getByText('查看依据与判断条件').click()
    await page.getByText('第一段与第二段').waitFor()
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
    await page.getByLabel('分析版本').selectOption('1')
    await page.locator('.analysis-archive [role=alert]').waitFor()
    assert.equal(await page.getByLabel('分析版本').inputValue(), '2')
    await page.getByRole('button', { name: '重新加载', exact: true }).click()
    await page.getByLabel('分析版本').locator('option:checked[value="1"]').waitFor({ state: 'attached' })
    await page.getByText('首次分析', { exact: true }).waitFor()
    const download = page.waitForEvent('download')
    await page.locator('.analysis-archive .materials button').click()
    assert.equal((await download).suggestedFilename(), 'reading.pdf')
    revoked = true
    await page.getByLabel('分析版本').selectOption('2')
    await page.locator('.analysis-archive [role=alert]').waitFor()
    assert.equal(await page.locator('.analysis-archive article').count(), 0)
  })
}
