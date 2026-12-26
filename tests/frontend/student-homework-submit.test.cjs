// Submitting homework and checking in happen in panels that expand inside the homework detail
// drawer. These tests execute the actual drafts (useHomeworkSubmission.ts) and panel SFCs with real
// Vue refs; only the upload request, homework API, toast and child components are replaced.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/user_portal/frontend')
const req = createRequire(path.join(frontend, 'package.json'))
const ts = req('typescript')
const vue = req('vue')
const { parse, compileScript, compileTemplate } = req('@vue/compiler-sfc')
const flush = async () => { for (let i = 0; i < 6; i++) { await new Promise(r => setImmediate(r)); await vue.nextTick() } }
const image = name => ({ name, type: 'image/png' })
const ok = partId => ({ ok: true, json: async () => ({ partId }) })

function deferred() {
  let resolve
  const promise = new Promise(r => { resolve = r })
  return { promise, resolve }
}

function sandbox({ upload = async () => ok('p') } = {}) {
  const calls = { submit: [], daily: [], toast: [] }
  const scope = vue.effectScope()
  let urls = 0
  const context = vm.createContext({
    console, Date, Math, JSON, Promise, Set, Map, setTimeout, clearTimeout,
    URL: { createObjectURL: () => `blob:${++urls}`, revokeObjectURL: () => {} },
    FormData: class { append() {} },
  })
  const cache = new Map()
  const resolve = name => {
    if (name === 'vue') return { ...vue, onMounted: () => {}, onBeforeUnmount: () => {} }
    if (name === '@/composables/useAuth') return { useAuth: () => ({ apiFetch: (_url, init) => upload(init) }) }
    if (name === '@/composables/useHomework') return { useHomework: () => ({
      submitHomework: async (id, body) => { calls.submit.push({ id, body }); return { success: true } },
      dailySubmit: async (id, body) => { calls.daily.push({ id, date: body.date, partIds: body.partIds }); return { success: true } },
    }) }
    if (name === '@shared/composables/useToast') return { useToast: () => ({ showToast: message => calls.toast.push(message) }) }
    if (name === '@/composables/useHomeworkSubmission') return loadFile(path.join(frontend, 'src/composables/useHomeworkSubmission.ts'))
    if (name.endsWith('.vue')) return { __esModule: true, default: { name, render: () => null } }
    throw new Error(`Unexpected import ${name}`)
  }
  const load = source => {
    const exports = {}
    const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(resolve, exports)
    return exports
  }
  const loadFile = file => {
    if (!cache.has(file)) cache.set(file, load(fs.readFileSync(file, 'utf8')))
    return cache.get(file)
  }
  const drafts = loadFile(path.join(frontend, 'src/composables/useHomeworkSubmission.ts'))
  const panel = (file, props) => {
    const filename = path.join(frontend, 'src/components', file)
    const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
    const script = compileScript(descriptor, { id: 'under-test' })
    const ui = scope.run(() => load(script.content).default.setup(props, { expose: () => {}, emit: () => {} }))
    const template = compileTemplate({ source: descriptor.template.content, filename, id: 'under-test', compilerOptions: { bindingMetadata: script.bindings } })
    assert.deepEqual(template.errors, [])
    const render = load(template.code).render
    return () => rendered(() => render({ $slots: {} }, [], props, vue.proxyRefs(ui), {}, {}))
  }
  return { calls, drafts, panel, run: fn => scope.run(fn), stop: () => scope.stop() }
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
  return nodes
}
const byClass = (nodes, cls) => nodes.filter(node => typeof node?.props?.class === 'string' && node.props.class.split(' ').includes(cls))
const text = node => typeof node.children === 'string' ? node.children : (node.children || []).map(child => typeof child === 'string' ? child : text(child)).join('')

const pending = { id: 'hw-1', title: 'Equations', status: 1, homeworkType: 'Normal', detail: { imagePaths: [] } }
const reviewed = { id: 'hw-2', title: 'Reading', status: 3, homeworkType: 'Normal', detail: { imagePaths: ['a.jpg', 'b.jpg', 'c.jpg'] } }

