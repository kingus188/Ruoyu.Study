// The 待组卷 composer (shared PracticeDraft) and its preview, where the layout is adjusted beside the page.
// Mounts the real SFC with a minimal renderer and a controllable timer and service, and checks that a
// regeneration is announced (old page kept, dimmed, with a status chip and a footer line), that a failure is
// shown with a retry, that an out-of-range width is reported beside its field, and that the preview dialog
// keeps the current page while the next one loads and reuses pages it already has.
// PracticeDialog and the other children are stubs; practice.ts and PracticeLayout are real. The full click-through flow lives in
// mistake-repractice.test.cjs (needs Playwright).
const { test } = require('node:test')
const { emptyStateModule } = require('./empty-state-fixture.cjs')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')

const root = path.resolve(__dirname, '../..')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')
const req = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const vue = req('vue')
const ts = req('typescript')
const compiler = req('@vue/compiler-sfc')
const practiceDir = path.join(shared, 'components/practice')

const transpile = source =>
  ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText

function createClock() {
  let next = 1
  const timers = new Map()
  const clock = {
    now: 1e12,
    setTimeout: (fn, ms) => { timers.set(next, { fn, ms }); return next++ },
    clearTimeout: id => { timers.delete(id) },
    pending: () => [...timers.values()].map(t => t.ms),
    run() {
      const due = [...timers.entries()]
      timers.clear()
      due.forEach(([, t]) => t.fn())
    },
  }
  return clock
}

const compiled = {}
function compile(name) {
  if (compiled[name]) return compiled[name]
  const filename = path.join(practiceDir, name)
  const { descriptor } = compiler.parse(fs.readFileSync(filename, 'utf8'), { filename })
  compiler.registerTS(() => ts)
  const files = { fileExists: file => fs.existsSync(file), readFile: file => fs.readFileSync(file, 'utf8') }
  return compiled[name] = transpile(compiler.compileScript(descriptor, { id: name, inlineTemplate: true, fs: files }).content)
}
function load(clock) {
  const modules = new Map()
  const stub = name => ({ name, render: () => vue.h('stub', { 'data-stub': name }) })
  // The dialog renders its slots in place and offers the two methods the composer calls.
  const Dialog = {
    name: 'PracticeDialog',
    props: ['title', 'back', 'panel', 'landscape'],
    emits: ['close'],
    methods: { top() {}, confirmAction: () => Promise.resolve(true) },
    render() {
      return vue.h('section', { 'data-title': this.title, leave: () => this.$emit('close', false) }, [
        this.$slots.actions?.(),
        this.$slots.default?.(),
        vue.h('footer', {}, this.$slots.footer?.()),
      ])
    },
  }
  const listeners = clock.listeners = {}
  const window = {
    setTimeout: clock.setTimeout, clearTimeout: clock.clearTimeout, dispatchEvent() {},
    addEventListener: (name, fn) => { listeners[name] = fn },
    removeEventListener: name => { delete listeners[name] },
  }
  const context = vm.createContext({
    console, Error, TypeError, Promise, Date: class extends Date { static now() { return clock.now } }, JSON, Map, Set, Object, Array, String, Number, Boolean, Math,
    structuredClone, window, setTimeout: clock.setTimeout, clearTimeout: clock.clearTimeout, Event: class {},
  })
  const run = (file, code) => {
    if (modules.has(file)) return modules.get(file)
    const exports = {}
    modules.set(file, exports)
    const resolve = name => {
      if (name === 'vue') return vue
      if (name === '@shared/utils/imageState') return { vImageState: {} }
      if (name === '@shared/utils/dateTime') return { dayLabel: () => '' }
      if (name === '@shared/utils/glide') return { vGlide: {} }
      if (name === '@shared/utils/scrollFade') return { vScrollFade: {} }
      if (name === '../data/EmptyState.vue') return emptyStateModule(vue)
      if (name === './practice') return run('practice', transpile(fs.readFileSync(path.join(practiceDir, 'practice.ts'), 'utf8')))
      if (name === './PracticeDialog.vue') return { __esModule: true, default: Dialog }
      if (name === './PracticeLayout.vue') return run('layout', compile('PracticeLayout.vue'))
      if (/^\.\/Practice\w+\.vue$/.test(name)) return { __esModule: true, default: stub(name) }
      throw new Error(`Unexpected import ${name}`)
    }
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(resolve, exports)
    return exports
  }
  return run('draft', compile('PracticeDraft.vue')).default
}

