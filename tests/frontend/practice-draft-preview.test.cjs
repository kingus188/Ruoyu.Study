// The 待组卷 composer (shared PracticeDraft) regenerates its paper thumbnail after every layout edit.
// Mounts the real SFC with a minimal renderer and a controllable timer and service, and checks that a
// regeneration is announced (old page kept, dimmed, with a status chip and a footer line), that a failure is
// shown with a retry, that an out-of-range width is reported beside its field, and that the preview dialog
// keeps the current page while the next one loads and reuses pages it already has.
// PracticeDialog and the other children are stubs; practice.ts is real. The full click-through flow lives in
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
  return {
    setTimeout: (fn, ms) => { timers.set(next, { fn, ms }); return next++ },
    clearTimeout: id => { timers.delete(id) },
    pending: () => [...timers.values()].map(t => t.ms),
    run() {
      const due = [...timers.entries()]
      timers.clear()
      due.forEach(([, t]) => t.fn())
    },
  }
}

let compiled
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
      return vue.h('section', { 'data-title': this.title }, [
        this.$slots.actions?.(),
        this.$slots.default?.(),
        vue.h('footer', {}, this.$slots.footer?.()),
      ])
    },
  }
  const window = { setTimeout: clock.setTimeout, clearTimeout: clock.clearTimeout, dispatchEvent() {} }
  const context = vm.createContext({
    console, Error, Promise, Date, JSON, Map, Set, Object, Array, String, Number, Boolean, Math,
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
      if (/^\.\/Practice\w+\.vue$/.test(name)) return { __esModule: true, default: stub(name) }
      throw new Error(`Unexpected import ${name}`)
    }
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(resolve, exports)
    return exports
  }
  if (!compiled) {
    const filename = path.join(practiceDir, 'PracticeDraft.vue')
    const { descriptor } = compiler.parse(fs.readFileSync(filename, 'utf8'), { filename })
    compiler.registerTS(() => ts)
    const files = { fileExists: file => fs.existsSync(file), readFile: file => fs.readFileSync(file, 'utf8') }
    compiled = transpile(compiler.compileScript(descriptor, { id: 'practice-draft', inlineTemplate: true, fs: files }).content)
  }
  return run('draft', compiled).default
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

function element(type) {
  return { type, props: {}, children: [], parent: null, addEventListener() {}, removeEventListener() {}, querySelector: () => null }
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
    held: [],
    release() { service.held.splice(0).forEach(go => go()) },
    fetcher: async (url, init) => {
      const op = url.split('/').pop()
      const body = JSON.parse(init.body)
      calls.push({ op, body })
      if (service.hold && (op.startsWith('preview') || op === 'publish')) await new Promise(go => service.held.push(go))
      if (op === 'save') return Response.json({ version: ++service.version })
      if (op === 'preview' && service.fail) return Response.json({ message: '排版服务暂时不可用' }, { status: 500 })
      if (op === 'preview') return Response.json({ id: 'paper-v' + body.version, count: 2 })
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
    studentId: 'student-a', fetcher: service.fetcher, book: structuredClone(book), initial: 2,
    onPublished: (...args) => published.push(args),
  })
  app.mount(host)
  await settle()
  const editor = () => all(host, n => n.props?.['data-title'] === '待组卷')[0]
  const footer = () => editor().children.find(n => n.type === 'footer')
  const thumb = () => byClass(host, 'rp-mini')[0]
  const status = () => byClass(host, 'rp-mini-status')[0]
  const pageNote = () => squash(byClass(host, 'rp-settings')[0].children.find(n => hasClass(n, 'rp-row')))
  const thumbImage = () => all(thumb() || element('x'), n => n.type === 'img')[0]?.props.src
  async function generate() {
    clock.run()
    await settle()
  }
  return { host, app, clock, service, published, footer, thumb, status, pageNote, thumbImage, generate }
}

test('opening the composer announces the first generation, then shows the page count', async () => {
  const d = await mount()
  assert.deepEqual(d.clock.pending(), [850], 'the saved list is laid out after the debounce')
  assert.ok(hasClass(d.thumb(), 'is-updating'))
  assert.equal(squash(d.status()), '正在生成预览…', 'nothing to dim yet, so the placeholder says it is generating')
  assert.match(squash(d.footer()), /正在按最新设置更新预览…/)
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
  button(d.host, '调整排版').props.onClick()
  await settle()

  d.service.hold = true
  labelled(d.host, '图 1 增加 5 毫米').props.onClick()
  await settle()
  // Saved; waiting out the debounce. The old page stays visible and the editor says so.
  assert.equal(d.service.calls.filter(c => c.op === 'save').at(-1).body.items[0].pictureWidthsMm.A, 85)
  assert.ok(hasClass(d.thumb(), 'is-updating'))
  assert.equal(d.thumbImage(), 'data:paper-v1/1', 'the last good page stays in place')
  assert.equal(squash(d.status()), '正在更新预览…')
  assert.match(d.pageNote(), /共 2 页 · 更新中/)
  assert.match(squash(d.footer()), /正在按最新设置更新预览…/)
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
  button(d.host, '调整排版').props.onClick()
  await settle()
  d.service.fail = true
  labelled(d.host, '作答留白毫米').props.onChange({ target: { value: '20' } })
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
  button(d.host, '调整排版').props.onClick()
  await settle()
  const saves = d.service.calls.filter(c => c.op === 'save').length
  const input = { valueAsNumber: 500, value: '500' }
  labelled(d.host, '图 1 打印宽度毫米').props.onChange({ target: input })
  await settle()

  assert.equal(input.value, '80', 'the field goes back to the last valid width')
  assert.equal(squash(byClass(d.host, 'rp-field-error')[0]), '请输入 1 至 182 毫米，已恢复为 80 mm')
  assert.equal(labelled(d.host, '图 1 打印宽度毫米').props['aria-invalid'], true)
  assert.equal(byClass(d.host, 'ip-alert').length, 0, 'no page-level alert with an unrelated 重新读取')
  assert.equal(d.service.calls.filter(c => c.op === 'save').length, saves, 'nothing is saved')

  labelled(d.host, '图 1 增加 5 毫米').props.onClick()
  await settle()
  assert.equal(byClass(d.host, 'rp-field-error').length, 0, 'the next valid edit clears the message')
  d.app.unmount()
})

