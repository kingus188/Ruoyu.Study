const assert = require('node:assert/strict')
const { test } = require('node:test')
const { createHash, randomUUID } = require('node:crypto')
const { readFileSync } = require('node:fs')
const { join } = require('node:path')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

const directory = process.env.EMENDA_PORTAL_FIXTURES
const hash = bytes => createHash('sha256').update(bytes).digest('hex')
const expectations = {
  physics: [14, 169, 10, '101 / 118', '88/100 + 13/18 = 101/118', '若三项都做到，预计可挽回 2 + 2 + 1 = 5 分'],
  chemistry: [10, 120, 7, '58 / 100', '36/45 + 22/55 = 58/100', '失去 22 分', '预计可挽回 6 分'],
  long: [60, 180, 0, '待核实 / 118', 'B 卷 待核实 / 18', '第 20 题未作答', '已复核，无已确认错题'],
}

test('published evidence matches the rendered download across portal roles and viewports',
  { skip: !directory && 'Generate PortalExamFixturesTests bundles first' }, async t => {
    const { server } = createFixture()
    await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
    t.after(() => server.close())
    const browser = await chromium.launch()
    t.after(() => browser.close())
    t.diagnostic('Chromium ' + browser.version())
    for (const [key, [pageCount, marks, corrections, total, ...phrases]] of Object.entries(expectations)) {
      const fixture = JSON.parse(readFileSync(join(directory, key + '.json')))
      const { exam, pages, publication, sha256 } = fixture
      const { originals, subject, score, title } = publication.sources
      assert.equal(fixture.contract, 1)
      assert.equal(fixture.skill, '1.0.0')
      assert.equal(originals.length, pageCount)
      assert.equal(pages.length, pageCount)
      assert.equal(new Set(originals.map(p => p.orientation)).size, 4)
      assert.deepEqual(pages.filter(p => p.role === 'answer-card').map(p => p.position), subject === 5 ? [9, 10] : [])
      const overlay = originals.flatMap(p => p.annotations.marks)
      assert.equal(overlay.length, marks)
      assert(overlay.every(mark => mark.color === '#ff0000'))
      pages.forEach((p, i) => {
        assert.equal(p.id, originals[i].id)
        assert.equal(p.position, i + 1)
        assert.equal(hash(Buffer.from(p.bytes, 'base64')), p.sha256)
      })
      const pdf = readFileSync(join(directory, key + '.pdf'))
      assert.equal(hash(pdf), sha256)
      const paper = { id: exam, title, subject, pageCount, score: score.earned, maxScore: score.maximum }
      let baseline
      for (const teacher of [false, true]) for (const phone of [false, true]) {
        const label = [key, teacher ? 'teacher' : 'learner', phone ? 'phone' : 'desktop'].join('-')
        await t.test(label, async scenario => {
          const page = await browser.newPage({ viewport: phone ? { width: 390, height: 844 } : { width: 1280, height: 880 },
            hasTouch: phone, locale: 'zh-CN' })
          scenario.after(() => page.close())
          page.setDefaultTimeout(8000)
          const errors = []
          page.on('pageerror', e => errors.push(e.message))
          let revoked = false, downloads = 0
          page.on('download', () => downloads++)
          const receipt = { jobId: randomUUID(), mode: 'published', revision: 2 }
          if (teacher) await page.route(/\/api\/auth\/(password-login|me|refresh)$/, async route => {
            const data = await (await route.fetch()).json()
            Object.assign(data.userInfo, { subjects: [4, 5], subjectsName: '物理、化学' })
            await route.fulfill({ json: data })
          })
          await page.route('**/api/emenda/options', route => route.fulfill({ json: {
            success: true, data: { enabled: true, canUpload: !teacher, canReview: !teacher, worksheetArchives: true },
          } }))
          await page.route('**/api/students/*/exams**', async route => {
            const req = route.request(), url = new URL(req.url())
            const [id, ...tail] = url.pathname.split('/exams')[1].split('/').slice(1)
            const resource = tail.join('/')
            const ok = data => route.fulfill({ json: { success: true, data } })
            if (!id) return ok({ items: url.searchParams.has('subject') && Number(url.searchParams.get('subject')) !== subject ? [] : [paper], subjects: [4, 5], hasMore: false })
            assert.equal(id, exam)
            if (!resource) return ok(paper)
            if (resource === 'annotations/summary') return ok({ positions: pages.map(p => p.position) })
            const index = Number(tail[1]) - 1
            if (resource.endsWith('/annotation')) return ok({ document: originals[index].annotations, editToken: 'saved' })
            if (tail[0] === 'pages') return route.fulfill({ contentType: 'image/png', body: Buffer.from(pages[index].bytes, 'base64') })
            if (resource === 'report/history') return ok([publication.publication])
            if (resource === 'report/published') {
              assert.equal(url.searchParams.get('revision'), '2')
              return ok(publication)
            }
            if (resource === 'exports/options') return ok({ published: 2, compilation: false, omissions: [] })
            if (resource === 'exports') {
              assert.equal(req.method(), 'POST')
              assert.equal(req.postDataJSON().mode, 'published')
              assert.equal(req.postDataJSON().revision, 2)
              return ok(receipt)
            }
            if (resource === 'exports/' + receipt.jobId) return ok({ ...receipt, state: 'ready', length: pdf.length, sha256 })
            if (resource === 'exports/' + receipt.jobId + '/file') return revoked
              ? route.fulfill({ status: 403 }) : route.fulfill({ contentType: 'application/pdf', body: pdf })
            errors.push(resource)
            return route.fulfill({ status: 404 })
          })
          const button = name => page.getByRole('button', { name, exact: true })
          await page.goto('http://127.0.0.1:' + server.address().port + (teacher ? '/teacher/' : '/'))
          await page.locator('.login-landing-btn').click()
          await page.getByLabel('账号', { exact: true }).fill('fixture')
          await page.getByLabel('密码', { exact: true }).fill('fixture')
          await page.locator('button[type=submit]').click()
          await button('考试档案').click()
          if (teacher && subject === 5) await page.locator('.exams .ip-chip').filter({ hasText: '化学' }).click()
          await page.locator('.exams .record').click()
          await button('隐藏批注').click()
          await button('显示批注').waitFor()
          await button('导出 PDF').click()
          await button('完整分析版').waitFor()
          assert.equal(await button('草稿预览版').count(), 0)
          const getting = page.waitForEvent('download')
          await button('完整分析版').click()
          const file = await getting
          assert(file.suggestedFilename().endsWith('-完整分析版.pdf'))
          assert(readFileSync(await file.path()).equals(pdf))
          await button('收起').click()
          await page.getByRole('tab', { name: '试卷分析', exact: true }).click()
          const reading = page.locator('.reading')
          await reading.locator('.katex').first().waitFor({ state: 'attached' })
          assert.equal(await reading.locator('.katex-error').count(), 0)
          assert.equal(await reading.locator('.correction').count(), corrections)
          assert((await reading.locator('.report-score').innerText()).includes(total))
          if (key === 'long') assert.equal(await reading.locator('table tr').count(), 181)
          const normalized = (await reading.textContent()).replace(/\s+/g, ' ')
          for (const phrase of phrases) assert(normalized.includes(phrase), phrase)
          baseline ??= normalized
          assert.equal(normalized, baseline)
          assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
          if (process.env.EXAM_REPORT_SCREENSHOTS) await page.screenshot({ path: join(process.env.EXAM_REPORT_SCREENSHOTS, label + '.png') })
          if (key === 'long') {
            revoked = true
            receipt.jobId = randomUUID()
            await page.getByRole('tab', { name: '原卷与批注', exact: true }).click()
            await button('导出 PDF').click()
            await button('完整分析版').click()
            await page.getByText(teacher ? /试卷已不可用/ : /访问权限已变化/).waitFor()
            if (teacher) assert.equal(await page.locator('.reading,.record-photos').count(), 0)
            assert.equal(await button('重试导出').count(), 0)
            assert.equal(downloads, 1)
          }
          assert.deepEqual(errors, [])
        })
      }
    }
  })
