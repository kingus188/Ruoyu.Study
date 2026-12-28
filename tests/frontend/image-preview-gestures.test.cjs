// Full-size image preview gestures on phones: a one-finger drag moves the row of pictures along with
// the finger and glides on to the next one in the same direction, moves are drawn straight onto the
// track or the picture's stage at most once per frame (no component re-render per touch event), a
// zoomed picture pans up to its edges, pinch zooms around the fingers and hands over to the remaining
// finger, a double tap zooms in and back, a deliberate tap on the dark area around the picture closes
// the preview while taps on the picture, drags, pinches and long presses never do, and nothing blurs
// the backdrop behind or above the moving picture.
// Executes the real shared ImagePreview.vue, useSwipeTrack.ts and useFrameTransform.ts with real Vue
// refs; only the modal manager, the slides' DOM and animation frames are replaced.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/user_portal/frontend')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')
const previewFile = path.join(shared, 'components/data/ImagePreview.vue')
const editorFile = path.join(root, 'src/teacher_portal/frontend/src/components/ImageAnnotationEditor.vue')
const req = createRequire(path.join(frontend, 'package.json'))
const ts = req('typescript')
const vue = req('vue')
const { parse, compileScript, compileTemplate } = req('@vue/compiler-sfc')
const flush = async () => { for (let i = 0; i < 4; i++) { await new Promise(r => setImmediate(r)); await vue.nextTick() } }

function harness() {
  const cache = new Map()
  const frames = new Map()
  let nextFrame = 1
  const scope = vue.effectScope()
  // Window keydown listeners, by capture flag, so a test can press a key the way the browser delivers it.
  const keyListeners = []
  const win = { innerWidth: 390,
    addEventListener: (type, fn, capture) => keyListeners.push({ type, fn, capture: !!capture }),
    removeEventListener: (type, fn, capture) => { const i = keyListeners.findIndex(l => l.type === type && l.fn === fn && l.capture === !!capture); if (i >= 0) keyListeners.splice(i, 1) } }
  const context = vm.createContext({ console, Math, JSON, Promise, Map, Set, setTimeout, clearTimeout, performance,
    HTMLElement: class {}, document: { querySelector: () => null },
    // A stub element sits where its inline transform puts it, as one at rest does.
    getComputedStyle: element => element.style,
    DOMMatrixReadOnly: class {
      constructor(transform = '') {
        const track = /calc\((-?[\d.]+) \* \(100% \+ ([\d.]+)px\) \+ (-?[\d.]+)px\)/.exec(transform)
        const stage = /translate3d\((-?[\d.]+)px, (-?[\d.]+)px, 0\) scale\((-?[\d.]+)\)/.exec(transform)
        this.m41 = track ? track[1] * (400 + +track[2]) + +track[3] : stage ? +stage[1] : 0
        this.m42 = stage ? +stage[2] : 0
        this.a = stage ? +stage[3] : 1
      }
    },
    requestAnimationFrame: fn => { const id = nextFrame++; frames.set(id, fn); return id },
    cancelAnimationFrame: id => frames.delete(id),
    navigator: { userAgent: 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X)' },
    window: win,
  })
  const module = base => fs.existsSync(base + '.ts') ? base + '.ts' : path.join(base, 'index.ts')
  function load(filename, source = fs.readFileSync(filename, 'utf8')) {
    if (cache.has(filename)) return cache.get(filename)
    const exports = {}; cache.set(filename, exports)
    const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    const resolve = name => {
      if (name === 'vue') return { ...vue, onBeforeUnmount: () => {} }
      if (name === '@/composables/useModalManager') return { useModalManager: () => ({ openModal: () => {}, closeModal: () => {} }) }
      if (name === '../common/CloseButton.vue') return { __esModule: true, default: { name: 'CloseButton' } }
      if (name === './ImagePreviewSlide.vue') return { __esModule: true, default: { name: 'ImagePreviewSlide' } }
      if (name.startsWith('./use')) return load(module(path.join(shared, 'composables', name.slice(2))))
      if (name.startsWith('@shared/')) return load(module(path.join(shared, name.slice(8))))
      throw new Error(`Unexpected import ${name}`)
    }
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(resolve, exports)
    return exports
  }
  function preview(props, emitted = []) {
    const { descriptor } = parse(fs.readFileSync(previewFile, 'utf8'), { filename: previewFile })
    const script = compileScript(descriptor, { id: 'image-preview' })
    const template = compileTemplate({ source: descriptor.template.content, filename: previewFile, id: 'image-preview', compilerOptions: { bindingMetadata: script.bindings } })
    assert.deepEqual(template.errors, [])
    const ui = scope.run(() => load(previewFile + '.script', script.content).default.setup(props, { expose: () => {}, emit: (...event) => emitted.push(event) }))
    const render = load(previewFile + '.render', template.code).render
    const draw = () => render({ $slots: {} }, [], props, vue.proxyRefs(ui), {}, {})
    // Counts how often the template would re-render: every reactive read of a render is tracked.
    let renders = 0
    scope.run(() => vue.watchEffect(() => { collect(draw()); renders++ }, { flush: 'sync' }))
    return { ui, emitted, view: () => rendered(draw), renders: () => renders }
  }
  const runFrames = () => { const due = [...frames.values()]; frames.clear(); due.forEach(fn => fn()) }
  return { preview, pendingFrames: () => frames.size, runFrames, keyListeners, stop: () => scope.stop() }
}
function collect(node, out = []) {
  if (node == null || node?.type === vue.Comment) return out
  if (Array.isArray(node)) { node.forEach(x => collect(x, out)); return out }
  out.push(node)
  if (typeof node !== 'object') return out
  if (Array.isArray(node.children) || typeof node.children === 'string') collect(node.children, out)
  else if (node.children && typeof node.children === 'object') for (const [k, slot] of Object.entries(node.children)) if (k !== '_' && typeof slot === 'function') collect(slot(), out)
  return out
}
function rendered(render) {
  let nodes
  const renderer = vue.createRenderer({ createComment: () => ({}), createText: () => ({}), createElement: () => ({}), setElementText: () => {}, patchProp: () => {}, insert: () => {}, remove: () => {}, parentNode: () => null, nextSibling: () => null })
  const app = renderer.createApp({ render: () => { nodes = collect(render()); return null } })
  app.mount({}); app.unmount()
  const classes = node => typeof node?.props?.class === 'string' ? node.props.class.split(' ') : []
  return { slides: () => nodes.filter(x => x?.type?.name === 'ImagePreviewSlide').map(x => x.props), classed: cls => nodes.filter(x => classes(x).includes(cls)), classes }
}
const touches = (...points) => ({ touches: points.map(([clientX, clientY]) => ({ clientX, clientY })), changedTouches: [], preventDefault: () => {}, timeStamp: 0 })
const release = (clientX, clientY, timeStamp = 100) => ({ touches: [], changedTouches: [{ clientX, clientY }], timeStamp })
const css = (x, y, scale) => `translate3d(${x}px, ${y}px, 0) scale(${scale})`