const classOf = node =>
  [node.props?.class].flat(Infinity).map(c => (c && typeof c === 'object' ? Object.keys(c).filter(k => c[k]).join(' ') : c || '')).join(' ')
const hasClass = (node, name) => classOf(node).split(/\s+/).includes(name)
const all = (node, match, found = []) => {
  if (match(node)) found.push(node)
  node.children?.forEach(child => all(child, match, found))
  return found
}
const byClass = (host, name) => all(host, node => hasClass(node, name))
const text = node => (node.type === '#comment' ? '' : (node.text ?? '')) + (node.children || []).map(text).join('')
const squash = node => text(node).replace(/\s+/g, ' ').trim()
const labelled = (host, label) => all(host, node => node.props?.['aria-label'] === label)[0]
const button = (host, name) => all(host, node => node.type === 'button' && squash(node) === name)[0]

// v-model asks whether its field is the focused one when it redraws.
globalThis.Document ??= class {}
globalThis.ShadowRoot ??= class {}
function element(type) {
  return { type, props: {}, children: [], parent: null, addEventListener() {}, removeEventListener() {}, querySelector: () => null, getRootNode: () => ({}) }
}
const ops = {
  createElement: element,
  createText: text => ({ type: '#text', text }),
  createComment: text => ({ type: '#comment', text }),
  setText: (node, text) => { node.text = text },
  setElementText: (node, text) => { node.text = text; node.children = [] },
  insert: (node, parent, anchor) => {
    node.parent = parent
    const at = anchor ? parent.children.indexOf(anchor) : -1
    if (at < 0) parent.children.push(node)
    else parent.children.splice(at, 0, node)
  },
  remove: node => { if (node.parent) node.parent.children = node.parent.children.filter(child => child !== node) },
  parentNode: node => node.parent,
  nextSibling: node => {
    const siblings = node.parent?.children || []
    return siblings[siblings.indexOf(node) + 1] || null
  },
  patchProp: (node, key, previous, next) => { node.props[key] = next },
}
const settle = async () => { for (let i = 0; i < 8; i++) { await new Promise(r => setImmediate(r)); await vue.nextTick() } }

// A service whose answers the test releases one at a time, so in-between states can be inspected.
function createService() {
  const calls = []
  const service = {
    calls,
    version: 1,
    fail: false,
    hold: false,
    count: 2,
    held: [],
    release() { service.held.splice(0).forEach(go => go()) },
    fetcher: async (url, init) => {
      const op = url.split('/').pop()
      const body = JSON.parse(init.body)
      calls.push({ op, body })
      if (service.hold && (op.startsWith('preview') || op === 'publish')) await new Promise(go => service.held.push(go))
      if (op === 'save') return Response.json({ version: ++service.version })
      if (op === 'preview' && service.fail) return Response.json({ message: '排版服务暂时不可用' }, { status: 500 })
      if (op === 'preview') return Response.json({ id: 'paper-v' + body.version, count: service.count })
      if (op === 'publish') return Response.json({ id: 'task-1', duplicates: [], challenge: '' })
      if (op === 'preview-page') return Response.json({ image: 'data:' + body.id + '/' + body.page })
      return Response.json({})
    },
  }
  return service
}

const book = {
  records: [{ id: 'r0', questionId: 'q0', subject: 2, linked: true }],
  questions: [
    { id: 'q0', subject: 2, content: '求圆的面积', options: [], picturePaths: [], answerSpaceMm: 40,
      pictures: [{ key: 'A', path: 'a', printWidthMm: 80 }] },
    { id: 'q1', subject: 2, content: '求原价', options: [], picturePaths: [], answerSpaceMm: 40 },
  ],
  lists: [{ subject: 2, version: 1, draft: { title: '数学错题重练', items: [
    { id: 'q0', selected: true, spaceMm: null, breakBefore: false },
    { id: 'q1', selected: true, spaceMm: null, breakBefore: false },
  ] } }],
}

