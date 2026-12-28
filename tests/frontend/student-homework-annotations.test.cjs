// Students see the teacher's current annotations on their submitted homework pictures: the detail
// thumbnails and the full-size preview overlay each picture's Annotation Document (ADR-0007).
// Executes the actual HomeworkDetail.vue and the shared HomeworkAnnotationOverlay.vue with real Vue
// refs; only the homework request, toast, lifecycle registration, canvas and child components are replaced.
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
const { parse, compileScript, compileTemplate } = req('@vue/compiler-sfc')
const settleZoom = () => new Promise(resolve => setTimeout(resolve, 200))
const flush = async () => { for (let i = 0; i < 6; i++) { await new Promise(r => setImmediate(r)); await vue.nextTick() } }

const MARKS = JSON.stringify({ version: 1, marks: [
  { id: 'm1', batchId: 'b1', type: 'check', color: '#e11d48', width: 0.004, x: 0.5, y: 0.5, size: 0.07 },
  { id: 'm2', batchId: 'b1', type: 'text', color: '#e11d48', width: 0.004, x: 0.1, y: 0.1, text: '很好', fontSize: 0.035 },
] })
const reviewed = {
  id: 'hw-1', studentId: 'student-a', subject: 2, title: 'Equations', status: 3, homeworkType: 'Normal',
  createdAt: '2026-10-20T08:00:00Z', gradingType: 'Points', maxScore: 100,
  detail: {
    imagePaths: ['uploads/homework/hw-1/student-a/a.jpg', 'uploads/homework/hw-1/student-a/b.jpg'],
    gradeValue: 92,
    annotations: [{ id: 'an-1', sourceImagePath: 'uploads/homework/hw-1/student-a/a.jpg', documentJson: MARKS, updatedAt: '2026-10-21T08:00:00Z' }],
  },
}

function harness(extraGlobals = {}) {
  const cache = new Map()
  const scope = vue.effectScope()
  /** What Back closes, the topmost open layer last. */
  const layers = []
  const back = () => layers.filter(layer => layer.open.value).at(-1)?.close()
  const context = vm.createContext({ console, Date, Math, JSON, Promise, Set, Map, setTimeout, clearTimeout, ...extraGlobals })
  const module = base => fs.existsSync(base + '.ts') ? base + '.ts' : path.join(base, 'index.ts')
  function load(filename, source = fs.readFileSync(filename, 'utf8')) {
    if (cache.has(filename)) return cache.get(filename)
    const exports = {}; cache.set(filename, exports)
    const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    const resolve = name => {
      if (name === 'vue') return { ...vue, onMounted: () => {}, onBeforeUnmount: () => {} }
      if (name === '@/composables/useHomework') return { useHomework: () => ({ fetchHomeworkDetail: async () => ({ success: true, data: reviewed }) }) }
      if (name === '@shared/composables/useBackClose') return { useBackClose: (open, close) => layers.push({ open, close }) }
      if (name === '@shared/composables/useToast') return { useToast: () => ({ showToast: () => {} }) }
      if (name.endsWith('.vue')) return { __esModule: true, default: { name, render: () => null } }
      if (name.startsWith('@shared/')) return load(module(path.join(shared, name.slice(8))))
      if (name.startsWith('@/')) return load(module(path.join(frontend, 'src', name.slice(2))))
      if (name.startsWith('.')) return load(module(path.resolve(path.dirname(filename), name)))
      throw new Error(`Unexpected import ${name}`)
    }
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(resolve, exports)
    return exports
  }
  function component(filename, props) {
    const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
    const script = compileScript(descriptor, { id: 'under-test' })
    const ui = scope.run(() => load(filename + '.script', script.content).default.setup(props, { expose: () => {}, emit: () => {} }))
    if (!descriptor.template) return { ui }
    const template = compileTemplate({ source: descriptor.template.content, filename, id: 'under-test', compilerOptions: { bindingMetadata: script.bindings } })
    assert.deepEqual(template.errors, [])
    const render = load(filename + '.render', template.code).render
    return { ui, render: () => rendered(() => render({ $slots: {} }, [], props, vue.proxyRefs(ui), {}, {})) }
  }
  return { back, component, stop: () => scope.stop() }
}

