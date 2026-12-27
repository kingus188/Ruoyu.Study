const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const frontend = path.resolve(__dirname, '../../src/teacher_portal/frontend')
const vue = require(path.join(frontend, 'node_modules/vue'))
const ts = require(path.join(frontend, 'node_modules/typescript'))
const { parse, compileScript, compileTemplate } = require(path.join(frontend, 'node_modules/@vue/compiler-sfc'))
const settle = async () => { await Promise.resolve(); await vue.nextTick(); await Promise.resolve() }

function component(filename, props, overrides = {}) {
  const calls = [], events = [], toasts = []
  const methods = {
    updateAssignment: async (...args) => { calls.push(['update', ...args]); return { success: true } },
    deleteAssignment: async (...args) => { calls.push(['delete', ...args]); return { success: true } },
    ...overrides,
  }
  const modules = name => {
    if (name === 'vue') return { ...vue, onBeforeUnmount: vue.onScopeDispose, useId: () => 'fixture-id' }
    if (name === '@/composables/useEnumOptions') return { useEnumOptions: () => ({ enumOptions: vue.ref({ grades: [] }) }) }
    if (name === '@/composables/useHomework') return {
      ...load(fs.readFileSync(path.join(frontend, 'src/composables/useHomework.ts'), 'utf8')),
      useHomework: () => methods,
    }
    if (name === '@/composables/useAuth') return { useAuth: () => ({ apiFetch: methods.apiFetch }) }
    if (['@shared/composables/useBackClose', '@shared/composables/useLeaveGuard'].includes(name)) return load(fs.readFileSync(path.join(__dirname, `../../src/ruoyu.common/frontend/shared${name.slice(7)}.ts`), 'utf8'))
    if (name === '@shared/composables/useToast') return { useToast: () => ({ showToast: (...args) => toasts.push(args) }) }
    if (name.endsWith('/utils/url')) return { resolveImageUrl: value => value }
    if (name.endsWith('/utils/imageState')) return { vImageState: {} }
    if (name.endsWith('.vue')) return { default: { name, render: () => null } }
    throw new Error(`Unexpected import ${name}`)
  }
  const context = vm.createContext({ URL, URLSearchParams, AbortController, FormData, console, Date, window: { addEventListener() {}, removeEventListener() {} } })
  function load(source) {
    const exports = {}
    const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(modules, exports)
    return exports
  }
  const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
  const script = compileScript(descriptor, { id: 'assignment' })
  const compiled = compileTemplate({ source: descriptor.template.content, filename, id: 'assignment', compilerOptions: { bindingMetadata: script.bindings } })
  assert.deepEqual(compiled.errors, [])
  const scope = vue.effectScope()
  const emit = (...args) => { events.push(args); if (args[0] === 'update:modelValue') props.modelValue = args[1] }
  const ui = scope.run(() => load(script.content).default.setup(props, { expose: () => {}, emit }))
  const render = load(compiled.code).render
  const ctx = vue.proxyRefs({ ...ui, $emit: emit })
  return { ui, calls, events, toasts, stop: () => scope.stop(), render: () => render(ctx, [], props, ctx, {}, {}) }
}
const teacher = name => path.join(frontend, 'src/components', name + '.vue')
const homework = (extra = {}) => ({ id: 'assignment-1', title: 'Practice', homeworkType: 'Normal', canEdit: true,
  canDelete: true, assignmentVersion: 3, attachments: [{ kind: 'image', imagePath: 'old.jpg' }, { kind: 'link', url: 'https://example.org' }], ...extra })

