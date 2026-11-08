// Exercise real pointer/touch/keyboard changes; locator auto-scrolling would mask this regression.
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { chromium, webkit } = require('playwright')
const engines = (process.env.HOMEWORK_GRADING_BROWSERS || 'chromium,webkit').split(',')
assert(engines.length > 0 && engines.every(name => ['chromium', 'webkit'].includes(name)), 'Use chromium and/or webkit in HOMEWORK_GRADING_BROWSERS')
const { createFixture } = require('./login-fixture.cjs')
const fixture = createFixture()
const screenshots = process.env.HOMEWORK_GRADING_SCREENSHOT_DIR
if (screenshots) fs.mkdirSync(screenshots, { recursive: true })
const labels = { Points: '分数制', Percentage: '正确率', CommentOnly: '仅评语' }
const errors = []
const external = []

async function measure(el, frames) {
  const result = []
  for (let i = 0; i < frames; i++) {
    await new Promise(resolve => requestAnimationFrame(resolve))
    const body = el.querySelector('.drawer-body'), options = el.querySelector('.grading-options')
    result.push({
      drawerY: el.getBoundingClientRect().y, drawerScroll: el.scrollTop,
      headerY: el.querySelector('.drawer-header').getBoundingClientRect().y,
      footerY: el.querySelector('.drawer-footer').getBoundingClientRect().y,
      bodyScroll: body.scrollTop, bodyHeight: body.scrollHeight,
      optionsY: options.getBoundingClientRect().y, optionsHeight: options.getBoundingClientRect().height,
      windowY: scrollY, checked: el.querySelector('.grading-option input:checked')?.value,
    })
  }
  return result
}

