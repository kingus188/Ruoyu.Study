// Follow one mixed-subject upload through two signed-in portals and a shared synthetic BFF.
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { pathToFileURL } = require('node:url')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

async function run() {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const base = 'http://127.0.0.1:' + server.address().port
  const browser = await chromium.launch()
  const output = process.env.EMENDA_SCREENSHOT_DIR
  if (output) fs.mkdirSync(output, { recursive: true })
  try {
    const paper = await browser.newPage({ viewport: { width: 740, height: 1080 } })
    await paper.goto(pathToFileURL(path.join(__dirname, 'fixtures/emenda-worksheet.html')).href)
    await paper.evaluate(() => document.fonts.ready)
    await paper.locator('#question-12 + article .work').evaluate(el => { el.textContent = '2x = 12，x = …' })
    const math = await paper.screenshot()
    const mathCrop = await paper.locator('#question-12').screenshot()
    await paper.locator('main').evaluate(node => {
      node.innerHTML = '<div class="meta">七年级英语　·　课堂练习</div><h1 class="title">Simple past tense</h1><h3>用所给动词的正确形式填空</h3><article><p>15. Yesterday, Amy ____ (go) to school.</p><div class="work">goes <span class="mark">×</span></div></article>'
    })
    const englishCrop = await paper.locator('main article').screenshot()
    await paper.locator('main').evaluate(el => el.insertAdjacentHTML('beforeend', '<article><p>16. Last Sunday, we ____ (visit) a museum.</p></article>'))
    const english = await paper.screenshot()
    await paper.close()

    function question(n, subject, statement, studentAnswer, referenceAnswer) {
      const sourceId = 'source-' + n
      return {
        question: { id: 'q' + n, subject, questionNumber: String(n), statement, studentAnswer, referenceAnswer,
          explanation: '', evidence: '', outcome: 'incorrect', regions: [{ sourceId, x0: 0, y0: 0, x1: 1, y1: 1 }] },
        itemId: 'item-' + n, itemDeleted: false, images: [{ sourceId, width: 650, height: 150 }]
      }
    }
    const questions = [question(12, 2, '解方程：3(x − 2) = 12。', 'x = 14/3', 'x = 6'),
      question(15, 3, 'Yesterday, Amy ____ (go) to school.', 'goes', 'went')]
    let found = false
    const hint = '第12题和第15题也做错了，请补进来。'
    const errors = []
    async function portal(role) {
      const teacher = role === 'teacher'
      const p = await browser.newPage({ viewport: { width: 390, height: 844 }, locale: 'zh-CN', hasTouch: true })
      p.on('pageerror', error => errors.push(error.message))
      p.setDefaultTimeout(10000)
      await p.route('**/api/emenda/**', async route => {
        const url = new URL(route.request().url())
        const endpoint = url.pathname
        const ok = data => route.fulfill({ json: { success: true, data } })
        if (endpoint.endsWith('/options')) return ok({ enabled: true, canUpload: !teacher, canReview: true,
          reviewSubjects: teacher ? [2] : undefined, canReadOriginals: true, canRemoveMistake: true, canAdjustQuestion: true, canReanalyze: true })
        if (endpoint.endsWith('/extractions') || endpoint.endsWith('/sample-job')) {
          const list = endpoint.endsWith('/extractions')
          const job = { id: 'sample-job', studentId: url.searchParams.get('studentId'), grade: 7, status: 'Succeeded',
            createdAt: '2026-11-28T02:30:00Z', updatedAt: '2026-11-28T02:31:00Z', version: found ? 2 : 1, questions: found ? questions : [],
            sources: [12, 15].map(n => ({ id: 'source-' + n, width: 740, height: 1080 })) }
          return list ? route.fulfill({ json: { success: true, data: [job], hasMore: false } }) : ok({ ...job, summary: { total: 6, incorrect: found ? 2 : 0 } })
        }
        if (endpoint.endsWith('/reanalyze')) {
          const body = route.request().postDataJSON()
          assert.equal(body.expectedVersion, 1)
          assert.equal(body.instruction, hint)
          assert(!found)
          found = true
          return ok({ jobId: 'sample-job', version: 2 })
        }
        if (endpoint.includes('/sources/')) return route.fulfill({ contentType: 'image/png', body: endpoint.endsWith('source-12') ? math : english })
        const target = questions.find(q => endpoint.includes('/questions/' + q.question.id + '/'))
        if (!target) return route.continue()
        const id = target.question.id
        assert(found, 'A zero-mistake detail must not fetch mistake items or crops.')
        if (endpoint.includes('/images/')) return route.fulfill({ contentType: 'image/png', body: id === 'q12' ? mathCrop : englishCrop })
        if (endpoint.endsWith('/mistake')) return ok({ id: target.itemId, reviewStatus: 1 })
        return route.continue()
      })
      await p.goto(base + (teacher ? '/teacher/' : '/'))
      await p.locator('.login-landing-btn').click()
      await p.getByLabel('账号', { exact: true }).fill('fixture-account')
      await p.getByLabel('密码', { exact: true }).fill('fixture-password')
      await p.locator('button[type=submit]').click()
      const list = p.getByRole('region', { name: '上传记录', exact: true })
      const card = list.locator('.upload-card')
      const dialog = p.getByRole('dialog', { name: '上传记录详情' })
      async function open() {
        await card.getByText('识别完成', { exact: true }).waitFor()
        assert.doesNotMatch(await card.innerText(), /待核对|待审核/)
        await card.click()
      }
      async function inspect(count) {
        await dialog.getByRole('heading', {name: '本次共处理 6 道题，其中 ' + count + ' 道错题'}).waitFor()
        await dialog.getByRole('button', {name: '补充分析提示'}).waitFor()
        assert.doesNotMatch(await dialog.innerText(), /待核对|待审核|待判定/)
        assert.deepEqual(await dialog.locator('.question').evaluateAll(nodes => nodes.map(n => n.dataset.questionId)), count ? ['q12', 'q15'] : [])
        if (count) {
          await dialog.locator('[data-question-id=q12]').getByRole('button', {name:'确认错题', exact:true}).waitFor()
          const english = dialog.locator('[data-question-id=q15]')
          if (teacher) {
            await english.getByText('仅查看', {exact:true}).waitFor()
            assert.equal(await english.getByRole('button', {name:'确认错题', exact:true}).count(), 0)
          } else await english.getByRole('button', {name:'确认错题', exact:true}).waitFor()
        }
        if (output) {
          for (const [device, width, height] of [['desktop',1366,1000], ['mobile',390,844]]) {
            await p.setViewportSize({width,height})
            await dialog.locator('.detail-body').evaluate(el => el.scrollTop = 0)
            await dialog.locator('img').first().waitFor()
            await dialog.locator('img').evaluateAll(images => Promise.all(images.map(img => img.decode())))
            await p.evaluate(() => document.fonts.ready)
            await dialog.screenshot({path:path.join(output, role + '-' + count + '-' + device + '.png'), animations:'disabled', scale:'css'})
          }
        }
      }
      return { p, open, dialog, inspect }
    }
    const [student, teacher] = await Promise.all([portal('student'), portal('teacher')])
    await Promise.all([student.open(), teacher.open()])
    await Promise.all([student.inspect(0), teacher.inspect(0)])
    await student.dialog.getByRole('button', {name:'补充分析提示'}).click()
    await student.dialog.locator('.task-editor textarea').fill(hint)
    await student.dialog.getByRole('button', {name:'重新分析'}).click()
    await student.dialog.getByRole('heading', {name:'本次共处理 6 道题，其中 2 道错题'}).waitFor()
    for (const session of [student, teacher]) {
      await session.dialog.getByRole('button', {name:'关闭详情'}).click()
      await session.open()
      await session.inspect(2)
    }
    assert.deepEqual(errors, [])
    console.log('Both portals read the same whole-upload totals before and after supplementing the zero-mistake result.')
  } finally {
    await browser.close()
    await new Promise(resolve => server.close(resolve))
  }
}
run().catch(error => { console.error(error); process.exitCode = 1 })
