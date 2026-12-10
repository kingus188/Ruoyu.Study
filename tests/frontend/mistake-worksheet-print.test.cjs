const assert = require('node:assert/strict')
const { readFileSync } = require('node:fs')
const { createRequire } = require('node:module')
const path = require('node:path')
const { test } = require('node:test')
const vm = require('node:vm')
const { deflateSync, inflateSync } = require('node:zlib')

const portal = createRequire(path.resolve(__dirname, '../../src/user_portal/frontend/package.json'))
const vue = portal('vue')
const { parse, compileScript, compileTemplate } = portal('@vue/compiler-sfc')
const ts = portal('typescript')
const compile = source => ts.transpileModule(source, {
  compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
}).outputText
const filename = path.resolve(__dirname, '../../src/ruoyu.common/frontend/shared/components/data/MistakeWorksheetPrint.vue')
const { descriptor } = parse(readFileSync(filename, 'utf8'), { filename })
const source = compile(compileScript(descriptor, { id: 'worksheet' }).content.replaceAll('import.meta.env.BASE_URL', JSON.stringify('./')))
const template = compile(compileTemplate({ source: descriptor.template.content, filename, id: 'worksheet' }).code)
const image = '/api/mistake/22222222-2222-4222-8222-222222222222/images/0?studentId=student-1&size=medium'

function setup(records, fetcher, options = {}) {
  const window = new EventTarget()
  let prints = 0, created = 0, unmount
  const revoked = []
  const blobs = [], bitmaps = []
  Object.assign(window, { setTimeout, clearTimeout, print: () => { prints++ } })
  const exports = {}
  const imports = {
    vue: { ...vue, onBeforeUnmount: fn => { unmount = fn } },
  }
  vm.runInNewContext(source + '\n{\n' + template + '\n}', {
    exports, require: name => imports[name], window, AbortController, URLSearchParams, Blob, atob,
    createImageBitmap: async blob => {
      const data = Buffer.from(await blob.arrayBuffer())
      if (options.decodeBitmap) await options.decodeBitmap(data)
      const width = data.readUInt32BE(16), height = data.readUInt32BE(20)
      let pixels
      for (let offset = 8; offset < data.length;) {
        const length = data.readUInt32BE(offset)
        if (data.toString('ascii', offset + 4, offset + 8) === 'IDAT') pixels = inflateSync(data.subarray(offset + 8, offset + 8 + length))
        offset += length + 12
      }
      if (!pixels || pixels.length !== (width * 4 + 1) * height) throw Error('Invalid PNG')
      const bitmap = { width, height, pixel: pixels[1], alpha: pixels[4], closed: false, close() { this.closed = true } }
      bitmaps.push(bitmap)
      return bitmap
    },
    document: {
      fonts: { ready: options.fontsReady || Promise.resolve() },
      createElement() {
        let pixel = 255
        return { getContext: () => ({
          fillRect() {}, drawImage(bitmap) { pixel = 255 + (bitmap.pixel - 255) * bitmap.alpha / 255 },
          getImageData: () => ({ data: [pixel, pixel, pixel, 255] }),
        }) }
      },
    },
    URL: {
      createObjectURL(blob) {
        blobs.push(blob)
        const url = `blob:worksheet-${++created}`
        options.onCreateUrl?.(url)
        return url
      },
      revokeObjectURL: url => revoked.push(url),
    },
  })
  const props = vue.reactive({ records, fetcher, studentId: 'student-1', loadAll: options.loadAll })
  const scope = vue.effectScope()
  const picker = scope.run(() => exports.default.setup(props, { expose() {} }))
  picker.printRoot.value = { querySelectorAll: () =>
    Array.from(picker.printContent.value.values()).flatMap(question => question.figureRows.flat().map(figure => ({
      dataset: { question: '1' }, decode: () => options.decodeImage ? options.decodeImage(figure.url) : Promise.resolve(),
    }))),
  }
  const renderedImages = () => {
    const images = []
    const visit = node => {
      if (Array.isArray(node)) node.forEach(visit)
      else if (node && typeof node === 'object') {
        if (node.type === 'img') images.push(node.props)
        visit(node.children)
      }
    }
    visit(exports.render(vue.proxyRefs(picker), []))
    return images
  }
  return { picker, props, window, revoked, blobs, bitmaps, renderedImages, unmount: () => { unmount(); scope.stop() }, prints: () => prints }
}