test('worksheet selection keeps each question ID once and invalidates the reviewed PDF on reorder or title change', async () => {
  const props = vue.reactive({ studentId: 'student', studentName: 'Learner', studentGrade: '7', subject: 2,
    subjectName: 'Math', title: 'Practice', disabled: false })
  const snapshots = []
  const c = component(teacher('WorksheetPicker'), props, {
    apiFetch: async (url, options) => {
      if (options.method === 'POST') {
        snapshots.push(JSON.parse(options.body).ids)
        return Response.json({ data: { worksheetId: 'preview-' + snapshots.length } })
      }
      return new Response('%PDF-', { headers: { 'Content-Type': 'application/pdf' } })
    },
  })
  try {
    c.ui.add({ id: 'question-a', grade: 7 })
    c.ui.add({ id: 'question-b', grade: 6 })
    c.ui.add({ id: 'question-a', grade: 7 })
    await c.ui.preview()
    assert.deepEqual(snapshots, [['question-a', 'question-b']])
    assert.equal(c.ui.approved.value, false)
    c.ui.approved.value = true
    assert.deepEqual(c.events.at(-1), ['change', 2, 'preview-1'])
    c.ui.move(1, -1)
    assert.deepEqual(c.events.at(-1), ['change', 2, ''])
    await c.ui.preview()
    assert.deepEqual(snapshots[1], ['question-b', 'question-a'])
    c.ui.approved.value = true
    props.title = 'New title'
    assert.deepEqual(c.events.at(-1), ['change', 2, ''])
    assert.equal(c.ui.bytes.value, undefined)
  } finally { c.stop() }
})

test('worksheet catalog button takes an added question back out and stops at 100 questions', () => {
  const props = vue.reactive({ studentId: 'student', studentName: 'Learner', studentGrade: '7', subject: 2,
    subjectName: 'Math', title: 'Practice', disabled: false })
  const c = component(teacher('WorksheetPicker'), props, { apiFetch: async () => Response.json({ data: [], totalPages: 0 }) })
  try {
    const q = id => ({ id, grade: 7, type: 1, level: 1, content: id, contentFormat: 'plain', picturePaths: [], options: [] })
    c.ui.toggle(q('question-a'))
    c.ui.toggle(q('question-b'))
    c.ui.toggle(q('question-a'))
    assert.deepEqual(Array.from(c.ui.selected.value, item => item.id), ['question-b'])
    assert.deepEqual(c.events.at(-1), ['change', 1, ''])
    for (let i = 0; i < 120; i++) c.ui.toggle(q('bulk-' + i))
    assert.equal(c.ui.selected.value.length, 100)
    c.ui.remove(0)
    assert.equal(c.ui.selected.value[0].id, 'bulk-0')
    assert.equal(c.ui.selected.value.length, 99)
  } finally { c.stop() }
})

for (const type of ['Normal', 'PeriodicCheckIn']) {
  test(`${type}: editing preserves images and links, and a failure retains the draft for retry`, async () => {
    const requests = []
    let fail = true
    const props = vue.reactive({ homework: homework({ homeworkType: type, startDate: '2026-11-07', periodDays: 10 }) })
    const c = component(teacher('HomeworkAssignmentActions'), props, {
      updateAssignment: async (...args) => { requests.push(args); return fail ? { success: false, message: 'Please retry' } : { success: true } },
    })
    c.ui.openEdit(); c.ui.title.value = 'Changed title'
    await c.ui.save()
    assert.equal(c.ui.editing.value, true)
    assert.equal(c.ui.error.value, 'Please retry')
    assert.equal(c.ui.attachments.value.images[0].path, 'old.jpg')
    fail = false; await c.ui.save()
    assert.equal(c.ui.editing.value, false)
    assert.equal(requests[1][1].expectedVersion, 3)
    assert.deepEqual(Array.from(requests[1][1].assignmentImagePaths), ['old.jpg'])
    assert.deepEqual(Array.from(requests[1][1].assignmentLinks), ['https://example.org'])
    assert.equal(c.events.filter(e => e[0] === 'saved').length, 1)
    c.stop()
  })
}

test('switching back to the reviewed scheme preserves the result without confirmation', async () => {
  const props = vue.reactive({ homework: homework({ status: 3, hasSubmissions: true, gradingType: 'Points', maxScore: 75.5 }) })
  const c = component(teacher('HomeworkAssignmentActions'), props)
  try {
    c.ui.openEdit()
    c.ui.gradingType.value = 'Percentage'
    c.ui.gradingType.value = 'Points'
    c.ui.title.value = 'New title'
    await c.ui.save()
    assert.equal(c.ui.confirmReset.value, false)
    assert.equal(c.calls.length, 1)
    const payload = c.calls[0][2]
    for (const key of ['gradingType', 'maxScore', 'confirmResetForUpdatedAt']) assert(!Object.hasOwn(payload, key))
  } finally { c.stop() }
})

