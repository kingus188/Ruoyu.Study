// One picture of the full-size viewer: the small picture already at hand stands in at full size, a
// picture that does not arrive says so and can be loaded again without leaving the viewer, and the
// ones beside the current picture are not fetched before their turn.
// Executes the real ImagePreviewSlide.vue with real Vue refs; only the image element is replaced.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')

const root = path.resolve(__dirname, '../..')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared/components')
const slideFile = path.join(shared, 'data/ImagePreviewSlide.vue')
const photoFile = path.join(shared, 'common/MistakePhoto.vue')
const req = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const ts = req('typescript')
const vue = req('vue')
const { parse, compileScript, compileTemplate } = req('@vue/compiler-sfc')
const { renderToString } = req('@vue/server-renderer')
const flush = async () => { for (let i = 0; i < 4; i++) { await new Promise(r => setImmediate(r)); await vue.nextTick() } }

function slide(extra = {}, file = slideFile) {
  const context = vm.createContext({ Promise })
  const evaluate = (source, resolve) => {
    const exports = {}
    vm.runInContext(`(function(require,exports){${ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText}\n})`, context)(resolve, exports)
    return exports
  }
  const image = { name: 'MistakeImage', props: ['src'], render() { return vue.h('img', { src: this.src }) } }
  const resolve = name => {
    if (name === 'vue') return vue
    if (name === '@shared/components/common/MistakeImage.vue' || name === './MistakeImage.vue') return { __esModule: true, default: image }
    throw new Error(`Unexpected import ${name}`)
  }
  const { descriptor } = parse(fs.readFileSync(file, 'utf8'))
  const script = compileScript(descriptor, { id: 'slide' })
  const template = compileTemplate({ source: descriptor.template.content, filename: file, id: 'slide', compilerOptions: { bindingMetadata: script.bindings } })
  assert.deepEqual(template.errors, [])
  const props = vue.reactive({ index: 1, current: true, preload: false, imageUrl: '/full.jpg', thumbnailUrl: '/small.jpg', scale: 1, gesturing: false, originalSrc: '', originalState: 'preview', ...extra })
  const events = []
  const component = evaluate(script.content, resolve).default
  const scope = vue.effectScope()
  const ui = scope.run(() => component.setup(props, { expose() {}, emit: (...event) => events.push(event) }))
  component.render = evaluate(template.code, resolve).render
  return { props, ui, events, html: () => renderToString(vue.createSSRApp({ ...component, setup: () => ui }, props)), stop: () => scope.stop() }
}

test('a mistake picture in the page never shows a broken image: small one first, then a word to the gallery', async () => {
  const s = slide({ src: '/medium.jpg', alt: '第 1 张题图', placeholder: '/thumb.jpg' }, photoFile)
  try {
    assert.match(await s.html(), /data-image-state="loading"/)
    assert.doesNotMatch(await s.html(), /is-shown/, 'nothing without pixels is visible')
    s.ui.covered.value = true
    await flush()
    assert.match(await s.html(), /data-image-state="loaded"[^>]*><!--.*?--><img[^>]*src="\/thumb\.jpg"[^>]*is-shown|is-shown[^>]*src="\/thumb\.jpg"|src="\/thumb\.jpg"[^>]*is-shown/s)
    s.ui.fail()
    assert.deepEqual(s.events, [['failed', true]], 'the small picture stays readable under the notice')
    s.ui.arrive()
    await flush()
    const html = await s.html()
    assert.doesNotMatch(html, /thumb\.jpg/)
    assert.match(html, /is-shown/)
    s.props.src = '/other.jpg'; s.props.placeholder = ''
    await flush()
    s.ui.fail()
    await flush()
    assert.match(await s.html(), /data-image-state="failed"/, 'ink-paper.css draws the tile')
    assert.deepEqual(s.events.slice(1), [['loaded'], ['failed', false]])
  } finally { s.stop() }
})