async function mount() {
  const clock = createClock()
  const service = createService()
  const published = []
  const host = element('main')
  const app = vue.createRenderer(ops).createApp(load(clock), {
    studentId: 'student-a', fetcher: (...args) => service.fetcher(...args), book: structuredClone(book), initial: 2,
    onPublished: (...args) => published.push(args),
  })
  app.mount(host)
  await settle()
  const editor = () => all(host, n => n.props?.['data-title'] === '待组卷')[0]
  const footer = () => editor().children.find(n => n.type === 'footer')
  const thumb = () => byClass(host, 'rp-mini')[0]
  const status = () => byClass(host, 'rp-mini-status')[0]
  const pageNote = () => squash(byClass(host, 'rp-settings')[0].children.find(n => hasClass(n, 'ip-facts')))
  const viewer = () => all(host, n => n.props?.['data-title'] === '试卷预览')[0]
  const sheet = () => byClass(viewer(), 'rp-sheet')[0]
  const sheetImage = () => all(sheet(), n => n.type === 'img')[0]?.props.src
  /** Opens the preview from the 调整排版 button; the first question's controls are open. */
  async function adjust() {
    button(editor(), '调整排版').props.onClick()
    await settle()
  }
  const thumbImage = () => all(thumb() || element('x'), n => n.type === 'img')[0]?.props.src
  async function generate() {
    clock.run()
    await settle()
  }
  return { host, app, clock, service, published, editor, viewer, sheet, sheetImage, adjust, footer, thumb, status, pageNote, thumbImage, generate, close: () => viewer().props.leave(), release: () => clock.listeners.pointerup() }
}

test('opening the composer announces the first generation, then shows the page count', async () => {
  const d = await mount()
  assert.deepEqual(d.clock.pending(), [850], 'the saved list is laid out after the debounce')
  assert.ok(hasClass(d.thumb(), 'is-updating'))
  assert.equal(squash(d.status()), '正在生成预览…', 'nothing to dim yet, so the placeholder says it is generating')
  assert.match(squash(d.footer()), /正在生成预览…/)
  assert.match(d.pageNote(), /排版中…/)

  await d.generate()
  assert.equal(d.status(), undefined)
  assert.equal(d.thumbImage(), 'data:paper-v1/1')
  assert.match(squash(d.footer()), /共 2 页 · 预览已是最新/)
  assert.match(d.pageNote(), /共 2 页$/)
  d.app.unmount()
})

test('a width change keeps the previous page dimmed under an update notice until the new layout arrives', async () => {
  const d = await mount()
  await d.generate()
  await d.adjust()

  d.service.hold = true
  labelled(d.host, '图片宽度增加 5 毫米').props.onClick()
  await settle()
  // Saved; waiting out the debounce. The old page stays visible and the editor says so.
  assert.equal(d.service.calls.filter(c => c.op === 'save').at(-1).body.items[0].pictureWidthsMm.A, 85)
  assert.ok(hasClass(d.thumb(), 'is-updating'))
  assert.equal(d.thumbImage(), 'data:paper-v1/1', 'the last good page stays in place')
  assert.equal(squash(d.status()), '正在更新预览…')
  assert.match(d.pageNote(), /共 2 页 · 更新中/)
  assert.match(squash(d.footer()), /正在更新预览…/)
  const open = all(d.thumb(), n => n.type === 'button')[0]
  assert.equal(open.props.disabled, true, 'a stale page cannot be opened as the preview')

  // Generating: the notice stays up while the service works.
  d.clock.run()
  await settle()
  assert.equal(d.service.calls.at(-1).op, 'preview')
  assert.equal(squash(d.status()), '正在更新预览…')

  d.service.hold = false
  d.service.release()
  await settle()
  assert.equal(d.thumbImage(), 'data:paper-v2/1')
  assert.equal(hasClass(d.thumb(), 'is-updating'), false)
  assert.match(squash(d.footer()), /预览已是最新/)
  d.app.unmount()
})

test('a failed regeneration is shown with a retry instead of a silent empty panel', async () => {
  const d = await mount()
  await d.generate()
  await d.adjust()
  d.service.fail = true
  labelled(d.host, '作答留白（毫米）').props.onChange({ target: { value: '20' } })
  await settle()
  await d.generate()

  assert.ok(hasClass(d.thumb(), 'is-failed'))
  assert.match(squash(d.status()), /预览更新失败/)
  assert.match(d.pageNote(), /预览未更新/)
  assert.match(squash(d.footer()), /预览更新失败/)
  assert.equal(d.thumbImage(), 'data:paper-v1/1', 'the old page stays, dimmed')

  d.service.fail = false
  button(d.status(), '重试').props.onClick()
  await settle()
  assert.deepEqual(d.clock.pending(), [0], 'a retry does not wait for the debounce')
  await d.generate()
  assert.equal(d.thumbImage(), 'data:paper-v2/1')
  assert.equal(d.status(), undefined)
  d.app.unmount()
})