function png(pixel = 0, width = 300, height = 240, alpha = 255, padding = 0) {
  const chunk = (type, data) => {
    const result = Buffer.alloc(data.length + 12)
    result.writeUInt32BE(data.length)
    result.write(type, 4, 'ascii')
    data.copy(result, 8)
    let crc = 0xffffffff
    for (const byte of result.subarray(4, -4)) {
      crc ^= byte
      for (let bit = 0; bit < 8; bit++) crc = (crc >>> 1) ^ ((crc & 1) ? 0xedb88320 : 0)
    }
    result.writeUInt32BE((crc ^ 0xffffffff) >>> 0, result.length - 4)
    return result
  }
  const header = Buffer.alloc(13)
  header.writeUInt32BE(width)
  header.writeUInt32BE(height, 4)
  header[8] = 8
  header[9] = 6
  const pixels = Buffer.alloc((width * 4 + 1) * height, pixel)
  for (let row = 0; row < height; row++) {
    const offset = row * (width * 4 + 1)
    pixels[offset] = 0
    for (let column = 0; column < width; column++) pixels[offset + column * 4 + 4] = alpha
  }
  return Buffer.concat([
    Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', header),
    ...(padding ? [chunk('ruOy', Buffer.alloc(padding))] : []),
    chunk('IDAT', deflateSync(pixels)), chunk('IEND', Buffer.alloc(0)),
  ])
}

const figures = (images, status = 200) => Response.json({ figures: images.map(bytes => bytes.toString('base64')) }, { status })
const figure = (pixel, status = 200) => figures([png(pixel)], status)
const printedFigures = picker => Array.from(picker.printContent.value.get('a').figureRows).flat()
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
  assert.equal(printedFigures(picker)[0].url, 'blob:worksheet-1')
  assert.deepEqual(reads[0], { path: figureRoute(), method: 'POST', body: '{}', cache: 'no-store', redirect: 'error' })
  assert.equal(prints(), 1)
  window.dispatchEvent(new Event('afterprint'))
  assert.deepEqual(revoked, ['blob:worksheet-1'])
  assert.equal(picker.printContent.value, null)
})

test('a corrupt image blocks print without hiding the failure, and allows retry', async () => {
  const { picker, prints, revoked } = setup([{ id: 'a', questionText: '求和。', imageUrl: image }], async () =>
    figures([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10])]))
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
  assert.deepEqual(printedFigures(picker), [])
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
  assert.deepEqual(printedFigures(picker).map(figure => figure.url), ['blob:worksheet-2', 'blob:worksheet-1'])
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
  assert.equal(printedFigures(picker)[0].url, 'blob:worksheet-1')
  window.dispatchEvent(new Event('afterprint'))
})

