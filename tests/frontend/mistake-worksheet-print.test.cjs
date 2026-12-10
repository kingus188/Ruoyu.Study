const assert = require('node:assert/strict')
const { readFileSync } = require('node:fs')
const { createRequire } = require('node:module')
const path = require('node:path')
const { test } = require('node:test')
const vm = require('node:vm')

const portal = createRequire(path.resolve(__dirname, '../../src/user_portal/frontend/package.json'))
const vue = portal('vue')
const { parse, compileScript } = portal('@vue/compiler-sfc')
const ts = portal('typescript')
const compile = source => ts.transpileModule(source, {
  compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
}).outputText
const filename = path.resolve(__dirname, '../../src/ruoyu.common/frontend/shared/components/data/MistakeWorksheetPrint.vue')
const { descriptor } = parse(readFileSync(filename, 'utf8'), { filename })
const source = compile(compileScript(descriptor, { id: 'worksheet' }).content.replaceAll('import.meta.env.BASE_URL', JSON.stringify('./')))
const image = '/api/mistake/22222222-2222-4222-8222-222222222222/images/0?studentId=student-1&size=medium'

function setup(records, fetcher) {
  const window = new EventTarget()
  let prints = 0, created = 0, unmount
  const revoked = []
  Object.assign(window, { setTimeout, clearTimeout, print: () => { prints++ } })
  const exports = {}
  const imports = {
    vue: { ...vue, onBeforeUnmount: fn => { unmount = fn } },
  }
  vm.runInNewContext(source, {
    exports, require: name => imports[name], window, AbortController, URLSearchParams,
    createImageBitmap: async blob => {
      const data = new Uint8Array(await blob.arrayBuffer())
      if (data.length !== 1) throw Error('Invalid test bitmap')
      return { width: 1, height: 1, pixel: data[0], close() {} }
    },
    document: {
      fonts: { ready: Promise.resolve() },
      createElement() {
        let pixel = 255
        return { getContext: () => ({
          fillRect() {}, drawImage(bitmap) { pixel = bitmap.pixel },
          getImageData: () => ({ data: [pixel, pixel, pixel, 255] }),
        }) }
      },
    },
    URL: { createObjectURL: () => `blob:worksheet-${++created}`, revokeObjectURL: url => revoked.push(url) },
  })
  const picker = exports.default.setup({ records, fetcher, studentId: 'student-1' }, { expose() {} })
  picker.printRoot.value = { querySelectorAll: () => [{ dataset: { question: '1' }, decode: async () => {} }] }
  return { picker, window, revoked, unmount: () => unmount(), prints: () => prints }
}

const figure = (pixel, status = 200) => new Response(Uint8Array.of(pixel), { status, headers: { 'Content-Type': 'image/png' } })
const noFigure = () => new Response(null, { status: 204 })
const figureRoute = (index = 0) => `/api/mistake/a/images/${index}/print-figures?studentId=student-1&size=medium`

test('protected print images require successful authenticated reads and are revoked after printing', async () => {
  let broken = true
  const reads = []
  const { picker, window, revoked, prints } = setup([{ id: 'a', questionText: '33. 如下图所示，求∠A。\nA. 30°\nB. 45°', fullscreenUrls: [image] }], async (path, init) => {
    reads.push({ path, method: init.method, body: init.body, cache: init.cache, redirect: init.redirect })
    return figure(0, broken ? 503 : 200)
  })
  await picker.open()
  await picker.printWorksheet()
  assert.equal(prints(), 0)
  assert.match(picker.error.value, /第 1 题的插图准备失败/)
  assert.equal(picker.printing.value, false)
  broken = false
  await picker.printWorksheet()
  assert.equal(picker.printContent.value.get('a').text, '如下图所示，求∠A。\nA. 30°\nB. 45°')
  assert.equal(picker.printContent.value.get('a').figures[0], 'blob:worksheet-1')
  assert.deepEqual(reads[0], { path: figureRoute(), method: 'POST', body: '{}', cache: 'no-store', redirect: 'error' })
  assert.equal(prints(), 1)
  window.dispatchEvent(new Event('afterprint'))
  assert.deepEqual(revoked, ['blob:worksheet-1'])
  assert.equal(picker.printContent.value, null)
})

test('a corrupt image blocks print without hiding the failure, and allows retry', async () => {
  const { picker, prints, revoked } = setup([{ id: 'a', questionText: '求和。', imageUrl: image }], async () =>
    new Response('not an image', { headers: { 'Content-Type': 'image/png' } }))
  await picker.open()
  await picker.printWorksheet()
  assert.equal(prints(), 0)
  assert.match(picker.error.value, /插图准备失败/)
  assert.deepEqual(revoked, [])
  assert.equal(picker.selectedIds.value.length, 1)
})

test('groups flow naturally without estimating page counts; numbering follows printed groups', async () => {
  const { picker } = setup([
    { id: 'a', grade: 8, subject: 2, questionText: 'Geometry', imageUrls: ['one', 'two', 'three', 'four'] },
    { id: 'b', grade: 7, subject: 3, questionText: 'English' },
    { id: 'c', grade: 8, subject: 2, questionText: 'Algebra' },
  ])
  await picker.open()
  assert.equal(picker.printPages.value.length, 2)
  assert.deepEqual(Array.from(picker.printPages.value[0].records, r => r.id), ['a', 'c'])
  assert.equal(picker.questionNumber('c'), 2)
  assert.equal(picker.questionNumber('b'), 3)
})

