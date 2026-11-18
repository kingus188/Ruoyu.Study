// Returned upload records are not sent to batch-status, so the stale-record cleanup must keep them, and
// completed (AI done, awaiting the teacher) records stay too: only records that no longer exist are removed.
// Executes the actual student and assistant RecordList.vue with real useAuth and Vue refs; only network,
// storage, lifecycle registration and child components are replaced.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const req = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const ts = req('typescript')
const vue = req('vue')
const { parse, compileScript } = req('@vue/compiler-sfc')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')
const json = (data, status = 200) => new Response(JSON.stringify(data), { status })
const plain = value => JSON.parse(JSON.stringify(value))
const loginData = { success: true, accessToken: 'fixture-token', refreshToken: 'fixture-refresh', userInfo: { userId: 'fixture-id', authMethod: 'Password', subjects: [2] }, isTeacher: true, isAssistant: true, hasStudent: true, students: [{ id: 'fixture-student', name: 'Fixture', isDefault: true }] }
const listed = [
  { id: 'record-processing', status: 'processing', imageCount: 1 },
  { id: 'record-returned', status: 'returned', returnReason: '第 2 张照片模糊', imageCount: 2 },
  { id: 'record-consumed', status: 'pending', imageCount: 1 },
  { id: 'record-failed', status: 'failed', imageCount: 1 },
  { id: 'record-awaiting', status: 'completed', imageCount: 1 },
  { id: 'record-analysed', status: 'processing', imageCount: 1 },
]
// The backend has since finished the AI analysis of record-analysed.
const current = { 'record-analysed': 'completed' }
const portals = {
  user: { category: 'pending', load: 'loadPendingRecords' },
  assistant: { category: 'uploads', load: 'loadUploadRecords' },
}