// Scoped slots (the preview overlay) are left for the test to call with its own arguments.
function collect(node, out = []) {
  if (node == null || node?.type === vue.Comment) return out
  if (Array.isArray(node)) { node.forEach(x => collect(x, out)); return out }
  out.push(node)
  if (typeof node !== 'object') return out
  if (Array.isArray(node.children) || typeof node.children === 'string') collect(node.children, out)
  else if (node.children && typeof node.children === 'object') for (const [k, slot] of Object.entries(node.children)) if (k !== '_' && k !== 'overlay' && typeof slot === 'function') collect(slot(), out)
  return out
}
function rendered(render) {
  let nodes
  const renderer = vue.createRenderer({ createComment: () => ({}), createText: () => ({}), createElement: () => ({}), setElementText: () => {}, patchProp: () => {}, insert: () => {}, remove: () => {}, parentNode: () => null, nextSibling: () => null })
  const app = renderer.createApp({ render: () => { nodes = collect(render()); return null } })
  app.mount({}); app.unmount()
  return { nodes, named: suffix => nodes.filter(x => x?.type?.name?.endsWith(suffix)) }
}
const overlayAt = (preview, index, scale = 1) => collect(preview.children.overlay({ index, scale }))
  .filter(x => x?.type?.name?.endsWith('/HomeworkAnnotationOverlay.vue'))

test('compact grading and review feedback retain legacy values without inventing missing scores', () => {
  const h = harness()
  try {
    const detail = h.component(path.join(frontend, 'src/components/HomeworkDetail.vue'), vue.reactive({ visible: true, homeworkId: 'hw-1' }))
    for (const sample of [
      { gradingType: undefined, maxScore: undefined, score: 0, badge: '100 分制', result: '得分：0 / 100 分' },
      { gradingType: 'Points', maxScore: 120, gradeValue: 85.5, badge: '120 分制', result: '得分：85.5 / 120 分' },
      { gradingType: 'Percentage', gradeValue: 0, badge: '正确率', result: '正确率：0%' },
      { gradingType: 'Points', gradeValue: null, score: null, badge: '100 分制', result: '' },
      { gradingType: 'CommentOnly', gradeValue: 99, reviewComments: '表达清楚。', badge: '不计分', result: '' },
    ]) {
      detail.ui.homework.value = { ...reviewed, gradingType: sample.gradingType, maxScore: sample.maxScore,
        detail: { imagePaths: [], gradeValue: sample.gradeValue, score: sample.score, reviewComments: sample.reviewComments } }
      assert.equal(detail.ui.gradingDescription.value, sample.badge)
      assert.equal(detail.ui.reviewResultText.value, sample.result)
      const nodes = detail.render().nodes
      const panel = nodes.find(node => node?.props?.class === 'detail-section review-section')
      assert.equal(Boolean(panel), Boolean(sample.result || sample.reviewComments), 'empty feedback renders no panel')
      assert.equal(nodes.filter(node => /\bgrading-badge\b/.test(node?.props?.class)).length, 1, 'the grading scheme is a single header badge')
    }
  } finally { h.stop() }
})

test('a reviewed detail leads with the result, numbers its pictures and keeps appending secondary', async () => {
  const h = harness()
  try {
    const detail = h.component(path.join(frontend, 'src/components/HomeworkDetail.vue'), vue.reactive({ visible: true, homeworkId: 'hw-1' }))
    await detail.ui.loadDetail(); await flush()
    const nodes = detail.render().nodes
    const at = cls => nodes.findIndex(node => node?.props?.class === cls)
    assert(at('detail-section review-section') >= 0 && at('detail-section review-section') < at('image-grid'), 'the review result comes before the submission')
    assert.equal(nodes.find(node => node?.props?.class === 'review-result-value').children, '92', 'the number is its own large span')
    assert.equal(nodes.filter(node => node?.props?.class === 'image-index').map(node => node.children).join(), '1,2')
    assert.equal(nodes.filter(node => node?.props?.class === 'image-mark').length, 1, 'only the annotated picture carries the 批注 badge')
    const quota = nodes.find(node => node?.props?.class === 'upload-quota')
    assert(quota, 'appending shows how many pictures are already uploaded')
    const button = nodes.find(node => node?.type === 'button' && /\baction-btn\b/.test(node?.props?.class ?? ''))
    assert.equal(button.props.class, 'action-btn outline', 'appending to reviewed work is an outlined, secondary action')

    detail.ui.homework.value = { ...reviewed, status: 1, detail: { imagePaths: [] } }
    const pendingNodes = detail.render().nodes
    assert.equal(pendingNodes.some(node => node?.props?.class === 'upload-quota'), false, 'first submission has no quota line')
    assert.equal(pendingNodes.find(node => node?.type === 'button' && /\baction-btn\b/.test(node?.props?.class ?? '')).props.class, 'action-btn primary')
  } finally { h.stop() }
})

