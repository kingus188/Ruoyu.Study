// Run against both built portals. EMENDA_SCREENSHOT_DIR saves the actual viewports.
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { pathToFileURL } = require('node:url')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

const questionText = '解方程：3(x − 2) = 12。'
const studentAnswer = 'x = 14/3'
const referenceAnswer = 'x = 6'
const evidence = '第一步写成了 3x − 2 = 12，括号里的 −2 没有乘以 3。'
const explanation = '先把等式两边同时除以 3，得到 x − 2 = 4。\n两边再加 2，解得 x = 6。代回原式，3 × (6 − 2) = 12。'
const rootCause = '去括号时漏乘常数项。'

async function run() {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const browser = await chromium.launch()
  const folder = process.env.EMENDA_SCREENSHOT_DIR
  if (folder) fs.mkdirSync(folder, { recursive: true })
  try {
    const paper = await browser.newPage({ viewport: { width: 740, height: 1080 } })
    await paper.goto(pathToFileURL(path.join(__dirname, 'fixtures/emenda-worksheet.html')).href)
    const crop = await paper.locator('#question-12').screenshot()
    const sheet = await paper.screenshot()
    await paper.close()
    for (const role of ['student', 'teacher']) {
      for (const [device, width, height] of [['desktop', 1440, 960], ['phone', 390, 844]]) {
        const teacher = role === 'teacher'
        const page = await browser.newPage({viewport:{width,height}, hasTouch:device === 'phone', locale:'zh-CN', reducedMotion:'reduce'})
        page.setDefaultTimeout(7000)
        const errors = []
        page.on('pageerror', error => errors.push(error.message))
        let confirmed = false
        const record = { id:'item-q1', subject:2, subjectName:'数学', gradeName:'初一', createdAt:'2026-11-29T01:20:00Z',
          questionText, imageUrls:['/worksheet.png'], thumbnailUrls:['/worksheet.png'], thumbnailUrl:'/worksheet.png', imageUrl:'/worksheet.png' }
        const answerLabel = teacher ? '学生作答' : '我的作答'
        await page.route('**/api/emenda/**', async route => {
          const url = new URL(route.request().url()).pathname
          const ok = data => route.fulfill({json:{success:true,data}})
          if (url.endsWith('/options')) return ok({enabled:true,canReview:true,canUpload:!teacher,canReadOriginals:true,
            canAdjustQuestion:true,canRemoveMistake:true,canReanalyze:true,reviewSubjects:teacher?[2]:undefined})
          if (url.includes('/sources/') || url.includes('/images/')) return route.fulfill({contentType:'image/png',body:url.includes('/sources/')?sheet:crop})
          if (url.endsWith('/review')) {
            assert.equal(route.request().postDataJSON().reviewStatus, 2)
            confirmed = true
            return ok({success:true})
          }
          if (url.endsWith('/mistake')) return ok({id:'item-q1',reviewStatus:confirmed?2:1,rootCause})
          if (url.endsWith('/sample-job')) {
            const data = (await (await route.fetch()).json()).data
            const view = data.questions[0]
            Object.assign(view.question, {subject:2, grade:7, questionNumber:'12', statement:questionText, studentAnswer, referenceAnswer, explanation, evidence})
            view.images = view.images.slice(0,1)
            view.question.regions = view.question.regions.slice(0,1)
            return ok({...data,sources:data.sources.slice(0,1),questions:[view],summary:{total:4,incorrect:1,uncertain:0,requested:0,collected:1}})
          }
          return route.continue()
        })
        await page.route('**/api/mistake/list?*', route => route.fulfill({json:{success:true,data:confirmed?[record]:[],total:Number(confirmed),totalPages:Number(confirmed)}}))
        await page.route(/\/api\/mistake\/item-q1(?:\?|$)/, route => route.fulfill({json:{success:true,data:{...record,
          studentAnswer,referenceAnswer,evidence,explanation,worksheetOutcome:'incorrect',...(teacher?{rootCause}:{description:rootCause})}}}))
        await page.route('**/worksheet.png*', route => route.fulfill({contentType:'image/png',body:crop}))
        await page.goto('http://127.0.0.1:'+server.address().port+(teacher?'/teacher/':'/'))
        await page.locator('.login-landing-btn').click()
        await page.getByLabel('账号',{exact:true}).fill('fixture-account')
        await page.getByLabel('密码',{exact:true}).fill('fixture-password')
        await page.locator('button[type=submit]').click()
        const dialog = page.locator('.extraction-dialog')
        await page.locator('.upload-card.status-recognized').first().click()
        const card = dialog.locator('[data-question-id=q1]')
        await card.getByText(answerLabel,{exact:true}).waitFor()
        await card.getByText(referenceAnswer,{exact:true}).waitFor()
        await card.getByText(evidence,{exact:true}).waitFor()
        assert.equal(await card.getByText(explanation).isVisible(),false)
        if (teacher) await dialog.getByText('任教学科待确认 1').waitFor()
        async function capture(stage) {
          await page.evaluate(async () => { await document.fonts.ready; await Promise.all([...document.images].filter(i=>i.currentSrc).map(i=>i.decode().catch(()=>{}))) })
          assert(await page.evaluate(()=>document.documentElement.scrollWidth <= innerWidth))
          if (folder) await page.screenshot({animations:'disabled',path:path.join(folder,role+'-'+device+'-'+stage+'.png')})
        }
        await capture('review')
        await card.getByRole('button',{name:'确认错题',exact:true}).click()
        await card.getByRole('button',{name:'确定收录',exact:true}).click()
        await card.locator('.confirmed-toggle').waitFor()
        await card.locator('.collapsed-statement').filter({hasText:questionText}).waitFor()
        await dialog.getByRole('heading',{name:'识别 4 题 · 收录 1 题'}).waitFor()
        if (teacher) await dialog.getByText('任教学科待确认 0').waitFor()
        await dialog.getByRole('button',{name:'关闭详情'}).click()
        const archive = page.locator('[aria-labelledby=confirmed-heading] .record-card').first()
        await archive.focus()
        await page.keyboard.press('Enter')
        const recap = page.getByRole('article',{name:'错题复盘'})
        for (const value of [answerLabel,studentAnswer,referenceAnswer,evidence,rootCause]) await recap.getByText(value,{exact:true}).waitFor()
        await recap.getByText(explanation).waitFor()
        await capture('recap')
        assert.deepEqual(errors,[])
        await page.close()
        console.log(role, device, 'confirmed and opened the saved recap')
      }
    }
  } finally { await browser.close(); await new Promise(resolve=>server.close(resolve)) }
}
run().catch(error=>{console.error(error);process.exitCode=1})
