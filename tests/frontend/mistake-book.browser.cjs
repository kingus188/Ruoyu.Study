const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')
const baseline = process.env.BOOK_BASELINE === '1'
const folder = process.env.BOOK_SCREENSHOTS
const names = ['林知夏', '陈星宇']

async function run() {
  const browser = await chromium.launch()
  const { server, state } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  if (folder) fs.mkdirSync(folder, {recursive:true})
  try {
    const paper = await browser.newPage({viewport:{width:740,height:1080}})
    await paper.goto(require('node:url').pathToFileURL(path.join(__dirname,'fixtures/emenda-worksheet.html')).href)
    const photo = await paper.locator('#question-12').screenshot()
    await paper.close()
    for (const role of baseline ? ['student'] : ['student','teacher']) {
      for (const [device,width,height] of [['desktop',1440,900],['phone',390,844]]) {
        for (const count of role === 'student' ? [1,2] : [2]) {
          state.reviewStatus = 1
          const page = await browser.newPage({viewport:{width,height},locale:'zh-CN',timezoneId:'Asia/Shanghai',hasTouch:device === 'phone',reducedMotion:'reduce'})
          page.setDefaultTimeout(8000)
          const errors = []
          let ownerId
          page.on('pageerror', e => errors.push(e.message))
          await page.route(/\/api\/auth\/(password-login|me|refresh)/, async route => {
            const data = await (await route.fetch()).json()
            if (role === 'teacher') Object.assign(data.userInfo, {subjects:[2,3], subjectsName:'数学、英语'})
            data.students = data.students.slice(0,count).map((s,i) => ({...s,name:names[i]}))
            ownerId = data.students[0].id
            await route.fulfill({json:data})
          })
          if (role === 'teacher') {
            await page.route('**/api/enum-options', route => route.fulfill({json:{subjects:[{value:2,displayName:'数学'},{value:3,displayName:'英语'}], grades:[]}}))
          }
          await page.route('**/worksheet.png*', route => route.fulfill({contentType:'image/png',body:photo}))
          await page.route(/\/extractions\/[^/]+\/(sources|questions\/[^/]+\/images)\//, route => route.fulfill({contentType:'image/png',body:photo}))
          // The upload list belongs to the worksheet archive. Only an existing result opens an extraction.
          const sheet = { id: 'saved-sheet', createdAt: '2026-11-17T08:00:00Z', pageCount: 2,
            resultTotal: 3, resultIncorrect: 1, resultUncertain: 1, analysisJob: 'sample-job' }
          let failList = !baseline && role === 'student' && device === 'desktop'
          if (role === 'student') {
            await page.route('**/api/emenda/options', route => route.fulfill({ json: { success: true, data: {
              enabled: true, canUpload: true, canReview: true, worksheetArchives: true,
              canReadOriginals: true, canReadReviewBatch: true, canAdjustQuestion: true, canRemoveMistake: true,
            } } }))
            await page.route('**/api/students/*/worksheets?*', route => {
              if (failList) return route.fulfill({ status: 502, json: { success: false } })
              const owner = new URL(route.request().url()).pathname === '/api/students/' + ownerId + '/worksheets'
              return route.fulfill({ json: { success: true, data: { items: owner ? [sheet] : [], hasMore: false } } })
            })
            await page.route(`**/api/students/*/worksheets/${sheet.id}/pages/*`, route =>
              route.fulfill({ contentType: 'image/png', body: photo }))
            await page.route(`**/${sheet.analysisJob}/reviews?*`, route => route.fulfill({ json: { success: true, data: {
              q1: { id: 'item-q1', reviewStatus: state.reviewStatus },
              q3: { id: 'item-q3', reviewStatus: 1 },
            } } }))
          }
          const archive = { id:'archive-1',subject:2,subjectName:'数学',gradeName:'八年级',createdAt:'2026-11-19T08:00:00Z',
            description:'去括号时，常数项也需要乘以括号外的系数。',imageCount:1,thumbnailUrl:'/worksheet.png',imageUrl:'/worksheet.png' }
          const collected = { ...archive, id: 'item-q1', subject: 3, subjectName: '英语', description: '需核对上下文时态与原始作答。' }
          await page.route('**/api/mistake/list?*', route => {
            const params = new URL(route.request().url()).searchParams
            const subject = params.get('subject')
            const records = state.reviewStatus === 2 ? [collected, archive] : [archive]
            const data = params.get('studentId') === ownerId
              ? records.filter(record => role === 'student' || !subject || String(record.subject) === subject)
              : []
            return route.fulfill({json:{success:true,total:data.length,totalPages:data.length,data}})
          })
          const queueRequests = []
          page.on('request', request => {
            const { pathname } = new URL(request.url())
            if ((role === 'teacher' && /\/api\/(emenda\/|students\/[^/]+\/worksheets)/.test(pathname)) ||
                pathname === '/api/emenda/extractions' || /\/mistake\/pending-(?:items|reviews)/.test(pathname)) {
              queueRequests.push(request.url())
            }
          })
          await page.goto('http://127.0.0.1:'+server.address().port+(role==='teacher'?'/teacher/':'/'))
          await page.locator('.login-landing-btn').click()
          await page.getByLabel('账号',{exact:true}).fill('fixture-account')
          await page.getByLabel('密码',{exact:true}).fill('fixture-password')
          await page.locator('button[type=submit]').click()
          const uploads = page.getByRole('region', { name: '上传记录' })
          const row = uploads.getByRole('button', { name: /2 张照片/ })
          const empty = uploads.getByText('暂无上传记录。', { exact: true })
          if (failList) {
            const alert = uploads.getByRole('alert')
            assert.match(await alert.innerText(), /暂时无法读取上传记录/)
            assert.equal(await empty.count(), 0)
            failList = false
            await alert.getByRole('button', { name: '重新加载' }).click()
          }
          await page.locator('.record-card').first().waitFor()
          if (role === 'student') {
            await row.waitFor()
            assert.equal(await uploads.getByRole('alert').count(), 0)
          } else assert.equal(await uploads.count(), 0)
          const capture = async suffix => {
            await page.evaluate(async () => {await document.fonts.ready; await Promise.all([...document.images].filter(i=>i.currentSrc).map(i=>i.decode().catch(()=>{})))})
            await page.mouse.move(0,0)
            assert(await page.evaluate(()=>document.documentElement.scrollWidth <= innerWidth))
            if(folder) await page.screenshot({animations:'disabled',path:path.join(folder,(baseline?'before':'after')+'-'+role+'-'+device+'-'+count+suffix+'.png')})
          }
          await capture('')
          if (!baseline && role === 'student' && count === 1) {
            const upload = page.locator('.mistake-capture')
            await upload.locator('input[type=file]').first().setInputFiles({name:'practice.png',mimeType:'image/png',buffer:photo})
            const clear = upload.getByRole('button', {name:'清空',exact:true})
            const confirm = page.getByRole('dialog', {name:'清空已选的全部照片？'})
            await clear.click()
            await confirm.waitFor()
            assert(await confirm.getByRole('button', {name:'取消'}).evaluate(el => el === document.activeElement))
            await page.keyboard.press('Escape')
            await confirm.waitFor({state:'detached'})
            assert(await clear.isVisible(), 'cancelling preserves the selected page')
            await clear.click()
            await confirm.getByRole('button', {name:'清空',exact:true}).click()
            await clear.waitFor({state:'detached'})
          }
          if (!baseline) {
            for (const label of ['待确认错题', '刷新进度', '返回上传记录', '审核']) {
              assert.equal(await page.getByRole('button', {name:label, exact:true}).count(), 0)
            }
            assert.equal(await page.getByLabel('按学生筛选').count(), 0)
          }
          if (!baseline && count === 2 && role === 'student') {
            const picker = page.getByRole('dialog', {name:'切换学生'})
            await page.locator('.student-switch').click()
            await picker.waitFor()
            assert.equal(await picker.getByText('全部学生', {exact:true}).count(), 0)
            await capture('-picker')
            await picker.getByRole('button', {name:new RegExp(names[1])}).click()
            await picker.getByRole('button', {name:'确认选择'}).click()
            await page.waitForFunction(name => document.querySelector('.student-switch b').textContent === name, names[1])
            await empty.waitFor()
            assert.equal(await row.count(), 0)
            await page.locator('.student-switch').click()
            await picker.getByRole('button', {name:new RegExp(names[0])}).click()
            await picker.getByRole('button', {name:'确认选择'}).click()
            await row.filter({ hasText: '待审核' }).click()
            const dialog = page.getByRole('dialog', {name:'上传记录详情'})
            const question = dialog.locator('[data-question-id="q1"]')
            await question.getByRole('button', {name:'确认',exact:true}).click()
            await dialog.getByRole('button', {name:'确定收录',exact:true}).click()
            await dialog.getByRole('heading', { name: '待审核 1 题' }).waitFor()
            assert.equal(await question.count(), 0)
            await dialog.getByRole('button', { name: '显示已确认' }).click()
            await question.getByRole('button', { name: /已确认/ }).waitFor()
            assert.equal(state.reviewStatus, 2)
            await dialog.getByRole('button', {name:'← 返回上传记录'}).click()
            await row.filter({ hasText: '待审核' }).waitFor()
            await page.locator('.record-card').filter({ hasText: collected.description }).waitFor()
          }
          assert.deepEqual(queueRequests, [])
          assert.deepEqual(errors,[])
          await page.close()
        }
      }
    }
  } finally {await browser.close(); await new Promise(resolve=>server.close(resolve))}
}
run().catch(error=>{console.error(error);process.exitCode=1})
