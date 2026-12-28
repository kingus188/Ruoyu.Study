// Exercise the built User Portal with a learner-scoped, single-unit practice fixture.
const assert = require('node:assert/strict')
const path = require('node:path')
const fs = require('node:fs/promises')
const { spawn } = require('node:child_process')
const { chromium } = require('playwright')
const alternateClicks = require('./alternate-clicks.cjs')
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

async function capture(page, width, name) {
  if (!captures || (width !== 390 && width !== 1280)) return
  const filename = (width >= 1024 ? 'desktop-' : '') + name + '.png'
  await page.evaluate(() => document.fonts.ready.then(() => new Promise(resolve => requestAnimationFrame(resolve))))
  await page.screenshot({path:path.join(captures, filename), animations:'disabled'})
}

async function assertDesktopFit(page, selectors) {
  for (const selector of selectors) {
    const overflow = await page.locator(selector).evaluate(el => ({
      x: el.scrollWidth - el.clientWidth, y: el.scrollHeight - el.clientHeight,
    }))
    assert(overflow.x <= 1 && overflow.y <= 1, selector + ' overflow ' + JSON.stringify(overflow))
  }
}

async function exercise(base, width) {
  const mobile = width < 600
  const page = await browser.newPage({
    viewport:{width,height:width === 390 ? 844 : mobile || width === 1024 ? 667 : 720},
    deviceScaleFactor:width === 390 ? 2 : 1, isMobile:mobile, hasTouch:mobile,
    locale:'zh-CN', reducedMotion:'reduce'
  })
  alternateClicks(page)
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
  await page.route('**/catalog/books/unit-practice?*', route => reply(route,{books:[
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
    assert.equal(body.mode,'spelling')
    assert.equal(body.bookId,'book-a')
    assert.equal(body.unitId,session ? 'unit-a' : 'unit-b')
    assert(!('unitIds' in body))
    if (session) { assert.equal(body.previousSessionId,session.sessionId); replacements++ }
    targets = body.unitId === 'unit-a' ? greetings : school
    session = {sessionId:body.sessionId,bookId:body.bookId,unitId:body.unitId,mode:body.mode,total:targets.length,answered:0,firstPassCorrect:0,
      round:1,roundTotal:targets.length,roundAnswered:0,nextQuestion:question(0,1),mistakes:[]}
    grades.clear()
    return reply(route,session)
  })
  await page.route('**/notebook/membership?*', route => reply(route,{included: added ? [{wordKey:'library',meaningKey:'图书馆'}] : []}))
  await page.route('**/notebook/items?*', route => { added = route.request().postDataJSON(); return reply(route,{}) })
  const button = name => page.getByRole('button',{name,exact:true})
  const input = page.getByRole('textbox',{name:'英文拼写'})
  const radios = page.locator('input[name=practice-unit]')
  const spelling = page.getByRole('radio',{name:/^拼写/})
  const start = page.getByRole('button',{name:/开始练习/})
  await page.goto(base)
  await button('日常').click()
  assert.deepEqual(await page.getByRole('tablist',{name:'词汇功能'}).getByRole('tab').allTextContents(), ['今日','学习计划','统计'])
  const entry = page.locator('.today').getByRole('button',{name:/单元突击/})
  await page.getByText(/也暂无到期复习/).waitFor()
  if (!mobile) await assertDesktopFit(page, ['.portal-view'])
  await entry.scrollIntoViewIfNeeded()
  await capture(page, width, '01-entry')
  await entry.click()
  await radios.first().waitFor()
  assert(await start.isDisabled())
  await capture(page, width, '02-choose-unit')
  await radios.first().check()
  await page.getByLabel('练习教材').selectOption('book-b')
  await page.waitForFunction(() => document.querySelectorAll('input[name=practice-unit]').length > 0)
  assert(await start.isDisabled())
  await page.getByLabel('练习教材').selectOption('book-a')
  await radios.first().check()
  await radios.nth(1).check()
  assert.equal(await radios.first().isChecked(),false)
  assert.equal(await page.locator('input[name=practice-unit]:checked').count(),1)
  assert.equal(await page.getByRole('radio',{name:/^选择/}).isChecked(),true)
  await spelling.check()
  if (!mobile) await assertDesktopFit(page, ['.portal-view', '.practice-panel .scroll', '.practice-panel footer'])
  await capture(page, width, '03-selected-unit')
  await start.click()
  await input.waitFor()
  assert.equal(await page.locator('.study.is-inline').count(),mobile ? 0 : 1)
  assert.match(await page.locator('.study-progress-text').innerText(),/Unit 2/)
  await capture(page, width, '04-first-question')
  if (mobile) { await input.fill('libary'); await button('提交').click() }
  else await button('不认识').click()
  if (width !== 390) {
    await page.locator('.study-foot').getByRole('button',{name:'重试'}).click()
    assert.deepEqual(submissions[0],submissions[1])
  }
  await button('下一题').waitFor()
  await capture(page, width, '05-incorrect-feedback')
  await button('下一题').click()
  await page.getByRole('heading',{name:'教室'}).waitFor()
  if (!mobile) await page.getByText('c________',{exact:true}).waitFor()
  await button('退出单元突击').click()
  const resume = page.getByRole('button',{name:/继续上次练习/})
  await resume.waitFor()
  await capture(page, width, 'branch-resume')
  await resume.click()
  await input.waitFor()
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
  await capture(page, width, '06-enter-spelling')
  await input.press('Enter')
  await button('查看小结').waitFor()
  await capture(page, width, '07-correct-feedback')
  await button('查看小结').click()
  await page.getByRole('heading',{name:'本次复习小结'}).waitFor()
  assert.equal(await page.locator('.cover strong').innerText(),'1')
  await capture(page, width, '08-first-summary')
  await button('+ 生词本').click()
  await button('已加入').waitFor()
  assert.deepEqual(added,{word:'library',meaningId:'meaning-1'})
  await button('返回选单元').click()
  await page.getByRole('button',{name:/查看最近小结/}).click()
  assert(await button('已加入').isDisabled())
  await capture(page, width, '09-notebook')
  await button('重练 1 道错题').click()
  await input.fill('library')
  await capture(page, width, '10-retry-question')
  await button('提交').click()
  await button('查看小结').waitFor()
  await capture(page, width, '11-retry-feedback')
  await button('查看小结').click()
  await page.getByRole('heading',{name:'订正小结'}).waitFor()
  assert.equal(await page.locator('.cover strong').innerText(),'1')
  assert.equal(await page.getByRole('button',{name:/重练.*错题/}).count(),0)
  await capture(page, width, '12-final-summary')
  // With nothing left to correct, the next unit is one step away and keeps the mode; nothing starts by itself.
  const viewport = page.viewportSize()
  await page.setViewportSize({width,height:460})
  await page.getByRole('button',{name:/练下一单元 · Unit 3/}).click()
  await page.waitForFunction(() => document.querySelectorAll('input[name=practice-unit]')[2]?.checked)
  assert.equal(await spelling.isChecked(),true)
  assert.equal(replacements,0)
  assert(await start.isEnabled())
  assert(await page.locator('.unit.selected').evaluate(row => {
    const list = row.closest('.scroll').getBoundingClientRect(), box = row.getBoundingClientRect()
    return box.top >= list.top - 1 && box.bottom <= list.bottom + 1
  }),'the preselected unit is scrolled into view')
  await page.setViewportSize(viewport)
  await radios.first().check()
  await spelling.check()
  await start.click()
  await capture(page, width, 'branch-replace')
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
  await capture(page, width, 'branch-perfect')
  await button('返回选单元').click()
  await radios.first().check()
  await spelling.check()
  await start.click()
  await button('替换并开始').click()
  await button('不认识').click()
  await button('查看小结').waitFor()
  assert.deepEqual(submissions.at(-1),{questionId:question(0,1).questionId,unknown:true})
  await capture(page, width, 'branch-unknown')
  await page.keyboard.press('Escape')
  await page.locator('.practice-panel').getByRole('button',{name:'背单词',exact:true}).click()
  assert.equal(await page.getByRole('tab',{name:'今日'}).getAttribute('aria-selected'),'true')
  assert(await entry.evaluate(el => el === document.activeElement))
  assert.equal(await page.locator('.portal-shell').evaluate(e => e.inert),false)
  assert.deepEqual(errors,[])
  await page.close()
}

// Choice and mixed sessions render generated questions through the daily question layout.
async function exerciseModes(base, width) {
  const mobile = width < 600
  const page = await browser.newPage({viewport:{width,height:mobile ? 844 : 720}, deviceScaleFactor:mobile ? 2 : 1,
    isMobile:mobile, hasTouch:mobile, locale:'zh-CN', reducedMotion:'reduce'})
  alternateClicks(page)
  const errors = [], submissions = [], starts = []
  page.on('pageerror', e => errors.push(e.message))
  await page.addInitScript(id => {
    const token = 'eyJhbGciOiJub25lIn0.' + btoa(JSON.stringify({sub:'fixture-account',exp:4102444800})) + '.fixture'
    localStorage.setItem('authToken', token)
    localStorage.setItem('userData',JSON.stringify({userInfo:{userId:'fixture-account'},students:[{id,name:'小予',isDefault:true}],hasStudent:true}))
    localStorage.setItem('lastSelectedStudentId',id)
  },studentId)
  const reply = (route,data) => route.fulfill({json:{success:true,data}})
  const id = n => `00000000-0000-4000-8000-${String(n).padStart(12,'0')}`
  const words = ['library','classroom','teacher','student']
  let session = null, issued = new Map(), serial = 0
  let failedStarts = 0
  const audioRequests = []
  await page.addInitScript(() => {
    window.practicePlayback = []
    window.Audio = class extends Audio {
      constructor(url) {
        super(url)
        this.addEventListener('playing', () => window.practicePlayback.push(this.currentSrc))
      }
    }
  })
  await page.route('**/questions/*/audio?*', route => {
    const url = new URL(route.request().url())
    const questionId = url.pathname.split('/').at(-2), locale = url.searchParams.get('locale')
    assert.equal(url.searchParams.get('studentId'), studentId)
    audioRequests.push({questionId, locale})
    return reply(route, {locale,status:'ready',url:base + '/fixture-audio/' + questionId + '/' + locale + '.mp3',expiresAt:'2030-01-01T00:00:00Z'})
  })
  await page.route('**/fixture-audio/**', route => route.fulfill({contentType:'audio/mpeg',path:path.join(__dirname,'fixtures/textbook-audio/tone.mp3')}))
  const played = (id, locale = 'en-US') => page.waitForFunction(
    suffix => window.practicePlayback.some(url => url.endsWith(suffix)), '/' + id + '/' + locale + '.mp3')
  await page.route('**/notebook/items?*', route => route.fulfill({status:404,json:{success:false,errorCode:'VOCAB_NOTEBOOK_MEANING_NOT_FOUND'}}))
  // Each question remembers how to grade itself; options carry no correctness for the browser.
  function generate(mode, index, round) {
    const target = school[index], questionId = id(++serial)
    const fill = mode === 'mixed' && index === 0
    const english = mode === 'mixed' && index === 1
    let question
    if (fill) question = {questionId, position:index + 1, type:'FillLetters', prompt:target.meaning, pattern:['l',null,'b','r',null,'r','y']}
    else {
      const texts = english ? ['教室','图书馆','老师','学生'] : (round > 1 ? [...words].reverse() : words)
      const options = texts.map((text,n) => ({optionId:id(1000 + serial * 10 + n), text}))
      question = {questionId, position:index + 1, type:english ? 'EnglishToChinese' : 'ChineseToEnglish',
        prompt:english ? target.word : target.meaning, options}
    }
    const correctText = english ? target.meaning : target.word
    issued.set(questionId, {question, target, correctOptionId:question.options?.find(o => o.text === correctText)?.optionId})
    return question
  }
  await page.route('**/api/auth/me', async route => {
    const response = await route.fetch()
    const account = await response.json()
    account.students = [{id:studentId,name:'小予',isDefault:true}]
    await route.fulfill({response,json:account})
  })
  await page.route('**/api/learning/clock', route => reply(route,{today:new Date().toISOString().slice(0,10)}))
  await page.route('**/catalog/books/unit-practice?*', route => reply(route,{books:[{id:'book-a',bookName:'校园英语 · 基础篇'}]}))
  await page.route(/\/unit-practice(?:\/|$)/, async route => {
    const req = route.request(), method = req.method(), body = req.postDataJSON()
    if (method === 'GET') return reply(route,session)
    if (req.url().endsWith('/answers')) {
      submissions.push(body)
      const entry = issued.get(body.questionId)
      assert.equal(body.questionId, session.nextQuestion.questionId)
      const correct = body.optionId ? body.optionId === entry.correctOptionId
        : body.letters ? body.letters.join('').toLowerCase() === 'ia' : false
      session.roundAnswered++
      if (session.round === 1) {
        session.answered++
        if (correct) session.firstPassCorrect++
        else session.mistakes.push({target:entry.target,corrected:false})
      } else if (correct) session.mistakes[0].corrected = true
      session.nextQuestion = session.roundAnswered === session.roundTotal ? null : generate(session.mode, session.answered, 1)
      return reply(route,{questionId:body.questionId,correct,target:entry.target,
        ...(entry.correctOptionId && {correctOptionId:entry.correctOptionId})})
    }
    if (method === 'PUT') {
      Object.assign(session,{round:2,roundAnswered:0,roundTotal:1,nextQuestion:generate(session.mode,0,2)})
      return reply(route,session)
    }
    starts.push(body)
    if (failedStarts < 2) {
      if (failedStarts) await new Promise(resolve => setTimeout(resolve,300))
      failedStarts++
      return route.fulfill({status:503,json:{success:false,errorCode:'VOCAB_CATALOG_UNAVAILABLE'}})
    }
    session = {sessionId:body.sessionId,bookId:body.bookId,unitId:body.unitId,mode:body.mode,total:2,answered:0,firstPassCorrect:0,
      round:1,roundTotal:2,roundAnswered:0,mistakes:[],nextQuestion:null}
    session.nextQuestion = generate(body.mode,0,1)
    return reply(route,session)
  })
  const button = name => page.getByRole('button',{name,exact:true})
  const start = page.getByRole('button',{name:/开始练习/})
  const options = page.locator('.study .options button')
  await page.goto(base)
  await button('日常').click()
  await page.locator('.practice-entry').click()
  await page.locator('input[name=practice-unit]').nth(1).check()
  assert.equal(await page.getByRole('radio',{name:/^选择/}).isChecked(),true)
  await capture(page, width, 'mode-pick')
  await page.getByRole('radio',{name:/^混合/}).check()
  await start.click()
  await button('重试').click()
  // The retry button leaves with its message; a visible wait takes its place.
  await page.locator('.practice-panel .ip-loading').waitFor()
  await button('重试').waitFor()
  assert(await start.isDisabled())
  assert.equal(starts[0].sessionId, starts[1].sessionId)
  await page.getByRole('radio',{name:/^选择/}).check()
  assert.equal(await button('重试').count(),0)
  await capture(page, width, 'changed-mode-after-failure')
  await start.click()
  await page.getByRole('heading',{name:'图书馆'}).waitFor()
  assert.equal(starts.at(-1).mode,'choice')
  assert.equal(await options.count(),4)
  assert.equal(await page.locator('.practice-input').count(),0)
  if (!mobile) await assertDesktopFit(page, ['.portal-view', '.study-main'])
  assert.equal(audioRequests.length,0)
  await capture(page, width, 'mode-choice')
  await options.filter({hasText:'classroom'}).click()
  await page.locator('.options button.correct').filter({hasText:'library'}).waitFor()
  assert.equal(await page.locator('.options button.wrong').count(),1)
  const firstId = submissions.at(-1).questionId
  await played(firstId)
  assert.deepEqual(audioRequests,[{questionId:firstId,locale:'en-US'}])
  await button('播放英音').click()
  await played(firstId,'en-GB')
  await capture(page, width, 'mode-choice-feedback')
  await button('下一题').focus()
  await page.keyboard.press('Enter')
  await page.getByRole('heading',{name:'教室'}).waitFor()
  await page.keyboard.press('2')
  await page.locator('.options button.correct').waitFor()
  await played(submissions.at(-1).questionId)
  assert.equal(submissions.at(-1).optionId, issued.get(submissions.at(-1).questionId).correctOptionId)
  await button('查看小结').click()
  await page.getByRole('heading',{name:'本次复习小结'}).waitFor()
  await page.getByText(/· 选择$/).waitFor()
  await button('+ 生词本').click()
  await page.getByRole('alert').filter({hasText:'这条释义已不在词库中'}).waitFor()
  assert(await button('释义已下架').isDisabled())
  assert.equal(await button('重试').count(),0)
  await capture(page, width, 'retired-meaning')
  await button('返回选单元').click()
  const resume = page.getByRole('button',{name:/查看最近小结/})
  await resume.waitFor()
  // Another device starts correction while this device still offers the previous summary.
  Object.assign(session,{round:2,roundAnswered:0,roundTotal:1,nextQuestion:generate(session.mode,0,2)})
  await resume.click()
  await page.getByText(/错词重练 · Unit 2/).waitFor()
  await capture(page, width, 'resumed-latest-round')
  await options.filter({hasText:'library'}).click()
  await button('查看小结').waitFor()
  await played(submissions.at(-1).questionId)
  await button('查看小结').click()
  await page.getByRole('heading',{name:'订正小结'}).waitFor()

  await button('返回选单元').click()
  assert.equal(await page.getByRole('radio',{name:/^选择/}).isChecked(),true)
  await page.locator('input[name=practice-unit]').nth(1).check()
  await page.getByRole('radio',{name:/^混合/}).check()
  await start.click()
  await button('替换并开始').click()
  const blanks = page.locator('.letter-input')
  await blanks.first().waitFor()
  assert.equal(starts.at(-1).mode,'mixed')
  assert.equal(starts.at(-1).previousSessionId, starts.at(-2).sessionId)
  assert.equal(await blanks.count(),2)
  await page.waitForFunction(() => document.activeElement?.classList.contains('letter-input'))
  await page.keyboard.type('i')
  await page.keyboard.type('a')
  await capture(page, width, 'mode-fill')
  await button('不认识').click()
  await page.locator('.correct-word strong').getByText('library').waitFor()
  assert.equal(await page.locator('.letter-input.correct').count(),0)
  assert.equal(await blanks.first().inputValue(),'')
  assert.equal(submissions.at(-1).unknown,true)
  await played(submissions.at(-1).questionId)
  await capture(page, width, 'mode-fill-unknown')
  await button('下一题').click()
  await page.getByRole('heading',{name:'classroom'}).waitFor()
  await played(session.nextQuestion.questionId)
  await options.filter({hasText:'教室'}).click()
  await button('查看小结').click()
  await page.getByText(/· 混合$/).waitFor()
  await button('重练 1 道错题').click()
  await blanks.first().waitFor()
  await page.keyboard.type('ia')
  await page.keyboard.press('Enter')
  await page.locator('.letter-input.correct').first().waitFor()
  assert.deepEqual(submissions.at(-1).letters,['i','a'])
  await capture(page, width, 'mode-fill-feedback')
  await button('查看小结').click()
  // A mode this portal does not know is an invalid snapshot, not a rendering failure.
  session.mode = 'dictation'
  await button('返回选单元').click()
  await page.getByRole('alert').filter({hasText:'未能确认操作结果'}).waitFor()
  assert.equal(await page.getByRole('button',{name:/继续上次练习|查看最近小结/}).count(),0)
  // Nothing can be started without units, so a phone shows the message alone.
  assert.equal(await page.locator('.practice-panel .scroll').getByRole('alert').count(),1)
  assert.equal(await page.locator('.practice-panel footer').isVisible(),!mobile)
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
  for (const width of [375,390,1024,1280]) await exercise(base,width)
  for (const width of [390,1280]) await exerciseModes(base,width)
  console.log('Unit practice passed at 375px, 390px, 1024px and 1280px, with choice and mixed modes at 390px and 1280px.')
}
main().catch(e => { console.error(e); process.exitCode = 1 }).finally(async () => { await browser?.close(); fixture?.kill() })
