// Production Teacher UI with an owned loopback fixture; no live services or uploads.
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { chromium } = require('playwright')
const { createFixture } = require('./login-fixture.cjs')
const fixture = createFixture()
const screenshots = process.env.HOMEWORK_FORM_SCREENSHOT_DIR
if (screenshots) fs.mkdirSync(screenshots, { recursive: true })
const normalId = '11111111-1111-4111-8111-111111111111'
const periodicId = '22222222-2222-4222-8222-222222222222'
const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+a9WQAAAAASUVORK5CYII=', 'base64')
const sample = `<svg xmlns="http://www.w3.org/2000/svg" width="240" height="240"><rect width="240" height="240" fill="#e8edf3"/><rect x="30" y="18" width="180" height="204" rx="8" fill="#fffdf8"/><path d="M52 52h90M52 78h136M52 98h120M52 145h136M52 165h118M52 185h126" stroke="#becad5" stroke-width="5"/><text x="52" y="128" font-family="sans-serif" font-size="16" fill="#3f5b79">1/2 + 1/4 = ?</text></svg>`
let browser
const errors = []
const external = []

function rows() {
  const common = { studentId: 'fixture-student', subject: 2, createdAt: new Date().toISOString(), canEdit: true, canDelete: false, canManage: true,
    canReview: true, hasSubmissions: true, assignmentVersion: 1, assignmentInstructions: '完成练习后上传答案，注意书写过程。', gradingType: 'Points', maxScore: 100,
    attachments: [{ kind: 'image', imagePath: 'fixture/worksheet.png' }, { kind: 'link', url: 'https://example.org/lesson' }] }
  return [
    { ...common, id: normalId, title: '分数加减练习', homeworkType: 'Normal', status: 2, deadline: '2027-01-12T15:59:59.999Z', detail: { imagePaths: [], submittedAt: new Date().toISOString(), submissionComments: '已完成练习' } },
    { ...common, id: periodicId, title: '每日朗读打卡', homeworkType: 'PeriodicCheckIn', status: 1, startDate: '2027-01-01', periodDays: 14 },
  ]
}

async function screenshot(page, name) {
  if (screenshots) await page.screenshot({ path: path.join(screenshots, name + '.png') })
}

async function checkLayout(page, drawer, viewport) {
  await drawer.evaluate(el => Promise.all(el.getAnimations({subtree:true}).filter(animation => animation.effect.getTiming().iterations !== Infinity).map(animation => animation.finished.catch(() => {}))))
  const box = await drawer.boundingBox()
  assert(box && box.x >= -1 && box.y >= -1 && box.x + box.width <= viewport.width + 1 && box.y + box.height <= viewport.height + 1, 'drawer stays inside the viewport: ' + JSON.stringify(box))
  // Editing keeps a 620px form; creation adds a 300px preview column from 1024px.
  const wide = viewport.width >= 1024 && await drawer.evaluate(el => el.classList.contains('homework-create-drawer'))
  if (viewport.width >= 768) assert.equal(Math.round(box.width), wide ? Math.min(960, viewport.width - 48) : 620, 'stable desktop drawer width')
  if (wide) assert(await drawer.locator('.task-compose-aside').isVisible(), 'creation shows its preview beside the form')
  assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), 'no page overflow')
  assert(await drawer.evaluate(el => el.scrollWidth <= el.clientWidth), 'no drawer overflow')
  for (const selector of ['.drawer-header', '.drawer-footer']) {
    const section = await drawer.locator(selector).boundingBox()
    assert(section.y >= box.y && section.y + section.height <= box.y + box.height + 1, 'header/footer remain visible')
  }
  const close = await drawer.locator('> .drawer-header .close-btn').boundingBox()
  assert(close.x >= box.x && close.y >= box.y && close.x + close.width <= box.x + box.width && close.y + close.height <= box.y + box.height, 'close button remains in view')
  for (const control of await drawer.locator('input:not(.upload-input):not([type=radio]), textarea, .link-row').all()) {
    const bounds = await control.boundingBox()
    assert(bounds.x >= box.x && bounds.x + bounds.width <= box.x + box.width + 1, 'fields never overflow horizontally')
  }
}

