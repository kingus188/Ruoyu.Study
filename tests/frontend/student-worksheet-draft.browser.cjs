const assert = require('node:assert/strict')
const { createHash, randomUUID } = require('node:crypto')
const fs = require('node:fs/promises')
const path = require('node:path')
const { pathToFileURL } = require('node:url')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

async function run() {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const browser = await chromium.launch()
  try {
    const paper = await browser.newPage({ viewport: { width: 740, height: 1080 } })
    await paper.goto(pathToFileURL(path.join(__dirname, 'fixtures/emenda-worksheet.html')).href)
    await paper.evaluate(() => document.fonts.ready)
    const first = { name: '一元一次方程.png', mimeType: 'image/png', buffer: await paper.screenshot() }
    await paper.evaluate(() => document.querySelector('main').replaceChildren(document.querySelector('template').content.cloneNode(true)))
    const second = { name: '解答续页.png', mimeType: 'image/png', buffer: await paper.screenshot() }
    const page = await browser.newPage({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true, locale: 'zh-CN', reducedMotion: 'reduce' })
    page.setDefaultTimeout(8000)
    const button = name => page.getByRole('button', { name, exact: true })
    const upload = page.locator('.mistake-capture')
    const photos = upload.locator('.photo-preview img')
    const submit = button('提交 2 张')
    const limit = 10 * 1024 * 1024
    const puts = [], saves = [], checks = []
    const release = Promise.withResolvers()
    await page.route('**/api/homework?*', route => route.fulfill({ json: { success: true, data: { items: [], pageMeta: { totalCount: 0, totalPages: 0 } } } }))
    await page.route('**/api/emenda/options', route => route.fulfill({ json: { success: true, data: {
      enabled: true, canUpload: true, canReview: true, worksheetArchives: true,
    } } }))
    await page.route('**/api/students/*/worksheet-pages/policy', async route => {
      const result = await (await route.fetch()).json()
      result.data.maxUploadBytes = limit
      await route.fulfill({ json: result })
    })
    await page.route('**/api/students/*/worksheet-pages/check', route => {
      checks.push(route.request().postDataJSON())
      return route.fulfill({ json: { success: true, data: [] } })
    })
    await page.route('**/api/students/*/worksheet-pages', route => {
      const imageId = randomUUID()
      puts.push({ imageId, bytes: route.request().postDataBuffer(), type: route.request().headers()['content-type'] })
      return route.fulfill({ json: { success: true, data: { imageId } } })
    })
    await page.route('**/api/students/*/worksheets**', async route => {
      const req = route.request()
      if (req.method() === 'GET') return route.fulfill({ json: { success: true, data: { items: [], hasMore: false } } })
      const id = req.url().split('/').pop()
      saves.push({ id, ...req.postDataJSON() })
      // The first response was lost after admission. A retry must reuse the same UUID and receipts.
      if (saves.length === 1) return route.fulfill({ status: 503, json: { success: false } })
      await release.promise
      await route.fulfill({ json: { success: true, data: { id } } })
    })
    async function clearPhotos() {
      await button('清空').click()
      await page.getByRole('dialog').getByRole('button', { name: '清空', exact: true }).click()
    }
    async function signIn() {
      await page.locator('.login-landing-btn').click()
      await page.getByLabel('账号', { exact: true }).fill('fixture-account')
      await page.getByLabel('密码', { exact: true }).fill('fixture-password')
      await page.locator('button[type=submit]').click()
      await upload.waitFor()
    }
    async function pickAndSort() {
      const picker = page.waitForEvent('filechooser')
      await upload.getByRole('button', { name: /上传错题/ }).click()
      await (await picker).setFiles([second, first])
      await button('第 2 页前移').click()
      await checkDraft()
    }
    async function checkDraft() {
      await submit.waitFor()
      assert(await submit.isEnabled())
      await photos.evaluateAll(images => Promise.all(images.map(image => image.decode())))
      assert.deepEqual(await photos.evaluateAll(images => images.map(image => image.alt)), ['第 1 页，一元一次方程.png', '第 2 页，解答续页.png'])
    }
    async function checkEmpty() {
      await upload.getByRole('button', { name: /上传错题/ }).waitFor()
      assert.equal(await photos.count(), 0)
      assert.equal(await submit.count(), 0)
    }
    async function switchStudent(name) {
      await page.getByRole('button', { name: /^当前学生 / }).click()
      const menu = page.getByRole('dialog', { name: '切换学生' })
      await menu.getByRole('button', { name: new RegExp(name) }).click()
      await menu.getByRole('button', { name: '确认选择' }).click()
      await button('当前学生 ' + name).waitFor()
    }
    async function screenshot(name) {
      if (!process.env.EMENDA_SCREENSHOT_DIR) return
      await fs.mkdir(process.env.EMENDA_SCREENSHOT_DIR, { recursive: true })
      await page.evaluate(() => document.fonts.ready)
      await page.screenshot({ path: path.join(process.env.EMENDA_SCREENSHOT_DIR, name + '.png'), animations: 'disabled', scale: 'css' })
    }
    await page.goto('http://127.0.0.1:' + server.address().port)
    await signIn()
    // A whole, valid PNG remains decodable with trailing bytes. Compare the uploaded
    // blobs directly to exercise both sides of the per-file threshold.
    const exact = Buffer.concat([first.buffer, Buffer.alloc(limit - first.buffer.length)])
    const over = Buffer.concat([exact, Buffer.alloc(1)])
    const fileInput = upload.locator('input[type=file]')
    await fileInput.setInputFiles([{...first,buffer:exact}, {...second,buffer:over}])
    await submit.waitFor()
    // The preview keeps the original. Compression happens at PUT, after fetching policy.
    await fileInput.setInputFiles({name:'bad.png', mimeType:'image/png',buffer:Buffer.alloc(limit+1)})
    await button('提交 3 张').click()
    await upload.getByRole('alert').waitFor()
    assert.equal(await photos.count(), 3)
    assert.equal(puts.length, 2)
    assert(puts[0].bytes.equals(exact))
    assert.equal(puts[1].type, 'image/jpeg')
    assert.ok(puts[1].bytes.length > 0 && puts[1].bytes.length <= limit)
    assert.equal(saves.length, 0)
    await clearPhotos()
    await checkEmpty()
    await pickAndSort()
    await screenshot('1-selected')
    await button('作业').click()
    await page.getByText('当前条件下没有作业', { exact: true }).waitFor()
    await screenshot('2-homework')
    await button('收录').click()
    await checkDraft()
    await screenshot('3-returned')
    assert.equal(saves.length, 0)
    await submit.click()
    await upload.getByRole('alert').waitFor()
    await button('作业').click()
    await button('收录').click()
    await checkDraft()

    assert.equal(puts.length, 4)
    assert(puts[2].bytes.equals(first.buffer) && puts[3].bytes.equals(second.buffer))
    assert.deepEqual(saves[0].pages, puts.slice(2).map(p => p.imageId))
    const accepted = page.waitForResponse(response => response.status() === 200 && response.url().endsWith('/worksheets/' + saves[0].id))
    await submit.click()
    await upload.getByRole('progressbar').waitFor()
    await button('作业').click()
    release.resolve()
    await accepted
    await upload.waitFor({ state: 'detached' })
    await button('收录').click()
    await checkEmpty()
    assert.deepEqual(saves, [saves[0], saves[0]])
    assert.equal(puts.length, 4)
    assert.equal(checks.length, 2)
    assert.deepEqual(checks[1], {
      destination: 'worksheet',
      hashes: [first, second].map(file => createHash('sha256').update(file.buffer).digest('hex')),
    })

    await pickAndSort()
    await clearPhotos()
    await button('作业').click()
    await button('收录').click()
    await checkEmpty()
    await pickAndSort()
    await button('作业').click()
    await switchStudent('切换验收学生')
    await button('收录').click()
    await checkEmpty()
    await switchStudent('识题验收学生')
    await checkEmpty()
    await pickAndSort()
    await button('我的').click()
    await page.getByRole('button', { name: /退出登录/ }).click()
    await signIn()
    await checkEmpty()
    await pickAndSort()
    await page.reload()
    await checkEmpty()
    assert.equal(saves.length, 2)
    const turns = []
    const conversation = '22222222-2222-4222-8222-222222222222'
    await page.route('**/api/ai-tutor/tutoring/chat?*', async route => {
      const execution = route.request().headers()['x-client-execution-id']
      turns.push(route.request().postDataJSON())
      await route.fulfill({headers:{'Content-Type':'text/event-stream','X-Conversation-Id':conversation,'X-Execution-Id':execution},
        body:'event: text\ndata: {"text":"Received."}\n\nevent: done\ndata: ' + JSON.stringify({conversationId:conversation,executionId:execution}) + '\n\n'})
    })
    await button('答疑').click()
    const batch = Array.from({length:9}, (_,i)=>({name:'page-'+i+'.png',mimeType:'image/png',buffer:i===0 ? exact : i===8 ? over : first.buffer}))
    await page.locator('[data-tutor-file]').setInputFiles(batch)
    await page.locator('.tutor-preview').nth(8).waitFor()
    const send = page.locator('[data-tutor-send]')
    await send.click()
    await page.getByText('Received.',{exact:true}).waitFor()
    assert.equal(turns[0].turnSize,9)
    assert.equal(turns[0].messages[0].image,'data:image/png;base64,' + exact.toString('base64'))
    const compressed = turns[0].messages[8].image
    assert.ok(compressed.startsWith('data:image/jpeg;base64,') && Buffer.from(compressed.split(',')[1],'base64').length <= limit)
    await page.locator('#ai-tutor-input').fill('请再解释第一张图。')
    await send.click()
    await page.getByText('Received.',{exact:true}).nth(1).waitFor()
    assert.equal(turns[1].conversationId,conversation)
    assert.deepEqual(turns[1].messages,[{role:'user',content:'请再解释第一张图。'}])
    console.log('Verified exact-threshold originals, oversized-file compression on both upload pages and a nine-photo follow-up.')
    console.log('Verified ordered draft restoration, manual retry, background admission, clear, student and account isolation, and reload.')
  } finally {
    await browser.close()
    await new Promise(resolve => server.close(resolve))
  }
}

run().catch(error => { console.error(error); process.exitCode = 1 })