test('a first submission starts from the photo picker and the summary says what is missing', () => {
  const s = sandbox()
  try {
    const draft = s.run(() => vue.reactive(s.drafts.useNormalSubmission(vue.ref(pending), () => {})))
    const nodes = s.panel('HomeworkSubmitPanel.vue', vue.reactive({ draft }))()
    const picker = nodes.find(node => node?.type?.name?.endsWith('/PhotoPicker.vue'))
    assert.equal(picker.props['start-number'], 1)
    assert.equal(picker.props.limit, 9)
    const empty = s.panel('PhotoPicker.vue', vue.reactive({ draft, limit: 9, startNumber: 1, noun: '图片' }))()
    assert.equal(byClass(empty, 'dropzone').length, 1, 'a mouse gets one place to click or drop on')
    assert.deepEqual(byClass(empty, 'source-tile').map(node => text(node)), ['拍照', '从相册选'], 'a finger gets the camera and the album')
    assert.equal(empty.some(node => node?.type?.name?.endsWith('/UploadThumbGrid.vue')), false)
    assert.equal(byClass(nodes, 'quota-note').length, 0, 'the running total only matters when appending')
    assert.equal(text(byClass(nodes, 'composer-title')[0]), '提交作业')
    assert.equal(draft.submitSummary, '添加图片或写下留言后即可提交')
    assert.equal(draft.canSubmitNow, false)

    draft.comments = '只写留言'
    assert.equal(draft.submitSummary, '只提交留言')
    assert.equal(draft.hasDraft, true)
  } finally { s.stop() }
})

test('appending numbers new pictures after the submitted ones and keeps the review', () => {
  const s = sandbox()
  try {
    const draft = s.run(() => vue.reactive(s.drafts.useNormalSubmission(vue.ref(reviewed), () => {})))
    assert.equal(draft.appendNote, '已提交 3 张，新图片接在后面，批阅结果保持不变。')
    assert.equal(draft.addFiles([image('a.png'), { name: 'notes.txt', type: 'text/plain' }, image('b.png')]), 2, 'only images are kept')
    draft.comments = '补拍第 5 题'

    const nodes = s.panel('HomeworkSubmitPanel.vue', vue.reactive({ draft }))()
    assert.equal(nodes.find(node => node?.type?.name?.endsWith('/PhotoPicker.vue')).props['start-number'], 4)
    const picker = s.panel('PhotoPicker.vue', vue.reactive({ draft, limit: 9, startNumber: 4, noun: '图片' }))()
    assert.equal(picker.find(node => node?.type?.name?.endsWith('/UploadThumbGrid.vue')).props['start-number'], 4)
    assert.equal(s.calls.toast.join(), '只能添加图片文件', 'a skipped file is explained')
    assert.equal(text(byClass(nodes, 'composer-title')[0]), '继续上传')
    assert.equal(text(byClass(nodes, 'quota-note')[0]).trim(), '提交后本作业共 5 / 30 张')
    assert.equal(nodes.find(node => node?.type === 'textarea').props.placeholder, '留空则保留原来的留言')
    assert.equal(draft.submitSummary, '本次 2 张图片 · 附留言')
  } finally { s.stop() }
})

test('uploads report progress, a failed picture retries in place, and submitting waits for it', async () => {
  const replies = []
  const s = sandbox({ upload: () => { const d = deferred(); replies.push(d); return d.promise } })
  try {
    const receipts = []
    const draft = s.run(() => vue.reactive(s.drafts.useNormalSubmission(vue.ref(pending), sent => receipts.push(sent))))
    draft.addFiles([image('a.png'), image('b.png')])

    const submitting = draft.submit()
    await flush()
    assert.equal(draft.submitLabel, '上传中 0/2')
    assert.equal(draft.submitSummary, '提交完成前请不要关闭')
    replies[0].resolve(ok('p1')); await flush()
    assert.equal(draft.submitLabel, '上传中 1/2')
    assert.equal(draft.progress, 50)
    replies[1].resolve({ ok: false }); await submitting

    assert.equal(s.calls.submit.length, 0, 'nothing is submitted while a picture failed')
    assert.equal(draft.submitSummary, '1 张上传失败，重试或移除后再提交')
    assert.equal(draft.isError, true)
    assert.equal(draft.submitLabel, '重试并提交')
    assert.equal(draft.progress, null)
    assert.equal(s.calls.toast.length, 1, 'one message for the whole send, not one per picture')

    const retrying = draft.retryUpload(1)
    await flush()
    assert.equal(draft.canSubmitNow, false, 'submit waits for the retry')
    await draft.submit()
    assert.equal(s.calls.submit.length, 0)
    replies[2].resolve(ok('p2')); await retrying

    assert.equal(draft.submitSummary, '本次 2 张图片')
    await draft.submit()
    assert.equal(replies.length, 3, 'already uploaded pictures are not sent again')
    assert.equal(JSON.stringify(s.calls.submit), JSON.stringify([{ id: 'hw-1', body: { partIds: ['p1', 'p2'] } }]))
    assert.equal(JSON.stringify(receipts), JSON.stringify([{ images: 2, hasNote: false }]))
    assert.equal(draft.images.length, 0, 'a successful submission clears the draft')
  } finally { s.stop() }
})

