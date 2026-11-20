const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

const screenshots = process.env.EMENDA_SCREENSHOT_DIR
async function capture(page, name, selector = 'dialog.editor[open]') {
  const dialog = page.locator(selector)
  assert(await dialog.evaluate(el => [el, el.querySelector('.scroll, .detail-body')].every(
    area => area && area.scrollWidth <= area.clientWidth + 1
  )), name + ' overflows horizontally')
  const previewFits = await dialog.locator('.preview-mat .result:visible').evaluateAll(results => results.every(result => {
    const box = result.getBoundingClientRect(), mat = result.parentElement.getBoundingClientRect()
    return box.left >= mat.left - 1 && box.right <= mat.right + 1
  }))
  assert(previewFits, name + ' clips the crop preview')
  if (!screenshots) return
  fs.mkdirSync(screenshots, { recursive: true })
  await page.evaluate(() => document.fonts.ready)
  await dialog.screenshot({ path: path.join(screenshots, name + '.png'), animations: 'disabled' })
}

async function dragHandle(page, stage, touch) {
  const handle = stage.locator('[data-corner=se]')
  await handle.scrollIntoViewIfNeeded()
  const corner = await handle.boundingBox(), photo = await stage.boundingBox()
  assert(corner && photo)
  const start = { x: corner.x + corner.width / 2, y: corner.y + corner.height / 2 }
  const end = { x: photo.x + photo.width * .96, y: photo.y + photo.height * .71 }
  if (touch) {
    const session = await page.context().newCDPSession(page)
    await session.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [start] })
    await session.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [end] })
    await session.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] })
    await session.detach()
  } else {
    await page.mouse.move(start.x, start.y)
    await page.mouse.down()
    await page.mouse.move(end.x, end.y)
    await page.mouse.up()
  }
}