test('submitting expands inside the detail drawer and its footer sends the panel', async () => {
  let nativeConfirms = 0
  const h = harness({ window: { confirm: () => { nativeConfirms++; return true } }, HTMLElement: class {} })
  try {
    const detail = h.component(path.join(frontend, 'src/components/HomeworkDetail.vue'), vue.reactive({ visible: true, homeworkId: 'hw-1' }))
    await detail.ui.loadDetail(); await flush()
    const panelOf = nodes => nodes.findIndex(node => node?.type?.name?.endsWith('/HomeworkSubmitPanel.vue'))
    const buttons = nodes => nodes.filter(node => node?.type === 'button' && /\baction-btn\b/.test(node?.props?.class ?? ''))
    assert.equal(panelOf(detail.render().nodes), -1, 'nothing is expanded until the student asks')

    buttons(detail.render().nodes).find(node => node.props.class === 'action-btn outline').props.onClick()
    await flush()
    let nodes = detail.render().nodes
    const review = nodes.findIndex(node => node?.props?.class === 'detail-section review-section')
    assert(panelOf(nodes) >= 0 && panelOf(nodes) < review, 'the panel opens near the top, above the review')
    assert.equal(buttons(nodes).length, 2, 'the footer holds only 取消 and the submit button')
    assert.equal(nodes.find(node => node?.props?.class === 'composer-summary').children, '添加图片或写下留言后即可提交')
    assert.equal(buttons(nodes).find(node => /composer-submit/.test(node.props.class)).props.disabled, true)

    const discardDialog = () => detail.render().nodes.find(node => node?.type?.name?.endsWith('/ConfirmDialog.vue'))
    buttons(nodes).find(node => /composer-cancel/.test(node.props.class)).props.onClick()
    assert.equal(detail.ui.composer.value, null, 'an empty panel closes without asking')
    assert.equal(discardDialog().props.visible, false)

    detail.ui.openComposer('normal')
    detail.ui.normalDraft.comments = '第 3 题不确定'
    detail.ui.handleClose()
    assert.equal(detail.ui.composer.value, 'normal', 'closing the drawer keeps a draft unless the student confirms')
    let dialog = discardDialog()
    assert.equal(dialog.props.visible, true, 'the portal asks in its own dialog')
    assert.equal(dialog.props.title, '放弃已选的图片和留言？')
    assert.equal(dialog.props['confirm-text'], '放弃')
    assert.ok('managed-focus' in dialog.props, 'the dialog keeps focus and answers Escape')
    dialog.props.onCancel()
    assert.equal(discardDialog().props.visible, false)
    assert.equal(detail.ui.composer.value, 'normal', 'cancelling keeps the draft')
    assert.equal(detail.ui.normalDraft.comments, '第 3 题不确定')
    h.back()
    assert.equal(discardDialog().props.visible, true, 'Back asks before the draft goes, too')
    // The question is a layer of its own (ConfirmDialog.vue); a second Back declines it.
    discardDialog().props.onCancel()
    assert.equal(discardDialog().props.visible, false)
    assert.equal(detail.ui.composer.value, 'normal')

    detail.ui.cancelComposer()
    discardDialog().props.onConfirm()
    assert.equal(detail.ui.composer.value, null)
    assert.equal(detail.ui.normalDraft.comments, '', 'discarding clears the draft')
    assert.equal(discardDialog().props.visible, false)
    assert.equal(nativeConfirms, 0, 'the browser confirm box is never used')

    detail.ui.homework.value = { ...reviewed, homeworkType: 'PeriodicCheckIn', status: 1 }
    detail.ui.openDailySubmit('2026-12-08')
    nodes = detail.render().nodes
    const checkIn = nodes.find(node => node?.type?.name?.endsWith('/CheckInSubmitPanel.vue'))
    assert.equal(checkIn.props.date, '2026-12-08', 'check-in also expands in place')
    assert.equal(panelOf(nodes), -1)
  } finally { h.stop() }
})

