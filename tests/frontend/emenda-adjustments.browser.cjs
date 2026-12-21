const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { chromium } = require('playwright')
const { createFixture, mockAnalyzedWorksheet } = require('./emenda-fixture.cjs')

const screenshots = process.env.EMENDA_SCREENSHOT_DIR
async function run() {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const base = 'http://127.0.0.1:' + server.address().port
  const browser = await chromium.launch({ headless: true })
  try {
    const worksheet = await browser.newPage({ viewport: { width: 740, height: 1080 } })
    await worksheet.goto(require('node:url').pathToFileURL(path.join(__dirname, 'fixtures/emenda-worksheet.html')).href)
    await worksheet.evaluate(() => document.fonts.ready)
    const sourcePng = await worksheet.screenshot()
    const firstBox = await worksheet.locator('#question-12').boundingBox()
    const first = await worksheet.locator('#question-12').screenshot()
    await worksheet.evaluate(() => document.querySelector('main').replaceChildren(document.querySelector('#continuation-page').content.cloneNode(true)))
    const continuation = await worksheet.screenshot()
    const secondBox = await worksheet.locator('#second-part').boundingBox()
    const second = await worksheet.locator('#second-part').screenshot()
    for (const [role,width,height] of [['user',390,844],['user',320,700],['user',1440,960],['user',1280,850]]) {
      const page = await browser.newPage({ viewport:{width,height}, hasTouch:width<600, locale:'zh-CN' })
      const writes = [], errors = []
      page.on('pageerror', e => errors.push(e.message))
      page.on('request', r => { if(r.url().includes('/api/emenda/') && r.method() === 'POST') writes.push(r.url()) })
      page.setDefaultTimeout(6000)
      await mockAnalyzedWorksheet(page, { canRemoveMistake: true, canAdjustQuestion: true,
        canReadReviewBatch: true }, [sourcePng, continuation])
      await page.route('**/sample-job/reviews?*', route => route.fulfill({ json: { success: true, data: {
        q1: { id: 'item-q1', reviewStatus: 1 }, q3: { id: 'item-q3', reviewStatus: 1 },
      } } }))
      await page.route('**/sample-job?*', async route => {
        const result = await (await route.fetch()).json()
        const view = result.data.questions[0]
        view.images.forEach((image,i) => Object.assign(image,{width:Math.round([firstBox,secondBox][i].width),height:Math.round([firstBox,secondBox][i].height)}))
        Object.assign(view.question,{questionNumber:'12',subject:2,grade:7,statement:'解方程：3(x − 2) = 12。',
          studentAnswer:'x = 14/3',referenceAnswer:'x = 6',explanation:'展开括号时，常数项也要乘以 3。',evidence:'第一步写成了 3x − 2，常数项漏乘了 3。'})
        await route.fulfill({json:result})
      })
      await page.route('**/q1/images/*/*?*', r=>r.fulfill({contentType:'image/png',body:new URL(r.request().url()).pathname.endsWith('/0')?first:second}))
      await page.goto(base + (role === 'user' ? '/' : '/teacher/'))
      await page.locator('.login-landing-btn').click()
      await page.getByLabel('账号',{exact:true}).fill('fixture-account')
      await page.getByLabel('密码',{exact:true}).fill('fixture-password')
      await page.locator('button[type=submit]').click()
      await page.locator('.sheet-row').filter({ hasText: '待审核' }).click()
      const detail = page.getByRole('dialog',{name:'上传记录详情'})
      const card = detail.locator('[data-question-id=q1]')
      const adjust = card.getByRole('button',{name:'修改',exact:true})
      const remove = card.locator('.decision').getByRole('button',{name:'移除',exact:true})
      const confirm = card.getByRole('button',{name:'确认',exact:true})
      await adjust.waitFor()
      assert.equal(await card.getByText('待确认',{exact:true}).count(),0)
      assert.equal(await card.getByRole('button',{name:/调整这道题|添加裁图|修改裁图/}).count(),0)
      await card.getByRole('button',{name:'显示第 2 张题图'}).click()
      await card.getByRole('button',{name:'放大第 2 张图片'}).waitFor()
      assert.equal(await card.locator('.image-counter').innerText(),'2 / 2')
      await card.getByRole('button',{name:'显示第 1 张题图'}).click()
      await card.getByRole('button',{name:'放大第 1 张图片'}).waitFor()
      const left = await remove.boundingBox(), right = await confirm.boundingBox()
      assert(left && right && left.x+left.width <= right.x && Math.abs(left.y-right.y)<4)
      const header = await card.locator('.question-title').boundingBox(), action = await adjust.boundingBox()
      // The narrow worksheet header can wrap its actions onto a second line.
      const beside = header.x + header.width <= action.x && Math.abs(header.y+header.height/2-action.y-action.height/2)<4
      assert(beside || (width <= 650 && action.y >= header.y + header.height))
      assert(action.x >= 0 && action.x + action.width <= width && action.height >= 44)
      if (width < 600) await card.evaluate(el => el.scrollIntoView({block:'center'}))
      else await page.locator('.portal-view').evaluate(el=>el.scrollTo(0,0))
      async function capture(name) {
        assert(await page.locator('.portal-view').evaluate(el => el.scrollWidth <= el.clientWidth+1))
        if (!screenshots) return
        fs.mkdirSync(screenshots,{recursive:true})
        await page.evaluate(()=>document.fonts.ready)
        await page.screenshot({path:path.join(screenshots,role+'-'+width+'-'+name+'.png'),animations:'disabled'})
      }
      await capture('card')
      async function checkPlaceholder(editor, example, name, input) {
        const field = editor.getByRole('textbox')
        assert.equal(await field.inputValue(), '')
        assert((await field.getAttribute('placeholder')).includes(example))
        assert(await field.evaluate(el => el.matches(':placeholder-shown') && el.scrollHeight <= el.clientHeight + 1))
        await capture(name + '-empty')
        await field.press('1')
        assert.equal(await field.inputValue(), '1')
        assert.equal(await field.evaluate(el => el.matches(':placeholder-shown')), false)
        await field.fill('')
        assert(await field.evaluate(el => el.matches(':placeholder-shown')))
        await field.fill(input)
        assert.equal(await field.inputValue(), input)
      }
      await adjust.click()
      const form = card.getByRole('form')
      await form.evaluate(el => el.scrollIntoView({block:'center'}))
      await checkPlaceholder(form, '最后一行验算', 'instruction', '请把第二张图里的验算过程裁完整，去掉下一题。')
      assert(await form.getByRole('button', {name:'调整题目',exact:true}).isEnabled())
      await capture('instruction')
      await form.getByRole('button',{name:'收起'}).click()
      await adjust.click()
      assert.equal(await form.getByRole('textbox').inputValue(), '请把第二张图里的验算过程裁完整，去掉下一题。')
      await form.getByRole('button',{name:'收起'}).click()
      assert.equal(await detail.getByRole('button', {name:'重新分析'}).count(), 0)
      for (const [button, name, action] of [[remove,'remove-check','确定移除'],[confirm,'confirm-check','确定收录']]) {
        await button.click()
        const check = card.getByRole('group',{name:'第 12 题操作确认'})
        const prompt = action === '确定移除' ? '从本次清单移除第 12 题？' : '将第 12 题收录到错题本？'
        await check.getByText(prompt, {exact:true}).waitFor()
        await check.getByRole('button',{name:action, exact:true}).waitFor()
        const cancel = check.getByRole('button',{name:'取消'})
        assert(await cancel.evaluate(el => el === document.activeElement))
        assert.equal(await page.locator('dialog[open]').count(),1)
        await check.evaluate(el => el.scrollIntoView({block:'center'}))
        await capture(name)
        await cancel.click()
      }
      assert.deepEqual(writes,[]); assert.deepEqual(errors,[])
      await page.close()
      console.log(role+' '+width+'px: card actions, thumbnails, inline instructions and two-step decisions passed')
    }
  } finally { await browser.close(); await new Promise(resolve => server.close(resolve)) }
}
run().catch(error=>{console.error(error);process.exitCode=1})
