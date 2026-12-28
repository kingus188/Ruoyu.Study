// Run against the built User portal with synthetic MCP approvals: the consent page and the panel in 我的.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const { chromium } = require('playwright')
const { createHomeworkFixture } = require('./homework-fixture.cjs')

const CODE = 'A1B2C3D4E5F6'

for (const width of [390, 1280]) {
  test(`assistant consent at ${width}px`, async t => {
    const { server } = createHomeworkFixture()
    await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
    t.after(() => server.close())
    const browser = await chromium.launch()
    t.after(() => browser.close())
    const base = 'http://127.0.0.1:' + server.address().port
    const page = await browser.newPage({ viewport: { width, height: 860 }, locale: 'zh-CN', reducedMotion: 'reduce' })
    page.setDefaultTimeout(7000)
    const errors = [], approvals = []
    page.on('pageerror', error => errors.push(error.message))
    let grants = [], listFails = true, revokeFails = true, approveStatus = 200, listGate = null
    await page.route('**/api/mcp/**', async route => {
      const request = route.request(), id = new URL(request.url()).pathname.split('/')[4]
      if (request.method() === 'POST') {
        const body = request.postDataJSON()
        approvals.push(body)
        if (approveStatus !== 200) return route.fulfill({ status: approveStatus })
        if (body.code !== CODE) return route.fulfill({ status: 409 })
        grants = [...grants.filter(g => g.id !== body.replaceGrantId), { id: 'new', pending: false, allStudents: body.allStudents, studentId: body.studentId, tools: body.tools, deviceSuffix: body.code.slice(-4) }]
        return route.fulfill({ json: { id: 'new' } })
      }
      if (request.method() === 'DELETE') {
        if (revokeFails) return route.fulfill({ status: 500 })
        grants = grants.filter(grant => grant.id !== id)
        return route.fulfill({ status: 204 })
      }
      await listGate
      if (listFails) return route.fulfill({ status: 503 })
      return route.fulfill({ json: { enabled: true, grants, examOperations: [
        { name: 'emenda_save_exam_report', label: '保存报告草稿', writes: true },
        { name: 'emenda_publish_exam_report', label: '向学生发布报告', writes: true },
      ] } })
    })
    const fits = async () => assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), 'no sideways scroll')

    await page.goto(base + '/mcp/authorize')
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号', { exact: true }).fill('fixture-account')
    await page.getByLabel('密码', { exact: true }).fill('fixture-password')
    await page.locator('button[type=submit]').click()

    // A failed first load can be retried on the page itself.
    await page.getByRole('alert').filter({ hasText: '授权信息加载失败' }).waitFor()
    listFails = false
    await page.getByRole('button', { name: '重试' }).click()

    const code = page.getByLabel('输入配对码'), submit = page.getByRole('button', { name: '确认永久授权' })
    await code.waitFor()
    assert.ok(await submit.isDisabled())
    await fits()

    // Typing groups the code, ignores other characters and steps back over a group space.
    await code.click()
    await page.keyboard.type('a1b2x')
    assert.equal(await code.inputValue(), 'A1B2')
    await page.getByText('其他字符已略过').waitFor()
    await page.keyboard.type('c')
    assert.equal(await code.inputValue(), 'A1B2 C')
    for (const left of ['A1B2', 'A1B', 'A1']) {
      await page.keyboard.press('Backspace')
      assert.equal(await code.inputValue(), left)
    }
    // An edit in the middle leaves the caret where the next character belongs.
    await page.keyboard.press('Home')
    await page.keyboard.type('9f')
    assert.equal(await code.inputValue(), '9FA1')
    // Every drawn cell stays in view with a full code and the caret at its end.
    await code.fill('')
    const paste = text => code.evaluate((field, text) => {
      const clipboardData = new DataTransfer()
      clipboardData.setData('text', text)
      return field.dispatchEvent(new ClipboardEvent('paste', { clipboardData, bubbles: true, cancelable: true }))
    }, text)
    assert.equal(await paste('decoded beef cafe'), false, 'words are not taken for a code')
    assert.equal(await code.inputValue(), '')
    await paste('code: ffff-ffff-ffff（5 分钟内有效）')
    assert.equal(await code.inputValue(), 'FFFF FFFF FFFF')
    assert.equal(await page.locator('.code').evaluate(node => node.scrollLeft), 0)
    // A full code takes no further character, wherever the caret is.
    await page.keyboard.press('Home')
    await page.keyboard.type('9')
    assert.equal(await code.inputValue(), 'FFFF FFFF FFFF')

    // The scope includes both learners even though the portal has a default learner.
    await submit.click()
    await page.getByRole('alert').filter({ hasText: '配对码不对' }).waitFor()
    assert.equal(await code.getAttribute('aria-invalid'), 'true')
    assert.deepEqual(approvals.at(-1).tools, ['mistake_summary'])
    assert.equal(approvals.at(-1).allStudents, true)
    assert.equal('studentId' in approvals.at(-1), false)
    assert.equal(await page.locator('.students .student').count(), 2)
    assert.equal(await page.getByRole('radio').count(), 0)
    await page.getByText(/新关联的学生自动纳入授权/).waitFor()

    await page.getByRole('button', { name: '允许全部错题' }).click()
    assert.equal(await page.getByLabel('保存报告草稿').isChecked(), false)
    assert.equal(await page.getByLabel('向学生发布报告').isChecked(), false)
    await page.getByRole('button', { name: '只留统计' }).click()
    await page.getByLabel('保存报告草稿').check()
    assert.equal(await page.getByLabel('向学生发布报告').isChecked(), false)
    await page.getByLabel('错题原图').check()
    await page.getByRole('button', { name: '一并允许列表' }).click()
    assert.ok(await page.getByLabel('错题列表').isChecked())
    await page.getByLabel('保存报告草稿').uncheck()
    await code.fill(CODE)
    await page.getByText('助手将能查看所有关联学生的错题统计、错题列表、错题原图').waitFor()

    // Another refusal keeps everything that was entered.
    approveStatus = 503
    await submit.click()
    await page.getByRole('alert').filter({ hasText: '暂未开放配对' }).waitFor()
    assert.equal(await code.inputValue(), 'A1B2 C3D4 E5F6')
    approveStatus = 200
    // A lost reply may hide a saved grant, so the list reloads and shows it.
    grants = [{ id: 'saved', studentId: '11111111-1111-1111-1111-111111111111', tools: ['mistake_summary'], deviceSuffix: '7777' }]
    approveStatus = 500
    await submit.click()
    await page.getByRole('alert').filter({ hasText: '授权没有确认' }).waitFor()
    await page.getByText('7777').waitFor()
    grants = []
    approveStatus = 200
    await submit.click()
    await page.getByRole('heading', { name: '已授权，请回到助手完成连接' }).waitFor()
    assert.deepEqual(new Set(approvals.at(-1).tools), new Set(['mistake_summary', 'list_mistakes', 'get_mistake_image']))
    assert.equal(approvals.at(-1).allStudents, true)
    assert.equal(approvals.at(-1).code, CODE)
    await fits()

    // Reconnect reuses a single existing grant with locked scope.
    await page.getByRole('button', { name: '重新连接', exact: true }).click()
    await page.getByText(/请填写新配对码/).waitFor()
    assert.ok(await page.getByLabel('错题原图').isDisabled())
    assert.equal(await page.locator('.students .student').count(), 2)
    await code.fill(CODE)
    await page.getByRole('button', { name: '确认重新连接' }).click()
    await page.getByRole('heading', { name: '已授权，请回到助手完成连接' }).waitFor()
    assert.equal(approvals.at(-1).replaceGrantId, 'new')
    assert.equal(approvals.at(-1).allStudents, true)
    assert.deepEqual(approvals.at(-1).tools, approvals.at(-2).tools)

    // Revoking asks first, reports a failure, and only then removes the assistant.
    const revoke = page.getByRole('button', { name: /撤销授权：所有关联学生/ }), dialog = page.getByRole('dialog')
    await revoke.click()
    await dialog.getByRole('button', { name: '取消' }).click()
    assert.equal(grants.length, 1)
    await revoke.click()
    await dialog.getByRole('button', { name: '撤销授权' }).click()
    await page.getByRole('alert').filter({ hasText: '撤销失败' }).waitFor()
    revokeFails = false
    let releaseList
    listGate = new Promise(resolve => { releaseList = resolve })
    await revoke.click()
    await dialog.getByRole('button', { name: '撤销授权' }).click()
    // The list is still reloading: focus stays in the field the user has moved on to.
    await code.click()
    await page.keyboard.type('a1')
    releaseList()
    await page.getByText('已撤销尾号 E5F6 的授权').waitFor()
    await page.keyboard.type('b2')
    assert.equal(await code.inputValue(), 'A1B2')
    assert.equal(await revoke.count(), 0)

    // The same panel stays folded in 我的 until it is opened.
    await page.getByRole('link', { name: '返回学生端', exact: true }).click()
    await page.locator(width < 768 ? '.portal-tabbar' : '.rail-nav').getByRole('button', { name: '我的' }).click()
    assert.ok(await code.isHidden())
    await page.getByText('智能助手授权 · MCP').click()
    await code.waitFor()
    await fits()
    assert.deepEqual(errors, [])
  })
}