test('key dates read as one row: set, due (or unlimited) and handed in, ahead of the review', async () => {
  const h = harness()
  try {
    const detail = h.component(path.join(frontend, 'src/components/HomeworkDetail.vue'), vue.reactive({ visible: true, homeworkId: 'hw-1' }))
    await detail.ui.loadDetail(); await flush()
    const textOf = node => collect(node.children).filter(x => typeof x === 'string').join('').replace(/\s+/g, ' ').trim()
    const facts = nodes => nodes.filter(node => node?.type === 'div' && /^fact\b/.test(node?.props?.class ?? ''))
    const read = nodes => facts(nodes).map(node => textOf(node))
    const assignedAt = new Date(2026, 9, 21, 12).toISOString()
    const submittedAt = new Date(2026, 9, 22, 9, 5).toISOString()

    detail.ui.homework.value = { ...reviewed, assignedAt, detail: { ...reviewed.detail, submittedAt } }
    let nodes = detail.render().nodes
    // Dates outside the current year carry it, so the expectation holds after 2026 too.
    const year = new Date().getFullYear() === 2026 ? '' : '2026年'
    assert.deepEqual(read(nodes), [`布置${year}10月21日 周三`, '截止不限', `提交${year}10月22日 09:05`], 'assignedAt wins over createdAt and a missing deadline reads 不限')
    const time = nodes.find(node => node?.type === 'time' && node.props.datetime === submittedAt)
    assert(time, 'the handed-in time keeps its machine-readable value')
    assert.equal(time.props.title, '2026年10月22日 周四 09:05', 'hovering shows the full moment')
    const at = cls => nodes.findIndex(node => node?.props?.class === cls)
    assert(at('detail-facts') >= 0 && at('detail-facts') < at('detail-section review-section'), 'the dates lead, the review follows')

    detail.ui.homework.value = { ...reviewed, status: 1, assignedAt: null, detail: { imagePaths: [], submittedAt } }
    nodes = detail.render().nodes
    assert.equal(read(nodes).length, 2, 'pending work has no handed-in cell')
    assert.match(read(nodes)[0], /^布置(\d+年)?\d+月\d+日 周[日一二三四五六]$/, 'legacy rows fall back to createdAt')
    assert.equal(nodes.some(node => node?.props?.class === 'detail-section' && textOf(node).startsWith('我的提交')), false, 'no empty 我的提交 section')
  } finally { h.stop() }
})

test('the deadline counts down for pending work and flags overdue work like the list card', () => {
  const h = harness()
  try {
    const detail = h.component(path.join(frontend, 'src/components/HomeworkDetail.vue'), vue.reactive({ visible: true, homeworkId: 'hw-1' }))
    const now = new Date()
    const endOfDay = offset => new Date(now.getFullYear(), now.getMonth(), now.getDate() + offset, 23, 59, 59, 999).toISOString()
    for (const [status, deadline, expected] of [
      [1, endOfDay(3), { text: '还剩 3 天', tone: 'later' }],
      [1, endOfDay(1), { text: '明天截止', tone: 'soon' }],
      [1, endOfDay(0), { text: '今天截止', tone: 'soon' }],
      [1, new Date(now.getTime() - 3_600_000).toISOString(), { text: '已过截止', tone: 'overdue' }],
      [2, new Date(now.getTime() - 3_600_000).toISOString(), { text: '已过截止', tone: 'overdue' }],
      [2, endOfDay(3), null],
      [3, new Date(now.getTime() - 3_600_000).toISOString(), null],
      [1, undefined, null],
      [1, 'not-a-date', null],
    ]) {
      detail.ui.homework.value = { ...reviewed, status, deadline }
      assert.equal(JSON.stringify(detail.ui.deadlineHint.value), JSON.stringify(expected), `${status} ${deadline}`)
    }
  } finally { h.stop() }
})

