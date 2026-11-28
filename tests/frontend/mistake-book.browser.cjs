const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')
const baseline = process.env.BOOK_BASELINE === '1'
const folder = process.env.BOOK_SCREENSHOTS
const ids = ['11111111-1111-1111-1111-111111111111', '22222222-2222-2222-2222-222222222222']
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
          let failList = !baseline && role === 'teacher' && device === 'desktop'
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
          let rows = names.slice(0,count).map((name,i) => ({id:'item-'+i, studentId:ids[i],subject:2,subjectName:'数学',gradeName:'八年级',
            sourceUploadId:'extract:sample-job',questionId:'q1',description:i?'移项时符号变化有误。':'展开括号时漏乘了常数项。',createdAt:'2026-11-20T08:00:00Z'}))
          await page.route('**/api/mistake/pending-items?*', route => {
            const params = new URL(route.request().url()).searchParams
            const id = params.get('studentId'), subject = params.get('subjects')
            const data = rows.filter(row => (!id || id === row.studentId) && (!subject || subject === String(row.subject)))
            return route.fulfill({json:{success:true,total:data.length,totalPages:data.length?1:0,allSubjectsTotal:rows.length,data}})
          })
          await page.route('**/questions/q1/review?*',async route => {
            assert.equal(new URL(route.request().url()).searchParams.get('studentId'),ids[1])
            rows = rows.filter(row => row.studentId !== ids[1])
            await route.fulfill({response:await route.fetch()})
          })
          await page.goto('http://127.0.0.1:'+server.address().port+(role==='teacher'?'/teacher/':'/'))
          await page.locator('.login-landing-btn').click()
          await page.getByLabel('账号',{exact:true}).fill('fixture-account')
          await page.getByLabel('密码',{exact:true}).fill('fixture-password')
          await page.locator('button[type=submit]').click()
          if (failList) {
            await page.locator('[aria-labelledby=processing-heading]').getByRole('alert').waitFor()
            assert.equal(await page.getByText('暂无上传记录。',{exact:true}).count(),0)
            failList = false
            await page.getByRole('alert').getByRole('button',{name:'重试'}).click()
          }
          await page.locator('.upload-card.status-recognized').first().waitFor()
          await page.locator('.record-card').first().waitFor()
          const capture = async suffix => {
            await page.evaluate(async () => {await document.fonts.ready; await Promise.all([...document.images].filter(i=>i.currentSrc).map(i=>i.decode().catch(()=>{})))})
            await page.mouse.move(0,0)
            assert(await page.evaluate(()=>document.documentElement.scrollWidth <= innerWidth))
            if(folder) await page.screenshot({animations:'disabled',path:path.join(folder,(baseline?'before':'after')+'-'+role+'-'+device+'-'+count+suffix+'.png')})
          }
          await capture('')
          if (!baseline) {
            for (const label of ['待确认错题', '刷新进度', '返回上传记录', '审核']) {
              assert.equal(await page.getByRole('button', {name:label, exact:true}).count(), 0)
            }
            assert.equal(await page.getByLabel('按学生筛选').count(), 0)
          }
          if (!baseline && count === 2) {
            const picker = page.getByRole('dialog', {name:'切换学生'})
            const choose = async name => {
              await page.locator('.student-switch').click()
              await picker.waitFor()
              if (name === '全部学生' && (await page.locator('.student-switch b').textContent()) === names[0]) await capture('-picker')
              await picker.getByRole('button', {name:new RegExp(name)}).click()
              await picker.getByRole('button', {name:'确认选择'}).click()
              await page.waitForFunction(name => document.querySelector('.student-switch b').textContent === name, name)
            }
            await choose('全部学生')
            const queue = page.getByRole('region', {name:'待确认错题'})
            await queue.locator('.pending-question').filter({hasText:names[1]}).waitFor()
            assert.equal(await queue.locator('.pending-question').count(), 2)
            assert.equal(await page.locator('.upload-card,.record-card').count(), 0)
            await capture('-queue')
            if (role === 'teacher') {
              const subject = queue.getByLabel('按学科筛选')
              await subject.selectOption('3')
              await queue.getByText('暂无待确认错题。').waitFor()
              await subject.selectOption('2')
            }
            const filtered = page.waitForRequest(req => {
              const url = new URL(req.url())
              return url.pathname.endsWith('/mistake/pending-items') && url.searchParams.get('studentId') === ids[1]
            })
            await choose(names[1])
            await filtered
            await queue.locator('.pending-question').filter({hasText:names[1]}).waitFor()
            assert.equal(await queue.locator('.pending-question').count(), 1)
            await page.locator('.record-card').waitFor()
            assert.equal(await page.getByText('暂无上传记录。', {exact:true}).isVisible(), false)
            await capture('-filtered')
            await queue.locator('.pending-question').filter({hasText:names[1]}).click()
            const dialog = page.getByRole('dialog', {name:'上传记录详情'})
            await dialog.getByRole('button', {name:'确认错题',exact:true}).click()
            await dialog.getByRole('button', {name:'确定收录',exact:true}).click()
            await dialog.locator('.confirmed-toggle').waitFor()
            await dialog.getByRole('button', {name:'关闭详情'}).click()
            await queue.waitFor({state:'hidden'})
            assert.equal(await page.locator('.student-switch b').textContent(), names[1])
            await choose('全部学生')
            await queue.locator('.pending-question').waitFor()
            assert.equal(await queue.locator('.pending-question').count(), 1)
            assert((await queue.locator('.pending-question').textContent()).includes(names[0]))
          }
          assert.deepEqual(errors,[])
          await page.close()
        }
      }
    }
  } finally {await browser.close(); await new Promise(resolve=>server.close(resolve))}
}
run().catch(error=>{console.error(error);process.exitCode=1})