test('a stale confirmation cannot be reused and the edited draft survives a conflict', async () => {
  const updatedAt = '2026-12-14T12:15:00.123456+00:00'
  const props = vue.reactive({ homework: homework({ status: 3, gradingType: 'CommentOnly', updatedAt }) })
  const writes = []
  const c = component(teacher('HomeworkAssignmentActions'), props, {
    updateAssignment: async (_, body) => { writes.push(body); return { success: false, message: 'Conflict' } },
  })
  try {
    c.ui.openEdit()
    c.ui.gradingType.value = 'Percentage'
    await c.ui.save()
    assert.equal(c.ui.confirmReset.value, true)
    assert.equal(writes.length, 0)
    await c.ui.saveConfirmed()
    assert.equal(writes[0].confirmResetForUpdatedAt, updatedAt)
    assert.equal(c.ui.confirmReset.value, false)
    assert.equal(c.ui.editing.value, true)
    assert.equal(c.ui.error.value, 'Conflict')
    assert.equal(c.ui.gradingType.value, 'Percentage')
    await c.ui.saveConfirmed()
    assert.equal(writes.length, 1)
  } finally { c.stop() }
})

test('submitted homework and another creator cannot invoke deletion', async () => {
  const props = vue.reactive({ homework: homework({ canDelete: false, hasSubmissions: true }) })
  const c = component(teacher('HomeworkAssignmentActions'), props)
  await c.ui.remove()
  assert.equal(c.calls.length, 0)
  props.homework = homework({ canEdit: false, canDelete: false })
  c.ui.openEdit()
  assert.equal(c.ui.editing.value, false)
  c.stop()
})

test('server rejects a newly submitted homework; keep it in the list and refresh permissions', async () => {
  const c = component(teacher('HomeworkAssignmentActions'), vue.reactive({ homework: homework() }), {
    deleteAssignment: async () => ({ success: false, message: '学生已提交作业，不能删除' }),
  })
  c.ui.confirmDelete.value = true
  await c.ui.remove()
  assert.equal(c.events.some(e => e[0] === 'deleted'), false)
  assert.equal(c.events.some(e => e[0] === 'saved'), true)
  assert.match(c.toasts[0][0], /不能删除/)
  c.stop()
})

test('switching homework while a delete is in flight does not close the new detail', async () => {
  let complete
  const props = vue.reactive({ homework: homework() })
  const c = component(teacher('HomeworkAssignmentActions'), props, {
    deleteAssignment: () => new Promise(resolve => { complete = resolve }),
  })
  const pending = c.ui.remove()
  props.homework = homework({ id: 'assignment-2' }); await settle()
  complete({ success: true }); await pending
  assert.equal(c.events.length, 0)
  assert.equal(c.toasts.length, 0)
  c.stop()
})

test('multi-image upload keeps completed images on partial failure, then allows retry', async () => {
  let count = 0
  const props = vue.reactive({ modelValue: { images: [], links: ['https://example.org'] } })
  const c = component(teacher('AssignmentAttachmentEditor'), props, {
    apiFetch: async () => { count++; return { ok: count !== 2, json: async () => ({ partId: `part-${count}`, ossPath: `staging/${count}` }) } },
  })
  const file = new Blob(['image'], { type: 'image/png' })
  const event = () => ({ target: { files: [file, file], value: 'selected' } })
  await c.ui.upload(event())
  assert.equal(props.modelValue.images.length, 1)
  assert.equal(props.modelValue.busy, false)
  assert.match(c.ui.error.value, /失败/)
  await c.ui.upload({ target: { files: [file], value: 'selected' } })
  assert.equal(props.modelValue.images.length, 2)
  assert.equal(props.modelValue.links[0], 'https://example.org')
  c.stop()
})

