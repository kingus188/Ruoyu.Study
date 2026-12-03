const assert = require('node:assert/strict')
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
    let submissions = 0
    await page.route('**/api/homework?*', route => route.fulfill({ json: { success: true, data: { items: [], pageMeta: { totalCount: 0, totalPages: 0 } } } }))
    await page.route('**/api/emenda/extractions?*', route => route.fulfill({ json: { success: true, data: [], hasMore: false } }))
    const endpoint = '**/api/emenda/extractions'
    page.on('request', request => {
      if (request.method() === 'POST' && new URL(request.url()).pathname === '/api/emenda/extractions') submissions++
    })
    async function signIn() {
      await page.locator('.login-landing-btn').click()
      await page.getByLabel('账号', { exact: true }).fill('fixture-account')
      await page.getByLabel('密码', { exact: true }).fill('fixture-password')
      await page.locator('button[type=submit]').click()
      await upload.waitFor()
    }
    async function pickAndSort() {
      const picker = page.waitForEvent('filechooser')
      await upload.getByRole('button', { name: /点击上传/ }).click()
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
      await upload.getByRole('button', { name: /点击上传/ }).waitFor()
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
    const limit = 10 * 1024 * 1024
    const exact = Buffer.concat([first.buffer, Buffer.alloc(limit - first.buffer.length)])
    const over = Buffer.concat([exact, Buffer.alloc(1)])
    const fileInput = upload.locator('input[type=file]')
    await fileInput.setInputFiles([{...first,buffer:exact}, {...second,buffer:over}])
    await submit.waitFor()
    const files = await photos.evaluateAll(async images => Promise.all(images.map(async image => {
      const blob = await (await fetch(image.src)).blob()
      const digest = await crypto.subtle.digest('SHA-256', await blob.arrayBuffer())
      return {size:blob.size, type:blob.type, hash:Array.from(new Uint8Array(digest), v=>v.toString(16).padStart(2,'0')).join('')}
    })))
    assert.equal(files[0].hash, require('node:crypto').createHash('sha256').update(exact).digest('hex'))
    assert.equal(files[1].type,'image/jpeg')
    assert.ok(files[1].size > 0 && files[1].size <= limit)
    await fileInput.setInputFiles({name:'bad.png', mimeType:'image/png',buffer:Buffer.alloc(limit+1)})
    await upload.getByRole('alert').waitFor()
    assert.equal(await photos.count(),2)
    page.once('dialog', dialog => dialog.accept())
    await button('清空').click()
    await checkEmpty()
    await pickAndSort()
    await screenshot('1-selected')
    await button('作业').click()
    await page.getByText('当前条件下没有作业', { exact: true }).waitFor()
    await screenshot('2-homework')
    await button('错题').click()
    await checkDraft()
    await screenshot('3-returned')
    assert.equal(submissions, 0)

    await page.route(endpoint, route => route.fulfill({ status: 400, json: { success: false } }), { times: 1 })
    await submit.click()
    await upload.getByRole('alert').waitFor()
    await button('作业').click()
    await button('错题').click()
    await checkDraft()

    const release = Promise.withResolvers()
    await page.route(endpoint, async route => {
      const data = route.request().postDataBuffer()
      assert(data.indexOf(first.buffer) >= 0 && data.indexOf(second.buffer) > data.indexOf(first.buffer))
      await release.promise
      await route.continue()
    }, { times: 1 })
    await submit.click()
    await upload.getByRole('progressbar').waitFor()
    await button('作业').click()
    const accepted = page.waitForResponse(response => response.status() === 202 && response.url().endsWith('/api/emenda/extractions'))
    release.resolve()
    await accepted
    await upload.waitFor({ state: 'detached' })
    await button('错题').click()
    await checkEmpty()
    assert.equal(submissions, 2)

    await pickAndSort()
    page.once('dialog', dialog => dialog.accept())
    await button('清空').click()
    await button('作业').click()
    await button('错题').click()
    await checkEmpty()
    await pickAndSort()
    await button('作业').click()
    await switchStudent('切换验收学生')
    await button('错题').click()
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
    assert.equal(submissions, 2)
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
