// Exercise the built User Portal with a learner-scoped, single-unit practice fixture.
const assert = require('node:assert/strict')
const path = require('node:path')
const fs = require('node:fs/promises')
const { spawn } = require('node:child_process')
const { chromium } = require('playwright')
const root = path.resolve(__dirname, '../..')
const studentId = '11111111-1111-1111-1111-111111111111'
const captures = process.env.UNIT_PRACTICE_SCREENSHOTS
const school = [
  {word:'library', meaningId:'meaning-1', meaning:'图书馆', partOfSpeech:'n.'},
  {word:'classroom', meaningId:'meaning-2', meaning:'教室', partOfSpeech:'n.'}
]
const greetings = [
  {word:'hello', meaningId:'meaning-3', meaning:'你好', partOfSpeech:'interj.'}
]
let browser, fixture

async function exercise(base, width) {
  const mobile = width < 600
  const page = await browser.newPage({
    viewport:{width,height:width === 390 ? 844 : mobile ? 667 : 840},
    deviceScaleFactor:width === 390 ? 2 : 1, isMobile:mobile, hasTouch:mobile,
    locale:'zh-CN', reducedMotion:'reduce'
  })
  async function capture(name) {
    if (!captures || width !== 390) return
    await page.evaluate(() => document.fonts.ready.then(() => new Promise(resolve => requestAnimationFrame(resolve))))
    await page.screenshot({path:path.join(captures, name + '.png'), animations:'disabled'})
  }
  const errors = [], submissions = [], grades = new Map()
  page.on('pageerror', e => errors.push(e.message))
  await page.addInitScript(id => {
    const token = 'eyJhbGciOiJub25lIn0.' + btoa(JSON.stringify({sub:'fixture-account',exp:4102444800})) + '.fixture'
    localStorage.setItem('authToken', token)
    localStorage.setItem('userData',JSON.stringify({userInfo:{userId:'fixture-account'},students:[{id,name:'小予',isDefault:true}],hasStudent:true}))
    localStorage.setItem('lastSelectedStudentId',id)
  },studentId)
  let replacements = 0, session = null, loseFirstReply = width !== 390, added = null
  const reply = (route,data) => route.fulfill({json:{success:true,data}})
  let targets = school
  const question = (i,round) => ({
    questionId:`00000000-0000-4000-8000-${String(round * 10 + i).padStart(12,'0')}`,
    meaning:targets[i].meaning, partOfSpeech:targets[i].partOfSpeech,
    spellingHint:!mobile && i === 1 ? 'c________' : null
  })
  await page.route('**/api/auth/me', async route => {
    const response = await route.fetch()
    const account = await response.json()
    account.students = [{id:studentId,name:'小予',isDefault:true}]
    await route.fulfill({response,json:account})
  })
  await page.route('**/api/learning/clock', route => reply(route,{today:new Date().toISOString().slice(0,10)}))
  await page.route('**/catalog/books?*', route => reply(route,{books:[
    {id:'book-a',bookName:'校园英语 · 基础篇'},{id:'book-b',bookName:'校园英语 · 进阶篇'}
  ]}))
  await page.route(/\/unit-practice(?:\/|$)/, async route => {
    const req = route.request(), method = req.method(), body = req.postDataJSON()
    assert(req.url().includes('/students/' + studentId + '/'))
    if (method === 'GET') return reply(route,session)
    if (req.url().endsWith('/answers')) {
      submissions.push(body)
      if (!grades.has(body.questionId)) {
        assert.equal(body.questionId,session.nextQuestion.questionId)
        const index = session.round === 1 ? session.answered : 0
        const target = targets[index]
        const correct = !body.unknown && body.answer?.trim().toLowerCase() === target.word
        grades.set(body.questionId,{questionId:body.questionId,correct,target})
        session.roundAnswered++
        if (session.round === 1) {
          session.answered++
          if (correct) session.firstPassCorrect++
        } else if (correct) session.mistakes[0].corrected = true
        session.nextQuestion = session.roundAnswered === session.roundTotal ? null : question(session.answered,1)
        if (!session.nextQuestion && session.round === 1)
          session.mistakes = [...grades.values()].filter(g => !g.correct).map(g => ({target:g.target,corrected:false}))
      }
      if (loseFirstReply) { loseFirstReply = false; return route.abort('failed') }
      return reply(route,grades.get(body.questionId))
    }
    if (method === 'PUT') {
      assert(req.url().endsWith('/rounds/2'))
      Object.assign(session,{round:2,roundAnswered:0,roundTotal:1,nextQuestion:question(0,2)})
      return reply(route,session)
    }
    assert.equal(method,'POST')
    assert.equal(body.bookId,'book-a')
    assert.equal(body.unitId,session ? 'unit-a' : 'unit-b')
    assert(!('unitIds' in body))
    if (session) { assert.equal(body.previousSessionId,session.sessionId); replacements++ }
    targets = body.unitId === 'unit-a' ? greetings : school
    session = {sessionId:body.sessionId,bookId:body.bookId,unitId:body.unitId,total:targets.length,answered:0,firstPassCorrect:0,
      round:1,roundTotal:targets.length,roundAnswered:0,nextQuestion:question(0,1),mistakes:[]}
    grades.clear()
    return reply(route,session)
  })
  await page.route('**/notebook/items?*', route => { added = route.request().postDataJSON(); return reply(route,{}) })
  const button = name => page.getByRole('button',{name,exact:true})
  const input = page.getByRole('textbox',{name:'英文拼写'})
  const radios = page.getByRole('radio')
  const start = page.getByRole('button',{name:/开始练习/})
  await page.goto(base)
  await button('日常').click()
  const entry = page.locator('.practice-entry')
  await page.getByText('暂无到期复习',{exact:true}).waitFor()
  await entry.scrollIntoViewIfNeeded()
  await capture('01-entry')
  await entry.click()
  await radios.first().waitFor()
  assert(await start.isDisabled())
  await capture('02-choose-unit')
  await radios.first().check()
  await page.getByLabel('练习教材').selectOption('book-b')
  await page.waitForFunction(() => document.querySelectorAll('input[type=radio]').length > 0)
  assert(await start.isDisabled())
  await page.getByLabel('练习教材').selectOption('book-a')
  await radios.first().check()
  await radios.nth(1).check()
  assert.equal(await radios.first().isChecked(),false)
  assert.equal(await page.getByRole('radio',{checked:true}).count(),1)
  await capture('03-selected-unit')
  await start.click()
  await input.waitFor()
  assert.equal(await page.locator('.study.is-inline').count(),mobile ? 0 : 1)
  assert.match(await page.locator('.study-progress-text').innerText(),/Unit 2/)
  await capture('04-first-question')
  if (mobile) { await input.fill('libary'); await button('提交').click() }
  else await button('不认识').click()
  if (width !== 390) {
    await page.locator('.study-foot').getByRole('button',{name:'重试'}).click()
    assert.deepEqual(submissions[0],submissions[1])
  }
  await button('下一题').waitFor()
  await capture('05-incorrect-feedback')
  await button('下一题').click()
  await page.getByRole('heading',{name:'教室'}).waitFor()
  if (!mobile) await page.getByText('c________',{exact:true}).waitFor()
  await button('退出单元突击').click()
  const resume = page.getByRole('button',{name:/继续上次练习/})
  await resume.waitFor()
  await capture('branch-resume')
  await resume.click()
  if (mobile) {
    assert.equal(await page.locator('.portal-shell').evaluate(e => e.inert),true)
    await page.evaluate(() => {
      Object.defineProperty(visualViewport,'height',{value:320,configurable:true})
      visualViewport.dispatchEvent(new Event('resize'))
    })
    await page.waitForFunction(() => {
      const footer = document.querySelector('.study-foot').getBoundingClientRect()
      const field = document.querySelector('.practice-input').getBoundingClientRect()
      return footer.bottom <= 321 && field.top >= 0 && field.bottom <= footer.top
    })
    await page.evaluate(() => { delete visualViewport.height; visualViewport.dispatchEvent(new Event('resize')) })
  }
  await input.fill('classroom')
  await capture('06-enter-spelling')
  await input.press('Enter')
  await button('查看小结').waitFor()
  await capture('07-correct-feedback')
  await button('查看小结').click()
  await page.getByRole('heading',{name:'本次复习小结'}).waitFor()
  assert.equal(await page.locator('.cover strong').innerText(),'1')
  await capture('08-first-summary')
  await button('+ 生词本').click()
  await button('已加入').waitFor()
  assert.deepEqual(added,{word:'library',meaningId:'meaning-1'})
  await capture('09-notebook')
  await button('重练 1 道错题').click()
  await input.fill('library')
  await capture('10-retry-question')
  await button('提交').click()
  await button('查看小结').waitFor()
  await capture('11-retry-feedback')
  await button('查看小结').click()
  await page.getByRole('heading',{name:'订正小结'}).waitFor()
  assert.equal(await page.locator('.cover strong').innerText(),'1')
  assert.equal(await page.getByRole('button',{name:/重练.*错题/}).count(),0)
  await capture('12-final-summary')
  await button('返回选单元').click()
  await radios.first().check()
  await start.click()
  await capture('branch-replace')
  await button('取消').click()
  assert.equal(replacements,0)
  await start.click()
  await button('替换并开始').click()
  await input.waitFor()
  assert.equal(replacements,1)
  assert.match(await page.locator('.study-progress-text').innerText(),/Unit 1/)
  await input.fill('hello')
  await button('提交').click()
  await button('查看小结').click()
  await page.getByText('本次复习首轮全部答对。').waitFor()
  assert.equal(await page.getByRole('button',{name:/重练.*错题/}).count(),0)
  await capture('branch-perfect')
  await button('返回选单元').click()
  await radios.first().check()
  await start.click()
  await button('替换并开始').click()
  await button('不认识').click()
  await button('查看小结').waitFor()
  assert.deepEqual(submissions.at(-1),{questionId:question(0,1).questionId,unknown:true})
  await capture('branch-unknown')
  await page.keyboard.press('Escape')
  await button('← 背单词').click()
  assert.equal(await page.locator('.portal-shell').evaluate(e => e.inert),false)
  assert.deepEqual(errors,[])
  await page.close()
}

async function main() {
  fixture = spawn(process.execPath,['tests/frontend/vocabulary-fixture.cjs'],{cwd:root,stdio:['ignore','pipe','inherit']})
  const base = await new Promise((resolve,reject) => {
    fixture.stdout.on('data', data => { const url = String(data).match(/http:\/\/127\.0\.0\.1:\d+/); if (url) resolve(url[0]) })
    fixture.once('exit', code => reject(new Error('Fixture exited ' + code)))
  })
  if (captures) await fs.mkdir(captures,{recursive:true})
  browser = await chromium.launch()
  for (const width of [375,390,1280]) await exercise(base,width)
  console.log('Unit practice passed at 375px, 390px and 1280px.')
}
main().catch(e => { console.error(e); process.exitCode = 1 }).finally(async () => { await browser?.close(); fixture?.kill() })