test('a reviewed picture shows the teacher annotations in the thumbnail and the full-size preview', async () => {
  const h = harness()
  try {
    const detail = h.component(path.join(frontend, 'src/components/HomeworkDetail.vue'), vue.reactive({ visible: true, homeworkId: 'hw-1' }))
    await detail.ui.loadDetail(); await flush()
    let view = detail.render()
    const thumbs = view.named('/HomeworkAnnotationThumbnail.vue')
    assert.equal(thumbs.length, 2, 'every submitted picture renders through the annotation thumbnail')
    assert.equal(thumbs[0].props['document-json'], MARKS, 'the annotated picture carries its current document')
    assert.equal(thumbs[1].props['document-json'], undefined, 'a picture without annotations stays the original')
    assert.match(thumbs[0].props['image-url'], /a\.jpg&size=medium$/, 'the original upload is still the image source')
    assert.match(thumbs[0].props.alt, /含教师批注/)

    thumbs[0].props.onClick()
    await flush()
    view = detail.render()
    const preview = view.named('/ImagePreview.vue')[0]
    assert.equal(preview.props.visible, true)
    assert.match(preview.props['image-urls'][0], /a\.jpg&size=full$/)
    const overlay = overlayAt(preview, 0, 2.5)
    assert.equal(overlay.length, 1, 'the full-size preview draws the annotations over the picture')
    assert.equal(overlay[0].props['document-json'], MARKS)
    assert.equal(overlay[0].props.scale, 2.5, 'the overlay follows the preview zoom')
    assert.equal(overlayAt(preview, 1).length, 0, 'an unannotated picture has no overlay')
    assert.equal(view.named('/HomeworkPageNotes.vue')[0].props['document-json'], MARKS)
    preview.props['onUpdate:index'](1)
    assert.equal(detail.render().named('/HomeworkPageNotes.vue')[0].props['document-json'], undefined)
  } finally { h.stop() }
})

test('check-in photos in the same preview never pick up homework annotations', async () => {
  const h = harness()
  try {
    const detail = h.component(path.join(frontend, 'src/components/HomeworkDetail.vue'), vue.reactive({ visible: true, homeworkId: 'hw-1' }))
    await detail.ui.loadDetail(); await flush()
    detail.ui.openDailyPreview({ date: '2026-10-20', status: 'submitted', imageCount: 1, imagePaths: ['uploads/checkin/day.jpg'] })
    const preview = detail.render().named('/ImagePreview.vue')[0]
    assert.equal(overlayAt(preview, 0).length, 0)
  } finally { h.stop() }
})

test('the overlay draws every mark and sizes its backing store to the zoom within the canvas limit', async () => {
  const calls = []
  const ctx = new Proxy({}, {
    get: (target, key) => key in target ? target[key] : (...args) => { calls.push([key, ...args]) },
    set: (target, key, value) => { target[key] = value; return true },
  })
  const window = { devicePixelRatio: 2 }
  const h = harness({ window, ResizeObserver: class { observe() {} disconnect() {} } })
  try {
    const props = vue.reactive({ documentJson: MARKS, scale: 1 })
    const { ui } = h.component(path.join(shared, 'components/data/HomeworkAnnotationOverlay.vue'), props)
    const canvas = { clientWidth: 400, clientHeight: 300, width: 0, height: 0, getContext: () => ctx }
    ui.canvasRef.value = canvas

    ui.redraw()
    assert.deepEqual([canvas.width, canvas.height], [800, 600])
    assert.ok(calls.some(([name]) => name === 'stroke'), 'the check mark is stroked')
    assert.ok(calls.some(([name, text]) => name === 'fillText' && text === '很好'), 'the text mark is written')

    canvas.clientWidth = 200
    canvas.clientHeight = 150
    ui.redraw()
    assert.equal(parseFloat(ctx.font.split(' ')[1]).toFixed(2), '7.00')
    assert.equal(ctx.lineWidth, .8, 'thin strokes scale with the page')
    assert.deepEqual(calls.filter(([name]) => name === 'fillText').at(-1), ['fillText', '很好', 20, 15])
    canvas.clientWidth = 400
    canvas.clientHeight = 300
    ui.redraw()

    // A pinch changes the zoom every frame; the canvas is re-rasterised once, after it settles.
    for (const scale of [1.5, 2, 2.5, 3]) { props.scale = scale; await flush() }
    assert.deepEqual([canvas.width, canvas.height], [800, 600], 'no reallocation while the zoom is still changing')
    await settleZoom()
    assert.deepEqual([canvas.width, canvas.height], [2400, 1800], 'the settled zoom redraws at the zoomed resolution')

    canvas.clientWidth = 1600; canvas.clientHeight = 1200; props.scale = 5; await flush(); await settleZoom()
    assert.ok(canvas.width * canvas.height <= 16_000_000, 'the backing store stays under the browser canvas limit')
  } finally { h.stop() }
})