function harness(portal) {
  const storage = new Map(), cache = new Map(), checked = [], uploads = [], toasts = []
  let upload = (url) => url.endsWith('upload-part') ? json({ partId: `part${uploads.length}` }) : json({ success: true })
  let batch = body => json({ success: true, data: body.ids.map(id => id === 'record-consumed' ? { id, exists: false, status: null } : { id, exists: true, status: current[id] ?? listed.find(r => r.id === id).status }) })
  const scope = vue.effectScope()
  const context = vm.createContext({ Response, AbortController, Error, FormData, URLSearchParams, atob, console,
    setTimeout, clearTimeout,
    window: { innerHeight: 844, location: { search: '' }, addEventListener: () => {}, removeEventListener: () => {} }, document: { addEventListener: () => {}, removeEventListener: () => {} },
    localStorage: { getItem: k => storage.get(k) ?? null, setItem: (k, v) => storage.set(k, String(v)), removeItem: k => storage.delete(k) },
    fetch: async (url, init = {}) => {
      if (url.startsWith('/api/image/upload')) { uploads.push({ url, body: init.body }); return upload(url, init) }
      if (url.includes('check-teacher')) return json({ isTeacher: false })
      if (url.includes('/api/pending/list')) return json({ success: true, data: listed.map(r => ({ ...r })), total: listed.length, totalPages: 1 })
      if (url.includes('/api/pending/batch-status')) { const body = JSON.parse(init.body); checked.push(body.ids); return batch(body) }
      return json(loginData)
    },
  })
  function load(filename, source = fs.readFileSync(filename, 'utf8')) {
    if (cache.has(filename)) return cache.get(filename)
    const exports = {}; cache.set(filename, exports)
    const code = ts.transpileModule(source.replaceAll('import.meta.env.BASE_URL', JSON.stringify(portal === 'user' ? '/' : './')), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    const resolve = name => {
      if (name === 'vue') return { ...vue, provide: () => {}, onMounted: () => {}, onUnmounted: fn => vue.onScopeDispose(fn) }
      if (name === '@/composables/useAuth') return load(path.join(root, `src/${portal}_portal/frontend/src/composables/useAuth.ts`))
      if (name.endsWith('/useEnumOptions')) return { useEnumOptions: () => ({ enumOptions: vue.ref({ subjects: [] }), loadEnumOptions: async () => {} }) }
      if (name.endsWith('/useReanalyzePolling')) return { useReanalyzePolling: () => ({ onJobDone: () => () => {}, loadActiveOnMount: async () => {} }) }
      if (name === '@/composables/useModalManager') return { useModalManager: () => ({ openModal: () => {}, closeModal: () => {} }) }
      if (name === '@shared/composables/useToast') return { useToast: () => ({ showToast: (...args) => toasts.push(args) }) }
      if (name === '@shared/composables/useStudentContext') return { STUDENT_CONTEXT_KEY: Symbol('student') }
      if (name.endsWith('.vue')) return { __esModule: true, default: { name, render: () => null } }
      if (name.startsWith('@shared/')) return load(path.join(shared, name.slice(8) + '.ts'))
      throw new Error(`Unexpected import ${name}`)
    }
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(resolve, exports)
    return exports
  }
  const authModule = load(path.join(root, `src/${portal}_portal/frontend/src/composables/useAuth.ts`))
  const auth = authModule.useAuth()
  authModule.useAuth = () => auth
  function records() {
    const filename = path.join(root, `src/${portal}_portal/frontend/src/components/RecordList.vue`)
    const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
    const script = compileScript(descriptor, { id: 'pending-returned' })
    const props = vue.reactive({ category: portals[portal].category, embedded: true })
    return scope.run(() => load(filename + '.script', script.content).default.setup(props, { expose: () => {}, emit: () => {} }))
  }
  return { auth, checked, records, uploads, toasts, setUpload: fn => { upload = fn }, setBatch: fn => { batch = fn }, stop: () => scope.stop(),
    login: () => auth.login({ method: 'password', username: 'fixture', password: 'fictional-login' }) }
}

test('student reupload stages all selected images and commits one complete batch', async () => {
  const h = harness('user')
  try {
    await h.login(); const ui = h.records(); await ui.loadPendingRecords()
    ui.handleReupload(ui.recordList.value[0])
    const files = [new File(['a'], 'a.png', { type: 'image/png' }), new File(['b'], 'b.png', { type: 'image/png' })]
    const control = { files, value: 'selected' }
    await ui.handleReuploadFileChange({ target: control })
    assert.equal(control.value, '')
    assert.deepEqual(h.uploads.slice(0, 2).map(call => call.body.get('image').name), ['a.png', 'b.png'])
    assert.deepEqual(JSON.parse(h.uploads[2].body), { studentId: 'fixture-student', partIds: ['part1', 'part2'] })
    assert.equal(h.uploads.length, 3); assert.equal(ui.isReuploading.value, false)
    assert.match(h.toasts.at(-1)[0], /成功/)
  } finally { h.stop() }
})

test('student reupload never commits an incomplete or invalid batch', async () => {
  const h = harness('user')
  try {
    await h.login(); const ui = h.records(); await ui.loadPendingRecords()
    const target = ui.recordList.value[0]
    const file = new File(['a'], 'a.png', { type: 'image/png' })
    ui.handleReupload(target)
    await ui.handleReuploadFileChange({ target: { files: Array(10).fill(file), value: '' } })
    assert.equal(h.uploads.length, 0)
    h.setUpload(() => h.uploads.length === 1 ? json({ partId: 'first' }) : json({ message: 'failed' }, 500))
    await ui.handleReuploadFileChange({ target: { files: [file, file], value: '' } })
    assert.equal(h.uploads.length, 2); assert.ok(h.uploads.every(call => call.url.endsWith('upload-part')))
    assert.equal(ui.isReuploading.value, false); assert.match(h.toasts.at(-1)[0], /失败/)
  } finally { h.stop() }
})

test('student reupload blocks duplicate submission and stops after a student switch', async () => {
  const h = harness('user')
  try {
    await h.login(); const ui = h.records(); await ui.loadPendingRecords()
    ui.handleReupload(ui.recordList.value[0])
    let finish
    h.setUpload(() => new Promise(resolve => { finish = resolve }))
    const event = { target: { files: [new File(['a'], 'a.png', { type: 'image/png' })], value: '' } }
    const pending = ui.handleReuploadFileChange(event)
    assert.equal(ui.isReuploading.value, true)
    await ui.handleReuploadFileChange(event); assert.equal(h.uploads.length, 1)
    h.auth.selectedStudent.value = { id: 'another-student', name: 'Other' }
    finish(json({ partId: 'late' })); await pending
    assert.equal(h.uploads.length, 1); assert.equal(ui.isReuploading.value, false)
    assert.equal(h.toasts.length, 0)
  } finally { h.stop() }
})

for (const portal of Object.keys(portals)) {
  test(`${portal}: the stale-record check keeps returned and awaiting-teacher records and removes only deleted ones`, async () => {
    const h = harness(portal)
    try {
      await h.login()
      const ui = h.records()
      await ui[portals[portal].load]()
      assert.deepEqual(plain(h.checked), [['record-processing', 'record-consumed', 'record-failed', 'record-awaiting', 'record-analysed']], 'returned records are not checked')
      assert.deepEqual(plain(ui.recordList.value.map(r => r.id)), ['record-processing', 'record-returned', 'record-failed', 'record-awaiting', 'record-analysed'], 'only the deleted record is removed')
      assert.equal(ui.recordList.value.find(r => r.id === 'record-awaiting').status, 'completed', 'records awaiting the teacher stay')
      assert.equal(ui.recordList.value.find(r => r.id === 'record-analysed').status, 'completed', 'a record that moved to awaiting the teacher stays with its new status')
      const returned = ui.recordList.value.find(r => r.id === 'record-returned')
      assert.equal(returned.status, 'returned')
      assert.equal(returned.returnReason, '第 2 张照片模糊')
      assert.equal(ui.totalCount.value, listed.length - 1)
    } finally { h.stop() }
  })

  test(`${portal}: a list of only returned records skips the check and keeps every record`, async () => {
    const h = harness(portal)
    try {
      await h.login()
      const ui = h.records()
      await ui[portals[portal].load]()
      ui.recordList.value = ui.recordList.value.filter(r => r.status === 'returned')
      h.checked.length = 0
      await ui.checkPendingStatuses()
      assert.deepEqual(plain(h.checked), [])
      assert.deepEqual(plain(ui.recordList.value.map(r => r.id)), ['record-returned'])
    } finally { h.stop() }
  })

  test(`${portal}: a failed batch-status response keeps the listed records`, async () => {
    const h = harness(portal)
    try {
      await h.login()
      const ui = h.records()
      h.setBatch(() => json({ success: false }, 502))
      await ui[portals[portal].load]()
      assert.deepEqual(plain(ui.recordList.value.map(r => r.id)), listed.map(r => r.id))
      assert.equal(ui.totalCount.value, listed.length)
    } finally { h.stop() }
  })
}