async function open(h, extra = {}) {
  const props = vue.reactive({ visible: false, imageUrls: ['/a-full.jpg', '/b-full.jpg'], thumbnailUrls: ['/a-thumb.jpg', '/b-thumb.jpg'], initialIndex: 0, ...extra })
  const p = h.preview(props)
  const stage = { style: {}, offsetWidth: 360, offsetHeight: 400 }
  p.ui.imageContainerRef.value = { clientWidth: 400, setPointerCapture: () => {}, getBoundingClientRect: () => ({ left: 0, top: 0, width: 400, height: 800 }) }
  p.ui.panAreaRef.value = { clientWidth: 400, clientHeight: 700 }
  const track = { style: {}, clientWidth: 400 }
  const mount = () => { for (const slide of p.ui.slides.value) p.ui.holdSlide(p.ui.keyOf(slide), { stage }) }
  props.visible = true
  await flush()
  p.ui.trackRef.value = track
  mount()
  await flush()
  const settle = async () => { await new Promise(r => setTimeout(r, 380)); mount(); await flush() }
  return { ...p, props, stage, track, settle, current: () => p.view().slides().find(slide => slide.current) }
}
const row = (position, x) => `translate3d(calc(${-position} * (100% + 24px) + ${x}px), 0, 0)`

test('a one-finger drag follows the finger without the settle animation or a re-render per move', async () => {
  const h = harness()
  try {
    const p = await open(h)
    assert.equal(p.stage.style.transform, css(0, 0, 1), 'a mounted stage starts from the reset view')
    const atRest = p.renders()
    p.ui.handleTouchStart(touches([300, 100]))
    await flush()
    assert.ok(p.renders() > atRest, 'the render counter tracks the template (gesture start re-renders once)')
    assert.equal(p.current().gesturing, true, 'touch dragging switches the transform transition off')
    assert.equal(p.track.style.transition, 'none', 'on the row as well')

    const before = p.renders()
    p.ui.handleTouchMove(touches([280, 105]))
    p.ui.handleTouchMove(touches([240, 110]))
    p.ui.handleTouchMove(touches([210, 120]))
    await flush()
    assert.equal(p.renders(), before, 'moves never touch reactive render state')
    assert.equal(h.pendingFrames(), 2, 'moves within one frame share a single write each for the row and the picture')
    assert.equal(p.track.style.transform, row(0, 0), 'nothing is written before the frame')
    h.runFrames()
    assert.equal(p.track.style.transform, row(0, -90), 'the frame draws the latest finger position')
    assert.equal(p.stage.style.transform, css(0, 0, 1), 'a sideways drag leaves the height alone')
  } finally { h.stop() }
})