async function scenario(base, viewport) {
  const context = await browser.newContext({ viewport, timezoneId: 'Asia/Shanghai', locale: 'zh-CN', isMobile: viewport.width < 768, hasTouch: viewport.width < 768 })
  const page = await context.newPage()
  const data = rows(), writes = []
  const studentDisplayName = viewport.width === 320 ? '验收学生姓名较长时也应完整展示且不影响关闭按钮' : '验收学生'
  let uploads = 0, releaseUpload, uploadStarted, holdUpload = false
  page.on('pageerror', error => errors.push(error.message))
  page.on('request', request => { if (!request.url().startsWith(base) && !/^(data:|blob:)/.test(request.url())) external.push(request.url()) })
  await page.route('**/api/**', async route => {
    const request = route.request(), url = new URL(request.url()), pathname = url.pathname.replace(/^\/teacher/, '')
    const json = value => route.fulfill({ json: value })
    if (pathname === '/api/auth/password-login') {
      const response = await route.fetch(), result = await response.json()
      result.students[0].name = studentDisplayName
      return json(result)
    }
    if (pathname === '/api/enum-options') return json({ subjects: [{value:2,name:'Math',displayName:'数学'}], grades:[], uploadStatuses:[], reviewStatuses:[] })
    if (pathname === '/api/image') return route.fulfill({ contentType: 'image/svg+xml', body: sample })
    if (pathname === '/api/image/upload-part') {
      if (holdUpload) await new Promise(resolve => { releaseUpload = resolve; uploadStarted() })
      return json({ partId: String(++uploads).padStart(32, '0'), ossPath: `fixture/${uploads}.png` })
    }
    if (pathname === '/api/homework' && request.method() === 'GET') return json({ success:true, data:{items:data, pageMeta:{totalCount:2,totalPages:1,page:1,size:20}} })
    if (['/api/homework', '/api/admin/homework/periodic'].includes(pathname) && request.method() === 'POST') {
      writes.push({ pathname, body: request.postDataJSON() })
      return json(pathname.endsWith('/periodic') ? { homework_ids:['created-checkin'] } : { success:true, data:{homework_id:'created-normal'} })
    }
    const row = data.find(item => pathname === '/api/homework/' + item.id)
    if (row) {
      if (request.method() === 'PUT') {
        const body = request.postDataJSON(); writes.push({ pathname, body })
        row.title = body.title; row.assignmentInstructions = body.assignmentInstructions; row.assignmentVersion++
        if (body.gradingType) {
          row.gradingType = body.gradingType
          row.maxScore = body.maxScore
          if (row.status === 3 && body.confirmResetForUpdatedAt === row.updatedAt) {
            row.status = 2
            row.detail.gradeValue = null
            row.detail.reviewedAt = null
          }
        }
        if (Object.hasOwn(body, 'deadline')) row.deadline = body.deadline || null
        return json({success:true})
      }
      return json({success:true,data:row})
    }
    if (/\/api\/admin\/homework\/.+\/students-progress/.test(pathname)) return json({success:true,data:[]})
    return route.continue()
  })
  try {
    await page.goto(base + '/teacher/')
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号', {exact:true}).fill('fixture-account')
    await page.getByLabel('密码', {exact:true}).fill('fixture-password')
    await page.locator('button[type=submit]').click()
    await page.getByRole('button', {name:'作业',exact:true}).first().click()
    await page.getByRole('button', {name:'新建任务',exact:true}).click()
    const create = page.locator('.create-task-drawer')
    await create.getByLabel('作业标题', {exact:false}).fill('分数加减练习')
    assert.equal(await create.locator('input[name=homework-student]').count(), 0)
    await create.locator('#new-homework-deadline').fill('2027-01-15')
    await create.getByLabel('详情及要求', {exact:false}).fill('完成第 1—5 题，写出计算过程。')
    await create.locator('.drawer-body').evaluate(el => { el.scrollTop = 0 })
    await checkLayout(page, create, viewport)
    await screenshot(page, `create-top-${viewport.width}`)
    const upload = create.getByLabel('添加图片', {exact:true})
    await upload.focus()
    assert(await upload.evaluate(el => document.activeElement === el), 'upload is keyboard accessible')
    await upload.setInputFiles([{ name:'practice.png', mimeType:'image/png', buffer:png }, { name:'reference.png', mimeType:'image/png', buffer:png }])
    await create.locator('.image').nth(1).waitFor()
    holdUpload = true
    const blockedUpload = new Promise(resolve => { uploadStarted = resolve })
    await upload.setInputFiles({name:'third.png',mimeType:'image/png',buffer:png})
    await blockedUpload
    await create.getByRole('status').waitFor()
    assert(await create.getByRole('button', {name:'创建任务',exact:true}).isDisabled())
    assert(await create.getByRole('button', {name:'关闭新建任务',exact:true}).isDisabled())
    assert(await create.getByRole('button', {name:'打卡任务',exact:true}).isDisabled())
    await screenshot(page, `uploading-${viewport.width}`)
    holdUpload = false; releaseUpload()
    await create.locator('.image').nth(2).waitFor()
    await create.getByRole('button', {name:'移除图片 2',exact:true}).click()
    await create.getByRole('button', {name:'添加链接',exact:true}).click()
    await create.getByLabel('参考链接 1', {exact:true}).fill('javascript:alert(1)')
    assert(await create.getByRole('button', {name:'创建任务',exact:true}).isDisabled())
    await create.getByLabel('参考链接 1', {exact:true}).fill('https://example.org/practice')
    await create.getByRole('button', {name:'添加链接',exact:true}).click()
    await create.getByLabel('参考链接 2', {exact:true}).fill('https://example.org/reference')
    await checkLayout(page, create, viewport)
    await screenshot(page, `attachments-${viewport.width}`)
    await create.getByRole('button', {name:'移除参考链接 2',exact:true}).click()
    await create.getByRole('button', {name:'创建任务',exact:true}).click()
    await create.waitFor({state:'hidden'})
    assert.equal(writes[0].body.studentId, 'fixture-student')
    assert.equal(writes[0].body.deadline, '2027-01-15T15:59:59.999Z')
    assert.equal(writes[0].body.assignmentImagePartIds.length, 2)
    assert.deepEqual(writes[0].body.assignmentLinks, ['https://example.org/practice'])

    await page.getByRole('button', {name:'新建任务',exact:true}).click()
    await create.getByRole('button', {name:'打卡任务',exact:true}).click()
    await create.getByLabel('作业标题', {exact:false}).fill('每日朗读打卡')
    await checkLayout(page, create, viewport)
    await screenshot(page, `create-checkin-${viewport.width}`)
    await create.getByRole('button', {name:'创建任务',exact:true}).click()
    await create.waitFor({state:'hidden'})
    assert.deepEqual(writes[1].body.studentIds, ['fixture-student'])

    for (const [id, title, parent] of [[normalId,'分数加减练习','.homework-detail-drawer'], [periodicId,'每日朗读打卡','.task-progress-drawer']]) {
      await page.locator('.homework-card').filter({hasText:title}).click()
      if (id === normalId) {
        await page.locator(parent + ' .homework-context-tags').waitFor()
        assert.equal(await page.locator(parent + ' .student-tag').innerText(), studentDisplayName)
        assert.equal(await page.locator(parent + ' .grading-tag').innerText(), '100 分制')
        assert.equal(await page.locator(parent + ' .submission-time').count(), 1)
        assert.equal(await page.locator(parent + ' .submission .section-count').count(), 0)
        await screenshot(page, `submitted-detail-${viewport.width}`)
      }
      await page.locator(parent).getByRole('button', {name:'作业操作',exact:true}).click()
      assert(await page.locator(parent).getByRole('menuitem', {name:'删除作业',exact:true}).isDisabled(), 'submitted homework cannot be deleted')
      assert(await page.locator(parent).getByText('已有提交或打卡记录，不可删除',{exact:true}).isVisible())
      await page.locator(parent).getByRole('menuitem', {name:'编辑作业',exact:true}).click()
      const edit = page.locator('.edit-homework-drawer')
      await edit.locator('.student-tag').waitFor()
      assert.equal(await edit.locator('.student-tag').innerText(), studentDisplayName)
      assert.equal(await edit.locator('.grading-tag').count(), id === normalId ? 1 : 0)
      assert.equal(await edit.getByRole('radiogroup', {name:'批阅方式'}).count(), id === normalId ? 1 : 0)
      await edit.getByLabel('作业标题', {exact:true}).fill(title + '（更新）')
      if (id === normalId) {
        assert.equal(await edit.locator('input[name=deadline]').getAttribute('type'), 'date')
        await edit.locator('input[name=deadline]').fill('2027-01-20')
      } else {
        assert(await edit.getByLabel('开始日期', {exact:true}).isDisabled())
        assert(await edit.getByLabel('打卡天数', {exact:true}).isDisabled())
      }
      await edit.locator('.drawer-body').evaluate(el => { el.scrollTop = 0 })
      await checkLayout(page, edit, viewport)
      await screenshot(page, `edit-${id === normalId ? 'normal' : 'checkin'}-${viewport.width}`)
      await edit.getByRole('button', {name:'保存修改',exact:true}).click()
      await edit.waitFor({state:'hidden'})
      const saved = writes.at(-1)
      assert.equal(saved.pathname, '/api/homework/' + id)
      assert(!Object.hasOwn(saved.body, 'gradingType') && !Object.hasOwn(saved.body, 'maxScore'))
      if (id === normalId) assert.equal(saved.body.deadline, '2027-01-20T15:59:59.999Z')
      else assert(!Object.hasOwn(saved.body, 'startDate') && !Object.hasOwn(saved.body, 'periodDays'))
      await page.locator(parent).getByRole('button', {name:'作业操作',exact:true}).click()
      await page.locator(parent).getByRole('menuitem', {name:'编辑作业',exact:true}).click()
      await edit.getByRole('button', {name:'关闭编辑作业',exact:true}).click()
      await edit.waitFor({state:'hidden'})
      await page.locator(parent + ' > .drawer-header .close-btn').click()
      await page.locator(parent).waitFor({state:'hidden'})
      if (id === normalId) {
        for (const [gradingType, maxScore, badge] of [['Points',75.5,'75.5 分制'],['Percentage',100,'正确率'],['CommentOnly',100,'不计分']]) {
          Object.assign(data[0], { gradingType, maxScore, title: 'LongHomeworkTitleWithoutSpaces'.repeat(5) })
          await page.locator('.homework-card').filter({hasText:title}).click()
          const detail = page.locator(parent)
          await detail.getByLabel(`批阅方式：${badge}`,{exact:true}).waitFor()
          assert.equal(await detail.locator('.grading-tag').count(),1)
          assert.equal(await detail.locator('.summary-row').count(),0)
          assert(await detail.evaluate(el => el.scrollWidth <= el.clientWidth), 'long context fits the detail')
          await screenshot(page, `detail-${gradingType}-${viewport.width}`)
          await detail.getByRole('button',{name:'作业操作',exact:true}).click()
          await detail.getByRole('menuitem',{name:'编辑作业',exact:true}).click()
          await edit.getByLabel(`批阅方式：${badge}`,{exact:true}).waitFor()
          assert.equal(await edit.locator('.student-tag').innerText(),studentDisplayName)
          await checkLayout(page,edit,viewport)
          await screenshot(page, `edit-${gradingType}-${viewport.width}`)
          await edit.getByRole('button',{name:'关闭编辑作业',exact:true}).click()
          await edit.waitFor({state:'hidden'})
          await detail.getByRole('button',{name:'关闭作业详情',exact:true}).click()
          await detail.waitFor({state:'hidden'})
        }
        const detail = page.locator(parent)
        const updatedAt = '2026-12-14T12:15:00.123456+00:00'
        for (const status of [2, 3]) {
          Object.assign(data[0], { title, status, updatedAt, gradingType:'Points', maxScore:100 })
          if (status === 3) Object.assign(data[0].detail, { gradeValue:81, reviewedAt:updatedAt, reviewComments:'保留这条评语' })
          await page.locator('.homework-card').filter({hasText:title}).click()
          await detail.getByRole('button',{name:'作业操作',exact:true}).click()
          await detail.getByRole('menuitem',{name:'编辑作业',exact:true}).click()
          const save = edit.getByRole('button',{name:'保存修改',exact:true})
          const before = writes.length
          if (status === 2) await edit.getByRole('radio',{name:'正确率'}).check()
          else await edit.locator('.max-score-field input').fill('120')
          await save.click()
          if (status === 3) {
            const dialog = page.getByRole('dialog',{name:'修改评分并重新批阅？'})
            await dialog.waitFor()
            assert.match(await dialog.innerText(), /评语和图片批注都会保留/)
            await dialog.getByRole('button',{name:'取消'}).click()
            await dialog.waitFor({state:'hidden'})
            assert.equal(writes.length, before)
            assert.equal(await edit.locator('.max-score-field input').inputValue(), '120')
            await save.click()
            await dialog.getByRole('button',{name:'确认修改'}).click()
          }
          await edit.waitFor({state:'hidden'})
          assert.equal(writes.length, before + 1)
          const payload = writes.at(-1).body
          assert.equal(payload.confirmResetForUpdatedAt, status === 3 ? updatedAt : undefined)
          assert.equal(payload.gradingType, status === 3 ? 'Points' : 'Percentage')
          assert.equal(payload.maxScore, status === 3 ? 120 : undefined)
          await detail.getByLabel('批阅方式：' + (status === 3 ? '120 分制' : '正确率'), {exact:true}).waitFor()
          assert.equal(await detail.locator('.status-tag').innerText(), '待批阅')
          if (status === 3) assert.equal(await detail.locator('.comment-field textarea').inputValue(), '保留这条评语')
          await detail.getByRole('button',{name:'关闭作业详情',exact:true}).click()
          await detail.waitFor({state:'hidden'})
        }
      }
      await page.locator(parent).waitFor({state:'hidden'})
    }
    console.log(`PASS ${viewport.width}x${viewport.height}: layout, upload controls, links, creation and submitted-work editing`)
  } finally { if (releaseUpload) releaseUpload(); await context.close() }
}

;(async () => {
  await new Promise(resolve => fixture.server.listen(0, '127.0.0.1', resolve))
  const base = `http://127.0.0.1:${fixture.server.address().port}`
  browser = await chromium.launch({headless:true})
  for (const viewport of [{width:320,height:568}, {width:390,height:844}, {width:768,height:1024}, {width:1280,height:900}]) await scenario(base, viewport)
  assert.deepEqual(errors, [], 'no browser errors')
  assert.deepEqual(external, [], 'no external requests')
})().catch(error => {console.error(error); process.exitCode = 1}).finally(async () => {
  if (browser) await browser.close()
  await new Promise(resolve => fixture.server.close(resolve))
})
