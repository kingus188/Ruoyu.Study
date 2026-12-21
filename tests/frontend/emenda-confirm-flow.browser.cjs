// Two linked family sessions exercise version conflicts and older review receipts without jobDeleted.
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { chromium } = require('playwright')
const { createFixture, withImageLinks, mockAnalyzedWorksheet } = require('./emenda-fixture.cjs')

async function run() {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const base = 'http://127.0.0.1:' + server.address().port
  const browser = await chromium.launch()
  const output = process.env.EMENDA_SCREENSHOT_DIR
  if (output) fs.mkdirSync(output, {recursive:true})
  const portals = []
  const errors = []
  try {
    const paper = await browser.newPage({ viewport:{width:740,height:1080} })
    await paper.goto(require('node:url').pathToFileURL(path.join(__dirname, 'fixtures/emenda-worksheet.html')).href)
    await paper.locator('article').nth(2).locator('.work').evaluate(node => { node.innerHTML = '解：2x = 17 + 5 = 22<br>　　　x = 11' })
    await paper.evaluate(() => document.fonts.ready)
    const original = await paper.screenshot()
    async function coords(index) {
      const b = await paper.locator('article').nth(index).boundingBox()
      return { sourceId:'source-2', x0:b.x/740, y0:b.y/1080, x1:(b.x+b.width)/740, y1:(b.y+b.height)/1080 }
    }
    const q12 = await coords(1), q13 = await coords(2)
    async function renderedCrop(r) {
      const clip = { x:r.x0 * 740, y:r.y0 * 1080, width:(r.x1 - r.x0) * 740, height:(r.y1-r.y0) * 1080 }
      return paper.screenshot({clip})
    }
    const initialCrop = await renderedCrop({...q12,y1:q12.y1-.055})
    const completeCrop = await renderedCrop(q12)
    let releaseAdjustment, adjustmentWrites, processing
    const missingCrop = await renderedCrop(q13)
    let version, questions, reviews, reviewWrites, crops
    function question(n, statement, answer, evidence, r) {
      return { question:{ id:'q'+n, questionNumber:String(n), subject:2, grade:7, statement, studentAnswer:answer,
        referenceAnswer:'x = 6', evidence, explanation:evidence, outcome:'incorrect', regions:[r] },
        itemId:'item-'+n, itemDeleted:false, images:[{sourceId:r.sourceId,width:650,height:150}] }
    }
    function reset() {
      processing = false
      releaseAdjustment = Promise.withResolvers(); adjustmentWrites = 0
      version=2; crops=new Map([['q12',initialCrop]]); reviews=new Map([['q12',1]]); reviewWrites=0
      questions=[question(12,'解方程：3(x − 2) = 12。','x = 14/3','展开括号时漏乘了常数项。',{...q12,y1:q12.y1-.055})]
    }
    function addQuestion(n, requested = false) {
      const view = question(n, '解方程：2x + 5 = 17。', requested ? 'x = 6' : 'x = 11',
        requested ? '原作答与参考答案相同。' : '移项时符号出错。', q13)
      if (requested) {
        view.question.outcome = 'correct'
        view.includedByRequest = true
      }
      questions.push(view)
      crops.set(view.question.id, missingCrop)
      reviews.set(view.question.id, 1)
    }
    reset()
    for (const [role,width,height] of [['user',390,844],['parent',320,640]]) {
      const p = await browser.newPage({viewport:{width,height},deviceScaleFactor:1.5,locale:'zh-CN',hasTouch:true})
      p.setDefaultTimeout(8000)
      p.on('pageerror', e => errors.push(e.message))
      // Independent accounts share a learner and one versioned set of review items.
      await p.route(/\/api\/auth\/(password-login|me)$/, async route => {
        const result = await (await route.fetch()).json()
        result.userInfo.userId = role
        result.accessToken = 'e30.' + Buffer.from(JSON.stringify({sub:role,exp:4102444800})).toString('base64url') + '.fixture'
        return route.fulfill({json:result})
      })
      await mockAnalyzedWorksheet(p, {canAdjustQuestion:true, canRemoveMistake:true, canReadReviewBatch:true}, [original, original])
      const item = view => ({id:view.itemId, reviewStatus:reviews.get(view.question.id),
        rootCause:view.question.id === 'q12' ? '没有把分配律用到括号里的每一项。' : ''})
      await p.route('**/api/emenda/**',async route=>{
        const pathname=new URL(route.request().url()).pathname
        const request=route.request(), ok=data=>route.fulfill({json:{success:true,data}})
        if (pathname.endsWith('/options')) return route.fallback()
        // The portal BFF refuses detail reads and writes while a correction is in progress.
        if (processing && (pathname.endsWith('/sample-job') || request.method() === 'POST'))
          return route.fulfill({status:409,json:{success:false,errorCode:'EMENDA_PROCESSING'}})
        if (pathname.endsWith('/reviews')) {
          assert.equal(Number(new URL(request.url()).searchParams.get('version')), version)
          return ok(Object.fromEntries(questions.map(view => [view.question.id, item(view)])))
        }
        if (pathname.endsWith('/sample-job')) {
          const result=await (await route.fetch()).json()
          return ok(withImageLinks({...result.data,version,questions,
            summary:{total:Math.max(3, questions.length),incorrect:questions.filter(view=>view.question.outcome==='incorrect').length},sources:[{id:'source-2',width:740,height:1080}]}))
        }
        if (pathname.includes('/sources/')) return route.fulfill({contentType:'image/png',body:original})
        const id=pathname.match(/\/questions\/(q\d+)\//)?.[1], view=questions.find(v=>v.question.id===id)
        if (pathname.includes('/images/') && view) return route.fulfill({contentType:'image/png',body:crops.get(id)})
        if (pathname.endsWith('/mistake')) return ok(item(view))
        if (request.method() !== 'POST') return route.continue()
        const body = request.postDataJSON()
        const conflict = () => route.fulfill({status:409,json:{success:false,errorCode:'EMENDA_CONFLICT'}})
        if (body.expectedVersion !== version) return conflict()
        if (pathname.endsWith('/adjust')) {
          assert.equal(id, 'q12')
          assert.deepEqual(Object.keys(body).sort(), ['expectedVersion','instruction','requestKey'])
          assert.equal(body.instruction, '请把解答的最后一行也裁进来。')
          assert.match(body.requestKey, /^[a-f0-9-]{36}$/)
          await releaseAdjustment.promise
          if (reviews.get(id) !== 1 || body.expectedVersion !== version) return conflict()
          adjustmentWrites++
          processing = true
          return route.fulfill({status:202,json:{success:true,data:{jobId:'sample-job',questionId:id,requestKey:body.requestKey,status:'Queued'}}})
        }
        if (pathname.endsWith('/remove-mistake')) {
          if (reviews.get(id) !== 1) return route.fulfill({status:409,json:{success:false,errorCode:'EMENDA_REVIEW_REJECTED'}})
          assert.equal(view.question.outcome, 'incorrect')
          assert.deepEqual(Object.keys(body), ['expectedVersion'])
          questions = questions.filter(row => row !== view)
          crops.delete(id); reviews.delete(id); version++
          return ok({questionId:id, version})
        }
        if (pathname.endsWith('/review')) {
          if (reviews.get(id)!==1) return route.fulfill({status:409,json:{success:false,errorCode:'EMENDA_REVIEW_REJECTED'}})
          assert.deepEqual(body,{expectedVersion:version,reviewStatus:2});reviews.set(id,2);reviewWrites++;return ok({success:true})
        }
        return route.continue()
      })
      await p.goto(base+'/')
      await p.locator('.login-landing-btn').click()
      await p.getByLabel('账号',{exact:true}).fill('fixture-account')
      await p.getByLabel('密码',{exact:true}).fill('fixture-password')
      await p.locator('button[type=submit]').click()
      const detail = p.getByRole('dialog',{name:'上传记录详情'})
      portals.push({ role, p, detail, open: async () => {
        if (await detail.isVisible()) await detail.getByRole('button',{name:'← 返回上传记录'}).click()
        await p.locator('.sheet-row').filter({hasText:'待审核'}).click()
        await detail.locator('.question .decision, .question .confirmed-toggle').first().waitFor()
        assert(await detail.locator('.sheet-pages').isVisible())
      } })
    }
    const showConfirmed = async portal => {
      await portal.detail.getByRole('button',{name:'显示已确认',exact:true}).click()
    }
    for (const portal of portals) {
      reset()
      const {role,p} = portal
      addQuestion(13, role === 'parent')
      const card=n=>p.locator('[data-question-id="q'+n+'"]')
      const confirm=target=>target.getByRole('button',{name:'确认',exact:true})
      async function capture(name) {
        assert.equal(await p.evaluate(()=>document.documentElement.scrollWidth>innerWidth),false)
        if(output){await p.evaluate(()=>document.fonts.ready);await p.screenshot({animations:'disabled',path:path.join(output,role+'-'+name+'.png')})}
      }

      await portal.open()
      await card(12).getByRole('heading',{name:'数学 初一 第 12 题',exact:true}).waitFor()
      await portal.detail.getByRole('heading',{name:'待审核 2 题'}).waitFor()
      const savedCause = '错因：没有把分配律用到括号里的每一项。'
      await card(12).getByText(savedCause, {exact:true}).waitFor()
      assert.equal(await card(12).getByRole('textbox').count(), 0)
      const mobile = p.viewportSize()
      for (const [name, size] of [['phone', mobile], ['desktop', {width:1440,height:960}]]) {
        await p.setViewportSize(size)
        await card(12).locator('.question-head').scrollIntoViewIfNeeded()
        const remove = card(12).locator('.decision').getByRole('button',{name:'移除',exact:true})
        const bounds = await remove.boundingBox()
        assert(bounds && bounds.height >= 44 && bounds.x >= 0 && bounds.x + bounds.width <= size.width)
        await capture('remove-'+name)
      }
      await p.setViewportSize(mobile)
      await card(12).getByRole('button',{name:'修改',exact:true}).click()
      const adjustment = card(12).getByRole('form')
      await adjustment.getByRole('textbox').fill('请把解答的最后一行也裁进来。')
      assert(await adjustment.getByRole('button',{name:'调整题目',exact:true}).isEnabled())
      await adjustment.getByRole('button',{name:'收起',exact:true}).click()
      const peers = portals.filter(x => x !== portal)
      await peers[0].open()
      await confirm(card(12)).click()
      assert.equal(reviewWrites,0)
      await p.route('**/questions/q12/mistake?*', route => route.fulfill({
        status: 503, json: { success: false, errorCode: 'DEPENDENCY_ERROR' }
      }), { times: 1 })
      await card(12).getByRole('button',{name:'确定收录'}).click()
      await card(12).getByRole('button', { name: /已确认.*展开/ }).waitFor()
      const retryRead = card(12).getByRole('button', { name: '重新读取', exact: true })
      await retryRead.waitFor()
      assert.equal(await confirm(card(12)).count(), 0)
      if (output) {
        await p.setViewportSize(role === 'parent' ? { width: 1280, height: 900 } : mobile)
        await retryRead.scrollIntoViewIfNeeded()
        await p.locator('dialog.sheet-detail[open]').screenshot({
          path: path.join(output, role + '-confirmed-read-failure.png'), animations: 'disabled'
        })
        await p.setViewportSize(mobile)
      }
      const refreshed = p.waitForResponse(response => response.url().includes('/questions/q12/mistake?') &&
        response.request().method() === 'GET' && response.ok())
      await retryRead.click()
      await refreshed
      await retryRead.waitFor({ state: 'detached' })
      await card(12).waitFor({state:'detached'})
      await portal.detail.getByRole('heading',{name:'待审核 1 题'}).waitFor()
      await showConfirmed(portal)
      await card(12).getByRole('button', { name: /已确认.*展开/ }).waitFor()
      assert.equal(reviewWrites, 1)
      const remove = target => target.getByRole('button',{name:'移除',exact:true})
      assert.equal(await remove(card(12)).count(),0)
      await card(12).getByRole('button',{name:/已确认.*展开/}).click()
      await card(12).getByText(savedCause, {exact:true}).waitFor()
      assert.equal(await remove(card(12)).count(),0)
      await card(12).getByRole('button',{name:/已确认.*收起/}).click()
      const peerCard = peers[0].p.locator('[data-question-id=q12]')
      await remove(peerCard).click()
      await peerCard.getByRole('button',{name:'确定移除'}).click()
      await peers[0].detail.getByText('题目状态已变化，已重新读取本次上传。').waitFor()
      await showConfirmed(peers[0])
      await peerCard.getByRole('button',{name:/已确认.*展开/}).waitFor()
      assert.equal(await remove(peerCard).count(),0)
      assert(crops.has('q12'))
      assert.equal(reviews.get('q12'),2)
      if (role === 'parent') {
        await remove(card(13)).click()
        await card(13).getByText('这道题会从错题清单移除，原题和作答会保留。').waitFor()
        await card(13).getByRole('button',{name:'取消'}).click()
        assert.equal(reviews.get('q13'), 1)
      }
      // Both sessions saw the same pending question. The second write must conflict.
      for (const session of [portal, peers[0]]) {
        const target = session.detail.locator('[data-question-id=q13]')
        await confirm(target).click()
        await target.getByRole('button',{name:'确定收录'}).click()
        await session.detail.getByRole('heading',{name:'已完成'}).waitFor()
        assert(await session.detail.locator('.sheet-pages').isVisible())
      }
      await peers[0].detail.getByText('这道错题已确认。').waitFor()
      assert.equal(reviewWrites,2)
      assert.equal(reviews.get('q13'),2)
      assert.equal(await remove(card(13)).count(),0)
      await capture('confirmed')
      console.log(role + ' shared confirmation, readback recovery and stale removal passed')
    }
    // Check the viewport deep inside a mobile upload, including the network read after removal.
    const student = portals[0]
    for (const [action, number, focus] of [['移除', 19, 20], ['确认', 19, 20], ['移除', 24, 23]]) {
      reset()
      for (let n = 13; n <= 24; n++) {
        questions.push(question(n, '题目 ' + n, '作答', '判定依据', q13))
        crops.set('q' + n, completeCrop); reviews.set('q' + n, 1)
      }
      await student.open()
      const page = student.p, scroller = page.locator('.portal-view')
      const card = page.locator('[data-question-id=q' + number + ']')
      await card.getByRole('button', {name:action, exact:true}).click()
      const commit = card.getByRole('button', {name:action === '确认' ? '确定收录' : '确定移除'})
      await commit.scrollIntoViewIfNeeded()
      // Leave room above a visible question so that forcing it to the top would be observable.
      await card.evaluate(el => {
        const body = el.closest('.portal-view')
        if (body.clientHeight > el.clientHeight + 110)
          body.scrollTop += el.getBoundingClientRect().top - body.getBoundingClientRect().top - 100
      })
      const offset = el => el.getBoundingClientRect().top - el.closest('.portal-view').getBoundingClientRect().top
      const oldTop = await card.evaluate(offset)
      const before = await scroller.evaluate(el => el.scrollTop)
      assert(before > 1000)
      if (action === '移除') {
        const resume = Promise.withResolvers()
        const detailUrl = '**/extractions/sample-job?*'
        await page.route(detailUrl, async route => {
          await resume.promise
          await route.fallback()
        }, {times:1})
        try {
          await Promise.all([page.waitForRequest(detailUrl), commit.click()])
          assert(await card.isVisible(), 'keep the current question visible while reading the updated upload')
          assert(Math.abs(await scroller.evaluate(el => el.scrollTop) - before) < 80)
        } finally { resume.resolve() }
        await page.getByText('这道错题已从本次清单移除。').waitFor()
      } else await commit.click()
      const id = 'q' + focus
      await page.waitForFunction(id => document.activeElement?.getAttribute('data-question-id') === id, id)
      if (action === '确认') {
        assert(oldTop > 50, 'the test begins with the card below the top of the viewport')
        assert(Math.abs(await page.locator('[data-question-id=' + id + ']').evaluate(offset) - oldTop) < 60, 'a visible confirmation must not snap to the top')
      }
      assert(await page.locator('[data-question-id=' + id + ']').evaluate(el => {
        const rect = el.getBoundingClientRect(), body = el.closest('.portal-view').getBoundingClientRect()
        return rect.bottom > body.top && rect.top < body.bottom
      }))
    }
    const [learner, parent] = portals
    await parent.p.setViewportSize({width:1280,height:900})
    const learnerCard = learner.p.locator('[data-question-id=q12]')
    const parentCard = parent.p.locator('[data-question-id=q12]')
    async function startEdit() {
      reset()
      addQuestion(13)
      await Promise.all([learner.open(), parent.open()])
      await learnerCard.getByRole('button',{name:'修改',exact:true}).click()
      await learnerCard.getByRole('textbox').first().fill('请把解答的最后一行也裁进来。')
      await Promise.all([
        learner.p.waitForRequest('**/questions/q12/adjust?*'),
        learnerCard.getByRole('button',{name:'调整题目',exact:true}).click(),
      ])
      await learnerCard.getByRole('button',{name:'处理中…'}).waitFor()
    }
    async function confirmParent() {
      await parentCard.getByRole('button',{name:'确认',exact:true}).click()
      await parentCard.getByRole('button',{name:'确定收录'}).click()
    }
    async function captureRace(portal, card, file) {
      if (!output) return
      await portal.p.evaluate(() => document.fonts.ready)
      const dialog = portal.p.locator('dialog.sheet-detail[open]')
      await card.evaluate(el => {
        const body = el.closest('.portal-view')
        body.scrollTop += el.getBoundingClientRect().top - body.getBoundingClientRect().top - 16
      })
      await dialog.screenshot({path:path.join(output,file+'.png'),animations:'disabled',scale:'css'})
    }
    await startEdit()
    await captureRace(learner,learnerCard,'race-1-student-editing')
    await confirmParent()
    await parent.detail.getByRole('heading',{name:'待审核 1 题'}).waitFor()
    releaseAdjustment.resolve()
    await learner.detail.getByText('这道题已确认，本次修改未应用。').waitFor()
    assert(await learner.detail.locator('.sheet-pages').isVisible())
    await showConfirmed(learner)
    await learnerCard.getByRole('button',{name:/已确认.*展开/}).waitFor()
    assert.equal(await learnerCard.getByRole('button',{name:/^(修改|移除|确认)$/}).count(),0)
    assert.equal(adjustmentWrites,0); assert.equal(version,2); assert.equal(reviewWrites,1)
    assert.equal(crops.get('q12'),initialCrop)
    await captureRace(learner,learnerCard,'race-2-student-confirmed')

    await startEdit()
    releaseAdjustment.resolve()
    await learner.detail.waitFor({state:'hidden'})
    assert(processing)
    const [busyRead] = await Promise.all([
      learner.p.waitForResponse('**/extractions/sample-job?*'),
      learner.p.locator('.sheet-row').filter({hasText:'待审核'}).click(),
    ])
    assert.equal(busyRead.status(), 409)
    assert.equal(await learner.detail.count(), 0)
    await confirmParent()
    await parent.detail.waitFor({state:'hidden'})
    assert.equal(reviewWrites,0)
    questions[0].question.regions = [q12]; crops.set('q12',completeCrop)
    assert.equal(adjustmentWrites,1)
    version++; processing = false
    const [readCrop] = await Promise.all([
      parent.p.waitForResponse(r => r.url().includes('/q12/images/3/0') && r.ok()),
      parent.open(),
    ])
    assert.deepEqual(await readCrop.body(),completeCrop)
    await confirmParent()
    await parent.detail.getByRole('heading',{name:'待审核 1 题'}).waitFor()
    assert.equal(reviewWrites,1)
    console.log('Confirmation-first and adjustment-first races passed across two signed-in sessions.')
    for (const {p} of portals) await p.unrouteAll({behavior:'wait'})
    assert.deepEqual(errors,[])
  } finally {await browser.close();await new Promise(resolve=>server.close(resolve))}
}
run().catch(error=>{console.error(error);process.exitCode=1})
