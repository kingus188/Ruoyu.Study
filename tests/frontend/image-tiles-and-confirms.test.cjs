// Server image tiles show a quiet shimmer while loading and one calm "图片加载失败" placeholder when the
// file can't be shown (`@shared/utils/imageState` + ink-paper.css), never the browser's broken-image icon.
// Questions before dropping chosen photos use the portal's ConfirmDialog, never the browser's confirm box.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/user_portal/frontend')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')
const req = createRequire(path.join(frontend, 'package.json'))
const ts = req('typescript')
const vue = req('vue')
const { parse, compileScript } = req('@vue/compiler-sfc')
const read = file => fs.readFileSync(path.join(root, file), 'utf8')

function loadTs(filename, source, resolve, globals = {}) {
  const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  const exports = {}
  vm.runInContext(`(function(require,exports){${code}\n})`, vm.createContext({ console, ...globals }))(resolve, exports)
  return exports
}

const failedTiles = []
const { vImageState, retryFailedImages } = loadTs('imageState.ts', fs.readFileSync(path.join(shared, 'utils/imageState.ts'), 'utf8'), name => {
  if (name === 'vue') return vue
  throw new Error(`Unexpected import ${name}`)
}, { document: { querySelectorAll: selector => { assert.equal(selector, '[data-image-state="failed"] > img[src]'); return failedTiles } } })

class FakeImage extends EventTarget {
  constructor(src = '', { complete = false, naturalWidth = 0 } = {}) {
    super()
    this.src = src; this.complete = complete; this.naturalWidth = naturalWidth
    this.parentElement = { dataset: {} }
  }
  getAttribute(name) { return name === 'src' ? this.src || null : null }
  get state() { return this.parentElement.dataset.imageState }
}
const mount = img => { vImageState.created(img); vImageState.mounted(img) }

test('a tile shimmers until its image arrives, then shows it', () => {
  const img = new FakeImage('/api/image?path=a.jpg')
  mount(img)
  assert.equal(img.state, 'loading')
  img.dispatchEvent(new Event('load'))
  assert.equal(img.state, 'loaded')
})

test('a missing file turns into the calm placeholder, and a new source starts over', () => {
  const img = new FakeImage('/api/image?path=gone.jpg')
  mount(img)
  img.dispatchEvent(new Event('error'))
  assert.equal(img.state, 'failed')
  vImageState.updated(img)
  assert.equal(img.state, 'failed', 'an unrelated re-render keeps the state')
  img.src = '/api/image?path=b.jpg'
  vImageState.updated(img)
  assert.equal(img.state, 'loading', 'switching to another picture loads again')
  img.dispatchEvent(new Event('load'))
  assert.equal(img.state, 'loaded')
})

test('leaving the viewer asks once more for the tiles that failed', () => {
  const img = new FakeImage('/api/image?path=late.jpg'), foreign = new FakeImage('/elsewhere.jpg')
  mount(img)
  img.dispatchEvent(new Event('error'))
  failedTiles.push(img, foreign)
  let asked = 0
  Object.defineProperty(img, 'src', { get: () => '/api/image?path=late.jpg', set: () => { asked++ } })
  retryFailedImages()
  assert.equal(asked, 1)
  assert.equal(img.state, 'loading')
  assert.equal(foreign.state, undefined, 'a tile this directive does not keep is left alone')
  img.dispatchEvent(new Event('load'))
  assert.equal(img.state, 'loaded')
})

test('an image that finished before mounting is judged by its pixels', () => {
  const cached = new FakeImage('/a.jpg', { complete: true, naturalWidth: 900 })
  mount(cached)
  assert.equal(cached.state, 'loaded')
  const broken = new FakeImage('/b.jpg', { complete: true, naturalWidth: 0 })
  mount(broken)
  assert.equal(broken.state, 'failed')
})

test('an image still waiting for its address is not reported as failed', () => {
  const img = new FakeImage('')
  mount(img)
  assert.equal(img.state, 'loading')
  img.dispatchEvent(new Event('error'))
  assert.equal(img.state, 'loading')
  vImageState.beforeUnmount(img)
  img.src = '/c.jpg'
  img.dispatchEvent(new Event('load'))
  assert.equal(img.state, 'loading', 'an unmounted tile stops listening')
})