test('an out-of-range width is reported beside its field and leaves the editor alert alone', async () => {
  const d = await mount()
  await d.generate()
  await d.adjust()
  const saves = d.service.calls.filter(c => c.op === 'save').length
  const input = { valueAsNumber: 500, value: '500' }
  labelled(d.host, '图片宽度（毫米）').props.onChange({ target: input })
  await settle()

  assert.equal(input.value, '80', 'the field goes back to the last valid width')
  assert.equal(squash(byClass(d.host, 'rp-field-error')[0]), '请填 1–182，已还原')
  assert.equal(labelled(d.host, '图片宽度（毫米）').props['aria-invalid'], true)
  assert.equal(byClass(d.host, 'ip-alert').length, 0, 'no page-level alert with an unrelated 重新读取')
  assert.equal(d.service.calls.filter(c => c.op === 'save').length, saves, 'nothing is saved')

  labelled(d.host, '图片宽度增加 5 毫米').props.onClick()
  await settle()
  assert.equal(byClass(d.host, 'rp-field-error').length, 0, 'the next valid edit clears the message')
  d.app.unmount()
})

test('the millimetre fields are text inputs, so a wheel over a focused field cannot change the layout', async () => {
  const d = await mount()
  await d.generate()
  await d.adjust()
  // A focused type=number input steps its value on wheel and arrow keys; blurring then saves and regenerates.
  for (const label of ['图片宽度（毫米）', '作答留白（毫米）']) {
    const field = labelled(d.host, label)
    assert.equal(field.props.type, 'text', label)
    assert.equal(field.props.inputmode, 'decimal', label + ' keeps the numeric keypad')
  }
  d.app.unmount()
})

test('re-entering the same value saves nothing and does not regenerate the preview', async () => {
  const d = await mount()
  await d.generate()
  await d.adjust()
  const saves = () => d.service.calls.filter(c => c.op === 'save').length
  const before = saves()
  const width = { value: ' 80.0 ' }
  labelled(d.host, '图片宽度（毫米）').props.onChange({ target: width })
  const space = { value: '４０' }
  labelled(d.host, '作答留白（毫米）').props.onChange({ target: space })
  await settle()

  assert.equal(width.value, '80', 'the entry is normalised')
  assert.equal(space.value, '40', 'full-width digits from a Chinese keyboard are read')
  assert.equal(saves(), before)
  assert.equal(d.clock.pending().includes(850), false, 'no new layout is scheduled')
  assert.equal(hasClass(d.thumb(), 'is-updating'), false)
  assert.equal(d.thumbImage(), 'data:paper-v1/1')
  d.app.unmount()
})

test('an empty or non-numeric answer space is rejected instead of becoming 0 mm', async () => {
  const d = await mount()
  await d.generate()
  await d.adjust()
  const before = d.service.calls.filter(c => c.op === 'save').length
  for (const typed of ['', 'abc', '-5']) {
    const input = { value: typed }
    labelled(d.host, '作答留白（毫米）').props.onChange({ target: input })
    await settle()
    assert.equal(input.value, '40', JSON.stringify(typed) + ' restores the current space')
    assert.equal(squash(byClass(d.host, 'rp-field-error')[0]), '请填非负数，已还原')
    assert.equal(labelled(d.host, '作答留白（毫米）').props['aria-invalid'], true)
  }
  assert.equal(d.service.calls.filter(c => c.op === 'save').length, before, 'nothing is saved')

  // A literal zero is still valid.
  labelled(d.host, '作答留白（毫米）').props.onChange({ target: { value: '0' } })
  await settle()
  assert.equal(d.service.calls.filter(c => c.op === 'save').at(-1).body.items[0].spaceMm, 0)
  assert.equal(byClass(d.host, 'rp-field-error').length, 0)
  d.app.unmount()
})

