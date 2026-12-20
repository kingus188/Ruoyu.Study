// Teacher annotation editor: annotations save automatically after every grading
// action. The header reports saving through a passive status instead of a manual
// save button, and closing or switching pictures no longer asks whether to
// discard unsaved edits — a failed automatic save is retried before leaving and
// only proceeds once it succeeds. Executes the real ImageAnnotationEditor.vue
// with real Vue refs; only network, storage, lifecycle registration, the toast
// channel, canvas and image APIs are replaced.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/teacher_portal/frontend')
const req = createRequire(path.join(frontend, 'package.json'))
const ts = req('typescript')
const vue = req('vue')
const { parse, compileScript, compileTemplate } = req('@vue/compiler-sfc')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')
const sourceImagePath = 'uploads/homework/hw-1/student-a/a.jpg'
const json = data => new Response(JSON.stringify(data))
const settle = async () => { for (let i = 0; i < 8; i++) { await new Promise(r => setImmediate(r)); await vue.nextTick() } }
const token = `e30.${Buffer.from(JSON.stringify({ sub: 'fixture-teacher', exp: 4102444800 })).toString('base64url')}.fixture`
const loginData = { success: true, accessToken: token, refreshToken: 'fixture-refresh', isTeacher: true, hasStudent: true, students: [], userInfo: { userId: 'fixture-teacher', authMethod: 'Password', subjects: [2] } }