test('disposing an upload for the previous student cannot write its attachments back into the parent', async () => {
  let finish, signal
  const props = vue.reactive({ modelValue: { images: [], links: ['https://example.org/previous-student'] } })
  const c = component(teacher('AssignmentAttachmentEditor'), props, {
    apiFetch: async (_url, options) => { signal = options.signal; return new Promise(resolve => { finish = resolve }) },
  })
  const pending = c.ui.upload({ target: { files: [new Blob(['image'], { type: 'image/png' })], value: '' } })
  const emitted = c.events.length
  c.stop()
  assert.equal(signal.aborted, true)
  assert.equal(c.events.length, emitted, 'unmount must not restore the old draft')
  finish({ ok: true, json: async () => ({ partId: 'late-upload', ossPath: 'staging/late' }) })
  await pending
  assert.equal(c.events.length, emitted, 'a late upload must not restore the old draft')
})

test('attachment display supports old empty rows and filters unsafe links', () => {
  const filename = path.resolve(frontend, '../../ruoyu.common/frontend/shared/components/data/HomeworkAttachments.vue')
  const props = vue.reactive({ attachments: undefined })
  const c = component(filename, props)
  assert.equal(c.ui.images.value.length, 0)
  assert.equal(c.ui.links.value.length, 0)
  props.attachments = [{ kind: 'image', imagePath: 'a.jpg' }, { kind: 'image', imagePath: 'b.jpg' },
    { kind: 'link', url: 'https://example.org' }, { kind: 'link', url: 'javascript:alert(1)' }]
  assert.equal(c.ui.images.value.length, 2)
  assert.equal(c.ui.links.value.length, 1)
  c.stop()
})


test('PDF rows keep authenticated requests local and discard pending state when the student changes', async () => {
  const student = '11111111-1111-4111-8111-111111111111'
  const exercisePath = `/api/students/${student}/analysis-reports/${student}/revisions/2/files/${student}?subject=2&exercise=1`
  const requests = []
  let resolve
  const props = vue.reactive({
    studentId: student,
    attachments: [
      { kind: 'link', url: 'https://portal.example.org' + exercisePath },
      { kind: 'link', url: 'https://portal.example.org' + exercisePath + '&extra=1' },
      { kind: 'worksheet', id: 'sheet/123' },
    ],
    fetcher: url => { requests.push(url); return new Promise(done => { resolve = done }) },
  })
  const c = component(path.resolve(frontend, '../../ruoyu.common/frontend/shared/components/data/HomeworkAttachments.vue'), props)
  try {
    const [exercise, sheet] = c.ui.files.value
    assert.equal(c.ui.files.value.length, 2)
    assert.equal(c.ui.links.value.length, 0)
    assert.equal(exercise.path, exercisePath)
    assert.equal(sheet.path, '/api/homework/sheet%2F123/worksheet?studentId=' + student)
    const pending = c.ui.download(exercise)
    await c.ui.download(exercise)
    assert.deepEqual(requests, [exercisePath])
    assert.equal(c.ui.downloads.value[exercisePath], 'busy')
    props.studentId = '22222222-2222-4222-8222-222222222222'
    await settle()
    resolve({ ok: false })
    await pending
    assert.equal(c.ui.files.value.length, 1)
    assert.equal(c.ui.downloads.value[exercisePath], undefined)
  } finally { c.stop() }
})

test('title-only edits preserve the exact deadline instead of rounding it to the end of the day', async () => {
  const props = vue.reactive({ homework: homework({ deadline: '2026-11-12T12:15:00+08:00' }) })
  const c = component(teacher('HomeworkAssignmentActions'), props)
  c.ui.openEdit(); c.ui.title.value = 'Only the title changed'
  await c.ui.save()
  assert.equal(Object.hasOwn(c.calls[0][2], 'deadline'), false)
  c.ui.openEdit(); c.ui.deadline.value = ''
  await c.ui.save()
  assert.equal(c.calls[1][2].deadline, '')
  c.stop()
})