test('the preview keeps the current page while the next loads and reuses pages it already has', async () => {
  const d = await mount()
  await d.generate()
  button(d.footer(), '预览试卷').props.onClick()
  await settle()
  const { viewer } = d
  const { sheet } = d
  const counter = () => squash(byClass(viewer(), 'rp-page-controls')[0])
  assert.equal(all(sheet(), n => n.type === 'img')[0].props.src, 'data:paper-v1/1')

  d.service.hold = true
  labelled(viewer(), '下一页').props.onClick()
  await settle()
  assert.ok(hasClass(sheet(), 'is-updating'))
  assert.equal(all(sheet(), n => n.type === 'img')[0].props.src, 'data:paper-v1/1', 'page 1 stays until page 2 arrives')
  assert.equal(squash(byClass(byClass(viewer(), 'rp-stage-note')[0], 'rp-mini-status')[0]), '正在加载第 2 页…')
  assert.equal(counter(), '2 / 2')

  d.service.hold = false
  d.service.release()
  await settle()
  assert.equal(all(sheet(), n => n.type === 'img')[0].props.src, 'data:paper-v1/2')
  assert.equal(hasClass(sheet(), 'is-updating'), false)

  const loads = d.service.calls.filter(c => c.op === 'preview-page').length
  labelled(viewer(), '上一页').props.onClick()
  await settle()
  assert.equal(all(sheet(), n => n.type === 'img')[0].props.src, 'data:paper-v1/1')
  assert.equal(d.service.calls.filter(c => c.op === 'preview-page').length, loads, 'page 1 comes from the cache')
  d.app.unmount()
})

test('the page rail fills ahead of the reader, one request per page, and any page opens from it', async () => {
  const d = await mount()
  await d.generate()
  button(d.footer(), '预览试卷').props.onClick()
  await settle()
  const { viewer } = d
  const rail = () => byClass(viewer(), 'rp-thumbs')[0]
  const pagesAsked = () => d.service.calls.filter(c => c.op === 'preview-page').map(c => c.body.page)
  assert.equal(all(rail(), n => n.type === 'button').length, 2)
  assert.deepEqual(pagesAsked(), [1], 'the open page comes first')

  // The reader turns to page 2 while it is still being fetched ahead: the same request answers both.
  d.service.hold = true
  d.clock.run()
  await settle()
  assert.deepEqual(pagesAsked(), [1, 2])
  labelled(rail(), '第 2 页').props.onClick()
  await settle()
  assert.deepEqual(pagesAsked(), [1, 2])
  d.service.hold = false
  d.service.release()
  await settle()
  assert.equal(all(byClass(viewer(), 'rp-sheet')[0], n => n.type === 'img')[0].props.src, 'data:paper-v1/2')
  assert.equal(labelled(rail(), '第 2 页').props['aria-current'], 'page')
  assert.equal(labelled(rail(), '第 1 页').props['aria-current'], undefined)
  assert.equal(all(rail(), n => n.type === 'img').length, 2)
  d.app.unmount()
})

test('publishing says that the official paper is being made and hands on the first page', async () => {
  const d = await mount()
  await d.generate()
  button(d.footer(), '预览试卷').props.onClick()
  await settle()
  const { viewer } = d
  // The button stands where 预览试卷 was, so the rest of a double click lands on it.
  button(viewer(), '确认布置作业').props.onClick()
  d.clock.now += 5000
  button(viewer(), '确认布置作业').props.onClick({ detail: 2 })
  await settle()
  assert.equal(d.service.calls.some(c => c.op === 'publish'), false, 'a double click assigns nothing')

  d.service.hold = true
  button(viewer(), '确认布置作业').props.onClick({ detail: 1 })
  await settle()
  const working = button(viewer(), '正在生成…')
  assert.equal(working.props['aria-disabled'], true)
  assert.equal(working.props['aria-busy'], true)
  d.service.hold = false
  d.service.release()
  await settle()
  assert.deepEqual(d.published, [['task-1', 'data:paper-v1/1']])
  d.app.unmount()
})