test('the millimetre fields are text inputs, so a wheel over a focused field cannot change the layout', async () => {
  const d = await mount()
  await d.generate()
  button(d.host, '调整排版').props.onClick()
  await settle()
  // A focused type=number input steps its value on wheel and arrow keys; blurring then saves and regenerates.
  for (const label of ['图 1 打印宽度毫米', '作答留白毫米']) {
    const field = labelled(d.host, label)
    assert.equal(field.props.type, 'text', label)
    assert.equal(field.props.inputmode, 'decimal', label + ' keeps the numeric keypad')
  }
  d.app.unmount()
})

test('re-entering the same value saves nothing and does not regenerate the preview', async () => {
  const d = await mount()
  await d.generate()
  button(d.host, '调整排版').props.onClick()
  await settle()
  const saves = () => d.service.calls.filter(c => c.op === 'save').length
  const before = saves()
  const width = { value: ' 80.0 ' }
  labelled(d.host, '图 1 打印宽度毫米').props.onChange({ target: width })
  const space = { value: '４０' }
  labelled(d.host, '作答留白毫米').props.onChange({ target: space })
  await settle()

  assert.equal(width.value, '80', 'the entry is normalised')
  assert.equal(space.value, '40', 'full-width digits from a Chinese keyboard are read')
  assert.equal(saves(), before)
  assert.deepEqual(d.clock.pending(), [], 'no new layout is scheduled')
  assert.equal(hasClass(d.thumb(), 'is-updating'), false)
  assert.equal(d.thumbImage(), 'data:paper-v1/1')
  d.app.unmount()
})

test('an empty or non-numeric answer space is rejected instead of becoming 0 mm', async () => {
  const d = await mount()
  await d.generate()
  button(d.host, '调整排版').props.onClick()
  await settle()
  const before = d.service.calls.filter(c => c.op === 'save').length
  for (const typed of ['', 'abc', '-5']) {
    const input = { value: typed }
    labelled(d.host, '作答留白毫米').props.onChange({ target: input })
    await settle()
    assert.equal(input.value, '40', JSON.stringify(typed) + ' restores the current space')
    assert.equal(squash(byClass(d.host, 'rp-field-error')[0]), '请输入 0 或更大的毫米数，已恢复为 40 mm')
    assert.equal(labelled(d.host, '作答留白毫米').props['aria-invalid'], true)
  }
  assert.equal(d.service.calls.filter(c => c.op === 'save').length, before, 'nothing is saved')

  // A literal zero is still valid.
  labelled(d.host, '作答留白毫米').props.onChange({ target: { value: '0' } })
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
  const viewer = () => all(d.host, n => n.props?.['data-title'] === '试卷预览')[0]
  const sheet = () => byClass(viewer(), 'rp-sheet')[0]
  const counter = () => squash(byClass(viewer(), 'rp-page-controls')[0])
  assert.equal(all(sheet(), n => n.type === 'img')[0].props.src, 'data:paper-v1/1')

  d.service.hold = true
  labelled(viewer(), '下一页').props.onClick()
  await settle()
  assert.ok(hasClass(sheet(), 'is-updating'))
  assert.equal(all(sheet(), n => n.type === 'img')[0].props.src, 'data:paper-v1/1', 'page 1 stays until page 2 arrives')
  assert.equal(squash(byClass(sheet(), 'rp-mini-status')[0]), '正在加载第 2 页…')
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
  const viewer = () => all(d.host, n => n.props?.['data-title'] === '试卷预览')[0]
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
  const viewer = () => all(d.host, n => n.props?.['data-title'] === '试卷预览')[0]
  d.service.hold = true
  button(viewer(), '确认布置作业').props.onClick()
  await settle()
  const working = button(viewer(), '正在生成正式试卷…')
  assert.equal(working.props.disabled, true)
  assert.equal(working.props['aria-busy'], true)
  d.service.hold = false
  d.service.release()
  await settle()
  assert.deepEqual(d.published, [['task-1', 'data:paper-v1/1']])
  d.app.unmount()
})
