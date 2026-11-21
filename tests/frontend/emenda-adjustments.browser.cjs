const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

const screenshots = process.env.EMENDA_SCREENSHOT_DIR
async function capture(page, name, selector = 'dialog.editor[open]') {
  const dialog = page.locator(selector)
  assert(await dialog.evaluate(el => [el, el.querySelector('.fullscreen, .scroll, .detail-body')].every(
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

async function touchDrag(page, start, end) {
  const session = await page.context().newCDPSession(page)
  try {
    await session.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [start] })
    for (const fraction of [.25, .5, .75, 1]) {
      const point = { x:start.x + (end.x-start.x)*fraction, y:start.y + (end.y-start.y)*fraction }
      await session.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [point] })
    }
    await session.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] })
  } finally { await session.detach() }
}

async function dragHandle(page, stage, touch, x1, y1) {
  const handle = stage.locator('[data-corner=se]')
  await handle.scrollIntoViewIfNeeded()
  const corner = await handle.boundingBox(), photo = await stage.boundingBox()
  assert(corner && photo)
  const start = { x: corner.x + corner.width / 2, y: corner.y + corner.height / 2 }
  const end = { x: photo.x + photo.width * x1, y: photo.y + photo.height * y1 }
  if (touch) {
    await touchDrag(page, start, end)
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
    const worksheet = await browser.newPage({ viewport: { width: 740, height: 1080 } })
    await worksheet.goto(require('node:url').pathToFileURL(path.join(__dirname, 'fixtures/emenda-worksheet.html')).href)
    await worksheet.evaluate(() => document.fonts.ready)
    const sourcePng = await worksheet.screenshot()
    const exercise = await worksheet.locator('#question-12').boundingBox()
    const manualRegion = { sourceId:'source-2', x0:.038, x1:.962, y0:(exercise.y+2)/1080, y1:(exercise.y+exercise.height-42)/1080 }
    const targetBottom = (exercise.y + exercise.height - 2) / 1080
    const continuation = await browser.newPage({viewport:{width:740,height:1080}})
    await continuation.goto(worksheet.url())
    await continuation.evaluate(() => {
      document.querySelector('main').replaceChildren(document.querySelector('#continuation-page').content.cloneNode(true))
      return document.fonts.ready
    })
    const secondPng = await continuation.screenshot()
    const second = await continuation.locator('#second-part').boundingBox()
    const extra = await continuation.locator('#extra-part').boundingBox()
    const secondRegion = {sourceId:'source-1', x0:.04, x1:.96, y0:(second.y+2)/1080, y1:(second.y+second.height-44)/1080}
    const secondBottom = (second.y+second.height-2)/1080
    const extraRegion = {sourceId:'source-1', x0:.04, x1:.96, y0:(extra.y+2)/1080, y1:(extra.y+extra.height-2)/1080}
    for (const [role, width, height] of [
      ['user', 390, 844], ['teacher', 320, 568], ['assistant', 375, 667],
      ['user', 1024, 768], ['teacher', 1280, 850], ['assistant', 1180, 820],
    ]) {
      const mobile = width < 781
      const name = role + '-' + width
      const sourceHeight = role === 'assistant' ? 1024 : 320
      const initial = mobile ? manualRegion : {sourceId:'source-2',x0:.02,y0:.07,x1:.96,y1:.45}
      const otherParts = mobile ? [secondRegion] : []
      let savedRegions = [initial, ...otherParts], savedVersion = 2, saveAttempts = 0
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
        Object.assign(view.question,{questionNumber:'12', subject:2, statement:'解方程：3(x − 2) = 12。', studentAnswer:'x = 14/3',referenceAnswer:'x = 6',explanation:'先分配括号外的系数，再移项。',evidence:'作答第一行把 3(x − 2) 展开为 3x − 2。',regions:savedRegions})
        view.images = savedRegions.map(box => ({sourceId:box.sourceId,width:300,height:100}))
        result.data.version = savedVersion
        for (const source of result.data.sources) Object.assign(source, mobile ? {width:740,height:1080} : {width:720,height:sourceHeight})
        await route.fulfill({json:result})
      })
      await page.route('**/sample-job/sources/*?*', route => route.fulfill(mobile ? {contentType:'image/png',body:route.request().url().includes('/sources/source-1?') ? secondPng : sourcePng} : {contentType:'image/svg+xml',body:samplePage(sourceHeight)}))
      await page.route('**/q1/images/*/*?*', async route => {
        if (!mobile) return route.fulfill({contentType:'image/svg+xml',body:samplePage(142)})
        const partIndex = Number(new URL(route.request().url()).pathname.split('/').pop())
        const {x0,y0,x1,y1,sourceId} = savedRegions[partIndex]
        const sheet = sourceId === 'source-1' ? continuation : worksheet
        const crop = await sheet.screenshot({clip:{x:x0*740,y:y0*1080,width:(x1-x0)*740,height:(y1-y0)*1080}})
        await route.fulfill({contentType:'image/png',body:crop})
      })
      await page.route('**/questions/q1/recrop?*', route => {
        const body = route.request().postDataJSON()
        assert.equal(route.request().method(), 'POST')
        assert.equal(body.expectedVersion, savedVersion)
        saveAttempts++
        if (savedVersion === 2) {
          assert.deepEqual(body.regions.slice(1), otherParts)
          assert.equal(body.regions[0].sourceId, initial.sourceId)
          assert(Math.abs(body.regions[0].y1 - targetBottom) < .015)
          if (saveAttempts === 1) return route.fulfill({status:503,json:{success:false,errorCode:'EMENDA_UNAVAILABLE'}})
        } else if (savedVersion === 3) {
          assert.equal(body.regions.length, 2)
          assert.deepEqual(body.regions[0], savedRegions[0])
          assert.equal(body.regions[1].sourceId, secondRegion.sourceId)
          assert(Math.abs(body.regions[1].y1 - secondBottom) < .015)
        } else {
          assert.equal(body.regions.length, savedRegions.length + 1)
          assert.deepEqual(body.regions.slice(0,-1), savedRegions)
          assert.equal(body.regions.at(-1).sourceId, extraRegion.sourceId)
          for (const edge of ['x0','x1','y0','y1']) assert(Math.abs(body.regions.at(-1)[edge] - extraRegion[edge]) < .015, `new ${edge}: got ${body.regions.at(-1)[edge]}, expected ${extraRegion[edge]}`)
        }
        savedRegions = body.regions
        savedVersion++
        return route.fulfill({json:{success:true,data:{success:true}}})
      })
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
      assert.equal(await details.locator('.question .launch, .crop-link, .add-crop').count(), 0)
      await details.getByLabel('识题历史').selectOption('2')
      await details.locator('.record-options summary').click()
      await question.waitFor()
      await question.locator('.launch').waitFor()
      await capture(page, name + '-record', 'dialog.extraction-dialog[open]')
      await question.getByRole('button', { name:role === 'user' ? /查看要求并补图/ : /调整这道题/ }).click()
      if (role === 'user') await question.getByRole('button', {name:'题图调整'}).click()
      const manual = question.getByRole('button', { name:'手动调框', exact:true })
      if (mobile) await manual.click()
      const stage = question.locator('.stage')
      await stage.scrollIntoViewIfNeeded()
      assert(await stage.evaluate(el => {
        const photo = el.querySelector('img').getBoundingClientRect(), box = el.getBoundingClientRect()
        return Math.abs(photo.width - box.width) < 1 && Math.abs(photo.height - box.height) < 1
      }), name + ' crop coordinates do not match the source image')
      if (mobile) {
        assert((await stage.boundingBox()).width > width * .88, 'worksheet should fill the available phone width')
        assert(await question.getByRole('button', {name:'保存裁切'}).isDisabled())
        await question.getByRole('button', {name:'手动裁切 · 原图', exact:false}).click()
        const sourcePicker = question.getByLabel('框选原图')
        assert(await sourcePicker.isVisible())
        if (otherParts.length) {
          const partPicker = question.getByLabel('题图片段')
          await partPicker.selectOption('1')
          assert.equal(await sourcePicker.inputValue(), 'source-1')
          await partPicker.selectOption('0')
          assert.equal(await sourcePicker.inputValue(), initial.sourceId)
        }
        await question.getByText('精确微调', {exact:true}).click()
        assert(await question.getByRole('spinbutton').first().isVisible())
        await question.getByRole('button', {name:'返回画布'}).click()
        await question.getByRole('button', { name:'放大', exact:true }).click()
        await question.getByRole('button', { name:'平移', exact:true }).click()
        const mat = question.locator('.mat'), bounds = await mat.boundingBox()
        const start = {x:bounds.x + bounds.width*.55, y:bounds.y + bounds.height*.55}
        const beforePan = await mat.evaluate(el => el.scrollTop)
        await touchDrag(page, start, { x:start.x, y:start.y - 65 })
        await page.waitForFunction(before => document.querySelector('.fullscreen .mat').scrollTop > before + 8, beforePan)
        assert(await question.getByRole('button', {name:'保存裁切'}).isDisabled())
      } else {
        await question.getByRole('button', { name:'放大原图' }).click()
      }
      assert(await question.locator('.mat').evaluate(el => el.scrollWidth > el.clientWidth || el.scrollHeight > el.clientHeight))
      await question.getByRole('button', { name:mobile ? '调框' : '编辑选框', exact:true }).click()
      await question.getByRole('button', { name:mobile ? '适合屏幕' : '适合窗口' }).click()
      const target = mobile ? targetBottom : .71
      await dragHandle(page, stage, mobile, initial.x1, target)
      const bottom = await stage.locator('.selection').evaluate(el => (parseFloat(el.style.height) + parseFloat(el.style.top))/100)
      assert(Math.abs(bottom - target) < .015)
      const save = question.getByRole('button', {name:'保存裁切'})
      assert(await save.isEnabled())
      await capture(page, name + '-crop')
      if (mobile) {
        await question.getByRole('button', {name:'预览', exact:true}).click()
        assert(await question.getByAltText('当前裁切效果').isVisible())
        await capture(page, name + '-preview')
        await page.setViewportSize({ width: height, height: width })
        const toolbar = await question.locator('.canvas-tools').boundingBox()
        assert(toolbar.width < toolbar.height && toolbar.x > height / 2)
        await capture(page, name + '-landscape-preview')
        const action = await save.boundingBox()
        assert(action && action.y >= 0 && action.y + action.height <= width + 1)
        await page.setViewportSize({ width, height })
        await question.getByRole('button', {name:'返回单题核对'}).click()
        assert(await manual.evaluate(el => el === document.activeElement))
        assert.equal(saveAttempts, 0)
      }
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
      else if (!mobile) {
        await confirm.click()
        await question.getByText('审核状态：已确认').waitFor()
      }
      if (mobile) {
        await question.locator('.launch').click()
        if (role === 'user') await question.getByRole('button', {name:'题图调整'}).click()
        else if (!await manual.isVisible()) await question.getByRole('button', {name:'题图调整'}).click()
        await manual.click()
        await save.click()
        await question.locator('.canvas-message').waitFor()
        assert.equal(saveAttempts, 1)
        assert(await save.isEnabled())
        await save.click()
        await details.getByText('调整已保存，没有自动确认错题。').waitFor()
        assert.equal(saveAttempts, 2)
        assert.equal(await details.locator('dialog.editor[open]').count(), 0)
        assert(await question.evaluate(el => el === document.activeElement))
        await question.getByText('审核状态：待审核').waitFor()
        const gallery = question.locator('.crop-parts'), direct = gallery.locator('.part-dialog[open]')
        const add = gallery.getByRole('button', {name:'＋ 添加裁图'})
        await gallery.getByRole('button', {name:'修改第 2 张裁图'}).waitFor()
        await question.evaluate(el => el.scrollIntoView({block:'start'}))
        await capture(page, name + '-crop-entries', 'dialog.extraction-dialog[open]')
        await gallery.getByRole('button', {name:'修改第 2 张裁图'}).locator('img').click()
        await direct.getByText('第 12 题 · 裁图 2').waitFor()
        assert(await direct.getByRole('button', {name:/原图 2 \/ 2/}).isVisible())
        await dragHandle(page, direct.locator('.stage'), true, secondRegion.x1, secondBottom)
        await capture(page, name + '-edit-second', '.part-dialog[open]')
        await direct.getByRole('button', {name:'保存裁切'}).click()
        await page.locator('.part-dialog[open]').waitFor({state:'detached'})
        assert.equal(savedVersion, 4)
        await add.click()
        const saveNewCrop = direct.getByRole('button', {name:'保存裁切', exact:true})
        assert(await saveNewCrop.isDisabled())
        await direct.getByLabel('框选原图').selectOption('source-1')
        await direct.locator('.stage img').evaluate(im => im.decode())
        const photo = await direct.locator('.stage').boundingBox()
        await touchDrag(page, {x:photo.x+photo.width*extraRegion.x0,y:photo.y+photo.height*extraRegion.y0},
          {x:photo.x+photo.width*extraRegion.x1,y:photo.y+photo.height*extraRegion.y1})
        assert(await saveNewCrop.isEnabled())
        await capture(page, name + '-add-region', '.part-dialog[open]')
        await direct.getByRole('button', {name:'预览',exact:true}).click()
        await capture(page, name + '-add-preview', '.part-dialog[open]')
        assert.equal(savedVersion, 4)
        await saveNewCrop.click()
        await gallery.getByRole('button', {name:'修改第 3 张裁图'}).waitFor()
        assert.equal(savedVersion, 5)
        assert.equal(await gallery.locator('.crop-link').count(), 3)
        await add.click()
        await direct.getByRole('button', {name:'返回单题核对'}).click()
        assert.equal(savedVersion, 5)
        assert.equal(await gallery.locator('.crop-link').count(), 3)
        await gallery.evaluate(el => el.scrollIntoView({block:'start'}))
        await capture(page, name + '-three-crops', 'dialog.extraction-dialog[open]')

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
