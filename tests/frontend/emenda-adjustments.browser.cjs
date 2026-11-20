const assert = require('node:assert/strict')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

async function run() {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const base = 'http://127.0.0.1:' + server.address().port
  const browser = await chromium.launch({ headless: true })
  try {
    for (const role of ['user', 'teacher', 'assistant']) {
      const page = await browser.newPage({ viewport: { width: role === 'user' ? 375 : 1024, height: 840 } })
      const errors = [], writes = []
      page.setDefaultTimeout(10000)
      page.on('pageerror', error => errors.push(error.message))
      await page.route('**/api/emenda/options', route => route.fulfill({ json: { success: true, data: {
        enabled:true, canUpload:role === 'user', canReview:true, canReadOriginals:true, canReviseQuestion:true, canSuggest:true, canSupplement:true,
      } } }))
      await page.route('**/questions/q1/suggest?*', route => {
        writes.push(route.request().postDataJSON())
        return route.fulfill({ json:{ success:true, data:{ id:'proposal', expectedVersion:2, changes:[{ questionId:'q1',
          summary:'缩小第一部分', regions:[{ sourceId:'source-2', x0:.1, y0:.2, x1:.8, y1:.9 }] }] } } })
      })
      await page.goto(base + (role === 'user' ? '/' : '/' + role + '/'))
      await page.locator('.login-landing-btn').click()
      await page.getByLabel('账号', { exact:true }).fill('fixture-account')
      await page.getByLabel('密码', { exact:true }).fill('fixture-password')
      await page.locator('button[type=submit]').click()
      if (role === 'user') await page.getByText('去核对 ›', { exact:true }).click()
      else {
        await page.getByRole('button', { name:'审核', exact:true }).first().click()
        await page.locator('.job-row').filter({ hasText:'识别已完成' }).click()
      }
      const question = page.locator('.question').first()
      await question.getByText('调整这道题', { exact:true }).click()
      const stage = question.locator('.stage')
      await stage.scrollIntoViewIfNeeded()
      const box = await stage.boundingBox()
      assert(box && box.width > 0 && box.height > 0)
      await page.mouse.move(box.x + box.width*.1, box.y + box.height*.2)
      await page.mouse.down(); await page.mouse.move(box.x + box.width*.8, box.y + box.height*.8); await page.mouse.up()
      assert(await question.getByRole('button', { name:'保存裁切，不确认错题' }).isEnabled())
      await question.getByRole('button', { name:'让 AI 按说明重提' }).click()
      await question.getByLabel('请描述需要改哪里').fill('缩小第一部分')
      await question.getByRole('button', { name:'生成建议' }).click()
      await question.getByText('建议预览 · 基于版本 2').waitFor()
      assert.equal(writes[0].scope, 'question')
      await question.getByRole('button', { name:'放弃建议' }).click()
      assert.equal(await question.getByText('建议预览 · 基于版本 2').count(), 0)
      await question.getByRole('button', { name:'请补图', exact:true }).click()
      await question.getByLabel('这道题还缺什么？').fill('最后两行')
      assert(await question.getByRole('button', { name:'发送补图提示' }).isEnabled())
      await question.getByRole('button', { name:'我来补图' }).click()
      await question.getByLabel('为原题追加图片').setInputFiles({ name:'sample.png', mimeType:'image/png', buffer:Buffer.from('fixture') })
      assert(await question.getByRole('button', { name:'追加到这道错题' }).isEnabled())
      await question.getByRole('button', { name:'手动调框' }).click()
      await question.getByRole('button', { name:'我来补图' }).click()
      assert(await question.getByRole('button', { name:'追加到这道错题' }).isDisabled())
      await question.getByRole('button', { name:'这不是错题' }).click()
      await question.getByRole('button', { name:'确认错题', exact:true }).click()
      await question.getByText('审核状态：已确认').waitFor()
      assert.equal(await question.getByRole('button', { name:'提交判定更正' }).count(), 0)
      assert.equal(await question.getByRole('button', { name:'退回此题' }).count(), 0)
      assert.equal(await page.evaluate(() => document.documentElement.scrollWidth > innerWidth), false)
      assert.deepEqual(errors, [])
      await page.close()
      await fetch(base + '/__control', { method:'POST', body:JSON.stringify({ reviewStatus:1 }) })
      console.log(role + ': drag crop, suggestion preview/discard, and per-question supplement OK')
    }
  } finally {
    await browser.close(); await new Promise(resolve => server.close(resolve))
  }
}
run().catch(error => { console.error(error); process.exitCode = 1 })