test('an edit in the preview redraws the page the reader is on and says when the page count changed', async () => {
  const d = await mount()
  await d.generate()
  await d.adjust()
  labelled(d.viewer(), '第 2 页').props.onClick()
  await settle()
  assert.equal(d.sheetImage(), 'data:paper-v1/2')

  labelled(d.viewer(), '图片宽度增加 5 毫米').props.onClick()
  await settle()
  assert.ok(hasClass(d.sheet(), 'is-updating'))
  assert.equal(d.sheetImage(), 'data:paper-v1/2', 'the page being read stays until the new one arrives')
  assert.equal(button(d.viewer(), '确认布置作业').props.disabled, true, 'an outdated paper cannot be published')

  d.service.count = 3
  await d.generate()
  assert.equal(d.sheetImage(), 'data:paper-v2/2', 'still on page 2, now of the new paper')
  assert.equal(button(d.viewer(), '确认布置作业').props.disabled, false)
  assert.match(squash(byClass(d.viewer(), 'rp-layout-head')[0]), /已更新 · 2 页变 3 页/)
  assert.equal(all(byClass(d.viewer(), 'rp-thumbs')[0], n => n.type === 'button').length, 3)

  // The paper shrinks below the open page: the reader lands on its last page.
  d.service.count = 1
  labelled(d.viewer(), '图片宽度减少 5 毫米').props.onClick()
  await settle()
  await d.generate()
  assert.equal(d.sheetImage(), 'data:paper-v3/1')
  d.app.unmount()
})

test('an edit that only shows on another page offers that page until it is looked at', async () => {
  const d = await mount()
  // Page 2 carries whatever the edit moved; page 1 looks the same in every version.
  const base = d.service.fetcher
  let second = 'a'
  d.service.fetcher = async (url, init) => {
    const response = await base(url, init)
    if (!url.endsWith('/preview-page')) return response
    const { page } = JSON.parse(init.body)
    return Response.json({ image: page === 1 ? 'data:same' : 'data:' + second })
  }
  await d.generate()
  await d.adjust()
  await d.generate() // The rail fills ahead of the reader.
  const offer = () => byClass(d.viewer(), 'rp-see')[0]
  assert.equal(offer(), undefined, 'nothing has changed yet')

  second = 'b'
  labelled(d.viewer(), '图片宽度增加 5 毫米').props.onClick()
  await settle()
  await d.generate()
  await d.generate()
  assert.equal(squash(offer()), '第 2 页有变化')
  assert.ok(labelled(d.viewer(), '第 2 页，有变化'))
  offer().props.onClick()
  await settle()
  assert.equal(d.sheetImage(), 'data:b')
  assert.equal(offer(), undefined)
  assert.ok(labelled(d.viewer(), '第 2 页'), 'the mark goes once the page was seen')
  d.app.unmount()
})

test('nothing can be changed or left while the official paper is being made', async () => {
  const d = await mount()
  await d.generate()
  await d.adjust()
  d.clock.now += 5000
  d.service.hold = true
  button(d.viewer(), '确认布置作业').props.onClick()
  await settle()
  assert.equal(byClass(d.viewer(), 'rp-viewer')[0].props.inert, true)
  assert.match(squash(byClass(d.viewer(), 'rp-publish-note')[0]), /正在生成/)
  const saves = d.service.calls.filter(c => c.op === 'save').length
  labelled(d.viewer(), '作答留白增加 5 毫米').props.onClick()
  await settle()
  assert.equal(d.service.calls.filter(c => c.op === 'save').length, saves)
  d.service.hold = false
  d.service.release()
  await settle()
  assert.equal(d.published.length, 1)
  d.app.unmount()
})

test('a failed publication offers a retry and goes away when the reader moves on', async () => {
  const d = await mount()
  await d.generate()
  await d.adjust()
  d.clock.now += 5000
  const online = d.service.fetcher
  const broken = async (url, init) => url.endsWith('/publish') ? Response.json({ message: '布置失败' }, { status: 500 }) : online(url, init)
  d.service.fetcher = broken
  const alerts = () => byClass(d.viewer(), 'ip-alert')
  button(d.viewer(), '确认布置作业').props.onClick()
  await settle()
  assert.match(squash(alerts()[0]), /布置失败/)
  labelled(d.viewer(), '下一页').props.onClick()
  await settle()
  assert.equal(alerts().length, 0)

  button(d.viewer(), '确认布置作业').props.onClick()
  await settle()
  d.service.fetcher = online
  button(alerts()[0], '重试').props.onClick()
  await settle()
  assert.equal(d.published.length, 1)
  d.app.unmount()
})

