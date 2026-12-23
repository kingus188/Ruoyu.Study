const { test } = require('node:test')
const assert = require('node:assert/strict')
const { chromium, webkit } = require('playwright')
const path = require('node:path')
const { createRequire } = require('node:module')
const { pathToFileURL } = require('node:url')
const frontend = path.resolve(__dirname, '../../src/user_portal/frontend')
const fromPortal = createRequire(path.join(frontend, 'package.json'))
const esm = (name) => import(pathToFileURL(fromPortal.resolve(name)).href)

// Exercise the actual shared Vue components against deterministic service responses.
test('selection, layout, publishing, photo return, correction and confirmed history', async (t) => {
  const { createServer } = await esm('vite')
  const { default: vue } = await esm('@vitejs/plugin-vue')
  const server = await createServer({
    configFile: false,
    root: frontend,
    logLevel: 'error',
    optimizeDeps: { noDiscovery: true, include: ['vue'] },
    resolve: {
      alias: {
        '@': path.resolve(frontend, 'src'),
        '@shared': path.resolve(frontend, '../../ruoyu.common/frontend/shared'),
      },
    },
    plugins: [
      vue(),
      {
        name: 'practice-fixture',
        resolveId(id) {
          if (id === '/practice-fixture.js') return path.join(frontend, 'practice-fixture.js')
        },
        load(id) {
          if (!id.endsWith('/practice-fixture.js')) return
          return `import {createApp,h} from 'vue'
          import '@shared/styles/ink-paper.css'
          import '@/styles/global.css'
          import '@fontsource/noto-serif-sc/600.css'
          import {usePortalSkin} from '@shared/composables/usePortalSkin'
          window.setSkin = usePortalSkin().setSkin
          import Task from '@shared/components/practice/PracticeTask.vue'
          import Book from '@shared/components/practice/PracticeBook.vue'
          createApp({ render:()=>h(location.search ? Task : Book,{...(location.search ? {id:'paper',teacher:true} : {}),studentId:'student',fetcher:fetch.bind(window)}) }).mount('#app')`
        },
        configureServer(vite) {
          vite.middlewares.use('/fixture', (_, res) => {
            res.setHeader('Content-Type', 'text/html')
            res.end(
              '<meta charset="utf-8"><meta name="viewport" content="width=device-width"><div class="ip-page" style="padding:16px;height:100dvh;overflow:auto" id="app"></div><script type="module" src="/practice-fixture.js"></script>',
            )
          })
        },
      },
    ],
    server: { host: '127.0.0.1', port: 0, fs: { allow: [path.resolve(frontend, '../..')] } },
  })
  await server.listen()
  t.after(() => server.close())
  const engine = process.env.PRACTICE_BROWSER === 'webkit' ? webkit : chromium
  const browser = await engine.launch({ headless: true })
  t.after(() => browser.close())
  const page = await browser.newPage({ viewport: { width: 850, height: 850 } })
  page.setDefaultTimeout(7000)
  async function inspect(name, width = 390) {
    for (const skin of ['paper', 'rizhi', 'mingchuang']) await inspectSkin(name, width, skin)
  }
  async function inspectSkin(name, width, skin) {
    await page.setViewportSize({ width, height: 800 })
    await page.evaluate((skin) => window.setSkin(skin), skin)
    assert.equal((await page.locator('html').getAttribute('data-skin')) ?? 'paper', skin)
    if (['draft', 'return', 'review', 'history', 'teacher'].includes(name)) {
      assert.equal(await page.locator('.rp-landscape').count(), skin === 'rizhi' ? 1 : 0)
    }
    await page.evaluate(() => document.fonts.ready)
    const overflow = await page.evaluate(() =>
      [...document.querySelectorAll('html,#app,dialog[open],dialog[open] > main,.rp-wrap,.rp-card')]
        .filter((el) => el.scrollWidth > el.clientWidth + 1)
        .map((el) => [el.className || el.tagName, el.clientWidth, el.scrollWidth]),
    )
    assert.deepEqual(overflow, [], skin + '/' + name)
    if (process.env.RP_ARTIFACTS)
      await page.screenshot({
        animations: 'disabled',
        path: path.join(process.env.RP_ARTIFACTS, skin + '-' + name + '.png'),
      })
  }
  const errors = []
  page.on('pageerror', (e) => errors.push(e.message))
  const stems = [
    '已知圆的直径是 8 厘米，求这个圆的面积。（π 取 3.14）',
    '阅读短文，找出文中描写春天景色的句子。',
    '一项工程，甲队单独完成需要 12 天，乙队需要 6 天。两队合作几天可以完成？',
    '一块长方形菜地，长与宽的比是 5 ∶ 3，周长为 48 米。菜地的面积是多少平方米？',
    '计算下面各题，能简算的要简算。  3.2 × 12.5 × 2.5',
    '一件外套打八折后售价 160 元，原价是多少元？',
  ]
  const records = Array.from({ length: 12 }, (_, i) => ({
    id: 'r' + i,
    questionId: 'q' + i,
    subject: i === 1 ? 1 : 2,
    grade: 6,
    statement:
      i >= 6 && i !== 10 ? '练习 ' + (i + 1) + ' · ' + stems[i % stems.length] : stems[i % stems.length],
    linked: i !== 1,
    // A fresh original can reopen eligibility without erasing the most recent result.
    stats:
      i === 0
        ? {
            original: 2,
            attempts: 1,
            wrong: 0,
            blank: 0,
            outcome: 'correct',
            effective: 'new',
            latest: '2026-07-01T00:00:00Z',
          }
        : { original: 1, attempts: 0, wrong: 0, blank: 0, effective: 'new' },
    collectedAt: '2026-07-03T11:11:11Z',
  }))
  let draft = { title: '', items: [] },
    version = 0,
    published = false
  let state = 'pending',
    photo,
    edit
  const submittedAt = '2026-07-05T10:00:00Z'
  const title = '数学错题重练 · 圆的面积与简便运算'
  const item = () => ({
    id: 'q0',
    number: 1,
    region: { start: 1, end: 1 },
    result: {
      parts: [{ label: '作答', response: '50.24', verdict: 'uncertain' }],
      crops: [],
      outcome: 'uncertain',
      answer: '50.24 平方厘米',
      solution: '3.14 × 4² = 50.24',
      trend: '',
      cause: '',
      ...edit,
    },
  })
  await page.route('**/api/homework/repractice/student/*', async (route) => {
    const op = route.request().url().split('/').pop()
    const input = route.request().postDataJSON()
    let json = {}
    if (op === 'book')
      json = {
        records: records.map((r) => ({ ...r, added: draft.items.some((item) => item.id === r.questionId) })),
        questions: records.map((r) => ({
          id: r.questionId, content: r.statement, answerSpaceMm: 40,
          pictures: r.questionId === 'q0' ? [
            { key: 'A'.repeat(64), printWidthMm: 80 },
            { key: 'B'.repeat(64), printWidthMm: 35 },
          ] : [],
        })),
        lists: version ? [{ subject: 2, version, draft }] : [],
      }
    if (op === 'recommend') {
      assert.equal(input.subject, 2)
      assert.deepEqual(input.groups, ['wrong', 'blank', 'new'])
      assert.equal(input.order, 'oldest')
      if (input.count === 1) {
        assert.deepEqual(input.seen, ['q2', 'q5'])
        json = [{ id: 'q3', reason: 'new' }]
      } else {
        assert.equal(input.count, 10)
        json = [
          { id: 'q2', reason: 'wrong' },
          { id: 'q5', reason: 'blank' },
        ]
      }
    }
    if (op === 'add' && input.token === 'recommend') {
      assert.deepEqual(input.ids, ['q3'])
      draft.items.push({ id: 'q3', selected: true })
      version++
    } else if (op === 'add') {
      assert.deepEqual(input.ids, ['q0', 'q10'])
      draft.items = input.ids.map((id) => ({ id, selected: true }))
      version++
    }
    if (op === 'save') {
      assert.equal(input.version, version)
      draft = { title: input.title, items: input.items }
      json = { version: ++version }
    }
    if (op === 'preview') {
      assert.equal(input.version, version)
      json = { id: 'paper', count: 1 }
      // Older services may still return a count when a picture width changes.
      if (draft.items.some(i => i.selected && i.pictureWidthsMm)) json.layoutChanges = 1
    }
    if (op === 'preview-page') {
      const svg =
        '<svg xmlns="http://www.w3.org/2000/svg" width="600" height="848"><rect width="600" height="848" fill="white"/>' +
        '<text x="50" y="70" font-size="26">数学错题重练</text>' +
        [0, 4, 3]
          .map(
            (n, i) =>
              '<text font-size="13" x="50" y="' +
              (140 + i * 190) +
              '">' +
              (i + 1) +
              '. ' +
              stems[n] +
              '</text>',
          )
          .join('') +
        '</svg>'
      json = { image: 'data:image/svg+xml,' + encodeURIComponent(svg) }
    }
    if (op === 'publish') {
      published = true
      json = { id: 'paper' }
    }
    if (op === 'upload') {
      if (!input.page) json = { needsPage: true }
      else {
        assert.equal(input.page, 1)
        photo = Buffer.from(input.photo, 'base64')
      }
    }
    if (op === 'photo') return route.fulfill({ contentType: 'image/jpeg', body: photo })
    if (op === 'submit') state = 'submitted'
    if (op === 'grade') state = 'review'
    if (op === 'edit') {
      assert.equal(input.edit.parts[0].verdict, 'correct')
      edit = { ...input.edit, outcome: 'correct' }
    }
    if (op === 'confirm') state = 'completed'
    if (op === 'history') json = [{ id: 'paper', title, submittedAt, item: item() }]
    if (op === 'detail')
      json = {
        summary: {
          title,
          subject: 2,
          state,
          pageCount: 1,
          total: 3,
          correct: 2,
          wrong: 1,
          blank: 0,
          submittedAt: state !== 'pending' ? submittedAt : null,
          confirmedAt: state === 'completed' ? submittedAt : null,
        },
        pages: photo ? [1] : [],
        items: ['review', 'completed'].includes(state)
          ? [
              item(),
              ...[2, 3].map((number) => ({
                ...item(),
                id: 'item' + number,
                number,
                result: { ...item().result, parts: [], outcome: number === 2 ? 'wrong' : 'correct' },
              })),
            ]
          : [],
      }
    await route.fulfill({ json })
  })
  await page.goto('http://127.0.0.1:' + server.httpServer.address().port + '/fixture')
  const button = (name) => page.getByRole('button', { name, exact: true })
  await button('筛选').waitFor()
  await inspect('book', 1200)
  await inspect('narrow', 320)
  await button('筛选').click()
  await inspect('filter')
  await page.getByLabel('未关联', { exact: true }).check()
  await button('应用筛选').click()
  assert.equal(await page.locator('article').count(), 1)
  assert.ok(await button('未关联题库').isDisabled())
  await button('筛选 · 1').click()
  await button('清空条件').click()
  await button('筛选').click()
  await page.getByLabel('上次正确', { exact: true }).check()
  await button('应用筛选').click()
  assert.equal(await page.locator('article').count(), 1)
  await page.getByText(stems[0], { exact: true }).waitFor()
  await button('筛选 · 1').click()
  await button('清空条件').click()
  await button('批量选择').click()
  await page.getByLabel('选择 ' + stems[0], { exact: true }).check()
  await button('筛选').click()
  await page.getByLabel('未关联', { exact: true }).check()
  await button('应用筛选').click()
  await button('取消').click()
  await button('返回').click()
  assert.ok(await page.getByLabel('选择 ' + stems[0], { exact: true }).isChecked())
  await button('下一页').click()
  await page.getByLabel('选择 ' + stems[4], { exact: true }).check()
  await button('加入待组卷 · 2').click()
  await button('待组卷 · 2').click()
  await button('系统推荐').waitFor()
  await inspect('draft', 320)
  await page.getByLabel('选择第 1 项').uncheck()
  await page.getByText('暂不入卷').waitFor()
  assert.equal(await page.getByText('第 1 题', { exact: true }).count(), 1)
  await page.getByLabel('选择第 1 项').check()
  await button('系统推荐').click()
  const panel = page.getByRole('dialog', { name: '系统推荐' })
  await panel.getByText(stems[2], { exact: true }).waitFor()
  await inspect('recommend', 390)
  await panel.getByRole('button', { name: '换一题' }).first().click()
  await panel.getByText(stems[3], { exact: true }).waitFor()
  assert.equal(draft.items.length, 2)
  await panel.locator('article input[type=checkbox]').last().uncheck()
  await button('加入待组卷 1 道').click()
  await panel.waitFor({ state: 'hidden' })
  assert.equal(draft.items.length, 3)
  await button('调整排版').click()
  const width = page.getByLabel('图 2 打印宽度毫米')
  assert.equal(await width.inputValue(), '35')
  await width.fill('48.5')
  await width.blur()
  await page.getByText('已保存', { exact: true }).waitFor()
  assert.equal(draft.items.find(item => item.id === 'q0').pictureWidthsMm['B'.repeat(64)], 48.5)
  assert.equal(await page.getByLabel('图 1 打印宽度毫米').inputValue(), '80')
  const layoutNotice = page.getByText('保存为题库默认值')
  await button('预览试卷').click()
  await button('确认布置作业').waitFor()
  assert.equal(await layoutNotice.count(), 0)
  await button('编辑').click()
  await page.getByLabel('图 2 恢复默认').click()
  await page.getByText('已保存', { exact: true }).waitFor()
  assert.equal(await width.inputValue(), '35')
  assert.equal(draft.items.find(item => item.id === 'q0').pictureWidthsMm, null)
  await button('预览试卷').click()
  await button('确认布置作业').waitFor()
  assert.equal(await layoutNotice.count(), 0)
  await button('编辑').click()
  const mm = page.getByLabel('作答留白毫米').first()
  await mm.fill('0')
  await mm.blur()
  await page.getByText('已保存', { exact: true }).waitFor()
  assert.equal(draft.items[0].spaceMm, 0)
  await page.getByAltText('排版缩略图').waitFor()
  await inspect('layout', 1280)
  await button('收起排版').click()
  await inspect('draft-live', 390)
  await button('预览试卷').click()
  await button('确认布置作业').waitFor()
  assert.equal(await layoutNotice.count(), 0)
  await inspect('preview', 320)
  await button('编辑').click()
  await button('预览试卷').click()
  assert.equal(published, false)
  assert.equal(await button('转发到微信').count(), 0, 'nothing is handed out before publication')
  await button('确认布置作业').click()
  await button('提交答卷').waitFor()
  await page.getByText('作业已布置，正式试卷已生成').waitFor()
  await inspect('deliver', 1200)
  const [download] = await Promise.all([page.waitForEvent('download'), button('转发到微信').click()])
  assert.equal(download.suggestedFilename(), title + '.pdf')
  const guide = page.getByRole('dialog', { name: '转发到微信' })
  await guide.getByText('把 PDF 拖进聊天窗口').waitFor()
  await inspect('forward', 390)
  // Without the Clipboard API, as inside WeChat, the copy has to come from a selection within the open dialog.
  await page.evaluate(() => {
    Object.defineProperty(navigator, 'clipboard', { configurable: true, value: undefined })
    document.addEventListener('copy', () => { window.__copied = document.activeElement?.value || '' }, { once: true })
  })
  await guide.getByRole('button', { name: '复制' }).click()
  await guide.getByRole('button', { name: '已复制' }).waitFor()
  assert.match(await page.evaluate(() => window.__copied), new RegExp('《' + title + '》共 '))
  await page.evaluate(() => { delete navigator.clipboard })
  await guide.getByRole('button', { name: '关闭' }).click()
  await guide.waitFor({ state: 'hidden' })
  assert.ok(await button('提交答卷').isDisabled())
  await inspect('return', 390)
  assert.equal(published, true)
  await page.locator('input[type=file]').setInputFiles({
    name: 'page.png',
    mimeType: 'image/png',
    buffer: await page.screenshot(),
  })
  const pagePicker = page.getByRole('dialog', { name: '选择答卷页码' })
  await pagePicker.getByRole('button', { name: '第 1 页', exact: true }).click()
  await button('提交答卷').click()
  await button('开始批改').waitFor()
  assert.equal(state, 'submitted')
  await button('开始批改').click()
  await button('确认批改').click()
  await button('确认整卷').waitFor()
  assert.ok(await button('确认整卷').isDisabled())
  await inspect('review', 390)
  await button('定位待判定题').click()
  assert.equal(await page.evaluate(() => document.activeElement.dataset.question), '1')
  await button('修正 / 重新分析').first().click()
  await inspect('edit', 320)
  await page.getByRole('combobox').selectOption('correct')
  await button('保存修正').click()
  await button('确认整卷').click()
  await button('确认结果').click()
  await page.getByText('已完成', { exact: true }).waitFor()
  await inspect('done', 1200)
  assert.equal(await button('修正 / 重新分析').count(), 0)
  await button('返回').click()
  await button('上一页').click()
  await button('重练记录').click()
  await page.getByText('参考答案、解析与错因').click()
  await page.getByText('50.24 平方厘米').waitFor()
  await inspect('history', 390)
  await page.goto(page.url() + '?teacher')
  await button('保存评语').waitFor()
  assert.equal(await button('修正 / 重新分析').count(), 3)
  await inspect('teacher', 320)
  assert.deepEqual(errors, [])
})