test('a drag with no picture that way gives less and less, and springs back', async () => {
  const h = harness()
  try {
    const p = await open(h)
    const at = dx => {
      p.ui.handleTouchStart(touches([100, 100])); p.ui.handleTouchMove(touches([100 + dx, 100])); h.runFrames()
      const x = +/\+ (-?[\d.]+)px\), 0/.exec(p.track.style.transform)[1]
      p.ui.handleTouchEnd(release(100 + dx, 100))
      assert.equal(p.track.style.transform, row(0, 0))
      assert.equal(p.track.style.transition, '', 'the way back is animated')
      return x
    }
    const short = at(50), long = at(250)
    assert.ok(short > 15 && short < 50 && long > short && long < 125, `${short} then ${long}`)
    assert.equal(p.ui.currentIndex.value, 0)
    p.ui.handleTouchStart(touches([100, 100])); p.ui.handleTouchMove(touches([105, 300])); h.runFrames()
    const lift = +/px, (-?[\d.]+)px/.exec(p.stage.style.transform)[1]
    assert.ok(lift > 10 && lift < 50, 'a vertical drag of a fitted picture hardly moves it: it leads nowhere')
    assert.equal(p.track.style.transform, row(0, 0), 'which never moves the row')
    p.ui.handleTouchEnd(release(105, 300))
    assert.equal(p.stage.style.transform, css(0, 0, 1))
  } finally { h.stop() }
})

test('a page turn keeps both pictures side by side until the row has arrived, whichever way it goes', async () => {
  const h = harness()
  try {
    const p = await open(h, { imageUrls: ['/a.jpg', '/b.jpg', '/c.jpg'], thumbnailUrls: [] })
    const lying = () => Array.from(p.ui.slides.value, slide => slide.position + ':' + slide.index)
    assert.deepEqual(lying(), ['0:0', '1:1'])
    p.ui.handleTouchStart(touches([300, 400])); p.ui.handleTouchMove(touches([200, 400])); p.ui.handleTouchEnd(release(200, 400))
    assert.deepEqual(lying(), ['0:0', '1:1', '2:2'], 'the picture left behind stays while it slides out')
    assert.equal(p.track.style.transform, row(1, 0))
    await p.settle()
    p.ui.nextImage(); await p.settle()
    assert.deepEqual(lying(), ['1:1', '2:2'])
    const dimmed = () => p.view().classed('nav-btn').filter(button => button.props['aria-disabled']).map(button => button.props['aria-label'])
    assert.deepEqual(dimmed(), ['下一张'])
    p.ui.nextImage()
    assert.equal(p.ui.currentIndex.value, 2, 'the button stops at the last picture, as a swipe does')
    assert.deepEqual(lying(), ['1:1', '2:2'], 'and nothing moves')
    p.ui.prevImage()
    assert.deepEqual(dimmed(), [])
    p.ui.prevImage(); p.ui.prevImage()
    assert.equal(p.ui.currentIndex.value, 0)
    assert.deepEqual(dimmed(), ['上一张'])
    assert.deepEqual(p.view().slides().filter(slide => slide.current).map(slide => slide.index), [0])
  } finally { h.stop() }
})

test('a finger that lands while the row is moving takes it over where it is, and a tap lets it arrive', async () => {
  const h = harness()
  try {
    const p = await open(h, { imageUrls: ['/a.jpg', '/b.jpg', '/c.jpg'] })
    p.ui.nextImage()
    p.track.style.transform = row(1, 220)
    p.ui.handleTouchStart(touches([300, 400]))
    assert.equal(p.track.style.transform, row(1, 220), 'caught 220px short of its place')
    p.ui.handleTouchEnd(release(300, 400))
    assert.equal(p.ui.currentIndex.value, 1)
    assert.equal(p.track.style.transform, row(1, 0))
    p.track.style.transform = row(1, 220)
    p.ui.handleTouchStart(touches([300, 400]))
    p.ui.handleTouchMove({ ...touches([230, 400]), timeStamp: 60 })
    h.runFrames()
    assert.equal(p.track.style.transform, row(1, 150))
    p.ui.handleTouchEnd(release(230, 400, 70))
    assert.equal(p.ui.currentIndex.value, 2, 'a second swipe in a row turns the next page')
  } finally { h.stop() }
})