async function scenario(browser, base, engine, viewport) {
  const mobile = viewport.width < 768
  const context = await browser.newContext({ viewport, isMobile: mobile, hasTouch: mobile, timezoneId: 'Asia/Shanghai', locale: 'zh-CN' })
  const page = await context.newPage(), writes = []
  page.on('pageerror', error => errors.push(error.message))
  page.on('request', request => { if (!request.url().startsWith(base) && !/^(blob:|data:)/.test(request.url())) external.push(request.url()) })
  await page.route('**/api/enum-options', route => route.fulfill({json:{subjects:[{value:2,name:'Math',displayName:'数学'}],grades:[],uploadStatuses:[],reviewStatuses:[]}}))
  await page.route(/\/api\/homework(?:\?.*)?$/, route => {
    if (route.request().method() !== 'POST') return route.fulfill({json:{success:true,data:{items:[],pageMeta:{totalCount:0,totalPages:0}}}})
    writes.push(route.request().postDataJSON())
    return route.fulfill({json:{success:true,data:{homework_id:'created-homework'}}})
  })
  const drawer = page.locator('.create-task-drawer'), body = drawer.locator('.drawer-body')
  const score = drawer.locator('.max-score-field input')
  const submit = drawer.getByRole('button', {name:'创建任务',exact:true})
  const checkStable = async (before, selected) => {
    const frames = await drawer.evaluate(measure, 12)
    for (const frame of frames) {
      assert.equal(frame.checked, selected)
      for (const key of ['drawerY','drawerScroll','headerY','footerY','bodyScroll','bodyHeight','optionsY','optionsHeight','windowY']) {
        assert(Math.abs(frame[key] - before[key]) <= 1, `${engine} ${viewport.width}: ${selected} moved ${key} by ${frame[key] - before[key]}px`)
      }
    }
    const bounds = await drawer.getByRole('radio', {name:labels[selected],exact:true}).boundingBox()
    const label = await drawer.locator('.grading-option').filter({hasText:labels[selected]}).boundingBox()
    assert(bounds.x >= label.x - 1 && bounds.y >= label.y - 1 && bounds.x + bounds.width <= label.x + label.width + 1 && bounds.y + bounds.height <= label.y + label.height + 1, 'focused radio stays inside its visible option')
    assert.equal(await page.evaluate(() => document.activeElement?.value), selected, 'selection retains focus')
  }
  const choose = async selected => {
    const before = (await drawer.evaluate(measure, 1))[0]
    const box = await drawer.locator('.grading-option').filter({hasText:labels[selected]}).boundingBox()
    const footer = await drawer.locator('.drawer-footer').boundingBox()
    assert(box.y >= 0 && box.y + box.height <= footer.y, 'option is visible before clicking')
    if (mobile) await page.touchscreen.tap(box.x + box.width / 2, box.y + box.height / 2)
    else await page.mouse.click(box.x + box.width / 2, box.y + box.height / 2)
    await checkStable(before, selected)
  }
  const bottom = async () => {
    await drawer.evaluate(el => Promise.all(el.getAnimations({subtree:true}).filter(a => a.effect.getTiming().iterations !== Infinity).map(a => a.finished.catch(() => {}))))
    await body.evaluate(el => { el.scrollTop = el.scrollHeight })
  }
  try {
    await page.goto(base + '/teacher/')
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号', {exact:true}).fill('fixture-account')
    await page.getByLabel('密码', {exact:true}).fill('fixture-password')
    await page.locator('button[type=submit]').click()
    await page.getByRole('button', {name:'作业',exact:true}).first().click()
    for (const finalType of ['Points','Percentage','CommentOnly']) {
      await page.getByRole('button', {name:'新建任务',exact:true}).click()
      await drawer.getByLabel('作业标题', {exact:false}).fill('连续切换批阅方式')
      await drawer.getByLabel('截止日期', {exact:false}).fill('2027-02-01')
      await drawer.getByLabel('详情及要求', {exact:false}).fill('作业内容必须在切换批阅方式后保留。')
      if (finalType !== 'Points') {
        for (let n = 1; n <= 5; n++) {
          await drawer.getByRole('button', {name:'添加链接',exact:true}).click()
          await drawer.getByLabel(`参考链接 ${n}`, {exact:true}).fill(`https://example.org/lesson-${n}`)
        }
      }
      await bottom()
      // Every pair of modes, repeated at the bottom of both short and long forms.
      for (const selected of ['Percentage','CommentOnly','Points','CommentOnly','Percentage','Points','Percentage','Points']) await choose(selected)
      await score.fill('75.5')
      await bottom()
      await choose('Percentage'); await choose('Points')
      assert.equal(await score.inputValue(), '75.5', 'switching preserves the configured maximum')
      for (const invalid of ['', '0', '10000.01', '1.001']) {
        await score.fill(invalid)
        assert(await submit.isDisabled(), `invalid Points maximum ${invalid} blocks submission`)
      }
      await bottom()
      await choose('Percentage')
      assert(await submit.isEnabled(), 'Percentage ignores the inactive Points maximum')
      assert(await score.isHidden() && await score.isDisabled(), 'inactive maximum is neither visible nor interactive')
      await choose('CommentOnly')
      assert(await submit.isEnabled(), 'CommentOnly ignores the inactive Points maximum')
      await choose('Points')
      assert(await submit.isDisabled(), 'returning to Points validates its preserved maximum')
      await score.fill('75.5'); await bottom(); await choose('Points')

      for (const [key, selected] of [['ArrowRight','CommentOnly'], ['ArrowLeft','Points'], ['ArrowLeft','Percentage'], ['ArrowRight','Points']]) {
        const before = (await drawer.evaluate(measure, 1))[0]
        await page.keyboard.press(key)
        await checkStable(before, selected)
      }
      await page.keyboard.press('Tab')
      assert(await score.evaluate(el => document.activeElement === el), 'Points maximum follows the radio group in tab order')
      await bottom(); await choose('CommentOnly'); await page.keyboard.press('Tab')
      assert(await drawer.getByRole('button', {name:'取消',exact:true}).evaluate(el => document.activeElement === el), 'Tab skips the inactive maximum')
      await bottom(); await choose(finalType)
      assert.equal(await drawer.getByLabel('作业标题', {exact:false}).inputValue(), '连续切换批阅方式')
      assert.equal(await drawer.getByLabel('详情及要求', {exact:false}).inputValue(), '作业内容必须在切换批阅方式后保留。')
      assert.equal(await drawer.getByLabel('截止日期', {exact:false}).inputValue(), '2027-02-01')
      if (screenshots) await page.screenshot({path:path.join(screenshots, `${engine}-${viewport.width}-${finalType}.png`)})
      await submit.click(); await drawer.waitFor({state:'hidden'})
      const saved = writes.at(-1)
      assert.equal(saved.gradingType, finalType)
      assert.equal(saved.studentId, 'fixture-student')
      assert.equal(saved.deadline, '2027-02-01T15:59:59.999Z')
      assert.equal(saved.assignmentLinks.length, finalType === 'Points' ? 0 : 5)
      if (finalType === 'Points') assert.equal(saved.maxScore, 75.5)
      else assert(!Object.hasOwn(saved, 'maxScore'), 'non-Points payloads never send a maximum')
    }
    assert.equal(writes.length, 3)
    console.log(`PASS ${engine} ${viewport.width}x${viewport.height}: repeated ${mobile ? 'touch' : 'mouse'} and keyboard switching, stable geometry/focus, score validation and all three payloads`)
  } finally { await context.close() }
}

;(async () => {
  await new Promise(resolve => fixture.server.listen(0, '127.0.0.1', resolve))
  const base = `http://127.0.0.1:${fixture.server.address().port}`
  for (const [engine, launcher] of [['chromium',chromium],['webkit',webkit]]) {
    if (!engines.includes(engine)) continue
    const browser = await launcher.launch({headless:true})
    try { for (const viewport of [{width:320,height:568},{width:390,height:844},{width:1280,height:900}]) await scenario(browser, base, engine, viewport) }
    finally { await browser.close() }
  }
  assert.deepEqual(errors, [])
  assert.deepEqual(external, [])
})().catch(error => {console.error(error); process.exitCode = 1}).finally(async () => { await new Promise(resolve => fixture.server.close(resolve)) })