test('a second visit does not repeat what the last one changed', async () => {
  const d = await mount()
  await d.generate()
  await d.adjust()
  labelled(d.viewer(), '图片宽度增加 5 毫米').props.onClick()
  await settle()
  await d.generate()
  const head = () => squash(byClass(d.viewer(), 'rp-layout-head')[0])
  assert.match(head(), /已更新/)
  d.close()
  await settle()
  await d.adjust()
  assert.doesNotMatch(head(), /已更新/)
  d.app.unmount()
})

test('a stepper goes on from a typed value that has not been taken over yet', async () => {
  const d = await mount()
  await d.generate()
  await d.adjust()
  const space = () => labelled(d.viewer(), '作答留白（毫米）').props
  const last = () => d.service.calls.filter(c => c.op === 'save').at(-1).body.items[0].spaceMm

  // A tap that leaves the keyboard in the field, as on a phone.
  space().onInput({ target: { value: '70' } })
  await settle()
  labelled(d.viewer(), '作答留白增加 5 毫米').props.onClick()
  await settle()
  assert.equal(last(), 75)

  // A long press: the field is left, and saves the typed value, after the press has begun.
  space().onInput({ target: { value: '90' } })
  await settle()
  labelled(d.viewer(), '作答留白增加 5 毫米').props.onPointerdown({ button: 0 })
  space().onChange({ target: { value: '90' } })
  await settle()
  assert.equal(last(), 90)
  for (let i = 0; i < 2; i++) { d.clock.run(); await settle() }
  d.release()
  await settle()
  assert.equal(last(), 100)
  d.app.unmount()
})

test('holding a stepper button counts on and saves once', async () => {
  const d = await mount()
  await d.generate()
  await d.adjust()
  const saves = () => d.service.calls.filter(c => c.op === 'save')
  const before = saves().length
  const plus = labelled(d.viewer(), '作答留白增加 5 毫米')
  plus.props.onPointerdown({ button: 0 })
  for (let i = 0; i < 4; i++) { d.clock.run(); await settle() }
  assert.equal(labelled(d.viewer(), '作答留白（毫米）').props.value, '60')
  assert.equal(saves().length, before, 'nothing is saved while counting')
  d.release()
  plus.props.onClick()
  await settle()
  assert.equal(saves().length, before + 1)
  assert.equal(saves().at(-1).body.items[0].spaceMm, 60, 'the click that ends the press adds nothing')
  d.app.unmount()
})

test('without a name the pages stay in place and the field says what is missing', async () => {
  const d = await mount()
  await d.generate()
  const name = all(d.editor(), n => n.props?.placeholder === '填写试卷名称')[0]
  name.props['onUpdate:modelValue']('')
  name.props.onInput()
  await settle()
  assert.equal(d.thumbImage(), 'data:paper-v1/1')
  assert.doesNotMatch(String(d.thumb().props.class), /is-updating/, 'nothing is being updated')
  assert.match(squash(byClass(d.editor(), 'rp-field-error')[0]), /填写名称后才能预览/)
  assert.equal(button(d.editor(), '调整排版').props.disabled, true)
  d.app.unmount()
})

test('a lost connection is reported in words the family can read', async () => {
  const d = await mount()
  await d.generate()
  await d.adjust()
  const online = d.service.fetcher
  d.service.fetcher = () => Promise.reject(new TypeError('Failed to fetch'))
  labelled(d.viewer(), '作答留白增加 5 毫米').props.onClick()
  await settle()
  const alert = byClass(d.viewer(), 'ip-alert')[0]
  assert.match(squash(alert), /网络连接异常，请检查网络后重试/)
  assert.match(squash(byClass(d.viewer(), 'rp-layout-head')[0]), /保存失败/)
  assert.match(squash(d.footer()), /修改未保存/)
  d.service.fetcher = online
  button(alert, '重试保存').props.onClick()
  await settle()
  assert.equal(d.service.calls.filter(c => c.op === 'save').at(-1).body.items[0].spaceMm, 45)
  d.app.unmount()
})

test('a redraw while a value is being typed keeps what was typed', async () => {
  const d = await mount()
  await d.generate()
  await d.adjust()
  labelled(d.viewer(), '图片宽度增加 5 毫米').props.onClick()
  await settle()
  labelled(d.viewer(), '作答留白（毫米）').props.onInput({ target: { value: '6' } })
  await d.generate() // The earlier edit finishes and its status changes in the panel.
  assert.equal(labelled(d.viewer(), '作答留白（毫米）').props.value, '6')
  labelled(d.viewer(), '作答留白（毫米）').props.onChange({ target: { value: '60' } })
  await settle()
  assert.equal(labelled(d.viewer(), '作答留白（毫米）').props.value, 60)
  d.app.unmount()
})