async function run() {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const base = 'http://127.0.0.1:' + server.address().port
  const browser = await chromium.launch({ headless: true })
  try {
    for (const [role, width, height] of [
      ['user', 390, 844], ['teacher', 320, 568], ['assistant', 375, 667],
      ['user', 1024, 768], ['teacher', 1280, 850], ['assistant', 1180, 820],
    ]) {
      const mobile = width < 781
      const name = role + '-' + width
      const sourceHeight = role === 'assistant' ? 1024 : 320
      const page = await browser.newPage({ viewport: { width, height }, hasTouch: mobile, locale: 'zh-CN', deviceScaleFactor: 1 })
      const errors = [], writes = []
      page.setDefaultTimeout(10000)
      page.on('pageerror', error => errors.push(error.message))
      if (role === 'user') await page.route('**/q1/mistake?*', async route => {
        const result = await (await route.fetch()).json()
        if (result.data.reviewStatus === 1) result.data.supplementReason = '请补拍第 12 题最后两行解答。'
        await route.fulfill({json:result})
      })
      await page.route('**/sample-job?*', async route => {
        const result = await (await route.fetch()).json(), view = result.data.questions[0]
        Object.assign(view.question,{questionNumber:'12', subject:2, statement:'解方程：3(x − 2) = 12。', studentAnswer:'x = 14/3',referenceAnswer:'x = 6',explanation:'先分配括号外的系数，再移项。',evidence:'作答第一行把 3(x − 2) 展开为 3x − 2。',regions:[{sourceId:'source-2',x0:.02,y0:.07,x1:.96,y1:.45}]})
        view.images = view.images.slice(0, 1)
        for (const source of result.data.sources) Object.assign(source,{width:720,height:sourceHeight})
        await route.fulfill({json:result})
      })
      await page.route('**/sample-job/sources/*?*', route => route.fulfill({contentType:'image/svg+xml',body:samplePage(sourceHeight)}))
      await page.route('**/q1/images/*/*?*', route => route.fulfill({contentType:'image/svg+xml',body:samplePage(142)}))
      await page.route('**/api/emenda/options', route => route.fulfill({ json: { success: true, data: {
        enabled:true, canUpload:role === 'user', canReview:role !== 'user', canReadOriginals:true, canReviseQuestion:true, canSuggest:true, canSupplement:true,
      } } }))
      await page.route('**/questions/q1/suggest?*', route => {
        writes.push(route.request().postDataJSON())
        return route.fulfill({ json:{ success:true, data:{ id:'proposal', expectedVersion:2, changes:[{ questionId:'q1',
          summary:'补入第 12 题最后一行解答，保留与第 13 题的间隔。', regions:[{ sourceId:'source-2', x0:.02, y0:.07, x1:.96, y1:.71 }] }] } } })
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
      const details = page.locator('dialog.extraction-dialog[open]')
      await details.locator('.record-options summary').click()
      await details.getByLabel('识题历史').selectOption('1')
      await details.getByText(/正在查看历史识别快照/).waitFor()
      assert.equal(await details.locator('.question .launch').count(), 0)
      await details.getByLabel('识题历史').selectOption('2')
      await details.locator('.record-options summary').click()
      await question.waitFor()
      await question.locator('.launch').waitFor()
      await capture(page, name + '-record', 'dialog.extraction-dialog[open]')
      await question.getByRole('button', { name:role === 'user' ? /查看要求并补图/ : /调整这道题/ }).click()
      if (role === 'user') await question.getByRole('button', {name:'题图调整'}).click()
      const stage = question.locator('.stage')
      await stage.scrollIntoViewIfNeeded()
      assert(await stage.evaluate(el => {
        const photo = el.querySelector('img').getBoundingClientRect(), box = el.getBoundingClientRect()
        return Math.abs(photo.width - box.width) < 1 && Math.abs(photo.height - box.height) < 1
      }), name + ' crop coordinates do not match the source image')
      await question.getByRole('button', { name: '放大原图' }).click()
      assert(await question.locator('.mat').evaluate(el => el.scrollWidth > el.clientWidth))
      await question.getByRole('button', { name: '编辑选框' }).click()
      await question.getByRole('button', { name: '适合窗口' }).click()
      await dragHandle(page, stage, mobile)
      const bottom = parseFloat(await stage.locator('.selection').evaluate(el => el.style.height)) / 100 + .07
      assert(Math.abs(bottom - .71) < .02)
      assert(await question.getByRole('button', { name:'保存裁切' }).isEnabled())
      if (mobile) {
        const save = await question.getByRole('button', { name: '保存裁切' }).boundingBox()
        assert(save && save.y >= 0 && save.y + save.height <= height + 1)
        await question.getByRole('button', { name: '裁切预览' }).click()
        assert(await question.getByAltText('当前裁切效果').isVisible())
        await question.getByRole('button', { name: '原图框选' }).click()
        await page.setViewportSize({ width: height, height: width })
        await question.getByRole('button', { name: '保存裁切' }).scrollIntoViewIfNeeded()
        const action = await question.getByRole('button', { name: '保存裁切' }).boundingBox()
        assert(action && action.y >= 0 && action.y + action.height <= width + 1)
        await page.setViewportSize({ width, height })
      }
      await question.locator('.scroll').evaluate(el => el.scrollTop = 0)
      await capture(page, name + '-crop')
      await question.getByRole('button', { name:'AI 重提' }).click()
      await question.getByText('对照上传原图', { exact: true }).click()
      await question.getByAltText('核对说明时参照的上传原图').waitFor()
      await question.getByText('对照上传原图', { exact: true }).click()
      await question.getByLabel('请描述需要改哪里').fill('把最后一行解答保留下来，不要切入下一题。')
      await question.getByRole('button', { name:'生成建议' }).click()
      await question.getByText('建议预览 · 基于版本 2').waitFor()
      assert.equal(writes[0].scope, 'question')
      await capture(page, name + '-suggestion')
      await question.getByRole('button', { name:'放弃建议' }).click()
      assert.equal(await question.getByText('建议预览 · 基于版本 2').count(), 0)
      await question.getByRole('button', { name:'补充照片', exact:true }).click()
      await question.getByRole('button', { name:'请补图', exact:true }).click()
      await question.getByLabel('这道题还缺什么？').fill('请补拍第 12 题最后两行解答，确保等号右边也在画面里。')
      assert(await question.getByRole('button', { name:'发送补图提示' }).isEnabled())
      await capture(page, name + '-request')
      await question.getByRole('button', { name:'我来补图' }).click()
      const upload = await page.evaluate(async url => {
        const image = new Image(); image.src = url; await image.decode()
        const canvas = document.createElement('canvas'); canvas.width = image.width; canvas.height = 130
        canvas.getContext('2d').drawImage(image,0,-88)
        return canvas.toDataURL('image/png').split(',')[1]
      }, 'data:image/svg+xml;base64,' + Buffer.from(samplePage(320)).toString('base64'))
      await question.getByLabel('为原题追加图片').setInputFiles({ name:'第12题-解答下半页.png', mimeType:'image/png', buffer:Buffer.from(upload,'base64') })
      assert(await question.getByRole('button', { name:'追加到原题' }).isEnabled())
      assert(await question.getByAltText('本题已保存的第一张题图').isVisible())
      await capture(page, name + '-append')
      await question.getByRole('button', { name:'题图调整' }).click()
      await question.getByRole('button', { name:'补充照片' }).click()
      await question.getByRole('button', { name:'我来补图' }).click()
      assert(await question.getByRole('button', { name:'追加到原题' }).isDisabled())
      await question.getByRole('button', { name:'判定更正' }).click()
      await page.keyboard.press('Escape')
      assert.equal(await page.locator('dialog.editor[open]').count(), 0)
      const confirm = question.getByRole('button', { name:'确认错题', exact:true })
      if (role === 'user') assert(await confirm.isDisabled())
      else {
        await confirm.click()
        await question.getByText('审核状态：已确认').waitFor()
      }
      await page.getByRole('button', { name: '关闭详情', exact: true }).click()
      assert.equal(await page.locator('dialog[open]').count(), 0)
      assert.equal(await question.getByRole('button', { name:'提交判定更正' }).count(), 0)
      assert.equal(await question.getByRole('button', { name:'退回此题' }).count(), 0)
      assert.equal(await page.evaluate(() => document.documentElement.scrollWidth > innerWidth), false)
      assert.deepEqual(errors, [])
      await page.close()
      await fetch(base + '/__control', { method:'POST', body:JSON.stringify({ reviewStatus:1 }) })
      console.log(name + ': drag crop, suggestion preview/discard, and per-question supplement OK')
    }
  } finally {
    await browser.close(); await new Promise(resolve => server.close(resolve))
  }
}
run().catch(error => { console.error(error); process.exitCode = 1 })

function samplePage(height) {
  return `<svg xmlns="http://www.w3.org/2000/svg" width="720" height="${height}" viewBox="0 0 720 ${height}"><rect width="720" height="${height}" fill="#fffdf6"/><g font-family="Noto Sans CJK SC" font-size="25" fill="#28342d"><text x="32" y="65">12．解方程：3(x − 2) = 12。</text><g fill="#285a81"><text x="66" y="128">解：3x − 2 = 12</text><text x="112" y="192">3x = 14，x = 14/3。</text></g><path d="M24 239H696" stroke="#dad4c7"/><text x="32" y="292">13．化简：2(a + 3) − a。</text></g></svg>`
}