test('four figures render separately at the same readable scale as one, without a shared height cap', async () => {
  const records = [{ id: 'a', questionText: 'Compare A, B, C and D.', imageUrl: image }]
  const single = setup(records, async () => figure(0))
  const multiple = setup(records, async () => figures([png(0), png(30), png(60), png(90)]))
  await single.picker.open()
  await single.picker.printWorksheet()
  await multiple.picker.open()
  await multiple.picker.printWorksheet()
  const baseline = single.renderedImages()[0]
  const images = multiple.renderedImages()
  assert.equal(multiple.prints(), 1)
  assert.equal(images.length, 4)
  assert.equal(multiple.picker.printContent.value.get('a').figureRows.length, 2)
  assert.deepEqual(images.map(image => image.src), ['blob:worksheet-1', 'blob:worksheet-2', 'blob:worksheet-3', 'blob:worksheet-4'])
  for (const image of images) {
    assert.equal(image.style.width, baseline.style.width)
    assert.equal(image.style.height, baseline.style.height)
    // A 16-pixel geometry label must not collapse below 10pt when siblings are added.
    assert.ok(parseFloat(image.style.width) / 300 * 16 * 72 / 25.4 >= 10)
  }
  assert.ok(multiple.bitmaps.every(bitmap => bitmap.closed))
  multiple.window.dispatchEvent(new Event('afterprint'))
  assert.deepEqual(multiple.revoked, images.map(image => image.src))
  assert.equal(multiple.picker.printContent.value, null)
  single.unmount()
  multiple.unmount()
})

test('wide and tall figures keep their aspect ratios and fit one printable page without forcing narrow neighbors to shrink', async () => {
  const dimensions = [[1200, 100], [100, 1200], [300, 240]]
  const run = setup([{ id: 'a', questionText: 'Compare the diagrams.', imageUrl: image }], async () =>
    figures(dimensions.map(([width, height]) => png(0, width, height))))
  await run.picker.open()
  await run.picker.printWorksheet()
  const images = run.renderedImages()
  assert.equal(images.length, 3)
  images.forEach((image, index) => {
    const width = parseFloat(image.style.width), height = parseFloat(image.style.height)
    assert.ok(width <= 182 && height <= 230)
    assert.ok(Math.abs(width / height - dimensions[index][0] / dimensions[index][1]) < 1e-9)
  })
  for (const row of run.picker.printContent.value.get('a').figureRows) {
    assert.ok(row.reduce((sum, figure) => sum + figure.widthMm, (row.length - 1) * 8) <= 182)
  }
  run.unmount()
})

test('each source crop keeps all its figures in reading order even when later crops finish first', async () => {
  let release
  const run = setup([{ id: 'a', questionText: 'Compare the diagrams.', imageUrls: [image, image, image] }], path => {
    if (path === figureRoute(0)) return new Promise(resolve => { release = resolve })
    if (path === figureRoute(1)) return Promise.resolve(noFigure())
    setImmediate(() => release(figures([png(0), png(20)])))
    return Promise.resolve(figures([png(40), png(60)]))
  })
  await run.picker.open()
  await run.picker.printWorksheet()
  assert.equal(run.prints(), 1)
  assert.deepEqual(run.renderedImages().map(image => image.src), ['blob:worksheet-3', 'blob:worksheet-4', 'blob:worksheet-1', 'blob:worksheet-2'])
  run.unmount()
})

test('a failed member blocks the whole worksheet, frees earlier figures and allows a clean retry', async () => {
  for (const invalid of [png(255), png(0, 300, 240, 0), Buffer.from('not a PNG')]) {
    let fail = true
    const run = setup([{ id: 'a', questionText: 'Find x.', imageUrl: image }], async () =>
      figures(fail ? [png(0), invalid, png(20)] : [png(0), png(20)]))
    await run.picker.open()
    await run.picker.printWorksheet()
    assert.equal(run.prints(), 0)
    assert.equal(run.picker.printContent.value, null)
    assert.deepEqual(run.revoked, ['blob:worksheet-1'])
    assert.match(run.picker.error.value, /第 1 题的插图准备失败/)
    assert.ok(run.bitmaps.every(bitmap => bitmap.closed))
    fail = false
    await run.picker.printWorksheet()
    assert.equal(run.prints(), 1)
    assert.equal(run.renderedImages().length, 2)
    run.unmount()
    assert.deepEqual(run.revoked, ['blob:worksheet-1', 'blob:worksheet-2', 'blob:worksheet-3'])
  }
})

