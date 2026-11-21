// Run against the disposable real-service stack created by unit-practice-live.sh.
const assert = require('node:assert/strict')
const path = require('node:path')
const { pathToFileURL } = require('node:url')
const { chromium } = require('playwright')
const root = path.resolve(__dirname, '../../src/user_portal/frontend')

async function run(portal) {
  const { preview } = await import(pathToFileURL(require.resolve('vite', { paths: [root] })).href)
  const site = await preview({ root, configFile: false, logLevel: 'silent',
    preview: { host: '127.0.0.1', port: 0, proxy: { '/api': portal } } })
  let browser
  try {
    const base = 'http://127.0.0.1:' + site.httpServer.address().port
    const login = await fetch(base + '/api/auth/sms-login', {
      method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ phone: '61111111-1111-4111-8111-111111111111', code: '123456' })
    }).then(r => r.json())
    assert.equal(login.success, true)
    assert.equal(login.students.length, 1)
    const student = login.students[0].id
    const headers = { Authorization: 'Bearer ' + login.accessToken, 'Content-Type': 'application/json' }
    const api = '/api/vocabulary/students/' + student + '/unit-practice'
    async function request(endpoint = api, method = 'GET', body, expectedStatus = 200) {
      const r = await fetch(base + endpoint, { headers, method, body: JSON.stringify(body) })
      assert.equal(r.status, expectedStatus, endpoint)
      const payload = await r.json()
      return expectedStatus === 200 ? payload.data : payload.errorCode
    }
    assert.equal(await request(), null)
    assert.equal(await request(api.replace(student, '91111111-1111-4111-8111-111111111111'), 'GET', undefined, 403), 'VOCAB_FORBIDDEN')
    browser = await chromium.launch()
    const page = await browser.newPage({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true, locale: 'zh-CN' })
    await page.addInitScript(session => {
      localStorage.setItem('authToken', session.accessToken)
      localStorage.setItem('userData', JSON.stringify({userInfo:session.userInfo, students:session.students, hasStudent:true}))
      localStorage.setItem('lastSelectedStudentId', session.students[0].id)
    }, login)
    const button = name => page.getByRole('button', { name, exact: true })
    const input = page.getByRole('textbox', { name: '英文拼写' })
    async function open() {
      await page.goto(base)
      await button('日常').click()
      await page.locator('.practice-entry').click()
    }
    await open()
    await page.getByRole('radio', { name: /空单元/ }).check()
    await page.getByRole('button', { name: /开始练习/ }).click()
    await page.getByRole('alert').filter({hasText:'这个单元暂无可练习的词义'}).waitFor()
    assert.equal(await request(), null)
    await page.getByRole('radio', { name: /学校/ }).check()
    await page.getByRole('button', { name: /开始练习/ }).click()
    await input.waitFor()
    const first = await request()
    assert.equal(first.unitId, 'school')
    assert.equal(first.total, 2)
    assert(!('word' in first.nextQuestion))
    const words = new Map([['图书馆', 'library'], ['教室', 'classroom']])
    const miss = words.get(first.nextQuestion.meaning)
    assert(miss)
    await button('不认识').click()
    await button('下一题').waitFor()
    assert.match(await page.locator('.practice-scored').innerText(), new RegExp(miss))
    const replay = await request(api + '/' + first.sessionId + '/answers', 'POST',
      { questionId: first.nextQuestion.questionId, unknown: true })
    assert.equal(replay.correct, false)
    assert.equal((await request()).answered, 1)
    // A new document must restore server progress, including the second question.
    await open()
    await page.getByRole('button', {name:/继续上次练习/}).click()
    const second = await request()
    const answer = words.get(second.nextQuestion.meaning)
    assert(answer && answer !== miss)
    await input.fill(answer)
    await button('提交').click()
    await button('查看小结').click()
    await page.getByRole('heading', {name:'本次复习小结'}).waitFor()
    assert.equal(await page.locator('.cover strong').innerText(), '1')
    const [saved] = await Promise.all([
      page.waitForResponse(r => r.url().includes('/notebook/items?') && r.request().method() === 'POST'),
      button('+ 生词本').click()
    ])
    assert.equal(saved.status(),200)
    assert.equal(saved.request().postDataJSON().meaningId,replay.target.meaningId)
    await button('已加入').waitFor()
    const notebook = await request('/api/vocabulary/notebook?studentId=' + student)
    assert(notebook.items.some(item => item.word === miss && item.meaning === replay.target.meaning && item.status === 'ready'))
    await button('重练 1 道错题').click()
    await input.fill(miss)
    await button('提交').click()
    await button('查看小结').click()
    await page.getByRole('heading', {name:'订正小结'}).waitFor()
    const final = await request()
    assert.equal(final.sessionId, first.sessionId)
    assert.equal(final.firstPassCorrect, 1)
    assert.equal(final.round, 2)
    assert.equal(final.nextQuestion, null)
    assert.deepEqual(final.mistakes.map(item => [item.target.word,item.corrected]), [[miss,true]])
    // A stale replacement and an empty target unit must both preserve the completed session.
    const replacement = { sessionId: crypto.randomUUID(), bookId:'campus', unitId:'greetings' }
    assert.equal(await request(api,'POST',replacement,409), 'VOCAB_PRACTICE_CONFLICT')
    assert.equal(await request(api,'POST',{...replacement, previousSessionId:first.sessionId, unitId:'empty'},422), 'VOCAB_PRACTICE_EMPTY')
    assert.equal((await request()).sessionId, first.sessionId)
    await button('返回选单元').click()
    await page.getByRole('radio',{name:/问候/}).check()
    await page.getByRole('button',{name:/开始练习/}).click()
    await button('替换并开始').click()
    await input.waitFor()
    const next = await request()
    assert.equal(next.unitId,'greetings')
    assert.equal(next.total,1)
    assert.notEqual(next.sessionId,first.sessionId)
    console.log('Live Lexarbor mobile practice passed: single unit, grading, replay, resume, notebook, retry, summary and replacement.')
  } finally {
    await browser?.close()
    await site.close()
  }
}

run(process.env.UNIT_PRACTICE_PORTAL).catch(error => { console.error(error); process.exitCode = 1 })
