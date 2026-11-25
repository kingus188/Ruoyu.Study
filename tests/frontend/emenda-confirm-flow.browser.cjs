// Exercise the three built portals against the same versioned worksheet and shared review state.
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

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
    const initialCrop = await renderedCrop({...q12,y1:q12.y1-.055}), missingCrop = await renderedCrop(q13)
    let version, questions, reviews, savedBy, reviewWrites, crops
    function question(n, statement, answer, evidence, r) {
      return { question:{ id:'q'+n, questionNumber:String(n), subject:2, statement, studentAnswer:answer,
        referenceAnswer:'x = 6', evidence, explanation:evidence, outcome:'incorrect', regions:[r] },
        itemId:'item-'+n, itemDeleted:false, images:[{sourceId:r.sourceId,width:650,height:150}] }
    }
    function reset() {
      version=2; crops=new Map([['q12',initialCrop]]); reviews=new Map([['q12',1]]); savedBy=[]; reviewWrites=0
      questions=[question(12,'解方程：3(x − 2) = 12。','x = 14/3','展开括号时漏乘了常数项。',{...q12,y1:q12.y1-.055})]
    }
    reset()
    for (const [role,width,height] of [['user',390,844],['teacher',320,640]]) {
      const p = await browser.newPage({viewport:{width,height},deviceScaleFactor:1.5,locale:'zh-CN',hasTouch:true})
      p.setDefaultTimeout(8000); p.on('pageerror', e=>errors.push(e.message))
      await p.route('**/api/emenda/**',async route=>{
        const pathname=new URL(route.request().url()).pathname
        const request=route.request(), ok=data=>route.fulfill({json:{success:true,data}})
        if (pathname.endsWith('/options')) return ok({ enabled:true, canUpload:role==='user', canReview:true, canReadOriginals:true,
          canReviseQuestion:true, canAddQuestion:true, canAnalyzeRegion:true, editableSubjects:[2] })
        if (pathname.endsWith('/sample-job')) {
          const result=await (await route.fetch()).json()
          return ok({...result.data,version,questions,sources:[{id:'source-2',width:740,height:1080}]})
        }
        if (pathname.includes('/sources/')) return route.fulfill({contentType:'image/png',body:original})
        const id=pathname.match(/\/questions\/(q\d+)\//)?.[1], view=questions.find(v=>v.question.id===id)
        if (pathname.includes('/images/') && view) return route.fulfill({contentType:'image/png',body:crops.get(id)})
        if (pathname.endsWith('/mistake')) return ok({id:view.itemId,reviewStatus:reviews.get(id),rootCause:view.question.evidence})
        if (request.method()!=='POST') return route.continue()
        const body=request.postDataJSON()
        assert.equal(body.expectedVersion,version)
        if (pathname.endsWith('/analyze-region')) {
          assert.match(body.preview,/^data:image\/jpeg;base64,/)
          return ok(body.questionId ? {question:view?.question||questions[0].question,region:q12} :
            {question:question(13,'解方程：2x + 5 = 17。','x = 11','移项时将减 5 写成加 5。',q13).question,region:q13})
        }
        if (pathname.endsWith('/recrop')) {
          crops.set(id, await renderedCrop(body.regions[0])); view.question.regions=body.regions; version++; savedBy.push(role); return ok({success:true,questionId:id})
        }
        if (pathname.endsWith('/missing-question')) {
          assert.equal(body.questionNumber,'13'); assert.equal(body.studentAnswer,'x = 11')
          assert( Math.abs(body.regions[0].y0-q13.y0)<.015 )
          questions.push(question(13,body.statement,body.studentAnswer,body.evidence,body.regions[0]))
          crops.set('q13',missingCrop); reviews.set('q13',1); version++; savedBy.push(role);return ok({success:true,questionId:'q13'})
        }
        if (pathname.endsWith('/review')) {
          if (reviews.get(id)!==1) return route.fulfill({status:409,json:{success:false,errorCode:'EMENDA_REVIEW_REJECTED'}})
          assert.equal(body.reviewStatus,2);reviews.set(id,2);reviewWrites++;return ok({success:true})
        }
        return route.continue()
      })
      await p.goto(base+(role==='user'?'/':'/'+role+'/'))
      await p.locator('.login-landing-btn').click()
      await p.getByLabel('账号',{exact:true}).fill('fixture-account')
      await p.getByLabel('密码',{exact:true}).fill('fixture-password')
      await p.locator('button[type=submit]').click()
      if(role!=='user') await p.getByRole('button',{name:'审核',exact:true}).first().click()
      portals.push({role,p,open:async()=>{
        const dialog=p.locator('dialog.extraction-dialog[open]')
        if(await dialog.count()) await dialog.getByRole('button',{name:'关闭详情'}).click()
        if(role==='user') await p.getByText('去核对 ›',{exact:true}).click()
        else await p.locator('.job-row').filter({hasText:'识别已完成'}).click()
        await p.locator('.question .decision, .question .confirmed-toggle').first().waitFor()
      }})
    }
    for (const portal of portals) {
      reset()
      const {role,p}=portal
      const card=n=>p.locator('[data-question-id="q'+n+'"]')
      const confirm=target=>target.getByRole('button',{name:'确认错题',exact:true})
      const editor=p.locator('dialog.editor[open]')
      async function capture(name) {
        assert.equal(await p.evaluate(()=>document.documentElement.scrollWidth>innerWidth),false)
        if(output){await p.evaluate(()=>document.fonts.ready);await p.screenshot({animations:'disabled',path:path.join(output,role+'-'+name+'.png')})}
      }
      async function assertReturned(n) {
        await p.waitForFunction(id=>document.activeElement?.getAttribute('data-question-id')===id,'q'+n)
        assert.equal(await p.locator('dialog[open]').count(),1);assert(await confirm(card(n)).isEnabled())
      }
      async function drag(box) {
        const area=p.locator('dialog[open] .fullscreen .stage').last()
        await area.locator('img').evaluate(im=>im.decode());const b=await area.boundingBox()
        const start={x:b.x+box.x0*b.width,y:b.y+box.y0*b.height},end={x:b.x+box.x1*b.width,y:b.y+box.y1*b.height}
        const session=await p.context().newCDPSession(p)
        await session.send('Input.dispatchTouchEvent',{type:'touchStart',touchPoints:[start]})
        await session.send('Input.dispatchTouchEvent',{type:'touchMove',touchPoints:[end]})
        await session.send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]});await session.detach()
      }
      await portal.open()
      await card(12).getByRole('button',{name:'修改第 1 张裁图'}).click()
      await drag({...q12,x0:.01,y0:q12.y0-.012,y1:q12.y1-.022})
      await capture('manual');await p.getByRole('button',{name:'保存裁切',exact:true}).click()
      await assertReturned(12);await capture('manual-return')
      await card(12).getByRole('button',{name:'调整这道题'}).click()
      await editor.getByRole('button',{name:'AI 重提'}).click()
      await editor.getByRole('button',{name:'AI 调整这张裁图'}).click()
      await editor.getByText('AI 建议已显示，请核对后保存。').waitFor()
      const save=editor.getByRole('button',{name:'保存并返回'})
      await capture('ai');await save.click();await assertReturned(12);await capture('ai-return')
      await confirm(card(12)).click();await card(12).getByRole('button', { name: /已确认.*展开/ }).waitFor()
      await p.getByRole('button',{name:'指出漏题或错分'}).click()
      await editor.getByRole('button',{name:'从原图圈出一道漏题'}).click()
      await drag(q13);await capture('missing-frame')
      await editor.getByRole('button',{name:'使用选区'}).click()
      if(role==='teacher'){
        await editor.getByLabel('题号（选填）').fill('13');await editor.getByLabel('题目',{exact:true}).fill('解方程：2x + 5 = 17。')
        await editor.getByLabel('原作答',{exact:true}).fill('x = 11');await editor.getByLabel('参考答案',{exact:true}).fill('x = 6')
        await editor.getByLabel('判错依据',{exact:true}).fill('移项时将减 5 写成加 5。')
      } else {
        await editor.getByRole('button',{name:'AI 辅助填写'}).click()
        await editor.getByText('AI 建议已显示，请核对后保存。').waitFor()
      }
      await capture('missing-edit');await save.click();await assertReturned(13)
      assert.equal(questions.length,2);assert.equal(reviews.get('q12'),2);assert.equal(reviewWrites,1)
      await capture('missing-return')
      const peers=portals.filter(x=>x!==portal)
      // Leave one peer looking at the old pending state to exercise the conflict refresh.
      await peers[0].open()
      await confirm(card(13)).click();await card(13).getByRole('button', { name: /已确认.*展开/ }).waitFor()
      await capture('confirmed')
      await confirm(peers[0].p.locator('[data-question-id=q13]')).click()
      await peers[0].p.locator('[data-question-id=q13]').getByRole('button', { name: /已确认.*展开/ }).waitFor()
      for(const peer of peers){await peer.open();await peer.p.locator('[data-question-id=q13]').getByRole('button', { name: /已确认.*展开/ }).waitFor()}
      assert.deepEqual(savedBy,[role,role,role]);assert.equal(reviewWrites,2)
      console.log(role+': manual, AI, missing question, focus, one confirmation and two peer reads passed')
    }
    for (const {p} of portals) await p.unrouteAll({behavior:'wait'})
    assert.deepEqual(errors,[])
  } finally {await browser.close();await new Promise(resolve=>server.close(resolve))}
}
run().catch(error=>{console.error(error);process.exitCode=1})