function harness() {
  const storage = new Map(), cache = new Map(), posts = [], toasts = [], emitted = [], heldPosts = []
  let confirmCalls = 0, annotationFails = false, holdPosts = false
  class FakeURL extends URL {}
  FakeURL.createObjectURL = () => 'blob:fixture'
  FakeURL.revokeObjectURL = () => {}
  class FakeImage { decode() { return Promise.resolve() } }
  const ctxStub = new Proxy({}, { get: (target, prop) => (prop === 'canvas' ? {} : () => ctxStub), set: () => true })
  // Vue refs deep-proxy plain objects (toReactive), which would break the editor's
  // `event.target !== canvasRef.value` guard; a real DOM element is tagged and left
  // raw, so the fake canvas carries the same Symbol.toStringTag.
  class FakeCanvas {
    get [Symbol.toStringTag]() { return 'HTMLCanvasElement' }
    constructor() { this.width = 400; this.height = 200 }
    getContext() { return ctxStub }
    getBoundingClientRect() { return { left: 0, top: 0, width: 400, height: 200 } }
  }
  const canvas = new FakeCanvas()
  const scope = vue.effectScope()
  const context = vm.createContext({ Response, Headers, FormData, AbortController, DOMException, Error, URLSearchParams, URL: FakeURL, Image: FakeImage, atob, btoa, Promise, Uint8Array,
    crypto: { randomUUID: () => `uuid-${Math.random()}` },
    console: { log: () => {}, warn: () => {}, error: console.error },
    setTimeout: (fn, ms = 0) => (ms <= 250 ? setImmediate(fn) : 0), clearTimeout: () => {},
    setInterval: () => 0, clearInterval: () => {},
    requestAnimationFrame: fn => setImmediate(fn), cancelAnimationFrame: id => clearImmediate(id),
    window: { innerHeight: 844, location: { search: '', href: 'http://fixture/teacher/' }, addEventListener: () => {}, removeEventListener: () => {},
      confirm: () => { confirmCalls++; return false } },
    document: { addEventListener: () => {}, removeEventListener: () => {} }, navigator: {},
    localStorage: { getItem: k => storage.get(k) ?? null, setItem: (k, v) => storage.set(k, String(v)), removeItem: k => storage.delete(k) },
    fetch: async (url, options = {}) => {
      url = String(url)
      if (url.endsWith('/annotations')) {
        const body = JSON.parse(options.body)
        posts.push(body)
        const answer = () => annotationFails
          ? json({ success: false, message: '保存批注失败' })
          : json({ success: true, data: { id: 'an-1', sourceImagePath, editToken: `token-${posts.length}`, documentJson: body.documentJson, updatedAt: '2026-11-08T09:00:00Z' } })
        return holdPosts ? new Promise(resolve => heldPosts.push(() => resolve(answer()))) : answer()
      }
      if (url.includes('annotation-source')) return new Response('fixture-image-bytes')
      return json(loginData)
    },
  })
  const module = base => fs.existsSync(base + '.ts') ? base + '.ts' : path.join(base, 'index.ts')
  function load(filename, source = fs.readFileSync(filename, 'utf8')) {
    if (cache.has(filename)) return cache.get(filename)
    const exports = {}; cache.set(filename, exports)
    const code = ts.transpileModule(source.replaceAll('import.meta.env.BASE_URL', '"/teacher/"'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    const resolve = name => {
      if (name === 'vue') return { ...vue, provide: () => {}, onMounted: () => {}, onUnmounted: fn => vue.onScopeDispose(fn), onBeforeUnmount: () => {} }
      if (name === '@shared/composables/useToast') return { useToast: () => ({ showToast: (...args) => toasts.push(args) }) }
      if (name.endsWith('.vue')) return { __esModule: true, default: { name, render: () => null } }
      if (name.startsWith('@shared/')) return load(module(path.join(shared, name.slice(8))))
      if (name.startsWith('@/')) return load(module(path.join(frontend, 'src', name.slice(2))))
      if (name.startsWith('.')) return load(module(path.resolve(path.dirname(filename), name)))
      throw new Error(`Unexpected import ${name}`)
    }
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(resolve, exports)
    return exports
  }
  const authModule = load(path.join(frontend, 'src/composables/useAuth.ts'))
  const auth = authModule.useAuth()
  authModule.useAuth = () => auth
  function editor(props) {
    const { saveHomeworkAnnotation } = load(path.join(frontend, 'src/composables/useHomework.ts')).useHomework()
    props.pageKey = props.sourceImagePath
    props.loadPage = async () => ({ image: new Blob() })
    props.savePage = async (documentJson, token) => {
      const result = await saveHomeworkAnnotation(props.homeworkId, props.sourceImagePath, documentJson, token)
      if (!result.success) throw new Error(result.message)
      return result.data.editToken
    }
    const filename = path.join(frontend, 'src/components/ImageAnnotationEditor.vue')
    const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
    const script = compileScript(descriptor, { id: 'annotation-editor' })
    const template = compileTemplate({ source: descriptor.template.content, filename, id: 'annotation-editor', compilerOptions: { bindingMetadata: script.bindings } })
    assert.deepEqual(template.errors, [])
    const ui = scope.run(() => load(filename + '.script', script.content).default.setup(vue.reactive(props), { expose: () => {}, emit: (...args) => emitted.push(args) }))
    const render = load(filename + '.render', template.code).render
    return { ui, render: () => rendered(() => render({ $slots: {} }, [], props, vue.proxyRefs(ui), {}, {})) }
  }
  const pointer = (pointerId, clientX, clientY) => ({ pointerType: 'mouse', button: 0, target: canvas, pointerId, clientX, clientY })
  const drawCheck = (ed, pointerId, clientX, clientY) => { ed.ui.activateTool('check'); ed.ui.pointerDown(pointer(pointerId, clientX, clientY)) }
  return { auth, posts, toasts, emitted, confirmCalls: () => confirmCalls, canvas, stop: () => scope.stop(), editor, drawCheck,
    setAnnotationFailure: value => { annotationFails = value },
    hold: () => { holdPosts = true }, release: () => { holdPosts = false; heldPosts.splice(0).forEach(resolve => resolve()) },
    login: () => auth.login({ method: 'password', username: 'fixture', password: 'fictional-login' }) }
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
  const classed = cls => nodes.filter(x => typeof x?.props?.class === 'string' && x.props.class.split(' ').includes(cls))
  return { nodes, classed, text: nodes.filter(x => typeof x === 'string').join(' ') }
}
const textOf = node => collect(node).filter(x => typeof x === 'string').map(x => x.trim()).filter(Boolean).join(' ')
const makeEditor = h => {
  const ed = h.editor({ visible: true, homeworkId: 'hw-1', sourceImagePath, thumbnailUrl: '', annotation: null, imageIndex: 0, imageCount: 2 })
  ed.ui.canvasRef.value = h.canvas
  return ed
}

test('the editor header reports automatic saving instead of a save button', async () => {
  const h = harness()
  try {
    await h.login()
    const ed = makeEditor(h)
    await settle()
    const view = ed.render()
    assert.equal(view.classed('save').length, 0, 'no manual save button remains')
    const status = view.classed('save-status')[0]
    assert.ok(status, 'a passive save status replaces the button')
    assert.match(textOf(status), /^自动保存$/)
    assert.equal(view.classed('close').length, 1)
    assert.equal(view.classed('icon-button').length, 7, 'pan, select, pen, check, text, undo and delete remain alongside the shared close button')
  } finally { h.stop() }
})

test('each grading action saves automatically without a manual save', async () => {
  const h = harness()
  try {
    await h.login()
    const ed = makeEditor(h)
    await settle()
    h.drawCheck(ed, 1, 80, 60)
    await settle()
    assert.equal(h.posts.length, 1, 'the check mark is posted immediately')
    assert.equal(h.posts[0].sourceImagePath, sourceImagePath)
    assert.equal(h.posts[0].baseEditToken, undefined)
    const document = JSON.parse(h.posts[0].documentJson)
    assert.equal(document.marks.length, 1)
    assert.equal(document.marks[0].type, 'check')
    assert.equal(ed.ui.hasUnsavedChanges.value, false)
    assert.equal(ed.ui.baseEditToken.value, 'token-1')
    assert.match(textOf(ed.render().classed('save-status')[0]), /已自动保存/)
    assert.equal(h.toasts.length, 0, 'successful automatic saves stay silent')
  } finally { h.stop() }
})

test('a captured pen stroke stays on the page when dragged outside the image', async () => {
  const h = harness()
  try {
    await h.login()
    const ed = makeEditor(h)
    await settle()
    const point = (clientX, clientY) => ({ target: h.canvas, pointerId: 1, clientX, clientY })
    ed.ui.activateTool('pen')
    ed.ui.pointerDown(point(200, 100))
    ed.ui.pointerMove(point(-60, 300))
    ed.ui.pointerUp(point(-60, 300))
    await settle()
    const mark = JSON.parse(h.posts[0].documentJson).marks[0]
    assert.deepEqual(mark.points, [{ x: .5, y: .5 }, { x: 0, y: 1 }])
  } finally { h.stop() }
})

test('undo during a pending write persists the restored empty document', async () => {
  const h = harness()
  try {
    await h.login()
    const ed = makeEditor(h)
    await settle()
    h.hold()
    h.drawCheck(ed, 1, 80, 60)
    await settle()
    ed.ui.undo()
    h.release()
    await settle()
    assert.equal(h.posts.length, 2)
    assert.equal(h.posts[1].baseEditToken, 'token-1')
    assert.deepEqual(JSON.parse(h.posts[1].documentJson).marks, [])
  } finally { h.stop() }
})

test('a mark drawn while a save is in flight triggers a follow-up save', async () => {
  const h = harness()
  try {
    await h.login()
    const ed = makeEditor(h)
    await settle()
    h.hold()
    h.drawCheck(ed, 1, 80, 60)
    await settle()
    assert.equal(h.posts.length, 1)
    assert.equal(ed.ui.saving.value, true, 'the first save is still in flight')
    h.drawCheck(ed, 2, 120, 90)
    await settle()
    assert.equal(ed.ui.saving.value, true)
    h.release()
    await settle()
    assert.equal(h.posts.length, 2, 'the in-flight save is followed by another one')
    assert.equal(JSON.parse(h.posts[0].documentJson).marks.length, 1)
    assert.equal(JSON.parse(h.posts[1].documentJson).marks.length, 2, 'the follow-up save carries both marks')
    assert.equal(h.posts[1].baseEditToken, 'token-1', 'the follow-up save builds on the acknowledged edit token')
    assert.equal(ed.ui.hasUnsavedChanges.value, false)
  } finally { h.stop() }
})

test('undo automatically persists the restored document', async () => {
  const h = harness()
  try {
    await h.login()
    const ed = makeEditor(h)
    await settle()
    h.drawCheck(ed, 1, 80, 60)
    await settle()
    assert.equal(h.posts.length, 1)
    ed.ui.undo()
    await settle()
    assert.equal(h.posts.length, 2, 'undoing a saved mark saves again automatically')
    assert.equal(JSON.parse(h.posts[1].documentJson).marks.length, 0)
    assert.equal(ed.ui.hasUnsavedChanges.value, false)
  } finally { h.stop() }
})

test('switching pictures proceeds immediately once everything is saved', async () => {
  const h = harness()
  try {
    await h.login()
    const ed = makeEditor(h)
    await settle()
    h.drawCheck(ed, 1, 80, 60)
    await settle()
    ed.ui.navigateBy(1)
    await settle()
    assert.deepEqual(h.emitted.find(([name]) => name === 'navigate'), ['navigate', 1], 'navigation is not blocked by a saved picture')
    assert.equal(h.confirmCalls(), 0, 'no discard confirmation is shown')
  } finally { h.stop() }
})

test('a failed automatic save is retried before closing instead of asking to discard', async () => {
  const h = harness()
  try {
    await h.login()
    const ed = makeEditor(h)
    await settle()
    h.setAnnotationFailure(true)
    h.drawCheck(ed, 1, 80, 60)
    await settle()
    assert.equal(ed.ui.hasUnsavedChanges.value, true, 'the failed save keeps the mark pending')
    assert.match(textOf(ed.render().classed('save-status')[0]), /未保存/)
    assert.equal(h.toasts.length, 1, 'the failure is reported once')

    ed.ui.requestClose()
    await settle()
    assert.equal(h.emitted.filter(([name]) => name === 'close').length, 0, 'closing waits for the retried save')

    h.setAnnotationFailure(false)
    ed.ui.requestClose()
    await settle()
    assert.deepEqual(h.emitted.find(([name]) => name === 'close'), ['close'], 'closing proceeds once the retry succeeds')
    assert.equal(h.confirmCalls(), 0, 'no discard confirmation is ever shown')
  } finally { h.stop() }
})

test('pan and pinch draw the surface once per frame and report the zoom when the gesture settles', async () => {
  const h = harness()
  try {
    await h.login()
    const ed = makeEditor(h)
    await settle()
    const surface = { style: {} }
    ed.ui.surfaceRef.value = surface
    ed.ui.shellRef.value = { getBoundingClientRect: () => ({ left: 0, top: 0, width: 400, height: 200 }), setPointerCapture: () => {}, hasPointerCapture: () => true, releasePointerCapture: () => {} }
    await settle()
    assert.equal(surface.style.transform, 'translate3d(0px, 0px, 0) scale(1)', 'a mounted surface starts from the reset view')
    const touch = (pointerId, clientX, clientY) => ({ pointerType: 'touch', button: 0, target: h.canvas, pointerId, clientX, clientY, type: 'pointerup' })
    ed.ui.activateTool('pan')

    // Shell centre is (200, 100); the fingers straddle it, then spread to twice the distance.
    ed.ui.pointerDown(touch(1, 100, 100))
    ed.ui.pointerDown(touch(2, 300, 100))
    ed.ui.pointerMove(touch(2, 500, 100))
    assert.equal(surface.style.transform, 'translate3d(0px, 0px, 0) scale(1)', 'moves wait for the next frame')
    await settle()
    assert.equal(surface.style.transform, 'translate3d(100px, 0px, 0) scale(2)', 'the pinch zooms around the moving midpoint')
    assert.equal(ed.ui.zoom.value, 1, 'zoom controls update when the gesture settles, not per move')

    ed.ui.pointerUp(touch(2, 500, 100))
    ed.ui.pointerMove(touch(1, 130, 120))
    await settle()
    assert.equal(surface.style.transform, 'translate3d(130px, 20px, 0) scale(2)', 'the remaining finger keeps panning')
    ed.ui.pointerUp(touch(1, 130, 120))
    assert.equal(ed.ui.zoom.value, 2)
    assert.equal(surface.style.transform, 'translate3d(130px, 20px, 0) scale(2)')

    ed.ui.resetViewport()
    assert.equal(ed.ui.zoom.value, 1)
    assert.equal(surface.style.transform, 'translate3d(0px, 0px, 0) scale(1)', 'reset recentres at once')
  } finally { h.stop() }
})