test('releasing an unzoomed drag snaps back and a pending frame cannot overwrite it', async () => {
  const h = harness()
  try {
    const p = await open(h)
    p.ui.handleTouchStart(touches([100, 100]))
    p.ui.handleTouchMove(touches([180, 160]))
    p.ui.handleTouchEnd(touches())
    assert.equal(p.stage.style.transform, css(0, 0, 1), 'release recentres immediately')
    assert.equal(h.pendingFrames(), 0, 'the stale gesture frame was dropped')
    await flush()
    assert.equal(p.current().gesturing, false, 'the recentre animates')
  } finally { h.stop() }
})

test('pinch zooms around the fingers and the remaining finger keeps panning afterwards', async () => {
  const h = harness()
  try {
    const p = await open(h)
    // Container centre is (200, 400); the fingers straddle it.
    p.ui.handleTouchStart(touches([150, 400], [250, 400]))
    p.ui.handleTouchMove(touches([100, 400], [300, 400]))
    h.runFrames()
    assert.equal(p.stage.style.transform, css(0, 0, 2), 'doubling the finger distance doubles the zoom around their midpoint')
    assert.equal(p.ui.scale.value, 1, 'toolbar and overlay sharpness wait until the gesture settles')

    p.ui.handleTouchMove(touches([140, 430], [340, 430]))
    h.runFrames()
    assert.equal(p.stage.style.transform, css(40, 30, 2), 'moving both fingers pans the zoomed picture with them')

    p.ui.handleTouchEnd(touches([340, 430]))
    p.ui.handleTouchMove(touches([360, 440]))
    h.runFrames()
    assert.equal(p.stage.style.transform, css(60, 40, 2), 'the finger left on the screen continues the drag')

    p.ui.handleTouchEnd(touches())
    assert.equal(p.ui.scale.value, 2, 'the settled zoom reaches the toolbar and overlay')
    assert.equal(p.stage.style.transform, css(60, 40, 2), 'a zoomed picture stays where it was released')

    p.ui.zoomOut(); p.ui.zoomOut(); p.ui.zoomOut(); p.ui.zoomOut()
    assert.equal(p.ui.scale.value, 1)
    assert.equal(p.stage.style.transform, css(0, 0, 1), 'zooming back out recentres the picture')
  } finally { h.stop() }
})

test('buttons and wheel stop at the fitted size, and every pinch comes back to it', async () => {
  const h = harness()
  try {
    const p = await open(h)
    p.ui.zoomIn()
    p.ui.zoomOut()
    p.ui.zoomOut()
    assert.equal(p.ui.scale.value, 1)
    assert.ok(p.view().classed('toolbar-btn').find(button => button.props['aria-label'] === '缩小').props['aria-disabled'])
    p.ui.handleWheel({ deltaY: 1, clientX: 80, clientY: 70, preventDefault() {} })
    assert.equal(p.stage.style.transform, css(0, 0, 1))
    p.ui.handleTouchStart(touches([100, 400], [300, 400]))
    p.ui.handleTouchMove(touches([175, 400], [225, 400]))
    h.runFrames()
    assert.equal(p.stage.style.transform, css(0, 0, 0.7), 'it gives a little while the fingers are down')
    p.ui.handleTouchEnd(touches([225, 400]))
    p.ui.handleTouchEnd(release(50, 400))
    assert.equal(p.stage.style.transform, css(0, 0, 1))
    assert.equal(p.ui.scale.value, 1)
    assert.equal(p.ui.currentIndex.value, 0, 'finishing a pinch never turns into a swipe')
  } finally { h.stop() }
})

test('a wheel zooms by the distance it turns, and a sideways scroll leaves the picture alone', async () => {
  const h = harness()
  try {
    const p = await open(h, {})
    const wheel = event => p.ui.handleWheel({ deltaY: 0, clientX: 80, clientY: 70, preventDefault() {}, ...event })
    wheel({ deltaX: 40 })
    assert.equal(p.ui.scale.value, 1)
    for (let i = 0; i < 8; i++) wheel({ deltaY: -3 })
    assert.ok(p.ui.scale.value > 1 && p.ui.scale.value < 1.1, 'a light trackpad stroke zooms a little')
    const before = p.ui.scale.value
    wheel({ deltaY: -100 })
    const notch = p.ui.scale.value / before
    assert.ok(notch > 1.2 && notch < 1.3, 'one notch of a mouse wheel is about a quarter')
    wheel({ deltaY: -4000 })
    assert.ok(p.ui.scale.value / before / notch < 1.3, 'no single event runs to the limit')
  } finally { h.stop() }
})

