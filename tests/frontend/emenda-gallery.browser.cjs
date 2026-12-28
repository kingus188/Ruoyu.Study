const fs = require('node:fs')
const path = require('node:path')
const { pathToFileURL } = require('node:url')
const assert = require('node:assert/strict')
const { chromium } = require('playwright')
const { createFixture, mockAnalyzedWorksheet, withImageLinks } = require('./emenda-fixture.cjs')

async function main() {
  const longStatement = [
    '解方程：3(x − 2) = 12。',
    '（1）先去括号，再移项求出 x。写出每一步变形后的等式，并说明括号外的 3 分别乘了哪两项。',
    '（2）一位同学把第一步写成 3x − 2 = 12。请指出出错的位置，并用分配律说明理由。',
    '（3）将你得到的解代回原方程，分别计算等号两边的值，检验它们是否相等。'
  ].join('\n')
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const browser = await chromium.launch()
  try {
    const sheet = await browser.newPage({ viewport: { width: 740, height: 1080 } })
    await sheet.goto(pathToFileURL(path.join(__dirname, 'fixtures/emenda-worksheet.html')).href)
    await sheet.evaluate(() => document.fonts.ready)
    const nextExercise = sheet.locator('#question-12 + article')
    await nextExercise.locator('.work').evaluate(el => { el.textContent = '解：2x = 22，x = 11　×' })
    const first = await sheet.screenshot()
    const crop = await sheet.locator('#question-12').screenshot()
    const nextCrop = await nextExercise.screenshot()
    await sheet.evaluate(() => document.querySelector('main').replaceChildren(document.querySelector('#continuation-page').content.cloneNode(true)))
    const second = await sheet.screenshot()
    const continuation = await sheet.locator('#second-part').screenshot()
    const answerClip = await sheet.evaluate(() => {
      document.querySelector('main').style.width = '430px'
      const heading = document.querySelector('h3').getBoundingClientRect()
      const lastLine = document.querySelector('#extra-part').getBoundingClientRect()
      return { x: heading.x, y: heading.y, width: heading.width, height: lastLine.bottom - heading.y }
    })
    const worksheetAnswer = await sheet.screenshot({ clip: answerClip })
    for (const width of [1366, 390]) {
      const page = await browser.newPage({ viewport: { width, height: width === 390 ? 844 : 860 }, hasTouch: width === 390, locale: 'zh-CN', timezoneId: 'Asia/Shanghai' })
      page.setDefaultTimeout(9000)
      // Reads are recorded as id:size; the page uses display variants and the viewers read originals on demand.
      const errors = [], reads = [], cropReads = []
      let sourceCount = 2, firstConfirmed = false, previewGate
      let releaseDetail
      const firstDetail = new Promise(resolve => { releaseDetail = resolve })
      page.on('pageerror', error => errors.push(error.message))
      await page.route('**/sample-job?*', async route => {
        await firstDetail
        const result = await (await route.fetch()).json()
        const view = result.data.questions[0]
        Object.assign(view.question, { questionNumber: '12', subject: 2, grade: 7, statement: longStatement, studentAnswer: 'x = 14/3', referenceAnswer: 'x = 6', explanation: '将括号外的系数分配给每一项，再移项。', evidence: '第一行把 3(x − 2) 展开为 3x − 2。' })
        const [_, correct, unknown] = result.data.questions
        Object.assign(correct.question, { subject: 2, questionNumber: '11', statement: 'Only in the correct question' })
        Object.assign(unknown.question, { subject: 2, questionNumber: '14', statement: 'Only in the unknown question' })
        const other = structuredClone(view)
        Object.assign(other.question, { id: 'q13', questionNumber: '13', statement: '解方程：2x + 5 = 17。', studentAnswer: 'x = 11', evidence: '移项时将减 5 写成加 5。' })
        other.itemId = 'item-q13'
        other.images = other.images.slice(0, 1)
        other.question.regions = other.question.regions.slice(0, 1)
        result.data.questions = [view, other]
        result.data.summary = {total:4,incorrect:2}
        if (sourceCount === 0) result.data.sources = []
        if (sourceCount === 4) result.data.sources.push({ id: 'source-3' }, { id: 'source-4' })
        withImageLinks(result.data)
        await route.fulfill({ json: result })
      })
      let failOriginal = true, failCrop = true
      await page.route('**/sample-job/sources/*?*', async route => {
        const url = new URL(route.request().url()), id = url.pathname.split('/').pop()
        if (id === 'source-1' && url.searchParams.get('size') === 'medium' && failOriginal) {
          failOriginal = false
          return route.fulfill({ status: 503 })
        }
        reads.push(id + ':' + (url.searchParams.get('size') || 'full'))
        if (id === 'source-1' && url.searchParams.get('size') === 'small') await previewGate
        if (id === 'source-4' && reads.filter(entry => entry.startsWith(id + ':')).length === 1) return route.fulfill({ status: 503 })
        return route.fulfill({ contentType: 'image/png', body: id === 'source-2' ? first : second })
      })
      await page.route('**/q1/images/*/*?*', route => {
        const url = new URL(route.request().url())
        if (url.pathname.endsWith('/1') && url.searchParams.get('size') === 'medium' && failCrop) {
          failCrop = false
          return route.fulfill({ status: 503 })
        }
        cropReads.push('q1/' + url.pathname.split('/').pop() + ':' + (url.searchParams.get('size') || 'full'))
        return route.fulfill({ contentType: 'image/png', body: url.pathname.endsWith('/1') ? continuation : crop })
      })
      await page.route('**/q13/images/*/*?*', route => route.fulfill({ contentType: 'image/png', body: nextCrop }))
      let reviewReads = 0
      await mockAnalyzedWorksheet(page, { canReadReviewBatch: true, canRemoveMistake: true })
      await page.route('**/sample-job/reviews?*', route => {
        reviewReads++
        return route.fulfill({ json: { success: true, data: {
          q1: { id:'item-q1', reviewStatus:firstConfirmed ? 2 : 1, rootCause:'展开括号时漏乘了常数项。' },
          q13: { id:'item-q13', reviewStatus:1, rootCause:'移项时符号出错。' }
        } } })
      })
      const archived = { id: '33333333-3333-4333-8333-333333333333', createdAt: '2026-11-17T08:00:00Z', subjectName: '数学', gradeName: '七年级',
        questionText: '解方程：3(x − 2) = 12。', studentAnswer: 'x = 14/3', referenceAnswer: 'x = 6',
        evidence: '第一行把 3(x − 2) 展开为 3x − 2，括号里的 −2 漏乘了 3。',
        description: '展开括号时漏乘了常数项。', explanation: '展开括号得到 3x − 6 = 12。两边加 6 得 3x = 18，再除以 3 得 x = 6。' }
      const legacy = { id: 'legacy-13', subjectName: '数学', gradeName: '七年级', createdAt: '2026-09-08T07:00:00Z',
        description: '移项时注意符号变化，可以把结果代回原式检查。' }
      const oldUpload = { id: 'older-upload', recordType: 'upload', status: 'returned', subjectName: '数学', gradeName: '七年级',
        createdAt: '2026-09-08T07:00:00Z', returnReason: '请拍全第 12 题的解题过程。', imageCount: 1, imageUrls: ['/sample-upload.png'] }
      await page.route('**/api/pending/list?*', route => route.fulfill({ json: { success: true, total: 1, totalPages: 1, data: [oldUpload] } }))
      await page.route('**/api/upload-record/older-upload?*', route => route.fulfill({ json: { success: true, data: oldUpload } }))
      await page.route('**/sample-upload.png', route => route.fulfill({ contentType: 'image/png', body: first }))
      const archivedItems = [archived, legacy]
      await page.route('**/api/mistake/list?*', route => route.fulfill({ json: { success: true, total: 2, totalPages: 1,
        data: archivedItems.map(item => ({ ...item, imageUrl: '/sample-' + item.id + '.png', thumbnailUrl: '/sample-' + item.id + '.png' })) } }))
      const archiveImage = '/api/mistake/' + archived.id + '/images/0?studentId=11111111-1111-1111-1111-111111111111'
      const archiveSizes = []
      await page.route('**' + archiveImage.split('?')[0] + '?*', route => {
        const params = new URL(route.request().url()).searchParams
        assert.equal(params.get('studentId'), '11111111-1111-1111-1111-111111111111')
        archiveSizes.push(params.get('size'))
        return route.fulfill({ contentType: 'image/png', body: crop })
      })
      const answerUrl = '/sample-question-12-answer.png'
      await page.route('**' + answerUrl, route => route.fulfill({ contentType: 'image/png', body: worksheetAnswer }))
      for (const item of archivedItems) {
        await page.route(`**/api/mistake/${item.id}?*`, route => route.fulfill({ json: { success: true, data: {
          ...item, ...(item === archived ? { fullscreenUrls: [archiveImage + '&size=medium', answerUrl], originalUrls: [archiveImage, answerUrl],
            thumbnailUrls: [archiveImage + '&size=thumbnail', answerUrl] } : {}), imageUrls: item === archived ? [archiveImage + '&size=small', answerUrl] : ['/sample-' + item.id + '.png'] } } }))
        await page.route('**/sample-' + item.id + '.png', route => route.fulfill({ contentType: 'image/png', body: item === legacy ? nextCrop : crop }))
      }
      await page.goto('http://127.0.0.1:' + server.address().port)
      await page.locator('.login-landing-btn').click()
      await page.getByLabel('账号', { exact: true }).fill('fixture-account')
      await page.getByLabel('密码', { exact: true }).fill('fixture-password')
      await page.locator('button[type=submit]').click()
      // Exam results still use the extraction gallery with per-source links.
      const exam = { id: 'exam', title: '期中考试', subject: 2, pageCount: 2, analysisJob: 'sample-job' }
      await page.route('**/api/students/*/exams**', route => {
        const parts = new URL(route.request().url()).pathname.split('/').slice(5)
        const ok = data => route.fulfill({ json: { success: true, data } })
        if (!parts.length) return ok({ items: [exam], subjects: [2], hasMore: false })
        if (parts[1] === 'pages') return route.fulfill({ contentType: 'image/png', body: first })
        if (parts[1] === 'analysis') return ok({ status: 'Succeeded', summary: { total: 3, incorrect: 2, uncertain: 0 } })
        return ok(exam)
      })
      async function openResults() {
        await page.getByRole('button', { name: '考试档案', exact: true }).click()
        await page.locator('.exams .record').click()
        await page.getByRole('button', { name: '查看识别结果' }).click()
      }
      await Promise.all([
        page.waitForRequest(request => new URL(request.url()).pathname.endsWith('/sample-job')),
        openResults()
      ])
      const dialog = page.locator('.extraction-dialog[open]')
      try {
        assert.equal(await dialog.count(), 0, 'The detail must stay closed until the server allows access')
        assert.equal(reviewReads, 0)
        assert.equal(cropReads.length, 0)
      } finally { releaseDetail() }
      await dialog.locator('.question[aria-label$=" 第 12 题"]').waitFor()
      const gallery = dialog.getByRole('region', { name: '原图', exact: true })
      const photo = gallery.getByRole('button', { name: '放大第 1 张原图' })
      assert.equal(await dialog.evaluate(el => el.matches(':modal')), false, 'the upload detail opens within the portal')
      assert.equal(await page.getByRole('heading', { name: '上传记录', exact: true }).isVisible(), false)
      await dialog.getByRole('button', { name: '2 张原图', exact: true }).click()
      assert(await gallery.evaluate(el => el === document.activeElement))
      await photo.waitFor()
      assert.equal((await photo.innerText()).trim(), '')
      assert(await photo.locator('svg[aria-hidden=true]').isVisible())
      await gallery.locator('.thumb img').nth(1).waitFor()
      await gallery.evaluate(el => Promise.all([...el.querySelectorAll('img')].map(img => img.decode())))
      assert.deepEqual(reads, ['source-2:small', 'source-2:thumbnail', 'source-1:thumbnail'])
      assert.equal(reviewReads, 1)
      const firstCard = dialog.locator('[data-question-id=q1]')
      await firstCard.locator('.thumbnail-strip').scrollIntoViewIfNeeded()
      await firstCard.locator('.thumbnail-item img').nth(1).waitFor()
      assert.deepEqual([...cropReads].sort(), ['q1/0:small', 'q1/0:thumbnail', 'q1/1:thumbnail'])
      const directory = process.env.EMENDA_GALLERY_SCREENSHOTS
      async function capture(name) {
        if (!directory) return
        fs.mkdirSync(directory, { recursive: true })
        await page.evaluate(() => document.fonts.ready)
        await page.screenshot({ path: path.join(directory, name + '.png'), animations: 'disabled' })
      }
      await dialog.locator('.detail-body').evaluate(el => el.scrollTo(0, 0))
      const cropBounds = await firstCard.locator('.detail-image-wrapper').boundingBox()
      assert(cropBounds.height <= 112, 'the inline crop is a compact preview')
      const body = await dialog.locator('.detail-body').boundingBox()
      for (const name of ['移除', '确认']) {
        const action = await firstCard.getByRole('button', { name, exact: true }).boundingBox()
        assert(action.y >= body.y && action.y + action.height <= body.y + body.height, 'short question actions are visible without scrolling')
      }
      await capture(String(width))
      const statement = firstCard.locator('.question-statement')
      assert.equal(await statement.isVisible(), false)
      await firstCard.getByRole('button', { name: '查看题干' }).press('Enter')
      assert.equal(await statement.innerText(), longStatement)
      assert.equal(await dialog.locator('[data-question-id=q13] .question-statement').isVisible(), false)
      assert.equal(await firstCard.locator('.analysis-details').evaluate(el => el.open), false)
      await capture(width + '-statement')
      await firstCard.getByRole('button', { name: '收起题干' }).click()
      assert.equal(await statement.isVisible(), false)
      const summary = dialog.getByRole('region', { name: '识别结果概览' })
      assert.match(await summary.innerText(), /待审核 2 题/)
      assert.doesNotMatch(await summary.innerText(), /判错|待核实/)
      assert.deepEqual(await dialog.locator('.question').evaluateAll(cards => cards.map(card => card.dataset.questionId)), ['q1', 'q13'])
      assert.doesNotMatch(await dialog.textContent(), /Only in the correct question/)
      assert.doesNotMatch(await dialog.textContent(), /Only in the unknown question/)
      assert.equal(await dialog.locator('.record-photos').count(), 2)
      const card = dialog.locator('[data-question-id=q1]')
      assert.equal(await summary.getByRole('button', { name: '重新分析' }).count(), 0)
      await card.scrollIntoViewIfNeeded()
      await capture(width + '-mistakes')
      const answerToggle = card.getByText('查看答案与解题过程', { exact: true })
      const answerFields = ['我的作答', '参考答案', '解题过程'].map(label => card.getByText(label, { exact: true }))
      for (const field of answerFields) assert.equal(await field.isVisible(), false)
      assert(await card.getByText('判定依据', { exact: true }).isVisible())
      await answerToggle.click()
      for (const field of answerFields) assert(await field.isVisible())
      await capture(width + '-upload-analysis')
      await answerToggle.click()
      for (const field of answerFields) assert.equal(await field.isVisible(), false)
      await card.getByRole('button',{name:'显示第 2 张题图'}).click()
      const tile = card.getByRole('button', { name: '放大第 2 张图片' })
      await tile.click()
      const enlarged = card.getByRole('dialog', { name: '错题裁图大图' })
      await enlarged.getByText('大图没有加载出来').waitFor()
      assert(await enlarged.locator('.is-current .preview-image-thumb').isVisible(), 'the part already on the page stays in view')
      await enlarged.getByRole('button', { name: '重新加载' }).click()
      const fullImage = enlarged.locator('.is-current .preview-image-highres.highres-loaded')
      await fullImage.waitFor()
      // The viewer reads only this part at 800px until the original is requested.
      assert.match(await fullImage.getAttribute('src'), /^blob:/)
      assert.deepEqual(cropReads.filter(read => read.endsWith(':full')), [])
      await enlarged.getByRole('button', { name: '查看原图' }).click()
      await enlarged.locator('img[alt="原图"].highres-loaded').waitFor()
      assert.equal(await enlarged.locator('.original-action').count(), 0)
      assert.deepEqual(cropReads.filter(read => read.endsWith(':full')), ['q1/1:full'])
      await capture(width + '-crop')
      await enlarged.getByRole('button', { name: '放大', exact: true }).click()
      assert.equal(await enlarged.locator('.zoom-level').innerText(), '125%')
      const secondPart = await enlarged.locator('img[alt="原图"]').getAttribute('src')
      await enlarged.getByRole('button', { name: '上一张', exact: true }).click()
      assert.notEqual(await fullImage.getAttribute('src'), secondPart)
      await page.keyboard.press('Escape')
      assert(await dialog.isVisible())
      await gallery.getByRole('button', { name: '下一张原图' }).click()
      const secondPhoto = gallery.getByRole('button', { name: '放大第 2 张原图' })
      await secondPhoto.press('Enter')
      const viewer = gallery.getByRole('dialog', { name: '原图大图' })
      await viewer.getByText('大图没有加载出来').waitFor()
      await page.keyboard.press('Escape')
      await viewer.waitFor({ state: 'hidden' })
      await secondPhoto.press('Enter')
      // The first viewer's queued native close can arrive after it has opened again.
      await viewer.dispatchEvent('close')
      await viewer.locator('.is-current .preview-image-highres.highres-loaded').waitFor()
      await page.waitForFunction(() => document.querySelector('.original-gallery dialog .is-current .preview-image-highres')?.getAttribute('src')
        !== document.querySelector('.original-gallery .photo img')?.getAttribute('src'))
      assert(!reads.includes('source-1:full'))
      await viewer.getByRole('button', { name: '查看原图' }).click()
      await viewer.locator('img[alt="原图"].highres-loaded').waitFor()
      assert.equal(await viewer.locator('.original-action').count(), 0)
      assert(reads.includes('source-1:full'))
      await viewer.getByRole('button', { name: '放大', exact: true }).click()
      assert.equal(await viewer.locator('.zoom-level').innerText(), '125%')
      await viewer.getByRole('button', { name: '上一张', exact: true }).click()
      assert.equal(await viewer.locator('.nav-counter').innerText(), '1 / 2')
      await page.keyboard.press('Escape')
      await viewer.waitFor({ state: 'hidden' })
      assert(await dialog.isVisible())
      await gallery.getByRole('button', { name: '第 1 张原图', exact: true }).click()
      assert(await photo.isVisible())
      if (width === 390) {
        // The gallery turns its pages under a finger, like the crops above it, and the swipe opens nothing.
        const touch = await page.context().newCDPSession(page)
        const box = await photo.boundingBox()
        const at = (type, x) => touch.send('Input.dispatchTouchEvent', { type, touchPoints: type === 'touchEnd' ? [] : [{ x, y: box.y + box.height / 2 }] })
        const swipe = async (from, to) => {
          await at('touchStart', from)
          for (let i = 1; i <= 5; i++) await at('touchMove', from + (to - from) * i / 5)
          await at('touchEnd')
        }
        const right = box.x + box.width - 20
        await swipe(right, right - 130)
        await secondPhoto.waitFor()
        assert.equal(await gallery.locator('.counter').innerText(), '2 / 2')
        await gallery.locator('.slide').nth(2).waitFor({ state: 'detached' })
        await swipe(right - 130, right)
        await photo.waitFor()
        assert.equal(await viewer.isVisible(), false)
      }
      assert.equal(new Set(reads).size, reads.length, 'revisiting a photo reuses its authorized bytes')
      assert(reads.every(read => /:(small|medium|thumbnail|full)$/.test(read)))
      assert(await dialog.locator('.detail-body').evaluate(el => el.scrollWidth <= el.clientWidth))
      await dialog.getByRole('button', { name: '关闭详情' }).click()
      firstConfirmed = true
      cropReads.length = 0
      reads.length = 0
      await openResults()
      await summary.getByRole('heading', { name: '待审核 1 题' }).waitFor()
      assert.equal(await card.count(), 0)
      await summary.getByRole('button', { name: '显示已确认' }).click()
      const disclosure = card.getByRole('button', { name: /已确认.*展开/ })
      await disclosure.waitFor()
      assert.equal(await disclosure.getAttribute('aria-expanded'), 'false')
      assert.equal(await card.locator('.question-evidence').count(), 0)
      await dialog.locator('[data-question-id=q13]').getByRole('button', { name: '确认', exact:true }).waitFor()
      await gallery.scrollIntoViewIfNeeded()
      await gallery.locator('.thumb img').nth(1).waitFor()
      assert.equal(cropReads.length, 0, 'collapsed cards do not request crops')
      await capture(width + '-mixed-review')
      let releasePreview
      previewGate = new Promise(resolve => { releasePreview = resolve })
      try {
        await gallery.getByRole('button', { name: '下一张原图' }).click()
        await gallery.getByRole('status').filter({ hasText: '正在加载预览图' }).waitFor()
        await gallery.locator('.placeholder img').evaluate(img => img.decode())
        assert(!reads.some(read => read.endsWith(':full')))
        await capture(width + '-preview-switch')
      } finally { releasePreview() }
      await secondPhoto.waitFor()
      await disclosure.click()
      await card.getByRole('button', { name: '放大第 1 张图片' }).waitFor()
      assert.equal(await card.getByText(/^查看第\s*\d+\s*张原图$/).count(), 0)
      assert.equal(await card.getByRole('button', { name: /调整这道题|补图|修改第|添加裁图|^确认$/ }).count(), 0)
      await answerToggle.waitFor()
      assert.equal(await card.getByText('解题过程', { exact: true }).isVisible(), false)
      await answerToggle.click()
      await card.getByText('解题过程', { exact: true }).waitFor()
      assert.equal(await card.getByLabel('本次文字订正').count(), 0)
      await card.getByRole('button', { name: /已确认.*收起/ }).click()
      if (width === 390) {
        await dialog.getByRole('button', { name: '关闭详情' }).click()
        reads.length = 0
        sourceCount = 4
        await openResults()
        await gallery.scrollIntoViewIfNeeded()
        await gallery.locator('.thumb img').nth(2).waitFor()
        assert.deepEqual(reads, ['source-2:small', 'source-2:thumbnail', 'source-1:thumbnail', 'source-3:thumbnail'])
        await gallery.getByRole('button', { name: '第 3 张原图', exact: true }).click()
        await gallery.getByRole('button', { name: '下一张原图' }).click()
        await gallery.getByRole('button', { name: '重新加载此图' }).click()
        await gallery.getByRole('button', { name: '放大第 4 张原图' }).waitFor()
        assert.equal(reads.filter(read => read === 'source-4:small').length, 2)
        await dialog.getByRole('button', { name: '关闭详情' }).click()
        sourceCount = 0
        await openResults()
        await dialog.locator('.question').first().waitFor()
        assert.equal(await gallery.count(), 0)
      }
      if (await dialog.isVisible()) await dialog.getByRole('button', { name: '关闭详情' }).click()
      const drawer = page.locator('.detail-drawer')
      const cards = page.locator('.record-card.type-mistake')
      async function captureList(role) {
        await cards.last().scrollIntoViewIfNeeded()
        if (role === 'student') {
          // Student cards lead with the statement; only an item without one shows the top of its crop.
          await cards.locator('.mistake-slice img').first().evaluate(img => img.decode())
          assert.equal(await cards.filter({ hasText: archived.questionText }).locator('img').count(), 0)
        } else await cards.first().locator('.card-image img').evaluate(img => img.decode())
        assert.equal(await cards.getByRole('button', { name: '查看错题' }).count(), 0)
        await capture(role + '-' + width + '-list')
      }
      async function checkGallery(role) {
        const thumbs = drawer.locator('.thumbnail-item')
        assert.equal(await thumbs.count(), 2)
        async function measure(orientation) {
          const img = drawer.locator('.detail-image-wrapper .is-current img[src]')
          await img.evaluate(el => el.decode())
          const ratio = await img.evaluate(el => el.naturalWidth / el.naturalHeight)
          assert(orientation === 'landscape' ? ratio > 1 : ratio < 1)
          const bounds = await drawer.evaluate(el =>
            Object.fromEntries(Object.entries({ image: '.detail-image-wrapper', gallery: '.record-photos',
              strip: '.thumbnail-strip', navigation: '.image-navigation', info: '.detail-info' }).map(([key, selector]) =>
              [key, el.querySelector(selector).getBoundingClientRect().toJSON()])))
          assert(bounds.strip.top >= bounds.image.bottom && bounds.navigation.top >= bounds.image.bottom)
          if (page.viewportSize().width >= 768) assert(bounds.gallery.right <= bounds.info.left, 'desktop image is on the left')
          else assert(bounds.gallery.bottom <= bounds.info.top, 'mobile image is above the record')
          assert(await drawer.evaluate(el => el.scrollWidth <= el.clientWidth))
          return bounds
        }
        await page.locator('.drawer-overlay.modal-enter-active').waitFor({ state: 'hidden' })
        const sizes = width === 1366 ? [1366, 768] : [width]
        for (const size of sizes) {
          if (size !== width) await page.setViewportSize({ width: size, height: 820 })
          const initial = await measure('landscape')
          await page.mouse.move(0, 0)
          await capture(role + '-' + size + '-landscape')
          await drawer.getByRole('button', { name: '下一张题图' }).click()
          assert.equal(await drawer.locator('.image-counter').innerText(), '2 / 2')
          assert.equal(await thumbs.nth(1).getAttribute('aria-pressed'), 'true')
          const switched = await measure('portrait')
          await page.mouse.move(0, 0)
          await capture(role + '-' + size + '-portrait')
          assert.deepEqual(switched, initial, role + ' ' + size + 'px: switching photos must preserve gallery and detail positions')
          await thumbs.first().click()
          assert.equal(await drawer.locator('.image-counter').innerText(), '1 / 2')
          assert.deepEqual(await measure('landscape'), initial)
        }
        if (sizes.length > 1) await page.setViewportSize({ width, height: 860 })
      }
      await captureList('student')
      for (const item of archivedItems) {
        const record = cards.filter({ hasText: item.questionText || item.description })
        if (width === 390) await record.locator('.mistake-body').click()
        else await record.press('Enter')
        await drawer.locator('.detail-image-wrapper .is-current img.is-shown:not([alt=""])').evaluate(img => img.decode())
        assert.equal(await drawer.getByText('解题过程', { exact: true }).count(), item === archived ? 1 : 0)
        if (item === archived) {
          for (const field of ['studentAnswer', 'referenceAnswer', 'explanation', 'evidence']) assert(await drawer.getByText(item[field], { exact: true }).isVisible())
        } else assert(await drawer.getByText(legacy.description, { exact: true }).isVisible())
        assert(await drawer.evaluate(el => el.scrollWidth <= el.clientWidth))
        await capture(width + (item === archived ? '-archive' : '-legacy'))
        if (item === archived) await checkGallery('student')
        else assert.equal(await drawer.locator('.gallery-controls').count(), 0)
        const enlarge = drawer.getByRole('button', { name: '放大第 1 张图片' })
        assert.equal(await enlarge.locator('img').count(), 1)
        assert.equal(await drawer.locator('.detail-image-wrapper svg').count(), 0)
        if (item === archived) {
          assert(archiveSizes.includes('small'))
          assert(!archiveSizes.includes('full'))
        }
        await enlarge.click()
        await page.locator('.is-current .preview-image-highres.highres-loaded:visible').waitFor()
        if (item === archived) {
          assert(archiveSizes.includes('medium'))
          assert(!archiveSizes.includes(null))
          const panel = page.locator('.image-preview-overlay:visible')
          const originalRead = page.waitForRequest(request => request.url().endsWith(archiveImage))
          let releaseOriginal
          const gate = new Promise(resolve => { releaseOriginal = resolve })
          await page.route(request => request.href.endsWith(archiveImage), async route => {
            await gate
            return route.fulfill({ status: 503 })
          }, { times: 1 })
          await panel.getByRole('button', { name: '查看原图' }).click()
          await originalRead
          await panel.getByRole('status', { name: '正在加载原图' }).waitFor()
          assert(await panel.getByRole('button', { name: '正在加载原图' }).isDisabled())
          assert(await panel.locator('.is-current .preview-image-highres.highres-loaded').isVisible())
          await capture('original-loading-' + width)
          releaseOriginal()
          await panel.getByRole('button', { name: '重试查看原图' }).click()
          await panel.locator('img[alt="原图"].highres-loaded').waitFor()
          assert.equal(await panel.locator('.original-action').count(), 0)
          await panel.getByText('已显示原图').waitFor()
          await capture('original-loaded-' + width)
          assert(archiveSizes.includes(null))
          assert(await panel.getByRole('button', { name: '缩小' }).isDisabled())
          const { x, y, width: imageWidth, height } = await panel.locator('.preview-image-container').boundingBox()
          const startX = x + imageWidth / 2
          const startY = y + height / 2
          await page.mouse.move(startX, startY)
          await page.mouse.down()
          await page.mouse.move(startX - 90, startY, { steps: 5 })
          await page.mouse.up()
          await panel.getByText('2 / 2', { exact: true }).waitFor()
          assert(await panel.getByRole('button', { name: '缩小' }).isDisabled())
        }
        const viewed = page.locator('.image-preview-overlay:visible .nav-counter')
        const lastViewed = await viewed.count() ? await viewed.innerText() : ''
        if (width === 390) await page.getByRole('button', { name: '关闭大图' }).click()
        else await page.keyboard.press('Escape')
        await page.locator('.image-preview-overlay:visible').waitFor({ state: 'hidden' })
        assert(await drawer.isVisible())
        if (lastViewed) assert.equal(await drawer.locator('.image-counter').innerText(), lastViewed, 'the page is at the picture last viewed')
        // Paging replaced the button that opened the viewer; the keyboard goes on from the one in its place.
        assert(await drawer.evaluate(el => !!document.activeElement.closest('.preview-photo') && el.contains(document.activeElement)))
        await drawer.getByRole('button', { name: '关闭错题详情' }).click()
        await drawer.waitFor({ state: 'hidden' })
      }
      if (width === 390) {
        await page.setViewportSize({ width: 320, height: 720 })
        const card = page.locator('.record-card.type-mistake').first()
        const detailUrl = '**/api/mistake/' + archived.id + '?*'
        await page.route(detailUrl, route => route.fulfill({ status: 503 }))
        await card.press('Space')
        await drawer.getByRole('alert').waitFor()
        await page.route(detailUrl, route => route.fulfill({ json: { success: true, data: {
          ...archived, questionText: 'x'.repeat(220), explanation: null, studentAnswer: 'a'.repeat(512),
          imageUrls: [archiveImage + '&size=medium', '/sample-legacy-13.png']
        } } }))
        await drawer.getByRole('button', { name: '重试' }).click()
        await drawer.getByText('a'.repeat(512), { exact: true }).waitFor()
        assert.equal(await drawer.locator('.image-counter').innerText(), '1 / 2')
        await drawer.locator('.nav-btn.next').click()
        assert.equal(await drawer.locator('.image-counter').innerText(), '2 / 2')
        await drawer.getByRole('button', { name: '放大第 2 张图片' }).press('Enter')
        await page.locator('.is-current .preview-image-highres.highres-loaded:visible').waitFor()
        assert.match(await page.locator('.is-current .preview-image-highres.highres-loaded:visible').getAttribute('src'), /sample-legacy-13/)
        await page.getByRole('button', { name: '关闭大图' }).click()
        assert.equal(await drawer.getByText('解题过程', { exact: true }).count(), 0)
        assert(await drawer.locator('.drawer-body').evaluate(el => el.scrollWidth <= el.clientWidth))
        await drawer.getByRole('button', { name: '关闭错题详情' }).click()
        await page.setViewportSize({ width, height: 844 })
      }
      await page.locator('.upload-card.status-returned').getByRole('button', { name: '处理', exact: true }).click()
      const old = page.locator('.legacy-upload')
      await old.getByText(oldUpload.returnReason).waitFor()
      await old.locator('.detail-image-wrapper img:not([alt=""])').evaluate(img => img.decode())
      await capture(width + '-old-upload')
      await old.getByRole('button', { name: '放大第 1 张图片' }).press('Enter')
      await page.locator('.is-current .preview-image-highres.highres-loaded:visible').waitFor()
      await page.getByRole('button', { name: '关闭大图' }).click()
      assert.equal(await old.getByRole('button', { name: /^(追加图片|再次提交)$/ }).count(), 0)
      await old.getByRole('button', { name: '整组重新提交' }).click()
      await old.waitFor({ state: 'hidden' })
      await page.getByRole('heading', { name: '退回后整组重交' }).waitFor()
      await page.route(/\/teacher\/api\/auth\/(?:[^/]+-login|me|refresh)$/, async route => {
        const result = await (await route.fetch()).json()
        Object.assign(result.userInfo, { subjects: [2], subjectsName: '数学' })
        await route.fulfill({ json: result })
      })
      await page.route('**/teacher/api/enum-options', route => route.fulfill({ json: {
        subjects: [{ value: 2, displayName: '数学' }], grades: [] } }))
      await page.route('**/teacher/api/mistake/' + archived.id, route => route.fulfill({ json: { success: true,
        data: { ...archived, imageUrls: [archiveImage + '&size=small', answerUrl],
          thumbnailUrls: [archiveImage + '&size=thumbnail', answerUrl], fullscreenUrls: [archiveImage + '&size=medium', answerUrl],
          originalUrls: [archiveImage, answerUrl] } } }))
      await page.goto('http://127.0.0.1:' + server.address().port + '/teacher/')
      await page.locator('.login-landing-btn').click()
      await page.getByLabel('账号', { exact: true }).fill('fixture-teacher')
      await page.getByLabel('密码', { exact: true }).fill('fixture-password')
      await page.locator('button[type=submit]').click()
      await page.getByRole('button', { name: '收录', exact: true }).first().click()
      await captureList('teacher')
      await cards.first().locator('.card-image').click()
      await page.locator('.is-current .preview-image-highres.highres-loaded:visible').waitFor()
      assert.equal(await drawer.count(), 0)
      await page.getByRole('button', { name: '关闭大图' }).click()
      if (width === 390) await cards.first().locator('.card-info').click()
      else await cards.first().press('Space')
      await drawer.getByText(archived.description, { exact: true }).waitFor()
      await drawer.locator('.detail-image-wrapper .is-current img.is-shown:not([alt=""])').evaluate(img => img.decode())
      assert(await drawer.evaluate(el => el.scrollWidth <= el.clientWidth))
      await capture('teacher-' + width + '-detail')
      await checkGallery('teacher')
      archiveSizes.length = 0
      await drawer.getByRole('button', { name: '放大第 1 张图片' }).click()
      await page.locator('.is-current .preview-image-highres.highres-loaded:visible').waitFor()
      assert(archiveSizes.includes('medium'))
      assert(!archiveSizes.includes(null))
      await Promise.all([page.waitForResponse(response => response.url().endsWith(archiveImage)), page.getByRole('button', { name: '查看原图' }).click()])
      assert(archiveSizes.includes(null))
      await page.locator('.image-preview-overlay:visible img[alt="原图"].highres-loaded').waitFor()
      assert.equal(await page.locator('.image-preview-overlay:visible .original-action').count(), 0)
      await page.keyboard.press('Escape')
      await page.locator('.image-preview-overlay:visible').waitFor({ state: 'hidden' })
      assert(await drawer.isVisible())
      await drawer.getByRole('button', { name: '关闭', exact: true }).click()
      await drawer.waitFor({ state: 'hidden' })
      assert.deepEqual(errors, [])
      await page.close()
    }
  } finally {
    await browser.close()
    server.close()
  }
}
main().catch(error => { console.error(error); process.exitCode = 1 })