test('Escape takes back a half-typed value and the arrow keys step it', async () => {
  const d = await mount()
  await d.generate()
  await d.adjust()
  const saves = () => d.service.calls.filter(c => c.op === 'save')
  const before = saves().length
  const press = (key, target, more = {}) => {
    const event = { key, target, prevented: false, preventDefault() { event.prevented = true }, ...more }
    labelled(d.viewer(), '作答留白（毫米）').props.onKeydown(event)
    return event
  }
  const input = { value: '77' }
  assert.equal(press('Escape', input).prevented, true)
  assert.equal(input.value, '40')
  assert.equal(press('Escape', input).prevented, false, 'with nothing typed Escape is left to the preview')
  assert.equal(saves().length, before)

  press('ArrowUp', input)
  await settle()
  assert.equal(saves().at(-1).body.items[0].spaceMm, 41)
  press('ArrowDown', input, { shiftKey: true })
  await settle()
  assert.equal(input.value, '36')
  assert.equal(saves().at(-1).body.items[0].spaceMm, 36)
  d.app.unmount()
})

test('a question card shows its layout and opens the preview on its own controls', async () => {
  const d = await mount()
  await d.generate()
  const card = label => all(d.editor(), n => n.type === 'button' && String(n.props['aria-label']).startsWith(label))[0]
  assert.equal(squash(card('调整第 1 题排版')), '留白 40 mm图宽 80 mm调整')
  card('调整第 2 题排版').props.onClick()
  await settle()
  const rows = byClass(d.viewer(), 'rp-layout-row')
  assert.deepEqual(rows.map(row => row.props['aria-expanded']), [false, true])
  assert.equal(labelled(d.viewer(), '图片宽度（毫米）'), undefined, 'only the open question shows its controls')

  const page = all(d.viewer(), n => n.type === 'input' && n.props.type === 'checkbox')[0]
  page.props.onChange()
  await settle()
  const saved = d.service.calls.filter(c => c.op === 'save').at(-1).body.items
  assert.deepEqual(saved.map(i => i.breakBefore), [false, true])
  assert.match(squash(card('调整第 2 题排版')), /另起一页/)
  d.app.unmount()
})

test('全部恢复 clears every override and a default value is stored as no override', async () => {
  const d = await mount()
  await d.generate()
  await d.adjust()
  assert.equal(button(d.viewer(), '全部恢复'), undefined, 'nothing to reset yet')
  const lastSave = () => d.service.calls.filter(c => c.op === 'save').at(-1).body.items[0]
  labelled(d.viewer(), '作答留白增加 5 毫米').props.onClick()
  await settle()
  assert.equal(lastSave().spaceMm, 45)
  labelled(d.viewer(), '作答留白减少 5 毫米').props.onClick()
  await settle()
  assert.equal(lastSave().spaceMm, null)
  labelled(d.viewer(), '图片宽度增加 5 毫米').props.onClick()
  await settle()
  button(d.viewer(), '全部恢复').props.onClick()
  await settle()
  assert.deepEqual(lastSave(), { id: 'q0', selected: true, spaceMm: null, breakBefore: false, pictureWidthsMm: null })
  d.app.unmount()
})

test('the preview opens while the layout is still being made and says why when that fails', async () => {
  const d = await mount()
  d.service.fail = true
  button(d.footer(), '预览试卷').props.onClick()
  await settle()
  assert.equal(squash(byClass(byClass(d.viewer(), 'rp-stage-note')[0], 'rp-mini-status')[0]), '正在生成预览…')
  assert.deepEqual(d.clock.pending(), [0], 'opening does not wait out the debounce')
  await d.generate()
  const alert = byClass(d.viewer(), 'ip-alert')[0]
  assert.match(squash(alert), /排版服务暂时不可用/)
  d.service.fail = false
  button(alert, '重试').props.onClick()
  await settle()
  await d.generate()
  assert.equal(d.sheetImage(), 'data:paper-v1/1')
  assert.equal(byClass(d.viewer(), 'ip-alert').length, 0)
  d.app.unmount()
})