test('the small picture stands in at the size of the large one until that has loaded', async () => {
  const s = slide()
  try {
    assert.match(await s.html(), /role="status" aria-label="正在加载图片"/)
    s.ui.fitThumbnail({ target: { naturalWidth: 300, naturalHeight: 400 } })
    let html = await s.html()
    assert.match(html, /preview-stage[^>]*--ratio:0\.75/)
    assert.match(html, /preview-image-thumb is-ready/)
    s.ui.arrive({ target: { naturalWidth: 600, naturalHeight: 800 } })
    await flush()
    html = await s.html()
    assert.match(html, /preview-stage[^>]*--ratio:0\.75/, 'the large picture takes the place of the small one without a jump')
    assert.doesNotMatch(html, /small\.jpg|role="status"/)
    assert.match(html, /highres-loaded/)
    assert.deepEqual(s.events, [['settled']])
  } finally { s.stop() }
})

test('a small version of 800px takes the room of the large one that follows, a thumbnail does not', async () => {
  for (const [width, imageUrl, roomy] of [[800, '/full.jpg', true], [200, '/full.jpg', false], [800, '/small.jpg', false]]) {
    const s = slide({ imageUrl })
    try {
      s.ui.fitThumbnail({ target: { naturalWidth: width, naturalHeight: width / 2 } })
      assert.equal(/preview-stage is-roomy/.test(await s.html()), roomy, `${width} ${imageUrl}`)
      s.ui.arrive({ target: { naturalWidth: 1600, naturalHeight: 800 } })
      await flush()
      assert.equal(/preview-stage is-roomy/.test(await s.html()), roomy, 'the size stays when the large one arrives')
    } finally { s.stop() }
  }
})

test('a picture that fails says so in place, over the small one, and can be loaded again', async () => {
  const s = slide()
  try {
    s.ui.fail()
    await flush()
    let html = await s.html()
    assert.match(html, /role="alert"/)
    assert.match(html, /图片没有加载出来/)
    assert.doesNotMatch(html, /role="status"/, 'nothing goes on turning')
    assert.deepEqual(s.events, [['settled']], 'the pictures beside it need not wait any longer')
    s.ui.fitThumbnail({ target: { naturalWidth: 300, naturalHeight: 400 } })
    assert.match(await s.html(), /大图没有加载出来/)
    const before = s.ui.attempt.value
    s.ui.retry()
    html = await s.html()
    assert.equal(s.ui.attempt.value, before + 1, 'a new image element asks the server again')
    assert.match(html, /role="status"/)
    assert.doesNotMatch(html, /role="alert"/)
  } finally { s.stop() }
})

test('a slide out of view waits for its turn, and one that failed there tries again on coming into view', async () => {
  const s = slide({ current: false })
  try {
    let html = await s.html()
    assert.doesNotMatch(html, /full\.jpg/)
    assert.match(html, /small\.jpg/)
    assert.match(html, /inert/)
    assert.match(html, /aria-hidden="true"/)
    s.props.preload = true
    await flush()
    assert.match(await s.html(), /full\.jpg/)
    s.ui.fail()
    await flush()
    assert.deepEqual(s.events, [], 'only the picture in view releases its neighbours')
    s.props.current = true
    await flush()
    assert.equal(s.ui.failed.value, false)
    assert.equal(s.ui.attempt.value, 1)
  } finally { s.stop() }
})

test('a picture its parent reads itself is asked for once, and an empty answer counts as a failure', async () => {
  const asked = []
  let answer
  const s = slide({ imageUrl: '', load: (index, again) => { asked.push(again ? 'again' : index); return new Promise((resolve, reject) => { answer = { resolve, reject } }) } })
  try {
    await flush()
    assert.deepEqual(asked, [1])
    assert.equal(s.ui.failed.value, false)
    answer.reject(new Error('offline'))
    await flush()
    assert.equal(s.ui.failed.value, true)
    s.ui.retry()
    s.props.imageUrl = 'blob:page'
    answer.resolve()
    await flush()
    assert.deepEqual(asked, [1, 'again'])
    assert.equal(s.ui.failed.value, false)
    assert.match(await s.html(), /blob:page/)
    // Bytes that arrived but cannot be shown: asking the same element again would not help.
    s.ui.fail()
    s.ui.retry()
    assert.deepEqual(asked, [1, 'again', 'again'])
    answer.resolve()
  } finally { s.stop() }
  const missing = slide({ imageUrl: '', thumbnailUrl: '' })
  await flush()
  assert.match(await missing.html(), /图片没有加载出来/)
  assert.doesNotMatch(await missing.html(), /重新加载/, 'nothing to ask again for')
  missing.stop()
})
