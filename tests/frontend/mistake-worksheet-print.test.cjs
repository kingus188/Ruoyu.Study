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
  const helper = {}
  const helperSource = readFileSync(path.resolve(path.dirname(filename), '../../composables/useProtectedMistakeImage.ts'), 'utf8')
  vm.runInNewContext(compile(helperSource), { exports: helper, require: () => vue })
  const window = new EventTarget()
  let prints = 0, created = 0, unmount
  const revoked = []
  Object.assign(window, { setTimeout, clearTimeout, print: () => { prints++ } })
  const exports = {}
  const imports = {
    vue: { ...vue, onBeforeUnmount: fn => { unmount = fn } },
    '../../composables/useProtectedMistakeImage': helper,
    '../../utils/url': { resolveImageUrl: value => value },
  }
  vm.runInNewContext(source, {
    exports, require: name => imports[name], window, document: { fonts: { ready: Promise.resolve() } }, AbortController, URLSearchParams,
    URL: { createObjectURL: () => `blob:worksheet-${++created}`, revokeObjectURL: url => revoked.push(url) },
  })
  const picker = exports.default.setup({ records, fetcher, studentId: 'student-1' }, { expose() {} })
  picker.printRoot.value = { querySelectorAll: () => [{ dataset: { question: '1' }, decode: async () => {} }] }
  return { picker, window, revoked, unmount: () => unmount(), prints: () => prints }
}

test('protected print images require successful authenticated reads and are revoked after printing', async () => {
  let broken = true
  const reads = []
  const { picker, window, revoked, prints } = setup([{ id: 'a', fullscreenUrls: [image] }], async (path, init) => {
    reads.push({ path, method: init.method, body: init.body, cache: init.cache, redirect: init.redirect })
    return new Response(new Uint8Array([137, 80, 78, 71]), { status: broken ? 401 : 200, headers: { 'Content-Type': 'image/png' } })
  })
  await picker.open()
  await picker.printWorksheet()
  assert.equal(prints(), 0)
  assert.match(picker.error.value, /第 1 题的无答案题图生成失败/)
  assert.equal(picker.printing.value, false)
  broken = false
  await picker.printWorksheet()
  assert.equal(picker.printSources.value.get(image), 'blob:worksheet-1')
  assert.deepEqual(reads[0], { path: '/api/mistake/a/images/0/print?studentId=student-1&size=medium', method: 'POST', body: '{}', cache: 'no-store', redirect: 'error' })
  assert.equal(prints(), 1)
  window.dispatchEvent(new Event('afterprint'))
  assert.deepEqual(revoked, ['blob:worksheet-1'])
  assert.equal(picker.printSources.value, null)
})

test('a corrupt image blocks print without hiding the failure, and allows retry', async () => {
  const { picker, prints, revoked } = setup([{ id: 'a', imageUrl: image }], async () =>
    new Response('not an image', { headers: { 'Content-Type': 'image/png' } }))
  await picker.open()
  picker.printRoot.value = { querySelectorAll: () => [{ dataset: { question: '1' }, decode: async () => { throw Error('Decode failed') } }] }
  await picker.printWorksheet()
  assert.equal(prints(), 0)
  assert.match(picker.error.value, /无答案题图生成失败/)
  assert.deepEqual(revoked, ['blob:worksheet-1'])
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
  let release
  const { picker, unmount, prints, revoked } = setup([{ id: 'a', imageUrl: image }], () =>
    new Promise(resolve => { release = resolve }))
  await picker.open()
  const printing = picker.printWorksheet()
  unmount()
  release(new Response(new Uint8Array([255, 216, 255]), { headers: { 'Content-Type': 'image/jpeg' } }))
  await printing
  assert.equal(prints(), 0)
  assert.deepEqual(revoked, [])
})

test('teacher-relative image links keep authenticated byte reads', async () => {
  const reads = []
  const { picker, window } = setup([{ id: 'a', imageUrls: ['.' + image] }], async path => {
    reads.push(path)
    return new Response(new Uint8Array([137, 80, 78, 71]), { headers: { 'Content-Type': 'image/png' } })
  })
  await picker.open()
  await picker.printWorksheet()
  assert.deepEqual(reads, ['/api/mistake/a/images/0/print?studentId=student-1&size=medium'])
  assert.equal(picker.printSources.value.get(image), 'blob:worksheet-1')
  window.dispatchEvent(new Event('afterprint'))
})

test('cancelled preparation cannot clear a newer print or leave an error', async () => {
  let release, calls = 0
  const { picker, window, prints } = setup([{ id: 'a', imageUrl: image, studentAnswer: 'old answer', referenceAnswer: 'solution' }], () => {
    if (++calls === 1) return new Promise(resolve => { release = resolve })
    return Promise.resolve(new Response('clean image', { headers: { 'Content-Type': 'image/png' } }))
  })
  await picker.open()
  const first = picker.printWorksheet()
  picker.finishPrinting()
  await picker.printWorksheet()
  release(new Response('late old image', { headers: { 'Content-Type': 'image/png' } }))
  await first
  assert.equal(prints(), 1)
  assert.equal(picker.printing.value, true)
  assert.equal(picker.error.value, '')
  assert.equal(picker.printSources.value.get(image), 'blob:worksheet-1')
  window.dispatchEvent(new Event('afterprint'))
})