function formNodes(node) {
  if (Array.isArray(node)) return node.flatMap(formNodes)
  if (!node || typeof node !== 'object') return []
  const children = typeof node.children?.default === 'function' ? node.children.default() : node.children
  return [node, ...formNodes(children)]
}

test('submitted normal homework keeps an editable date-only deadline, saves the local day end and can clear it', async () => {
  const originalDeadline = '2026-11-12T12:15:32.123+08:00'
  const c = component(teacher('HomeworkAssignmentActions'), vue.reactive({ homework: homework({
    deadline: originalDeadline, hasSubmissions: true, canDelete: false, status: 2,
  }) }))
  c.ui.openEdit()
  const input = formNodes(c.render()).find(node => node.type === 'input' && node.props.name === 'deadline')
  assert.equal(input.props.type, 'date')
  assert.equal(input.props.disabled, false)
  const localDeadline = new Date(originalDeadline)
  assert.equal(c.ui.deadline.value, `${localDeadline.getFullYear()}-${String(localDeadline.getMonth() + 1).padStart(2, '0')}-${String(localDeadline.getDate()).padStart(2, '0')}`)
  assert.equal(c.ui.canSave.value, true)
  c.ui.title.value = 'Keep exact seconds'
  await c.ui.save()
  assert.equal(Object.hasOwn(c.calls[0][2], 'deadline'), false)
  c.ui.openEdit(); c.ui.deadline.value = '2026-11-20'
  await c.ui.save()
  assert.equal(c.calls[1][2].deadline, new Date(2026, 10, 20, 23, 59, 59, 999).toISOString())
  c.ui.openEdit(); c.ui.deadline.value = ''
  await c.ui.save()
  assert.equal(c.calls[2][2].deadline, '')
  c.stop()
})

test('deadline dates stay on the selected local day across daylight saving transitions', async () => {
  const c = component(teacher('HomeworkAssignmentActions'), vue.reactive({ homework: homework() }))
  for (const date of ['2027-03-14', '2027-11-07']) {
    c.ui.openEdit(); c.ui.deadline.value = date
    await c.ui.save()
    const saved = new Date(c.calls.at(-1)[2].deadline)
    assert.equal(`${saved.getFullYear()}-${String(saved.getMonth() + 1).padStart(2, '0')}-${String(saved.getDate()).padStart(2, '0')}`, date)
    assert.deepEqual([saved.getHours(), saved.getMinutes(), saved.getSeconds(), saved.getMilliseconds()], [23, 59, 59, 999])
  }
  c.stop()
})

test('submitted legacy check-in without a date window can still edit its title without rewriting the window', async () => {
  const props = vue.reactive({ homework: homework({ homeworkType: 'PeriodicCheckIn', startDate: null, periodDays: null, hasSubmissions: true, canDelete: false }) })
  const c = component(teacher('HomeworkAssignmentActions'), props)
  c.ui.openEdit(); c.ui.title.value = 'Corrected title'
  assert.equal(c.ui.canSave.value, true)
  await c.ui.save()
  assert.equal(Object.hasOwn(c.calls[0][2], 'startDate'), false)
  assert.equal(Object.hasOwn(c.calls[0][2], 'periodDays'), false)
  c.stop()
})

test('busy confirmation prevents both dismissal and a duplicate destructive request', () => {
  const props = vue.reactive({ visible: true, title: 'Delete?', description: 'Fixture', confirmDisabled: true, cancelDisabled: true, managedFocus: true })
  const c = component(path.resolve(frontend, '../../ruoyu.common/frontend/shared/components/common/ConfirmDialog.vue'), props)
  try {
    c.ui.handleConfirm(); c.ui.handleCancel()
    assert.equal(c.events.length, 0)
    props.confirmDisabled = false; props.cancelDisabled = false
    c.ui.handleCancel(); c.ui.handleConfirm()
    assert.deepEqual(c.events.map(e => e[0]), ['cancel', 'confirm'])
    props.visible = false
    c.ui.handleCancel(); c.ui.handleConfirm()
    assert.equal(c.events.length, 2, 'clicks during the exit transition are ignored')
  } finally { c.stop() }
})
