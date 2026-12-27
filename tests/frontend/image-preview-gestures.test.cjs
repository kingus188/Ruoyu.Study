// Full-size image preview gestures on phones: a one-finger drag follows the finger without the
// settle animation, moves are drawn straight onto one transformed stage at most once per frame
// (no component re-render per touch event), pinch zooms around the fingers and hands over to the
// remaining finger, a deliberate tap on the dark area around the picture closes the preview while
// taps on the picture, drags, pinches and long presses never do, and nothing blurs the backdrop
// behind or above the moving picture.
// Executes the real shared ImagePreview.vue and useFrameTransform.ts with real Vue refs; only the
// modal manager, the stage/container elements and animation frames are replaced.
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
  const context = vm.createContext({ console, Math, JSON, Promise, Map, Set, setTimeout, clearTimeout,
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
      if (name === '@shared/components/common/MistakeImage.vue') return { __esModule: true, default: { name: 'MistakeImage' } }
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
  return { classed: cls => nodes.filter(x => classes(x).includes(cls)), classes }
}
const touches = (...points) => ({ touches: points.map(([clientX, clientY]) => ({ clientX, clientY })), changedTouches: [], preventDefault: () => {}, timeStamp: 0 })
const release = (clientX, clientY, timeStamp = 100) => ({ touches: [], changedTouches: [{ clientX, clientY }], timeStamp })
const css = (x, y, scale) => `translate3d(${x}px, ${y}px, 0) scale(${scale})`

async function open(h, extra = {}) {
  const props = vue.reactive({ visible: false, imageUrls: ['/a-full.jpg', '/b-full.jpg'], thumbnailUrls: ['/a-thumb.jpg', '/b-thumb.jpg'], initialIndex: 0, ...extra })
  const p = h.preview(props)
  const stage = { style: {}, offsetWidth: 360 }
  p.ui.imageContainerRef.value = { clientWidth: 400, setPointerCapture: () => {}, getBoundingClientRect: () => ({ left: 0, top: 0, width: 400, height: 800 }) }
  props.visible = true
  await flush()
  p.ui.stageRef.value = stage
  await flush()
  p.ui.handleImageLoad()
  await flush()
  return { ...p, props, stage }
}

test('a one-finger drag follows the finger without the settle animation or a re-render per move', async () => {
  const h = harness()
  try {
    const p = await open(h)
    assert.equal(p.stage.style.transform, css(0, 0, 1), 'a mounted stage starts from the reset view')
    const atRest = p.renders()
    p.ui.handleTouchStart(touches([100, 100]))
    await flush()
    assert.ok(p.renders() > atRest, 'the render counter tracks the template (gesture start re-renders once)')
    const stage = p.view().classed('preview-stage')[0]
    assert.ok(p.view().classes(stage).includes('is-gesturing'), 'touch dragging switches the transform transition off')

    const before = p.renders()
    p.ui.handleTouchMove(touches([130, 150]))
    p.ui.handleTouchMove(touches([160, 190]))
    p.ui.handleTouchMove(touches([170, 200]))
    await flush()
    assert.equal(p.renders(), before, 'moves never touch reactive render state')
    assert.equal(h.pendingFrames(), 1, 'moves within one frame share a single write')
    assert.equal(p.stage.style.transform, css(0, 0, 1), 'nothing is written before the frame')
    h.runFrames()
    assert.equal(p.stage.style.transform, css(70, 100, 1), 'the frame draws the latest finger position')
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
    const stage = p.view().classed('preview-stage')[0]
    assert.ok(!p.view().classes(stage).includes('is-gesturing'), 'the recentre animates')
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

    p.ui.handleTouchMove(touches([140, 450], [340, 450]))
    h.runFrames()
    assert.equal(p.stage.style.transform, css(40, 50, 2), 'moving both fingers pans the zoomed picture with them')

    p.ui.handleTouchEnd(touches([340, 450]))
    p.ui.handleTouchMove(touches([360, 480]))
    h.runFrames()
    assert.equal(p.stage.style.transform, css(60, 80, 2), 'the finger left on the screen continues the drag')

    p.ui.handleTouchEnd(touches())
    assert.equal(p.ui.scale.value, 2, 'the settled zoom reaches the toolbar and overlay')
    assert.equal(p.stage.style.transform, css(60, 80, 2), 'a zoomed picture stays where it was released')

    p.ui.zoomOut(); p.ui.zoomOut(); p.ui.zoomOut(); p.ui.zoomOut()
    assert.equal(p.ui.scale.value, 1)
    assert.equal(p.stage.style.transform, css(0, 0, 1), 'zooming back out recentres the picture')
  } finally { h.stop() }
})

test('mistake previews stop at the fitted size for buttons, wheel and pinch', async () => {
  const h = harness()
  try {
    const p = await open(h, { galleryGestures: true })
    p.ui.zoomIn()
    p.ui.zoomOut()
    p.ui.zoomOut()
    assert.equal(p.ui.scale.value, 1)
    assert.ok(p.view().classed('toolbar-btn').find(button => button.props['aria-label'] === '缩小').props.disabled)
    p.ui.handleWheel({ deltaY: 1, clientX: 80, clientY: 70, preventDefault() {} })
    assert.equal(p.stage.style.transform, css(0, 0, 1))
    p.ui.handleTouchStart(touches([100, 400], [300, 400]))
    p.ui.handleTouchMove(touches([175, 400], [225, 400]))
    h.runFrames()
    assert.equal(p.stage.style.transform, css(0, 0, 1))
    p.ui.handleTouchEnd(touches([225, 400]))
    p.ui.handleTouchEnd(release(50, 400))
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

test('a touch swipe selects one adjacent image on release and stops at either end', async () => {
  const h = harness()
  try {
    const p = await open(h, { galleryGestures: true })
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
    p.ui.handleTouchStart(touches([200, 400]))
    p.ui.handleTouchMove(touches([80, 400]))
    p.view().classed('preview-image-container')[0].props.onTouchcancel(touches())
    p.ui.handleTouchEnd(release(80, 400))
    assert.equal(p.ui.currentIndex.value, 0)
    assert.equal(await swipe(-64), 1)
    assert.equal(await swipe(-100), 1)
    assert.equal(await swipe(100), 0)
  } finally { h.stop() }
})

test('a mouse drag pans a zoomed mistake before an edge swipe selects the next image', async () => {
  const h = harness()
  try {
    const p = await open(h, { galleryGestures: true })
    for (let i = 0; i < 4; i++) p.ui.zoomIn()
    const down = { pointerId: 1, pointerType: 'mouse', button: 0, clientX: 300, clientY: 400 }
    const drag = dx => {
      p.ui.handlePointerDown(down)
      p.ui.handlePointerUp({ ...down, clientX: 300 + dx })
    }
    drag(-150)
    assert.equal(p.ui.currentIndex.value, 0)
    assert.equal(p.stage.style.transform, css(-150, 0, 2))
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
    const p = await open(h, { galleryGestures: true })
    p.ui.panAreaRef.value = { clientWidth: 240 }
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

test('the blurred placeholder leaves the preview once the full image has loaded', async () => {
  const h = harness()
  try {
    const props = vue.reactive({ visible: true, imageUrls: ['/a-full.jpg'], thumbnailUrls: ['/a-thumb.jpg'], initialIndex: 0 })
    const p = h.preview(props)
    assert.equal(p.view().classed('preview-image-thumb').length, 1, 'the placeholder shows while the full image loads')
    p.ui.handleImageLoad()
    await flush()
    assert.equal(p.view().classed('preview-image-thumb').length, 0, 'its blur filter is no longer composited during gestures')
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
const click = (clientX, clientY) => ({ clientX, clientY })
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

test('pinching, panning, swiping and long presses never close the preview', async () => {
  const h = harness()
  try {
    const p = await openWithPicture(h, { galleryGestures: true })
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
    p.view().classed('preview-image-container')[0].props.onTouchcancel(touches())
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
    const key = (name) => { const e = { key: name, prevented: false, stopped: false, preventDefault() { this.prevented = true }, stopImmediatePropagation() { this.stopped = true } }; listeners().forEach(l => l.fn(e)); return e }
    const other = key('ArrowRight')
    assert.equal(other.stopped, false, 'other keys pass through')
    assert.deepEqual(p.emitted.filter(([name]) => name === 'update:visible'), [])
    const esc = key('Escape')
    assert.equal(esc.stopped, true)
    assert.equal(esc.prevented, true, 'a modal dialog underneath does not cancel either')
    assert.deepEqual(p.emitted.filter(([name]) => name === 'update:visible'), [['update:visible', false]])
    p.props.visible = false
    await flush()
    assert.equal(listeners().length, 0, 'a closed preview stops listening, so Esc reaches the drawer again')
    const inline = await open(h, { inline: true })
    assert.equal(listeners().length, 0, 'an inline preview leaves Esc to its page')
    inline.props.visible = false
  } finally { h.stop() }
})
