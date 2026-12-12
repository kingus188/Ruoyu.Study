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
          page.on('pageerror', e => errors.push(e.message))
          await page.route(/\/api\/auth\/(password-login|me|refresh)/, async route => {
            const data = await (await route.fetch()).json()
            if (role === 'teacher') Object.assign(data.userInfo, {subjects:[2,3], subjectsName:'数学、英语'})
            data.students = data.students.slice(0,count).map((s,i) => ({...s,name:names[i]}))
            await route.fulfill({json:data})
          })
          if (role === 'teacher') {
            await page.route('**/api/enum-options', route => route.fulfill({json:{subjects:[{value:2,displayName:'数学'},{value:3,displayName:'英语'}], grades:[]}}))
          }
          await page.route('**/worksheet.png*', route => route.fulfill({contentType:'image/png',body:photo}))
          await page.route(/\/extractions\/[^/]+\/(sources|questions\/[^/]+\/images)\//, route => route.fulfill({contentType:'image/png',body:photo}))
          let failList = !baseline && role === 'student' && device === 'desktop'
          await page.route('**/api/emenda/extractions?*', async route => {
            if (failList) return route.fulfill({status:502,json:{success:false}})
            const body = await (await route.fetch()).json()
            body.data = body.data.filter(job => job.status === 'Succeeded')
            await route.fulfill({json:body})
          })
          const archive = { id:'archive-1',subject:2,subjectName:'数学',gradeName:'八年级',createdAt:'2026-11-19T08:00:00Z',
            description:'去括号时，常数项也需要乘以括号外的系数。',imageCount:1,thumbnailUrl:'/worksheet.png',imageUrl:'/worksheet.png' }
          await page.route('**/api/mistake/list?*', route => {
            const subject = new URL(route.request().url()).searchParams.get('subject')
            const data = role === 'teacher' && subject && subject !== '2' ? [] : [archive]
            return route.fulfill({json:{success:true,total:data.length,totalPages:data.length,data}})
          })
          const queueRequests = []
          page.on('request', request => {
            if (role === 'teacher' && request.url().includes('/api/emenda/')) queueRequests.push(request.url())
            if (/\/mistake\/pending-(?:items|reviews)/.test(request.url())) queueRequests.push(request.url())
          })
          await page.goto('http://127.0.0.1:'+server.address().port+(role==='teacher'?'/teacher/':'/'))
          await page.locator('.login-landing-btn').click()
          await page.getByLabel('账号',{exact:true}).fill('fixture-account')
          await page.getByLabel('密码',{exact:true}).fill('fixture-password')
          await page.locator('button[type=submit]').click()
          if (failList) {
            await page.locator('[aria-labelledby=processing-heading]').getByRole('alert').waitFor()
            await page.locator('[aria-labelledby=processing-heading] .compact-empty').waitFor({state:'hidden'})
            assert.equal(await page.getByText('暂无上传记录。',{exact:true}).count(),0)
            failList = false
            await page.getByRole('alert').getByRole('button',{name:'重试'}).click()
          }
          if (role === 'student') await page.locator('.upload-card.status-recognized').first().waitFor()
          else assert.equal(await page.getByRole('region', {name:'上传记录'}).count(), 0)
          await page.locator('.record-card').first().waitFor()
          const capture = async suffix => {
            await page.evaluate(async () => {await document.fonts.ready; await Promise.all([...document.images].filter(i=>i.currentSrc).map(i=>i.decode().catch(()=>{})))})
            await page.mouse.move(0,0)
            assert(await page.evaluate(()=>document.documentElement.scrollWidth <= innerWidth))
            if(folder) await page.screenshot({animations:'disabled',path:path.join(folder,(baseline?'before':'after')+'-'+role+'-'+device+'-'+count+suffix+'.png')})
          }
          await capture('')
          if (!baseline && role === 'student') {
            const records = page.getByRole('region', { name:'上传记录', exact:true })
            const book = page.getByRole('region', { name:'已收录错题', exact:true })
            const upload = await records.locator('.upload-card').first().boundingBox()
            const saved = await book.locator('.record-card').first().boundingBox()
            if (device === 'desktop') {
              assert(upload.x + upload.width < saved.x)
              assert(Math.abs(upload.y - saved.y) < 2)
            } else {
              assert(upload.y + upload.height < saved.y)
              assert(saved.y + saved.height <= (await page.locator('.portal-tabbar').boundingBox()).y)
            }
            assert.equal(await records.getByRole('button', { name:'查看已收录错题' }).count(), 0)
            await book.getByRole('button', { name:/打印试卷/ }).click()
            await book.getByRole('dialog', { name:'重新排版打印' }).waitFor()
            await book.getByRole('button', { name:'关闭打印设置' }).click()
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
            await page.locator('.upload-card.status-recognized').waitFor({state:'hidden'})
            await page.locator('.student-switch').click()
            await picker.getByRole('button', {name:new RegExp(names[0])}).click()
            await picker.getByRole('button', {name:'确认选择'}).click()
            await page.locator('.upload-card.status-recognized').first().click()
            const dialog = page.getByRole('dialog', {name:'上传记录详情'})
            await dialog.locator('.question').first().getByRole('button', {name:'确认',exact:true}).click()
            await dialog.getByRole('button', {name:'确定收录',exact:true}).click()
            await dialog.locator('.confirmed-toggle').waitFor()
            await dialog.getByRole('button', {name:'关闭详情'}).click()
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