// Tiles that show a file from the server (not a local preview of a file being chosen).
const serverTiles = {
  'src/ruoyu.common/frontend/shared/components/data/HomeworkAttachments.vue': 1,
  'src/ruoyu.common/frontend/shared/components/data/HomeworkAnnotationThumbnail.vue': 1,
  'src/ruoyu.common/frontend/shared/components/data/UploadRecordDetail.vue': 2,
  'src/teacher_portal/frontend/src/console/MistakesPanel.vue': 1,
  'src/teacher_portal/frontend/src/console/PhotoStage.vue': 2,
  'src/teacher_portal/frontend/src/components/AssignmentAttachmentEditor.vue': 1,
  'src/user_portal/frontend/src/console/UploadDetailDialog.vue': 2,
}
for (const [file, count] of Object.entries(serverTiles)) {
  test(`${path.basename(file)} marks its server images for the shared tile states`, () => {
    const source = read(file)
    const template = source.split('<script')[0]
    assert.equal((template.match(/<img v-image-state\b/g) || []).length, count)
    assert.match(source, /import \{ vImageState \} from '@shared\/utils\/imageState'/)
  })
}

test('the shared stylesheet hides the broken image and labels the tile instead', () => {
  const css = read('src/ruoyu.common/frontend/shared/styles/ink-paper.css')
  assert.match(css, /\[data-image-state="loading"\]\[data-image-state\] > img \{[^}]*animation: imageTileShimmer/)
  assert.match(css, /\[data-image-state="failed"\]\[data-image-state\] > img \{\s*opacity: 0;/, 'the alt text stays for screen readers')
  assert.match(css, /\[data-image-state="failed"\]::after \{[^}]*content: "图片加载失败" \/ "";/, 'the visible label is not read twice')
  assert.match(css, /prefers-reduced-motion: reduce\) \{\s*\[data-image-state="loading"\]\[data-image-state\] > img \{ animation: none;/)
})

test('no portal page asks through the browser confirm box', () => {
  const sources = []
  const walk = dir => fs.readdirSync(dir, { withFileTypes: true }).forEach(entry => {
    const full = path.join(dir, entry.name)
    if (entry.isDirectory()) walk(full)
    else if (/\.(vue|ts)$/.test(entry.name)) sources.push(full)
  })
  for (const dir of ['src/user_portal/frontend/src', 'src/teacher_portal/frontend/src', 'src/ruoyu.common/frontend/shared']) walk(path.join(root, dir))
  const offenders = sources.filter(file => /\bwindow\.confirm\(/.test(fs.readFileSync(file, 'utf8'))).map(file => path.relative(root, file))
  assert.deepEqual(offenders, [])
})

function worksheetUpload(files) {
  const filename = path.join(frontend, 'src/components/WorksheetPhotoUpload.vue')
  const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
  const script = compileScript(descriptor, { id: 'under-test' })
  const log = []
  // Arrays made inside the VM context fail deepEqual across realms; keep a plain copy.
  const emitted = { get list() { return JSON.parse(JSON.stringify(log)) } }
  const scope = vue.effectScope()
  const resolve = name => {
    if (name === 'vue') return { ...vue, onMounted: () => {}, onBeforeUnmount: () => {}, useModel: (props, key) => vue.ref(props[key]) }
    if (name === '@shared/composables/useLeaveGuard') return { useLeaveGuard() {} }
    if (name.endsWith('.vue')) return { __esModule: true, default: { name } }
    throw new Error(`Unexpected import ${name}`)
  }
  const props = vue.reactive({ files, busy: false, percent: 0, receipt: null, error: '', draft: files })
  const module = loadTs(filename, script.content, resolve, { URL: { createObjectURL: () => 'blob:x', revokeObjectURL: () => {} } })
  const ui = scope.run(() => module.default.setup(props, { expose: () => {}, emit: (...args) => log.push(args) }))
  return { ui, emitted, props, stop: () => scope.stop() }
}

test('clearing the chosen photos asks in the portal dialog first', () => {
  const files = [{ name: 'p1.jpg' }, { name: 'p2.jpg' }]
  const { ui, emitted, stop } = worksheetUpload(files)
  try {
    ui.clearPhotos()
    assert.deepEqual(emitted.list, [], 'nothing is cleared before the student answers')
    assert.equal(ui.pendingReset.value.title, '清空已选的全部照片？')
    assert.equal(ui.pendingReset.value.description, '清空后需要重新选择这 2 张照片。')
    ui.pendingReset.value = null
    assert.deepEqual(emitted.list, [], 'cancelling keeps the photos')
    ui.clearPhotos()
    ui.confirmReset()
    assert.deepEqual(emitted.list, [['change', []]])
    assert.equal(ui.pendingReset.value, null)
  } finally { stop() }
})

test('dragging a page tile reorders the set; dropping files on a tile still adds them at the end', () => {
  const files = [{ name: 'p1.jpg' }, { name: 'p2.jpg' }, { name: 'p3.jpg' }]
  const { ui, emitted, props, stop } = worksheetUpload(files)
  const drag = (types = []) => ({ preventDefault() {}, dataTransfer: { types, files: [], setData() {} } })
  try {
    ui.pageDragStart(0, drag())
    ui.pageDragOver(2, drag())
    assert.equal(ui.dragOver.value, 2, 'the target tile is marked while hovering')
    ui.pageDrop(2, drag())
    assert.deepEqual(emitted.list.at(-1)[1].map(file => file.name), ['p2.jpg', 'p3.jpg', 'p1.jpg'])
    assert.equal(ui.dragFrom.value, null)
    assert.equal(ui.dragOver.value, null)
    // A page dropped where it started changes nothing.
    const count = emitted.list.length
    ui.pageDragStart(1, drag())
    ui.pageDrop(1, drag())
    assert.equal(emitted.list.length, count)
    // Files from the desktop light the panel up, and a drop onto a tile appends them.
    ui.dragEnter(drag(['Files']))
    assert.equal(ui.dragging.value, true)
    const added = { name: 'p4.png', type: 'image/png', size: 10 }
    ui.pageDrop(0, { preventDefault() {}, dataTransfer: { types: ['Files'], files: [added] } })
    assert.equal(ui.dragging.value, false)
    assert.deepEqual(emitted.list.at(-1)[1].map(file => file.name), [...props.files.map(file => file.name), 'p4.png'])
    // Dropping a page on the trailing add tile moves it to the end.
    ui.pageDragStart(0, drag())
    ui.pageDropAtEnd(drag())
    assert.deepEqual(emitted.list.at(-1)[1].map(file => file.name).slice(-1), [props.files[0].name])
    assert.equal(ui.dragFrom.value, null)
    // Nothing moves while the set is being sent.
    props.busy = true
    let prevented = false
    ui.pageDragStart(0, { preventDefault() { prevented = true }, dataTransfer: null })
    assert.equal(prevented, true)
    assert.equal(ui.dragFrom.value, null)
  } finally { stop() }
})

test('starting a resubmission over chosen photos asks before dropping them', () => {
  const { ui, emitted, stop } = worksheetUpload([{ name: 'p1.jpg' }])
  try {
    ui.startResubmission('returned')
    assert.deepEqual(emitted.list, [])
    assert.equal(ui.pendingReset.value.confirmText, '重新选择')
    ui.confirmReset()
    assert.deepEqual(emitted.list, [['change', []]])
  } finally { stop() }
  const empty = worksheetUpload([])
  try {
    empty.ui.startResubmission('failed')
    assert.equal(empty.ui.pendingReset.value, null, 'with nothing chosen there is nothing to ask')
    assert.deepEqual(empty.emitted.list, [['change', []]])
  } finally { empty.stop() }
})

test('leaving an unsaved exam form for its source paper asks in the portal dialog', () => {
  const source = read('src/user_portal/frontend/src/components/ExamArchive.vue')
  assert.match(source, /<ConfirmDialog\s+:visible="!!pendingSource"\s+title="离开当前编辑并查看来源试卷？"\s+description="未保存的内容将丢失。"\s+confirm-text="离开"\s+managed-focus/)
  assert.match(source, /if \(!leavingForm\) return openSource\(id, false\)\s*if \(!busy\.value\) pendingSource\.value = id/, 'a list view opens the paper at once; a form waits for the answer')
  assert.match(source, /function confirmLeave\(\) \{[^}]*if \(id && !busy\.value\) void openSource\(id, true\)/)
})

test('an upload record with no recognised questions is never labelled all correct', () => {
  const source = fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/components/WorksheetArchive.vue'), 'utf8')
  assert.doesNotMatch(source, /全部正确/)
})

// A swipe that starts on a chosen photo must scroll the page. A photo list with its own capped scroller (and
// overscroll-behavior: contain) traps that swipe on a phone once a long set is chosen.
test('chosen-photo lists grow with the page instead of scrolling on their own', () => {
  const lists = [
    ['src/user_portal/frontend/src/components/WorksheetPhotoUpload.vue', '.pages'],
    ['src/user_portal/frontend/src/components/UploadThumbGrid.vue', '.upload-grid'],
  ]
  for (const [file, selector] of lists) {
    const css = parse(read(file), { filename: file }).descriptor.styles.map(style => style.content).join('\n')
    const escaped = selector.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')
    const rules = [...css.matchAll(new RegExp(`(?:^|[},])\\s*${escaped}\\s*\\{([^}]*)\\}`, 'g'))].map(match => match[1])
    assert.ok(rules.length, `${file} keeps a ${selector} rule`)
    for (const body of rules) {
      assert.doesNotMatch(body, /overflow(-y)?\s*:\s*(auto|scroll)|max-height|overscroll-behavior/, `${file} ${selector} must not scroll on its own`)
    }
  }
})