test('old PNG responses and invalid JSON collections fail closed', async () => {
  const encoded = png().toString('base64')
  const responses = [
    new Response(png(), { headers: { 'Content-Type': 'image/png' } }),
    new Response('{', { headers: { 'Content-Type': 'application/json' } }),
    ...[null, {}, { figures: [] }, { figures: Array(9).fill(encoded) }, { figures: encoded },
      { figures: [null] }, { figures: [''] }, { figures: ['!!!!'] }, { figures: [encoded.slice(1)] },
      { figures: ['data:image/png;base64,' + encoded] }].map(body => Response.json(body)),
    new Response(null, { status: 502 }),
  ]
  for (const response of responses) {
    const run = setup([{ id: 'a', questionText: 'Find x.', imageUrl: image }], async () => response)
    await run.picker.open()
    await run.picker.printWorksheet()
    assert.equal(run.prints(), 0)
    assert.equal(run.picker.printContent.value, null)
    assert.match(run.picker.error.value, /插图准备失败/)
    assert.deepEqual(run.revoked, [])
    run.unmount()
  }
})

test('eight independent PNGs are allowed and the aggregate 16 MiB limit is applied before decoding any member', async () => {
  const run = setup([{ id: 'a', questionText: 'Find x.', imageUrl: image }], async () => figures(Array(8).fill(png())))
  await run.picker.open()
  await run.picker.printWorksheet()
  assert.equal(run.prints(), 1)
  assert.equal(run.renderedImages().length, 8)
  run.unmount()
  assert.equal(run.revoked.length, 8)

  const padded = png(0, 1, 1, 255, 8 * 1024 * 1024)
  const oversized = setup([{ id: 'a', questionText: 'Find x.', imageUrl: image }], async () => figures([padded, padded]))
  await oversized.picker.open()
  await oversized.picker.printWorksheet()
  assert.equal(oversized.prints(), 0)
  assert.match(oversized.picker.error.value, /插图准备失败/)
  assert.deepEqual(oversized.blobs, [])
  assert.deepEqual(oversized.bitmaps, [])
  oversized.unmount()
})

test('cancellation, context changes and unmount release every ready figure and block late responses', async () => {
  for (const action of ['cancel', 'student', 'subject', 'unmount']) {
    let release, notifyReady, pendingSignal
    const ready = new Promise(resolve => { notifyReady = resolve })
    const run = setup([{ id: 'a', questionText: 'Find x.', imageUrls: [image, image] }], (path, { signal }) => {
      if (path === figureRoute(0)) return Promise.resolve(figures([png(0), png(20)]))
      pendingSignal = signal
      return new Promise(resolve => { release = resolve })
    }, { onCreateUrl: url => { if (url === 'blob:worksheet-2') notifyReady() } })
    await run.picker.open()
    const printing = run.picker.printWorksheet()
    await ready
    if (action === 'cancel') run.picker.finishPrinting()
    else if (action === 'student') run.props.studentId = 'student-2'
    else if (action === 'subject') run.props.subjectName = 'Physics'
    else run.unmount()
    assert.equal(pendingSignal.aborted, true)
    assert.deepEqual(run.revoked, ['blob:worksheet-1', 'blob:worksheet-2'])
    release(figures([png(40), png(60)]))
    await printing
    assert.equal(run.prints(), 0)
    assert.equal(run.picker.printContent.value, null)
    assert.equal(run.picker.error.value, '')
    assert.equal(run.blobs.length, 2)
    if (action !== 'unmount') run.unmount()
  }
})