test('unmount aborts pending image reads and prevents a late print', async () => {
  let release, start
  const started = new Promise(resolve => { start = resolve })
  const { picker, unmount, prints, revoked } = setup([{ id: 'a', questionText: 'Find x', imageUrl: image }], (_, { signal }) =>
    new Promise(resolve => { release = resolve; start(signal) }))
  await picker.open()
  const printing = picker.printWorksheet()
  const signal = await started
  unmount()
  assert.equal(signal.aborted, true)
  release(figure(0))
  await printing
  assert.equal(prints(), 0)
  assert.deepEqual(revoked, [])
})

test('legacy detail supplies missing text and explicit no-figure adds no image', async () => {
  const reads = []
  const { picker, window, prints } = setup([{ id: 'a', imageUrls: ['.' + image] }], async (path, init) => {
    reads.push([path, init.method])
    return path === figureRoute() ? noFigure() : Response.json({ success: true, data: { questionText: '４２、33 + 34 = ?' } })
  })
  await picker.open()
  await picker.printWorksheet()
  assert.deepEqual(reads, [['/api/mistake/a?studentId=student-1', undefined], [figureRoute(), 'POST']])
  assert.equal(prints(), 1)
  assert.equal(picker.printContent.value.get('a').text, '33 + 34 = ?')
  assert.deepEqual(Array.from(picker.printContent.value.get('a').figures), [])
  window.dispatchEvent(new Event('afterprint'))
})

test('unreadable transcription prevents figure requests and printing', async () => {
  const { picker, prints } = setup([{ id: 'a', questionText: 'Find [ illegible ]', imageUrl: image }], async () => {
    assert.fail('Should not fetch a figure for an unreadable question')
  })
  await picker.open()
  await picker.printWorksheet()
  assert.equal(prints(), 0)
  assert.match(picker.error.value, /第 1 题缺少完整题干/)
})

test('explicit figure and table references prevent printing even after an explicit no-figure response', async () => {
  for (const questionText of ['See [图:三角形]', '求图中的角。', '比较图甲、图乙。', '根据表中的数据求平均值。', '完成【表：调查结果】。']) {
    for (const urls of [[], [image]]) {
      const { picker, prints } = setup([{ id: 'a', questionText, fullscreenUrls: urls }], async () => noFigure())
      await picker.open()
      await picker.printWorksheet()
      assert.equal(prints(), 0, questionText)
      assert.match(picker.error.value, /第 1 题的插图准备失败/)
    }
  }
})

test('a blank success or an uncertain figure blocks printing rather than silently dropping it', async () => {
  for (const response of [figure(255), new Response(null, { status: 422 })]) {
    const { picker, prints } = setup([{ id: 'a', questionText: 'Find x.', fullscreenUrls: [image] }], async () => response)
    await picker.open()
    await picker.printWorksheet()
    assert.equal(prints(), 0)
    assert.match(picker.error.value, /第 1 题的插图准备失败/)
  }
})

test('numeric ratios and instructions to create a figure survive reflow without source images', async () => {
  const statements = ['1:2 等于几比几？', '１： ２ 化为分数。', '1: x = 2:3，求 x。', '从列表中选择一组数据，绘制统计图。']
  const records = statements.map((questionText, index) => ({ id: String(index), questionText }))
  const { picker, window, prints } = setup(records, async () => assert.fail('Text-only questions need no figures'))
  await picker.open()
  await picker.printWorksheet()
  assert.equal(prints(), 1)
  assert.deepEqual(Array.from(picker.printContent.value.values(), question => question.text), statements)
  window.dispatchEvent(new Event('afterprint'))
})

test('two crops retain source order when the second figure resolves first', async () => {
  let release
  const { picker, window, prints } = setup([{ id: 'a', questionText: 'Compare both diagrams', imageUrls: [image, image] }], path => {
    if (path === figureRoute(0)) return new Promise(resolve => { release = resolve })
    assert.equal(path, figureRoute(1))
    setImmediate(() => release(figure(0)))
    return Promise.resolve(figure(0))
  })
  await picker.open()
  await picker.printWorksheet()
  assert.equal(prints(), 1)
  assert.deepEqual(Array.from(picker.printContent.value.get('a').figures), ['blob:worksheet-2', 'blob:worksheet-1'])
  window.dispatchEvent(new Event('afterprint'))
})

test('cancelled preparation cannot clear a newer print or leave an error', async () => {
  let release, start, calls = 0
  const started = new Promise(resolve => { start = resolve })
  const { picker, window, prints } = setup([{ id: 'a', questionText: 'Find x', imageUrl: image }], () => {
    if (++calls === 1) return new Promise(resolve => { release = resolve; start() })
    return Promise.resolve(figure(0))
  })
  await picker.open()
  const first = picker.printWorksheet()
  await started
  picker.finishPrinting()
  await picker.printWorksheet()
  release(figure(0))
  await first
  assert.equal(prints(), 1)
  assert.equal(picker.printing.value, true)
  assert.equal(picker.error.value, '')
  assert.equal(picker.printContent.value.get('a').figures[0], 'blob:worksheet-1')
  window.dispatchEvent(new Event('afterprint'))
})
