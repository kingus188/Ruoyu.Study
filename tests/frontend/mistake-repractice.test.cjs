const { test } = require('node:test')
const assert = require('node:assert/strict')
const { chromium } = require('playwright')
const path = require('node:path')
const { createRequire } = require('node:module')
const { pathToFileURL } = require('node:url')
const frontend = path.resolve(__dirname, '../../src/user_portal/frontend')
const fromPortal = createRequire(path.join(frontend, 'package.json'))
const esm = (name) => import(pathToFileURL(fromPortal.resolve(name)).href)

// Exercise the actual shared Vue components against deterministic service responses.
test('manual selection across pages, recommendations, saved layout and publishing', async (t) => {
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
          import Book from '@shared/components/practice/PracticeBook.vue'
          createApp({ render:()=>h(Book,{studentId:'student',fetcher:fetch.bind(window)}) }).mount('#app')`
        },
        configureServer(vite) {
          vite.middlewares.use('/fixture', (_, res) => {
            res.setHeader('Content-Type', 'text/html')
            res.end(
              '<meta charset="utf-8"><div id="app"></div><script type="module" src="/practice-fixture.js"></script>',
            )
          })
        },
      },
    ],
    server: { host: '127.0.0.1', port: 0, fs: { allow: [path.resolve(frontend, '../..')] } },
  })
  await server.listen()
  t.after(() => server.close())
  const browser = await chromium.launch({ headless: true })
  t.after(() => browser.close())
  const page = await browser.newPage({ viewport: { width: 850, height: 850 } })
  page.setDefaultTimeout(7000)
  const errors = []
  page.on('pageerror', (e) => errors.push(e.message))
  const records = Array.from({ length: 12 }, (_, i) => ({
    id: 'r' + i,
    questionId: 'q' + i,
    subject: i === 1 ? 1 : 2,
    grade: 6,
    statement: 'Example ' + i,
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
        : undefined,
    collectedAt: '2026-07-03T11:11:11Z',
  }))
  let draft = { title: '', items: [] },
    version = 0,
    published = false
  await page.route('**/api/homework/repractice/student/*', async (route) => {
    const op = route.request().url().split('/').pop()
    const input = route.request().postDataJSON()
    let json = {}
    if (op === 'book')
      json = {
        records: records.map((r) => ({ ...r, added: draft.items.some((item) => item.id === r.questionId) })),
        questions: records.map((r) => ({ id: r.questionId, content: r.statement, answerSpaceMm: 40 })),
        lists: version ? [{ subject: 2, version, draft }] : [],
      }
    if (op === 'recommend') {
      assert.equal(input.subject, 2)
      assert.deepEqual(input.groups, ['wrong', 'blank', 'new'])
      assert.equal(input.order, 'oldest')
      if (input.count === 1) {
        assert.deepEqual(input.seen, ['q2', 'q3'])
        json = [{ id: 'q4', reason: 'new' }]
      } else {
        assert.equal(input.count, 10)
        json = [
          { id: 'q2', reason: 'wrong' },
          { id: 'q3', reason: 'blank' },
        ]
      }
    }
    if (op === 'add' && input.token === 'recommend') {
      assert.deepEqual(input.ids, ['q4'])
      draft.items.push({ id: 'q4', selected: true })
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
    }
    if (op === 'preview-page') json = { image: 'data:image/gif;base64,R0lGODlhAQABAAAAACw=' }
    if (op === 'publish') {
      published = true
      json = { id: 'paper' }
    }
    if (op === 'detail')
      json = {
        summary: { title: 'Practice', state: 'pending', pageCount: 1, total: 3 },
        pages: [],
        items: [],
      }
    await route.fulfill({ json })
  })
  await page.goto('http://127.0.0.1:' + server.httpServer.address().port + '/fixture')
  const button = (name) => page.getByRole('button', { name, exact: true })
  await button('筛选').click()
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
  await page.getByText('Example 0', { exact: true }).waitFor()
  await button('筛选 · 1').click()
  await button('清空条件').click()
  await button('批量选择').click()
  await page.getByLabel('选择 Example 0', { exact: true }).check()
  await button('下一页').click()
  await page.getByLabel('选择 Example 10', { exact: true }).check()
  await button('加入待组卷 · 2').click()
  await button('待组卷 · 2').click()
  await button('系统推荐').click()
  const panel = page.getByRole('dialog', { name: '系统推荐' })
  await panel.getByText('Example 2', { exact: true }).waitFor()
  await panel.getByRole('button', { name: '换一题' }).first().click()
  await panel.getByText('Example 4', { exact: true }).waitFor()
  assert.equal(draft.items.length, 2)
  await panel.locator('article input[type=checkbox]').last().uncheck()
  await button('加入待组卷 1 道').click()
  await panel.waitFor({ state: 'hidden' })
  assert.equal(draft.items.length, 3)
  const mm = page.getByLabel('作答留白毫米').first()
  await mm.fill('0')
  await mm.blur()
  await page.getByText('已保存', { exact: true }).waitFor()
  assert.equal(draft.items[0].spaceMm, 0)
  await page.getByAltText('排版缩略图').waitFor()
  await button('预览试卷').click()
  await button('确认布置作业').waitFor()
  assert.equal(published, false)
  await button('确认布置作业').click()
  await button('提交答卷').waitFor()
  assert.ok(await button('提交答卷').isDisabled())
  assert.equal(published, true)
  assert.deepEqual(errors, [])
})
