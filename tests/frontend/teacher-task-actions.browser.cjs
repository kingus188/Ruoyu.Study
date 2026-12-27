// Actual Teacher build and synthetic loopback responses; no real homework or learning data.
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { chromium } = require('playwright')
const { server, students } = require('./teacher-daily-roster-fixture.cjs')
const screenshots = process.env.TEACHER_ACTION_SCREENSHOT_DIR
if (screenshots) fs.mkdirSync(screenshots, { recursive: true })
let browser
const errors = [], external = []
const shot = async (page, name) => { if (screenshots) await page.screenshot({ path: path.join(screenshots, name + '.png') }) }
const focused = locator => locator.evaluate(element => document.activeElement === element)
async function settled(drawer) {
  await drawer.evaluate(el => Promise.all(el.getAnimations({subtree:true}).filter(a => a.effect.getTiming().iterations !== Infinity).map(a => a.finished.catch(() => {}))))
}
async function layout(page, drawer, viewport) {
  await settled(drawer)
  const box = await drawer.boundingBox()
  assert(box.x >= -1 && box.y >= -1 && box.x + box.width <= viewport.width + 1 && box.y + box.height <= viewport.height + 1)
  assert(await drawer.evaluate(el => el.scrollWidth <= el.clientWidth), 'no drawer overflow')
  assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), 'no page overflow')
  for (const control of await drawer.locator('> .drawer-header button, > .drawer-footer button').all()) {
    const rect = await control.boundingBox()
    assert(rect.x >= box.x && rect.x + rect.width <= box.x + box.width + 1, 'buttons fit the drawer')
    assert(rect.height >= 40 && rect.y >= box.y && rect.y + rect.height <= box.y + box.height + 1, 'buttons remain reachable')
  }
}
async function scenario(base, viewport) {
  const context = await browser.newContext({viewport, locale:'zh-CN', timezoneId:'Asia/Shanghai', isMobile:viewport.width < 768, hasTouch:viewport.width < 768})
  const page = await context.newPage()
  let releaseDelete, releaseSave, releaseRevoke, deleteStarted, saveStarted, revokeStarted
  const writes = [], gradingWrites = []
  const row = { id:'33333333-3333-4333-8333-333333333333', studentId:students[0].id, subject:3, title:'英语阅读练习', homeworkType:'Normal', status:1,
    canEdit:true, canDelete:true, canManage:true, hasSubmissions:false, createdAt:new Date().toISOString(), gradingType:'Points', maxScore:100, assignmentVersion:1, attachments:[], detail:{imagePaths:[]} }
  if (viewport.width === 1280) row.title = '英语阅读练习'.repeat(33)
  let removed = false
  page.on('pageerror', error => errors.push(error.message))
  page.on('console', message => { if (message.type() === 'error') console.error(message.text()) })
  page.on('request', request => { if (!request.url().startsWith(base) && !/^(data:|blob:)/.test(request.url())) external.push(request.url()) })
  await page.route(/\/api\/homework(?:[/?].*)?$/, async route => {
    const request = route.request(), url = new URL(request.url()), pathname = url.pathname.replace(/^\/teacher/,'')
    if (pathname === '/api/homework') return route.fulfill({json:{success:true,data:{items:removed ? [] : [row],pageMeta:{page:1,size:20,totalCount:removed ? 0 : 1,totalPages:1}}}})
    if (request.method() === 'PUT') {
      const body = request.postDataJSON()
      gradingWrites.push(body)
      if (body.gradingType) Object.assign(row, { gradingType: body.gradingType, maxScore: body.maxScore })
      row.assignmentVersion++
      return route.fulfill({json:{success:true}})
    }
    if (request.method() === 'DELETE') {
      writes.push('delete')
      await new Promise(resolve => { releaseDelete = resolve; deleteStarted() })
      removed = true
      return route.fulfill({json:{success:true}})
    }
    return route.fulfill({json:{success:true,data:row}})
  })
  await page.route('**/api/admin/vocabulary/plans/*', async route => {
    if (route.request().method() !== 'PUT') return route.continue()
    const payload = route.request().postDataJSON()
    if (route.request().url().endsWith(students[1].id.replace('2222222','4444444'))) {
      assert.deepEqual(payload, { version: 3, dailyNewWords: 30 })
      writes.push('takeover')
      return route.continue()
    }
    assert.deepEqual(payload, { version: 3, dailyNewWords: 25 })
    writes.push('save')
    await new Promise(resolve => { releaseSave = resolve; saveStarted() })
    return route.continue()
  })
  await page.route('**/api/admin/vocabulary/plans/*/revoke', async route => {
    writes.push('revoke')
    await new Promise(resolve => { releaseRevoke = resolve; revokeStarted() })
    return route.fulfill({json:{success:true}})
  })
  try {
    await page.goto(base + '/teacher/')
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号',{exact:true}).fill('fixture-account')
    await page.getByLabel('密码',{exact:true}).fill('fixture-password')
    await page.locator('button[type=submit]').click()
    // The async homework badge can appear before the click, before or after the label.
    await page.locator('.portal-tabbar:visible,.rail-nav:visible').getByRole('button',{name:/作业/}).click()
    await page.locator('.homework-card').filter({hasText:row.title}).click()
    const detail = page.locator('.homework-detail-drawer')
    await detail.locator('.homework-context-tags').waitFor()
    assert.equal(await detail.locator('.student-tag').innerText(), students[0].name)
    assert.equal(await detail.locator('.grading-tag').innerText(), '100 分制')
    assert.equal(await detail.locator('.status-tag').innerText(), '待学生提交')
    assert.equal(await detail.locator('.summary-row, .submission, .review-section, .submission-time').count(), 0)
    await layout(page,detail,viewport); await shot(page,`pending-detail-${viewport.width}`)
    const trigger = detail.getByRole('button',{name:'作业操作',exact:true})
    await trigger.focus(); await page.keyboard.press('ArrowDown')
    const edit = detail.getByRole('menuitem',{name:'编辑作业',exact:true}), remove = detail.getByRole('menuitem',{name:'删除作业',exact:true})
    await edit.waitFor(); assert(await focused(edit))
    await page.keyboard.press('ArrowDown'); assert(await focused(remove))
    await page.keyboard.press('Escape'); await detail.getByRole('menu').waitFor({state:'hidden'})
    assert(await focused(trigger)); assert(await detail.isVisible())
    await trigger.click(); await page.keyboard.press('Tab')
    await detail.getByRole('menu').waitFor({state:'hidden'})
    assert(await focused(detail.getByRole('button',{name:'关闭作业详情',exact:true})), 'Tab leaves the menu for the next header control')
    await trigger.click(); await layout(page,detail,viewport)
    await shot(page,`assignment-menu-${viewport.width}`)
    await edit.click()
    const editor = page.locator('.edit-homework-drawer')
    await editor.waitFor()
    assert.equal(await editor.locator('.student-tag').innerText(), students[0].name)
    assert.equal(await editor.locator('.grading-tag').innerText(), '100 分制')
    assert(await editor.evaluate(el => el.contains(document.activeElement)), 'opening edit moves focus into the editor')
    assert(await focused(editor.getByRole('heading',{name:'编辑作业',exact:true})), 'initial edit focus does not open a mobile keyboard')
    await page.keyboard.press('Tab')
    assert(await focused(editor.getByRole('button',{name:'关闭编辑作业',exact:true})), 'Tab starts inside the editor')
    await page.keyboard.press('Escape'); await editor.waitFor({state:'hidden'})
    assert(await detail.isVisible(), 'Escape closes only the editor')
    for (const [type, label, badge] of [['Percentage','正确率','正确率'], ['CommentOnly','不计分','不计分'], ['Points','分数制','75.5 分制']]) {
      await trigger.click(); await edit.click()
      const previous = row.gradingType
      assert(await editor.locator('input[value="' + previous + '"]').isChecked())
      await editor.getByRole('radio', {name:label,exact:true}).check()
      const save = editor.getByRole('button',{name:'保存修改',exact:true})
      if (type === 'Points') {
        const score = editor.locator('.max-score-field input')
        await score.fill('1.001')
        assert(await save.isDisabled())
        await score.fill('75.5')
      }
      assert.equal(await editor.locator('.grading-tag').innerText(), badge)
      await layout(page,editor,viewport)
      await save.click(); await editor.waitFor({state:'hidden'})
      const body = gradingWrites.at(-1)
      assert.equal(body.expectedVersion, gradingWrites.length)
      assert.equal(body.gradingType, type)
      assert.equal(body.maxScore, type === 'Points' ? 75.5 : undefined)
      await detail.getByLabel('批阅方式：' + badge, {exact:true}).waitFor()
      await page.locator('.homework-card').filter({hasText:type === 'Points' ? '满分 75.5 分' : label}).waitFor()
    }
    await trigger.click(); await edit.click()
    assert.equal(await editor.locator('.max-score-field input').inputValue(), '75.5')
    await editor.getByLabel('详情及要求', {exact:false}).fill('写出解题过程')
    await editor.getByRole('button',{name:'保存修改',exact:true}).click()
    await editor.waitFor({state:'hidden'})
    assert(!Object.hasOwn(gradingWrites.at(-1), 'gradingType'))
    assert(!Object.hasOwn(gradingWrites.at(-1), 'maxScore'))
    await detail.getByLabel('批阅方式：75.5 分制', {exact:true}).waitFor()
    await trigger.click(); await remove.click()
    const confirmation = page.getByRole('dialog',{name:'删除这份作业？',exact:true})
    const cancel = confirmation.getByRole('button',{name:'取消',exact:true})
    await confirmation.waitFor(); assert(await focused(cancel)); assert.equal(writes.length,0)
    assert.equal(await confirmation.evaluate(el => getComputedStyle(el).textAlign), 'left')
    assert(await confirmation.evaluate(el => document.getElementById(el.getAttribute('aria-describedby'))?.textContent.includes('无法撤销')))
    if (viewport.width === 1280) {
      await settled(confirmation)
      await page.setViewportSize({width:568,height:280})
      const panel = await confirmation.boundingBox()
      assert(panel.y >= 0 && panel.y + panel.height <= 280, 'a long assignment name fits a short landscape screen')
      assert(await confirmation.evaluate(el => el.scrollHeight > el.clientHeight), 'the full description can scroll')
      for (const edge of ['start','end']) {
        await confirmation.evaluate((el, pos) => { el.scrollTop = pos === 'start' ? 0 : el.scrollHeight }, edge)
        const actions = await confirmation.locator('.confirm-actions').boundingBox()
        assert(actions.y >= panel.y && actions.y + actions.height <= panel.y + panel.height + 1, 'actions stay in view while reading')
      }
      await page.setViewportSize(viewport)
    }
    await page.keyboard.press('Shift+Tab'); assert(await focused(confirmation.getByRole('button',{name:'删除作业',exact:true})))
    await page.keyboard.press('Tab'); assert(await focused(cancel))
    await shot(page,`delete-confirm-${viewport.width}`)
    await page.keyboard.press('Escape'); await confirmation.waitFor({state:'hidden'}); assert(await detail.isVisible())
    await trigger.click(); await remove.click()
    const startedDelete = new Promise(resolve => { deleteStarted = resolve })
    await confirmation.getByRole('button',{name:'删除作业',exact:true}).click(); await startedDelete
    assert(await cancel.isDisabled()); assert(await confirmation.getByRole('button',{name:'删除中…',exact:true}).isDisabled())
    assert(await confirmation.locator('[aria-busy="true"] .global-spinner').isVisible())
    assert(await detail.getByRole('button',{name:'关闭作业详情',exact:true}).isDisabled())
    assert(await focused(confirmation), 'disabling both actions moves focus to the confirmation itself')
    await page.keyboard.press('Tab')
    assert(await confirmation.evaluate(el => el.contains(document.activeElement)), 'busy confirmation keeps keyboard focus inside')
    await page.keyboard.press('Escape'); assert(await confirmation.isVisible())
    releaseDelete(); await detail.waitFor({state:'hidden'}); assert.equal(writes.filter(w => w === 'delete').length,1)

    await page.getByRole('button',{name:'日常',exact:true}).first().click()
    const manage = name => page.locator('.rr').filter({hasText:name}).getByRole('button',{name:'管理',exact:true})
    await manage('陈语').click()
    const settings = page.locator('.vocab-settings-drawer')
    await settings.getByRole('button',{name:'调整词数',exact:true}).click()
    await settings.getByRole('spinbutton',{name:'每日总词数',exact:true}).fill('50')
    await layout(page,settings,viewport)
    await shot(page,`daily-settings-${viewport.width}`)
    await settings.getByRole('button', { name: /^拍照加词/ }).click()
    await page.getByRole('dialog', { name: '拍照加词' }).getByLabel('拍照导入单词表').waitFor()
    await page.keyboard.press('Escape')
    assert(await settings.isVisible())
    assert.equal(await settings.locator('> .drawer-footer').count(),0)
    const startedSave = new Promise(resolve => { saveStarted = resolve })
    await settings.getByRole('button',{name:'保存词数',exact:true}).click(); await startedSave
    assert(await settings.getByRole('button',{name:'取消调整',exact:true}).isDisabled())
    assert(await settings.getByRole('button',{name:'关闭学习计划',exact:true}).isDisabled())
    assert(await settings.getByRole('tab',{name:'学习情况',exact:true}).isDisabled())
    assert(await settings.getByRole('spinbutton',{name:'每日总词数',exact:true}).isDisabled())
    releaseSave(); await settings.getByRole('button',{name:'调整范围',exact:true}).click()
    await settings.getByRole('button',{name:'撤销指派',exact:true}).click()
    const revoke = page.getByRole('dialog',{name:'撤销指派',exact:true})
    await revoke.waitFor(); await shot(page,`daily-revoke-${viewport.width}`)
    await page.keyboard.press('Escape'); await revoke.waitFor({state:'hidden'}); assert(await settings.isVisible())
    await settings.getByRole('button',{name:'撤销指派',exact:true}).click()
    const startedRevoke = new Promise(resolve => { revokeStarted = resolve })
    await revoke.getByRole('button',{name:'撤销指派',exact:true}).click(); await startedRevoke
    assert(await revoke.getByRole('button',{name:'取消',exact:true}).isDisabled())
    await page.keyboard.press('Escape'); assert(await revoke.isVisible())
    releaseRevoke(); await settings.waitFor({state:'hidden'})
    await manage('林悦').click()
    await settings.getByRole('button',{name:'调整范围',exact:true}).click()
    await settings.getByRole('button',{name:'接管当前计划',exact:true}).waitFor()
    assert.equal(await settings.getByRole('spinbutton').count(),0)
    assert.equal(await settings.getByRole('button',{name:'撤销指派',exact:true}).count(),0)
    assert(!writes.includes('takeover'))
    await settings.getByRole('button',{name:'接管当前计划',exact:true}).click()
    await settings.getByText('老师安排',{exact:true}).waitFor()
    assert.equal(writes.filter(w => w === 'takeover').length,1)
    await settings.getByRole('button',{name:'调整范围',exact:true}).click()
    await settings.getByRole('button',{name:'撤销指派',exact:true}).waitFor()
    await settings.getByRole('button',{name:'关闭学习计划',exact:true}).click(); await settings.waitFor({state:'hidden'})
    await page.getByRole('tab',{name:/听课文/}).first().click()
    await page.locator('.rr:not(.rr--head)').first().click()
    const listening = page.locator('.daily-student-drawer')
    await listening.getByRole('button',{name:'下一位学生',exact:true}).waitFor()
    await layout(page,listening,viewport); await shot(page,`daily-listening-${viewport.width}`)
    await listening.getByRole('button',{name:'下一位学生',exact:true}).click()
    await listening.getByRole('button',{name:'上一位学生',exact:true}).click()
    await listening.getByRole('button',{name:'关闭听课详情',exact:true}).click(); await listening.waitFor({state:'hidden'})
    console.log(`PASS ${viewport.width}: assignment menu, nested Escape, confirmed deletion, Daily actions and pending locks`)
  } catch (error) {
    await shot(page,`failure-${viewport.width}`)
    console.error('Browser errors:', errors)
    throw error
  } finally {
    releaseDelete?.(); releaseSave?.(); releaseRevoke?.()
    await context.close()
  }
}
;(async () => {
  await new Promise(resolve => server.listen(0,'127.0.0.1',resolve))
  const base = `http://127.0.0.1:${server.address().port}`
  browser = await chromium.launch({headless:true})
  for (const viewport of [{width:320,height:568},{width:390,height:844},{width:1280,height:900}]) await scenario(base,viewport)
  assert.deepEqual(errors,[]); assert.deepEqual(external,[])
})().catch(error => {console.error(error);process.exitCode=1}).finally(async () => {
  if (browser) await browser.close()
  await new Promise(resolve => server.close(resolve))
})