test('a zoomed picture never leaves the view: it stops at its edges and glides on a little when flicked', async () => {
  const h = harness()
  try {
    const p = await open(h, { imageUrls: ['/a-full.jpg'] })
    for (let i = 0; i < 4; i++) p.ui.zoomIn()
    // Twice 360×400 in a room of 400×700: 160 and 50 to spare each way.
    p.ui.handleTouchStart(touches([100, 100])); p.ui.handleTouchMove(touches([350, 700]))
    p.ui.handleTouchEnd(release(350, 700, 5000))
    assert.equal(p.stage.style.transform, css(160, 50, 2))
    p.ui.handleTouchStart(touches([300, 400]))
    p.ui.handleTouchMove({ ...touches([250, 400]), timeStamp: 50 })
    p.ui.handleTouchEnd(release(200, 400, 100))
    const x = +/translate3d\((-?[\d.]+)px/.exec(p.stage.style.transform)[1]
    assert.ok(x < 60 && x >= -160, `a flick of 100px glides past it: ${x}`)
    p.ui.zoomOut(); p.ui.zoomOut()
    assert.ok(Math.abs(+/translate3d\((-?[\d.]+)px/.exec(p.stage.style.transform)[1]) <= 70, 'zooming out keeps the edges outside')
  } finally { h.stop() }
})

test('a second tap in the same place zooms in there, and another two go back', async () => {
  const h = harness()
  try {
    const p = await openWithPicture(h)
    const tap = (x, y, at) => { p.ui.handleTouchStart({ ...touches([x, y]), timeStamp: at }); p.ui.handleTouchEnd(release(x, y, at + 40)); p.ui.handleContainerClick({ ...click(x, y), timeStamp: at + 40 }) }
    tap(260, 420, 0); tap(100, 300, 200)
    assert.equal(p.ui.scale.value, 1, 'two taps far apart are not one double tap')
    tap(260, 420, 1000); tap(262, 421, 1600)
    assert.equal(p.ui.scale.value, 1, 'nor are two slow ones')
    tap(260, 420, 3000); tap(260, 420, 3200)
    assert.equal(p.ui.scale.value, 2.5)
    assert.equal(p.stage.style.transform, css(-90, -30, 2.5), 'the point tapped stays under the finger')
    tap(260, 420, 4000); tap(260, 420, 4200)
    assert.equal(p.stage.style.transform, css(0, 0, 1))
    assert.ok(!closed(p))
  } finally { h.stop() }
})

test('a long narrow picture zooms to the full width of the view, others as before', async () => {
  const h = harness()
  try {
    const p = await openWithPicture(h)
    const doubleTap = () => { for (const at of [0, 120]) { p.ui.handleTouchStart(touches([200, 400])); p.ui.handleTouchEnd(release(200, 400)); p.ui.handleContainerClick({ ...click(200, 400), timeStamp: 1000 + at }) } }
    doubleTap()
    assert.equal(p.ui.scale.value, 2.5)
    p.ui.resetTransform()
    Object.assign(p.stage, { offsetWidth: 50, offsetHeight: 700 })
    await flush()
    doubleTap()
    assert.equal(p.ui.scale.value, 8, 'fifty pixels wide, four hundred to fill')
    for (let i = 0; i < 40; i++) p.ui.zoomIn()
    assert.equal(p.ui.scale.value, 16)
  } finally { h.stop() }
})

test('a picture that replaces the one in view starts at its fitted size', async () => {
  const h = harness()
  try {
    const p = await open(h)
    for (let i = 0; i < 4; i++) p.ui.zoomIn()
    p.props.imageUrls = ['/a-again.jpg', '/b-full.jpg']
    await flush()
    assert.equal(p.ui.scale.value, 1)
    assert.equal(p.stage.style.transform, css(0, 0, 1))
    // A parent that reads its pictures itself only fills in what was missing.
    p.props.imageUrls = ['', '/b-full.jpg']
    await flush()
    p.ui.zoomIn()
    p.props.imageUrls = ['blob:a', '/b-full.jpg']
    await flush()
    assert.equal(p.ui.scale.value, 1.25)
  } finally { h.stop() }
})

test('a touch swipe selects one adjacent image on release and stops at either end, for every caller', async () => {
  const h = harness()
  try {
    const p = await open(h)
    async function swipe(dx, dy = 0) {
      p.ui.handleTouchStart(touches([200, 400]))
      p.ui.handleTouchMove(touches([200 + dx, 400 + dy]))
      p.ui.handleTouchEnd(release(200 + dx, 400 + dy))
      await flush()
      return p.ui.currentIndex.value
    }
    assert.equal(await swipe(100), 0)
    assert.equal(await swipe(-63), 0)
    assert.equal(await swipe(-80, 120), 0)
    assert.equal(await swipe(-40), 0, 'a slow short drag comes back')
    p.ui.handleTouchStart(touches([200, 400]))
    p.ui.handleTouchMove({ ...touches([60, 400]), timeStamp: 100 })
    p.ui.handleTouchMove({ ...touches([110, 400]), timeStamp: 150 })
    p.ui.handleTouchEnd(release(130, 400, 160))
    assert.equal(p.ui.currentIndex.value, 0, 'one that is on its way back when let go turns nothing')
    p.ui.handleTouchStart(touches([200, 400]))
    p.ui.handleTouchMove(touches([80, 400]))
    p.view().classed('image-preview-overlay')[0].props.onTouchcancel(touches())
    p.ui.handleTouchEnd(release(80, 400))
    assert.equal(p.ui.currentIndex.value, 0)
    assert.equal(await swipe(-64), 1)
    assert.equal(await swipe(-100), 1)
    p.ui.handleTouchStart(touches([200, 400]))
    p.ui.handleTouchMove({ ...touches([215, 400]), timeStamp: 20 })
    p.ui.handleTouchEnd(release(230, 400, 40))
    await flush()
    assert.equal(p.ui.currentIndex.value, 0, 'a quick flick is enough')
    p.ui.nextImage()
    await flush()
    assert.equal(await swipe(100), 0)
  } finally { h.stop() }
})

test('a mouse drag pans a zoomed mistake before an edge swipe selects the next image', async () => {
  const h = harness()
  try {
    const p = await open(h)
    for (let i = 0; i < 4; i++) p.ui.zoomIn()
    const down = { pointerId: 1, pointerType: 'mouse', button: 0, clientX: 300, clientY: 400 }
    const drag = dx => {
      p.ui.handlePointerDown(down)
      p.ui.handlePointerUp({ ...down, clientX: 300 + dx })
    }
    drag(-150)
    assert.equal(p.ui.currentIndex.value, 0)
    assert.equal(p.stage.style.transform, css(-150, 0, 2))
    p.ui.resetTransform()
    for (let i = 0; i < 4; i++) p.ui.zoomIn()
    drag(-400)
    assert.equal(p.ui.currentIndex.value, 0, 'a drag that reaches the edge on its way stops there, however far it goes')
    assert.equal(p.stage.style.transform, css(-160, 0, 2))
    drag(-40)
    assert.equal(p.stage.style.transform, css(-160, 0, 2), 'short overshoot settles at the edge')
    drag(-80)
    await flush()
    assert.equal(p.ui.currentIndex.value, 1)
    assert.equal(p.stage.style.transform, css(0, 0, 1))
  } finally { h.stop() }
})

test('a wide image can pan clear of the side controls before a swipe changes the page', async () => {
  const h = harness()
  try {
    const p = await open(h)
    p.ui.panAreaRef.value = { clientWidth: 240, clientHeight: 700 }
    p.stage.offsetWidth = 240
    for (let i = 0; i < 4; i++) p.ui.zoomIn()
    p.ui.handleTouchStart(touches([300, 400]))
    p.ui.handleTouchEnd(release(180, 400))
    assert.equal(p.ui.currentIndex.value, 0)
    assert.equal(p.stage.style.transform, css(-120, 0, 2))
    p.ui.handleTouchStart(touches([300, 400]))
    p.ui.handleTouchEnd(release(220, 400))
    assert.equal(p.ui.currentIndex.value, 1)
  } finally { h.stop() }
})

test('the pictures beside the current one wait until it has loaded, and an original stays with its picture', async () => {
  const h = harness()
  try {
    const p = await open(h, { originalUrls: ['/a-original.jpg', '/b-original.jpg'] })
    const slide = index => p.view().slides().find(item => item.index === index)
    assert.equal(slide(1).preload, false)
    slide(0).onSettled()
    assert.equal(slide(1).preload, true)
    await p.ui.openOriginal()
    assert.equal(slide(0)['original-src'], '/a-original.jpg')
    slide(0).onOriginal(true)
    assert.equal(p.ui.originalState.value, 'shown')
    p.ui.nextImage()
    assert.equal(p.ui.originalState.value, 'preview', 'the toolbar speaks of the picture in view')
    assert.equal(slide(0)['original-state'], 'shown', 'the one sliding out does not change on the way')
    assert.equal(slide(1)['original-state'], 'preview')
    await p.settle()
    p.ui.prevImage()
    assert.equal(p.ui.originalState.value, 'preview', 'and starts over when it comes back')
  } finally { h.stop() }
})

test('nothing re-blurs the backdrop behind or above a moving picture', () => {
  for (const file of [previewFile, editorFile]) {
    const style = fs.readFileSync(file, 'utf8').split('<style')[1]
    assert.doesNotMatch(style, /backdrop-filter/, `${path.basename(file)} keeps controls and backdrops unblurred`)
  }
})

// The picture is displayed in the box (20, 200)–(380, 600) of a 400×800 container.
async function openWithPicture(h, extra) {
  const p = await open(h, extra)
  p.stage.querySelectorAll = () => [{ getBoundingClientRect: () => ({ left: 20, top: 200, right: 380, bottom: 600, width: 360, height: 400 }) }]
  return p
}
const closed = p => p.emitted.some(([name, value]) => name === 'update:visible' && value === false)
const click = (clientX, clientY) => ({ clientX, clientY, timeStamp: 0 })
const mouse = (clientX, clientY, timeStamp = 0) => ({ pointerId: 1, pointerType: 'mouse', button: 0, clientX, clientY, timeStamp, preventDefault: () => {} })

test('a tap on the dark area around the picture closes the preview, a tap on the picture does not', async () => {
  const h = harness()
  try {
    const p = await openWithPicture(h)
    p.ui.handleTouchStart(touches([200, 400]))
    p.ui.handleTouchEnd(release(200, 400))
    p.ui.handleContainerClick(click(200, 400))
    p.ui.handleTouchStart(touches([375, 605]))
    p.ui.handleTouchEnd(release(375, 605))
    p.ui.handleContainerClick(click(375, 605))
    assert.ok(!closed(p), 'taps on the picture, or just past its edge, keep it open')

    p.ui.handleTouchStart(touches([200, 700]))
    p.ui.handleTouchMove(touches([204, 703]))
    p.ui.handleTouchEnd(release(204, 703))
    p.ui.handleContainerClick(click(204, 703))
    assert.ok(closed(p), 'a tap below the picture closes it, even with a little finger jitter')
  } finally { h.stop() }
})

test('a tap that catches a moving row only stops it, and a near miss of a narrow picture is not the dark area', async () => {
  const h = harness()
  try {
    const p = await openWithPicture(h)
    const press = (x, y) => { p.ui.handleTouchStart(touches([x, y])); p.ui.handleTouchEnd(release(x, y)); p.ui.handleContainerClick(click(x, y)) }
    p.ui.nextImage()
    p.track.style.transform = row(1, 300)
    press(20, 700)
    assert.ok(!closed(p), 'the row was still on its way')
    assert.equal(p.ui.currentIndex.value, 1)
    await p.settle()
    press(20, 700)
    assert.ok(closed(p), 'at rest the same tap closes')
  } finally { h.stop() }
})

test('a swipe may set off from the pager or the toolbar, and a press there is left to the button', async () => {
  const h = harness()
  try {
    const p = await open(h)
    const target = { closest: () => ({}) }
    let prevented = 0
    const from = (...points) => ({ ...touches(...points), target, preventDefault: () => prevented++ })
    p.ui.handleTouchStart(from([200, 780]))
    p.ui.handleTouchMove(from([203, 781]))
    assert.equal(p.ui.isGesturing.value, false)
    assert.equal(prevented, 0, 'the browser still turns it into a click')
    p.ui.handleTouchMove(from([100, 780]))
    h.runFrames()
    assert.equal(p.track.style.transform, row(0, -100))
    assert.equal(prevented, 1)
    p.ui.handleTouchEnd(release(100, 780))
    await flush()
    assert.equal(p.ui.currentIndex.value, 1)
  } finally { h.stop() }
})

test('a phone that is turned keeps the zoomed part in the middle', async () => {
  const h = harness()
  try {
    const p = await open(h, { imageUrls: ['/a-full.jpg'] })
    for (let i = 0; i < 8; i++) p.ui.zoomIn()
    p.ui.handleTouchStart(touches([100, 100])); p.ui.handleTouchMove(touches([200, 200])); p.ui.handleTouchEnd(release(200, 200, 5000))
    assert.equal(p.stage.style.transform, css(100, 100, 3))
    p.stage.offsetWidth = 270; p.stage.offsetHeight = 300
    h.keyListeners.filter(l => l.type === 'resize').forEach(l => l.fn())
    assert.equal(p.stage.style.transform, css(75, 75, 3))
  } finally { h.stop() }
})

test('pinching, panning, swiping and long presses never close the preview', async () => {
  const h = harness()
  try {
    const p = await openWithPicture(h)
    // Pinch whose fingers end up over the dark area; browsers may still deliver a click.
    p.ui.handleTouchStart(touches([200, 400], [210, 410]))
    p.ui.handleTouchEnd(touches([210, 410]))
    p.ui.handleTouchEnd(release(210, 410))
    p.ui.handleContainerClick(click(210, 410))
    // The first finger stays put over the dark area while the second one spreads, then both lift.
    p.ui.handleTouchStart(touches([200, 700]))
    p.ui.handleTouchStart(touches([200, 700], [260, 700]))
    p.ui.handleTouchMove(touches([200, 700], [360, 700]))
    p.ui.handleTouchEnd(touches([200, 700]))
    p.ui.handleTouchEnd(release(200, 700))
    p.ui.handleContainerClick(click(200, 700))
    assert.ok(!closed(p), 'a second finger turns the whole touch sequence into a pinch')

    p.ui.handleTouchStart(touches([200, 700]))
    p.ui.handleTouchMove(touches([200, 300]))
    p.ui.handleTouchMove(touches([200, 703]))
    p.ui.handleTouchEnd(release(200, 703))
    p.ui.handleContainerClick(click(200, 703))
    assert.ok(!closed(p), 'a pan never counts as a tap, even when it returns near where it started')

    p.ui.handleTouchStart(touches([200, 700]))
    p.ui.handleTouchEnd(release(200, 700, 800))
    p.ui.handleContainerClick(click(200, 700))
    p.ui.handleTouchStart(touches([200, 700]))
    p.view().classed('image-preview-overlay')[0].props.onTouchcancel(touches())
    p.ui.handleContainerClick(click(200, 700))
    p.ui.handleContainerClick(click(200, 700))
    assert.ok(!closed(p), 'long presses, cancelled touches and clicks without a press keep it open')
  } finally { h.stop() }
})

test('a mouse click outside the picture closes the preview, a mouse drag released there does not', async () => {
  const h = harness()
  try {
    const p = await openWithPicture(h)
    p.ui.handlePointerDown(mouse(200, 700))
    p.ui.handlePointerMove(mouse(200, 300))
    p.ui.handlePointerMove(mouse(202, 702))
    p.ui.handlePointerUp(mouse(202, 702))
    p.ui.handleContainerClick(click(202, 702))
    assert.ok(!closed(p), 'dragging the picture and releasing over the dark area keeps it open')
    p.ui.handlePointerDown(mouse(10, 100, 0))
    p.ui.handlePointerUp(mouse(10, 100, 2000))
    p.ui.handleContainerClick(click(10, 100))
    assert.ok(closed(p), 'a click on the dark area closes it, however long the button was held')
  } finally { h.stop() }
})

test('Esc closes only the picture: the key never reaches the drawer or dialog underneath', async () => {
  const h = harness()
  try {
    const p = await open(h)
    const listeners = () => h.keyListeners.filter(l => l.type === 'keydown')
    assert.equal(listeners().length, 1)
    assert.equal(listeners()[0].capture, true, 'caught on window in the capture phase, before document listeners such as BaseDrawer')
    const key = (name, extra) => { const e = { key: name, target: null, ...extra, prevented: false, stopped: false, preventDefault() { this.prevented = true }, stopImmediatePropagation() { this.stopped = true } }; listeners().forEach(l => l.fn(e)); return e }
    assert.equal(key('PageDown').stopped, false, 'other keys pass through')
    assert.equal(key('ArrowRight', { altKey: true }).stopped, false, 'so do browser shortcuts')
    assert.equal(key('ArrowRight').stopped, true)
    assert.equal(p.ui.currentIndex.value, 1, 'an arrow key turns the page')
    key('ArrowLeft')
    assert.equal(p.ui.currentIndex.value, 0)
    key('End'); assert.equal(p.ui.currentIndex.value, 1)
    key('Home'); assert.equal(p.ui.currentIndex.value, 0)
    assert.equal(key('ArrowDown').stopped, false, 'nothing to look around at the fitted size')
    key('+', { shiftKey: true }); key('+'); key('-')
    assert.equal(p.ui.scale.value, 1.25)
    // Enlarged, the arrows look around it, and turn the page once its edge is in view.
    for (let i = 0; i < 3; i++) key('+')
    key('ArrowDown'); assert.match(p.stage.style.transform, /^translate3d\(0px, -50px/)
    key('ArrowRight'); key('ArrowRight'); assert.match(p.stage.style.transform, /^translate3d\(-160px, -50px/)
    assert.equal(p.ui.currentIndex.value, 0)
    key('ArrowRight'); assert.equal(p.ui.currentIndex.value, 1)
    key('Home'); key('+')
    key('0'); assert.equal(p.ui.scale.value, 1)
    assert.deepEqual(p.emitted.filter(([name]) => name === 'update:visible'), [])
    const esc = key('Escape')
    assert.equal(esc.stopped, true)
    assert.equal(esc.prevented, true, 'a modal dialog underneath does not cancel either')
    assert.deepEqual(p.emitted.filter(([name]) => name === 'update:visible'), [['update:visible', false]])
    p.props.visible = false
    await flush()
    assert.equal(listeners().length, 0, 'a closed preview stops listening, so Esc reaches the drawer again')
    const inline = await open(h, { inline: true })
    assert.equal(key('Escape').stopped, false, 'an inline preview leaves Esc to its page')
    key('ArrowRight')
    assert.equal(inline.ui.currentIndex.value, 1, 'but still turns pages')
    inline.props.visible = false
  } finally { h.stop() }
})