test('a bitmap finishing after cancellation cannot leak a URL or replace a newer successful worksheet', async () => {
  let release, start, decodes = 0, calls = 0
  const started = new Promise(resolve => { start = resolve })
  const run = setup([{ id: 'a', questionText: 'Find x.', imageUrl: image }], async () =>
    figures(++calls === 1 ? [png(0), png(20)] : [png(40)]), {
    decodeBitmap: () => {
      if (++decodes === 2) return new Promise(resolve => { release = resolve; start() })
    },
  })
  await run.picker.open()
  const oldPrint = run.picker.printWorksheet()
  await started
  run.picker.finishPrinting()
  assert.deepEqual(run.revoked, ['blob:worksheet-1'])
  await run.picker.printWorksheet()
  release()
  await oldPrint
  assert.equal(run.prints(), 1)
  assert.deepEqual(run.renderedImages().map(image => image.src), ['blob:worksheet-2'])
  assert.equal(run.picker.error.value, '')
  assert.ok(run.bitmaps.every(bitmap => bitmap.closed))
  run.unmount()
  assert.deepEqual(run.revoked, ['blob:worksheet-1', 'blob:worksheet-2'])
})

test('rendered-image failure frees all prepared figures rather than printing a partial worksheet', async () => {
  const run = setup([{ id: 'a', questionText: 'Find x.', imageUrl: image }], async () => figures([png(0), png(20)]), {
    decodeImage: async url => { if (url === 'blob:worksheet-2') throw Error('Decode failed') },
  })
  await run.picker.open()
  await run.picker.printWorksheet()
  assert.equal(run.prints(), 0)
  assert.equal(run.picker.printContent.value, null)
  assert.deepEqual(run.revoked, ['blob:worksheet-1', 'blob:worksheet-2'])
  assert.match(run.picker.error.value, /插图准备失败/)
  run.unmount()
})

test('a pending old-context record load cannot repopulate selection after the student changes', async () => {
  let release
  const run = setup([], async () => figure(0), { loadAll: () => new Promise(resolve => { release = resolve }) })
  const opening = run.picker.open()
  run.props.studentId = 'student-2'
  release([{ id: 'a', questionText: 'Old student question', imageUrl: image }])
  await opening
  assert.equal(run.picker.visible.value, false)
  assert.equal(run.picker.loading.value, false)
  assert.deepEqual(Array.from(run.picker.selectedIds.value), [])
  assert.deepEqual(Array.from(run.picker.allRecords.value), [])
  await run.picker.printWorksheet()
  assert.equal(run.prints(), 0)
  run.unmount()
})

test('a valid collection above 10 MiB still prints under the 16 MiB PNG limit', async () => {
  const padded = png(0, 1, 1, 255, 6 * 1024 * 1024)
  const run = setup([{ id: 'a', questionText: 'Find x.', imageUrl: image }], async () => figures([padded, padded]))
  await run.picker.open()
  await run.picker.printWorksheet()
  assert.equal(run.prints(), 1)
  assert.equal(run.renderedImages().length, 2)
  run.unmount()
  assert.deepEqual(run.revoked, ['blob:worksheet-1', 'blob:worksheet-2'])
})

test('one failed crop releases completed figures and cancels a concurrent crop with no late partial print', async () => {
  let fail, release, ready, pendingSignal
  const started = new Promise(resolve => { ready = resolve })
  const run = setup([{ id: 'a', questionText: 'Find x.', imageUrls: [image, image, image] }], (path, { signal }) => {
    if (path === figureRoute(0)) return Promise.resolve(figures([png(0), png(20)]))
    if (path === figureRoute(1)) return new Promise(resolve => { fail = resolve })
    pendingSignal = signal
    return new Promise(resolve => { release = resolve; ready() })
  })
  await run.picker.open()
  const printing = run.picker.printWorksheet()
  await started
  fail(new Response(null, { status: 422 }))
  await printing
  assert.equal(pendingSignal.aborted, true)
  assert.equal(run.prints(), 0)
  assert.equal(run.picker.printContent.value, null)
  assert.deepEqual(run.revoked, ['blob:worksheet-1', 'blob:worksheet-2'])
  release(figures([png(40), png(60)]))
  await new Promise(resolve => setImmediate(resolve))
  assert.equal(run.blobs.length, 2)
  assert.equal(run.prints(), 0)
  assert.match(run.picker.error.value, /插图准备失败/)
  run.unmount()
})
