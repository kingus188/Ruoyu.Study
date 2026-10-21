// The student site lands on 错题: the mistake upload, the 处理中 list and the confirmed
// mistakes share one page, and there is no separate 记录 destination.
// Executes the actual App.vue, RecordList.vue and useAuth with real Vue refs; only network,
// storage, lifecycle registration and child components are replaced.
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
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')
const json = data => new Response(JSON.stringify(data))
const plain = value => JSON.parse(JSON.stringify(value))
const settle = async () => { await new Promise(r => setImmediate(r)); await vue.nextTick() }
const loginData = { success: true, accessToken: 'fixture-token', refreshToken: 'fixture-refresh', userInfo: { userId: 'fixture-id', authMethod: 'Password', subjects: [2] }, hasStudent: true, students: [{ id: 'fixture-student', name: 'Fixture', isDefault: true }] }

function harness() {
  const storage = new Map(), cache = new Map(), toasts = []
  const scope = vue.effectScope()
  const context = vm.createContext({ Response, AbortController, Error, URLSearchParams, atob, console,
    setTimeout: () => 0, clearTimeout: () => {},
    window: { innerHeight: 844, location: { search: '' }, addEventListener: () => {}, removeEventListener: () => {} }, document: { addEventListener: () => {}, removeEventListener: () => {} },
    localStorage: { getItem: k => storage.get(k) ?? null, setItem: (k, v) => storage.set(k, String(v)), removeItem: k => storage.delete(k) },
    fetch: async url => url.includes('check-teacher') ? json({ isTeacher: false }) : json(loginData),
  })
  function load(filename, source = fs.readFileSync(filename, 'utf8')) {
    if (cache.has(filename)) return cache.get(filename)
    const exports = {}; cache.set(filename, exports)
    const code = ts.transpileModule(source.replaceAll('import.meta.env.BASE_URL', '"/"'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    const resolve = name => {
      if (name === 'vue') return { ...vue, provide: () => {}, onMounted: () => {}, onUnmounted: fn => vue.onScopeDispose(fn) }
      if (name === '@/composables/useAuth' || name === './composables/useAuth') return load(path.join(frontend, 'src/composables/useAuth.ts'))
      if (name === '@shared/composables/useToast') return { useToast: () => ({ showToast: (...args) => toasts.push(args) }) }
      if (name === '@shared/composables/useStudentContext') return { STUDENT_CONTEXT_KEY: Symbol('student') }
      if (name.endsWith('.vue')) return { __esModule: true, default: { name, render: () => null } }
      if (name.startsWith('@shared/')) return load(path.join(shared, name.slice(8) + '.ts'))
      throw new Error(`Unexpected import ${name}`)
    }
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(resolve, exports)
    return exports
  }
  const authModule = load(path.join(frontend, 'src/composables/useAuth.ts'))
  const auth = authModule.useAuth()
  authModule.useAuth = () => auth
  function component(filename, props = vue.reactive({})) {
    const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
    const script = compileScript(descriptor, { id: 'mistakes-landing' })
    const template = compileTemplate({ source: descriptor.template.content, filename, id: 'mistakes-landing', compilerOptions: { bindingMetadata: script.bindings } })
    assert.deepEqual(template.errors, [])
    const ui = scope.run(() => load(filename + '.script', script.content).default.setup(props, { expose: () => {}, emit: () => {} }))
    const render = load(filename + '.render', template.code).render
    return { ui, render: () => rendered(() => render({}, [], props, vue.proxyRefs(ui), {}, {})) }
  }
  return { auth, toasts, stop: () => scope.stop(),
    app: () => component(path.join(frontend, 'src/App.vue')),
    records: props => component(path.join(frontend, 'src/components/RecordList.vue'), vue.reactive(props)),
    login: () => auth.login({ method: 'password', username: 'fixture', password: 'fictional-login' }) }
}
function collect(node, out = []) {
  if (node == null) return out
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
  const named = suffix => nodes.filter(x => x?.type?.name?.endsWith(suffix))
  return { nodes, named, text: nodes.filter(x => typeof x === 'string').join(' ') }
}

test('navigation has five destinations without 记录, and login lands on 错题', async () => {
  const h = harness()
  try {
    const app = h.app()
    assert.deepEqual(plain(app.ui.tabs.map(tab => tab.id)), ['tutor', 'mistakes', 'homework', 'daily', 'me'])
    assert.deepEqual(plain(app.ui.tabs.map(tab => tab.label)), ['答疑', '错题', '作业', '日常', '我的'])
    const shell = app.render().named('/PortalShell.vue')[0]
    assert.equal(shell.props.tabs.some(tab => tab.id === 'records' || tab.label === '记录'), false)
    assert.equal(app.render().named('/LoginLanding.vue').length, 1)
    assert.doesNotMatch(app.render().named('/LoginLanding.vue')[0].props.description, /记录/)

    await h.login(); await settle()
    assert.equal(app.ui.activeTab.value, 'mistakes')
    assert.equal(app.render().named('/PortalShell.vue')[0].props['active-tab'], 'mistakes')
  } finally { h.stop() }
})

test('日常 shows its modules above the existing vocabulary sections', async () => {
  const h = harness()
  try {
    await h.login()
    const app = h.app(); await settle()
    app.ui.setTab('daily'); await settle()
    const view = app.render()
    assert.equal(view.named('/PageHead.vue')[0].props.title, '日常')
    assert.equal(view.named('/DailyModules.vue').length, 1)
    assert.equal(view.named('/VocabularyLearning.vue').length, 1)
    assert.match(view.text, /教材录音/)
  } finally { h.stop() }
})

test('错题 renders the upload, then the compact 处理中 list, then confirmed mistakes', async () => {
  const h = harness()
  try {
    await h.login()
    const app = h.app(); await settle()
    const view = app.render()
    const head = view.named('/PageHead.vue')[0]
    assert.equal(head.props.title, '错题')
    assert.doesNotMatch(head.props.subtitle, /记录/)
    assert.equal(view.named('/UploadZone.vue').length, 1)
    assert.match(view.text, /拍下错题 · 试卷、作业、错题本都可以/)
    const lists = view.named('/RecordList.vue')
    assert.deepEqual(plain(lists.map(list => list.props.category)), ['pending', 'mistake'])
    assert.equal(lists[0].props['compact-empty'], '', 'the 处理中 list collapses when empty')
    assert.equal(lists[1].props['compact-empty'], undefined)
    const order = ['/UploadZone.vue', '处理中', '/RecordList.vue', '已确认错题']
      .map(marker => view.nodes.findIndex(x => marker.startsWith('/') ? x?.type?.name?.endsWith(marker) : x === marker))
    assert.ok(order.every((index, i) => index >= 0 && (i === 0 || index > order[i - 1])), `section order ${order}`)
    assert.doesNotMatch(view.text, /待处理记录/)
  } finally { h.stop() }
})

test('upload success refreshes 处理中, and viewing progress scrolls to it', async () => {
  const h = harness()
  try {
    await h.login()
    const app = h.app(); await settle()
    const calls = []
    app.ui.processingListRef.value = { refresh: () => calls.push('refresh') }
    app.ui.processingSectionRef.value = { scrollIntoView: options => calls.push(['scroll', options.block]) }
    const zone = app.render().named('/UploadZone.vue')[0]
    zone.props.onUploadSuccess()
    assert.deepEqual(calls, ['refresh'])
    zone.props.onViewRecordList()
    assert.deepEqual(calls, ['refresh', 'refresh', ['scroll', 'start']])
  } finally { h.stop() }
})

test('upload requested before login lands on 错题 and continues the upload', async () => {
  const h = harness()
  try {
    const app = h.app()
    app.ui.activeTab.value = 'homework'
    let continued = 0
    app.ui.uploadZoneRef.value = { triggerPendingUpload: () => continued++ }
    h.auth.showLogin('upload')
    await h.login(); await settle()
    assert.equal(app.ui.activeTab.value, 'mistakes')
    assert.equal(continued, 1)

    h.auth.logout(); app.ui.activeTab.value = 'homework'
    h.auth.showLogin('view-list')
    await h.login(); await settle()
    assert.equal(app.ui.activeTab.value, 'mistakes')
    assert.equal(continued, 1, 'viewing the list does not start an upload')
  } finally { h.stop() }
})

test('logout returns to 错题 and AI tutoring exits back to 错题 by default', async () => {
  const h = harness()
  try {
    await h.login()
    const app = h.app(); await settle()
    assert.equal(app.ui.tabBeforeTutor.value, 'mistakes')
    app.ui.setTab('tutor')
    app.render().named('/AiTutor.vue')[0].props.onExit()
    assert.equal(app.ui.activeTab.value, 'mistakes')

    app.ui.setTab('me'); await settle()
    app.render().named('/ProfilePanel.vue')[0].props.onLogout(); await settle()
    assert.equal(h.auth.isLoggedIn.value, false)
    assert.equal(app.ui.activeTab.value, 'mistakes')
    await h.login(); await settle()
    assert.equal(app.ui.activeTab.value, 'mistakes')

    // An expired session (401) clears the login without the explicit logout handler.
    app.ui.setTab('daily'); await settle()
    h.auth.isLoggedIn.value = false; await settle()
    await h.login(); await settle()
    assert.equal(app.ui.activeTab.value, 'mistakes', 'signing in again after expiry starts on 错题')
  } finally { h.stop() }
})

test('compact 处理中 list shows one quiet line instead of an empty state, and cards when present', async () => {
  const h = harness()
  try {
    await h.login()
    const compact = h.records({ category: 'pending', embedded: true, compactEmpty: true })
    compact.ui.isLoading.value = true
    let view = compact.render()
    assert.match(view.text, /正在读取处理进度/)
    assert.equal(view.named('/SkeletonCard.vue').length, 0)
    compact.ui.isLoading.value = false
    view = compact.render()
    assert.match(view.text, /暂无处理中的图片/)
    assert.equal(view.named('/EmptyState.vue').length, 0)
    assert.doesNotMatch(view.text, /共/)

    compact.ui.recordList.value = [{ id: 'fixture-record', status: 'processing', type: 'upload', imageCount: 1 }]
    compact.ui.totalCount.value = 1
    view = compact.render()
    assert.equal(view.named('/RecordCard.vue').length, 1)
    assert.doesNotMatch(view.text, /暂无处理中的图片/)
    assert.match(view.text, /共/)

    const regular = h.records({ category: 'mistake', embedded: true, compactEmpty: false })
    view = regular.render()
    assert.equal(view.named('/EmptyState.vue').length, 1, 'other lists keep their empty state')
    assert.doesNotMatch(view.text, /暂无处理中的图片/)
  } finally { h.stop() }
})