test('pictures are submitted in the order the student arranged, and a replaced one is uploaded again', async () => {
  const sent = []
  const s = sandbox({ upload: async () => { sent.push(sent.length + 1); return ok(`p${sent.length}`) } })
  try {
    const draft = s.run(() => vue.reactive(s.drafts.useNormalSubmission(vue.ref(pending), () => {})))
    draft.addFiles([image('a.png'), image('b.png'), image('c.png')])
    const names = () => draft.images.map(item => item.file.name).join()
    assert.equal(draft.moveImage(2, 0), true)
    assert.equal(names(), 'c.png,a.png,b.png')
    assert.equal(draft.moveImage(0, 3), false, 'a place outside the set is ignored')
    assert.equal(draft.moveImage(-1, 1), false)
    assert.equal(names(), 'c.png,a.png,b.png')

    await draft.retryUpload(1)
    assert.equal(draft.images[1].partId, 'p1')
    assert.equal(draft.replaceImage(1, { name: 'notes.txt', type: 'text/plain' }), false)
    assert.equal(draft.images[1].partId, 'p1', 'a file that is not a picture changes nothing')
    assert.equal(draft.replaceImage(1, image('a2.png')), true)
    assert.equal(names(), 'c.png,a2.png,b.png', 'the new picture keeps the place')
    assert.equal(draft.images[1].partId, null)

    const submitting = draft.submit()
    assert.equal(draft.moveImage(0, 1), false, 'the order is fixed while sending')
    assert.equal(draft.replaceImage(0, image('x.png')), false)
    await submitting
    assert.equal(JSON.stringify(s.calls.submit[0].body.partIds), JSON.stringify(['p2', 'p3', 'p4']))
  } finally { s.stop() }
})

test('check-in photos upload as soon as they are chosen and sign in once all are ready', async () => {
  const replies = []
  const s = sandbox({ upload: () => { const d = deferred(); replies.push(d); return d.promise } })
  try {
    const receipts = []
    const draft = s.run(() => vue.reactive(s.drafts.useCheckInSubmission(vue.ref('hw-9'), vue.ref('2026-12-08'), sent => receipts.push(sent))))
    assert.equal(draft.submitSummary, '拍照或从相册选择今天的照片')

    draft.addFiles([image('a.png'), image('b.png')])
    await flush()
    assert.equal(replies.length, 1, 'photos upload one at a time')
    assert.equal(draft.submitSummary, '照片上传中…')
    assert.equal(draft.progress, 0)
    replies[0].resolve(ok('c1')); await flush()
    replies[1].resolve({ ok: false }); await flush()
    assert.equal(draft.submitSummary, '1 张上传失败，重试或移除后再签到')
    assert.equal(draft.canSubmitNow, false)

    draft.retryUpload(1); await flush()
    replies[2].resolve(ok('c2')); await flush()
    assert.equal(draft.submitSummary, '2 张照片已就绪')
    await draft.submit()
    assert.equal(JSON.stringify(s.calls.daily), JSON.stringify([{ id: 'hw-9', date: '2026-12-08', partIds: ['c1', 'c2'] }]))
    assert.equal(JSON.stringify(receipts), JSON.stringify([{ images: 2, hasNote: false }]))

    const nodes = s.panel('CheckInSubmitPanel.vue', vue.reactive({ draft, date: '2026-12-08' }))()
    assert.equal(text(byClass(nodes, 'composer-note')[0]), '12月8日 · 照片选好后会自动上传')
    assert.equal(nodes.find(node => node?.type?.name?.endsWith('/PhotoPicker.vue')).props.noun, '照片')
    const picker = s.panel('PhotoPicker.vue', vue.reactive({ draft, limit: 9, startNumber: 1, noun: '照片' }))()
    assert.equal(picker.filter(node => node?.type === 'input' && node.props.capture === 'environment').length, 1, 'the camera stays one tap away')
  } finally { s.stop() }
})