for (const width of [360, 1280]) {
  test(`teacher consent without student portal access at ${width}px`, async t => {
    const { server } = createHomeworkFixture()
    await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
    t.after(() => server.close())
    const browser = await chromium.launch()
    t.after(() => browser.close())
    const page = await browser.newPage({ viewport: { width, height: 860 }, locale: 'zh-CN', reducedMotion: 'reduce' })
    page.setDefaultTimeout(7000)
    const token = `e30.${Buffer.from(JSON.stringify({ sub: 'teacher', exp: 4102444800 })).toString('base64url')}.fixture`
    await page.route(/\/api\/auth\/(password-login|me)$/, route => route.fulfill({ json: { success: true, accessToken: token, refreshToken: 'fixture',
      userInfo: { userId: 'teacher', username: 'teacher', authMethod: 'Password' }, isTeacher: true, studentPortalEnabled: false,
      studentLookupConfirmed: false, hasStudent: false, students: [] } }))
    let choices = null, approved, enabled = false
    const grants = [{ id: 'old', studentId: 'gone', tools: ['mistake_summary'], deviceSuffix: '9F3A' }]
    await page.route('**/api/mcp/**', route => {
      const { pathname } = new URL(route.request().url())
      if (pathname.endsWith('/students')) return choices ? route.fulfill({ json: choices }) : route.fulfill({ status: 503 })
      if (pathname.endsWith('/approve')) { approved = route.request().postDataJSON(); return route.fulfill({ json: { id: 'new' } }) }
      return route.fulfill({ json: { enabled, grants } })
    })
    await page.goto('http://127.0.0.1:' + server.address().port + '/mcp/authorize')
    await page.locator('.login-landing-btn').click()
    await page.getByLabel('账号', { exact: true }).fill('fixture-account')
    await page.getByLabel('密码', { exact: true }).fill('fixture-password')
    await page.locator('button[type=submit]').click()

    // A closed service skips the learner lookup, so the page cannot say that a learner is unlinked.
    await page.getByRole('heading', { name: '暂时不能新增授权' }).waitFor()
    await page.getByText('未知学生').waitFor()
    assert.equal(await page.getByText('已取消关联的学生').count(), 0)
    enabled = true
    await page.reload()

    // Without learners the form gives way to a retry, while existing grants can still be revoked.
    await page.getByRole('alert').filter({ hasText: '暂时无法获取关联学生' }).waitFor()
    assert.ok(await page.getByRole('button', { name: /撤销授权：/ }).isEnabled())
    choices = []
    await page.getByRole('button', { name: '重试' }).click()
    await page.getByRole('heading', { name: '当前账号尚未关联学生' }).waitFor()
    choices = [{ id: 'a', name: '甲' }, { id: 'b', name: '乙' }]
    await page.getByRole('button', { name: '重新获取关联学生' }).click()

    // The same account-wide scope applies to teacher-only sessions.
    await page.getByLabel('输入配对码').fill(CODE)
    assert.equal(await page.locator('.students .student').count(), 2)
    assert.ok(await page.getByRole('button', { name: '确认永久授权' }).isEnabled())
    await page.getByRole('button', { name: '确认永久授权' }).click()
    await page.getByRole('heading', { name: '已授权，请回到助手完成连接' }).waitFor()
    assert.deepEqual(approved, { code: CODE, allStudents: true, tools: ['mistake_summary'] })
    await page.getByText('已取消关联的学生').waitFor()

    assert.equal(await page.getByRole('link', { name: '返回学生端' }).count(), 0)
    assert.ok(await page.getByRole('button', { name: '进入教师端' }).isVisible())
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), 'no sideways scroll')
    if (process.env.SHOTS) await page.screenshot({ path: `${process.env.SHOTS}/teacher-${width}.png` })
    await page.getByRole('button', { name: '切换账号' }).click()
    await page.getByLabel('账号', { exact: true }).waitFor()
  })
}
