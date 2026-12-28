const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const portalRequire = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const ts = portalRequire('typescript')
const vue = portalRequire('vue')
const { parse, compileScript, compileTemplate } = portalRequire('@vue/compiler-sfc')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')
const password = { method: 'password', username: 'demo.account', password: '  demo secret  ' }
const sms = { method: 'sms', phone: '13800000000', code: '123456' }
const reply = (overrides = {}) => ({ success: true, accessToken: 'test-token', refreshToken: 'test-refresh', userInfo: { userId: 'identity-1', username: 'demo.account', subjects: [2], roles: ['teacher'] }, isTeacher: true, studentLookupConfirmed: true, students: [], hasStudent: false, ...overrides })
const response = data => new Response(JSON.stringify(data), { headers: { 'Content-Type': 'application/json' } })
const settle = async () => { await new Promise(resolve => setImmediate(resolve)); await vue.nextTick() }
const deferred = () => { let resolve, reject; const promise = new Promise((a, b) => { resolve = a; reject = b }); return { promise, resolve, reject } }

// Execute actual source with the existing compiler and Vue reactivity. Only browser
// storage/network and component lifecycle registration are replaced, not auth logic.
function harness(portal, fetchImpl, lifecycle = [], options = {}) {
  const storage = new Map(), writes = [], logs = [], timers = new Map()
  let timerId = 0
  const sandbox = { exports: {}, console: Object.fromEntries(['log', 'warn', 'error'].map(k => [k, (...args) => logs.push(args)])), Response, AbortController, AbortSignal, Error, FormData, atob, setInterval: options.fakeTimers ? fn => { timers.set(++timerId, fn); return timerId } : setInterval, clearInterval: options.fakeTimers ? id => timers.delete(id) : clearInterval, setTimeout, clearTimeout, requestAnimationFrame: fn => { fn(); return 1 }, cancelAnimationFrame: () => {}, window: { innerHeight: 800 }, document: { addEventListener: () => {}, removeEventListener: () => {} }, fetch: fetchImpl,
    localStorage: { getItem: key => storage.get(key) ?? null, setItem: (key, value) => { writes.push(key); storage.set(key, String(value)) }, removeItem: key => storage.delete(key) } }
  const context = vm.createContext(sandbox)
  const cache = new Map()
  const vueMock = { ...vue, provide: () => {}, onUnmounted: fn => lifecycle.push(fn), onMounted: fn => fn() }
  function load(filename, source = fs.readFileSync(filename, 'utf8')) {
    if (cache.has(filename)) return cache.get(filename)
    const exports = {}
    cache.set(filename, exports)
    const transformed = ts.transpileModule(source.replaceAll('import.meta.env.BASE_URL', JSON.stringify(portal === 'user' ? '/' : './')), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    function resolve(name) {
      if (name === 'vue') return vueMock
      if (name === '@/composables/useModalManager') return { useModalManager: () => ({ openModal: () => {}, closeModal: () => {} }) }
      if (name.endsWith('.vue')) return { __esModule: true, default: { name, render: () => null } }
      if (name === '@shared/composables/useStudentContext') return { STUDENT_CONTEXT_KEY: Symbol('test-context') }
      if (name.startsWith('@shared/')) return load(path.join(shared, name.slice(8) + '.ts'))
      if (name === '@/composables/useAuth') return load(path.join(root, `src/${portal}_portal/frontend/src/composables/useAuth.ts`))
      if (name === '../utils/pairingCode') return load(path.join(root, 'src/user_portal/frontend/src/utils/pairingCode.ts'))
      throw new Error(`Unexpected test import: ${name}`)
    }
    vm.runInContext(`(function(require,exports){${transformed}\n})`, context)(resolve, exports)
    return exports
  }
  const auth = load(path.join(root, `src/${portal}_portal/frontend/src/composables/useAuth.ts`)).useAuth()
  return { auth, storage, writes, logs, timers, load, context }
}

for (const portal of ['user', 'teacher']) {
  test(`${portal}: both methods keep the same student, subject and persistence flow`, async () => {
    const requests = []
    let data
    const h = harness(portal, async (url, options) => { requests.push({ url, options }); return response(url.includes('check-teacher') ? { isTeacher: true } : structuredClone(data)) })
    const prefix = portal === 'user' ? '/' : './'
    const tokenKey = portal === 'user' ? 'authToken' : `${portal}AuthToken`
    for (const list of [[], [{ id: 'one', name: 'One', isDefault: false }], [{ id: 'first', name: 'First', isDefault: false }, { id: 'default', name: 'Default', isDefault: true }]]) {
      for (const credentials of [password, sms]) {
        h.auth.logout()
        data = reply({ isTeacher: portal === 'teacher', students: list, hasStudent: list.length > 0 })
        await h.auth.login(credentials)
        assert.equal(h.auth.isLoggedIn.value, true)
        assert.equal(h.auth.userInfo.value.userId, 'identity-1')
        assert.equal(h.auth.selectedStudent.value?.id ?? null, list.length === 2 ? 'default' : list[0]?.id ?? null)
        assert.equal(h.auth.defaultStudentId.value, list.length === 2 ? 'default' : list[0]?.id ?? null)
        if (portal !== 'user') {
          assert.deepEqual([...h.auth[`${portal}Subjects`].value], [2])
          assert.equal(h.auth.selectedSubject.value, 2)
        }
        assert.equal(h.storage.get(tokenKey), 'test-token')
        assert.ok(!JSON.stringify([...h.storage]).includes(password.password))
        const sent = requests.findLast(r => r.url.includes('-login'))
        assert.equal(sent.url, `${prefix}api/auth/${credentials.method === 'password' ? 'password' : 'sms'}-login`)
        assert.deepEqual(JSON.parse(sent.options.body), credentials.method === 'password' ? { username: password.username, password: password.password } : { phone: sms.phone, code: sms.code })
      }
    }
    h.auth.logout()
    const lastKey = portal === 'user' ? 'lastSelectedStudentId' : `${portal}LastSelectedStudentId`
    h.storage.set(lastKey, 'last')
    data = reply({ isTeacher: portal === 'teacher', students: [{ id: 'first', name: 'First' }, { id: 'last', name: 'Last' }] })
    await h.auth.login(password)
    assert.equal(h.auth.selectedStudent.value.id, 'last')
    assert.equal(h.auth.defaultStudentId.value, null)
  })

  test(`${portal}: failed, malformed and cancelled responses never initialize or persist`, async () => {
    const outcomes = [() => response(reply({ success: false, message: password.password })), () => new Response('bad', { status: 502 }), () => new Response('{bad'), () => response(null), () => response(reply({ students: {} })), () => response(reply({ userInfo: { userId: 'identity-1', subjects: 'bad' } })), () => response(reply({ accessToken: ' ' })), () => response(reply({ userInfo: { userId: '' } })), () => { throw new Error(password.password) }]
    if (portal === 'teacher') outcomes.push(() => response(reply({ isTeacher: false })))
    for (const outcome of outcomes) {
      const h = harness(portal, outcome)
      for (const credentials of [password, sms]) {
        await assert.rejects(h.auth.login(credentials), error => !error.message.includes(password.password))
        assert.equal(h.auth.isLoggedIn.value, false)
        assert.equal(h.auth.userInfo.value, null)
        assert.equal(h.storage.size, 0)
      }
    }
    const late = deferred()
    const h = harness(portal, () => late.promise)
    const controller = new AbortController()
    const promise = h.auth.login(password, controller.signal)
    controller.abort()
    late.resolve(response(reply()))
    await assert.rejects(promise, error => error.name === 'AbortError')
    assert.equal(h.storage.size, 0)
    assert.equal(h.auth.isLoggedIn.value, false)
    let calls = 0
    const empty = harness(portal, () => { calls++; return response(reply()) })
    await assert.rejects(empty.auth.login({ ...password, password: '  ' }))
    assert.equal(calls, 0)
  })

  test(portal + ' managed logout fences once and clears both portals before bootstrap logout', async () => {
    const calls = []
    const h = harness(portal, async (url, init) => {
      calls.push({ url, init })
      const res = response(reply({ isTeacher: portal === 'teacher', refreshToken: null }))
      if (url.includes('password-login')) res.headers.set('X-Portal-Session', 'a'.repeat(32))
      return res
    })
    await h.auth.login(password)
    assert.equal(h.storage.get(portal + 'PortalSession'), 'a'.repeat(32))
    assert.equal(h.storage.has(portal + 'RefreshToken'), false)
    h.storage.set((portal === 'user' ? 'teacher' : 'user') + 'PortalSession', 'b'.repeat(32))
    calls.length = 0
    h.auth.logout()
    await settle()
    assert.equal(h.storage.has('userPortalSession'), false)
    assert.equal(h.storage.has('teacherPortalSession'), false)
    assert.equal(calls.length, 2)
    assert.ok(calls[0].url.endsWith('api/auth/session/logout'))
    assert.equal(calls[0].init.headers['X-Portal-Session'], 'a'.repeat(32))
    assert.equal(calls[1].url, '/oauth2/session/bootstrap/logout')
  })

  test(`${portal}: refresh restore, logout and 401 retain existing storage isolation`, async () => {
    let unauthorized = false
    const h = harness(portal, async url => unauthorized ? new Response('', { status: 401 }) : response(reply({ isTeacher: portal === 'teacher' })))
    await h.auth.login(password)
    h.auth.isLoggedIn.value = false
    await h.auth.restoreSession()
    assert.equal(h.auth.isLoggedIn.value, true)
    unauthorized = true
    await assert.rejects(h.auth.apiFetch('/api/test'))
    assert.equal(h.auth.isLoggedIn.value, false)
    h.auth.logout()
    assert.equal(h.storage.size, 0)
  })
}

for (const role of ['student', 'teacher']) {
  test(`LoginDialog ${role}: defaults, validation, secret cleanup and request ownership`, async () => {
    const lifecycle = []
    const h = harness(role === 'student' ? 'user' : role, url => response(url.includes('login-options') ? { passwordEnabled: true, smsLoginEnabled: true } : reply()), lifecycle)
    const pending = []
    const calls = []
    h.auth.login = (credentials, signal) => { calls.push({ credentials, signal }); const d = deferred(); pending.push(d); return d.promise }
    // The component imports the same module; replace its exported composable only.
    const authModule = h.load(path.join(root, `src/${role === 'student' ? 'user' : role}_portal/frontend/src/composables/useAuth.ts`))
    authModule.useAuth = () => h.auth
    const filename = path.join(shared, 'components/common/LoginDialog.vue')
    const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
    const component = h.load(filename + '.test', compileScript(descriptor, { id: 'login-test' }).content).default
    const ui = component.setup({ role }, { expose: () => {} })
    h.auth.showLogin()
    await settle()
    assert.equal(ui.method.value, 'password')
    await ui.handleLogin()
    assert.match(ui.errorMessage.value, /账号和密码/)
    ui.password.value = 'do not retain'
    ui.switchMethod('sms')
    assert.equal(ui.password.value, '')
    assert.equal(ui.errorMessage.value, '')
    ui.closeLogin()
    h.auth.showLogin()
    await settle()
    assert.equal(ui.method.value, 'password')
    ui.username.value = password.username
    ui.password.value = password.password
    const old = ui.handleLogin()
    await ui.handleLogin()
    ui.switchMethod('sms')
    assert.equal(calls.length, 1)
    assert.equal(ui.method.value, 'password')
    assert.equal(calls[0].credentials.password, password.password)
    ui.closeLogin()
    assert.equal(calls[0].signal.aborted, true)
    assert.equal(ui.password.value, '')
    h.auth.showLogin()
    await settle()
    ui.username.value = 'new-account'
    ui.password.value = 'new-password'
    const newer = ui.handleLogin()
    pending[0].resolve(reply())
    await old
    assert.equal(h.auth.showLoginDialog.value, true)
    assert.equal(ui.isSubmitting.value, true)
    pending[1].reject(new Error('Retry allowed'))
    await newer
    assert.equal(ui.errorMessage.value, 'Retry allowed')
    assert.equal(ui.isSubmitting.value, false)
    await settle()
    ui.switchMethod('sms')
    ui.phone.value = sms.phone
    ui.code.value = sms.code
    const success = ui.handleLogin()
    pending[2].resolve(reply())
    await success
    assert.equal(h.auth.showLoginDialog.value, false)
    assert.equal(ui.password.value, '')
    assert.equal(ui.code.value, '')
    h.auth.showLogin()
    await settle()
    ui.username.value = password.username
    ui.password.value = password.password
    const unmounted = ui.handleLogin()
    lifecycle.forEach(fn => fn())
    assert.equal(calls[3].signal.aborted, true)
    assert.equal(ui.password.value, '')
    pending[3].reject(new Error('late failure'))
    await unmounted
    assert.equal(ui.errorMessage.value, '')
  })
}

test('Mobile drawer swipe emits the existing shared close event', async () => {
  const h = harness('user', () => response(reply()))
  const filename = path.join(shared, 'components/data/BaseDrawer.vue')
  const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
  const component = h.load(filename + '.test', compileScript(descriptor, { id: 'drawer-test' }).content).default
  let closed = false
  const drawer = component.setup({ visible: true }, { expose: () => {}, emit: event => { if (event === 'close') { closed = true } } })
  drawer.drawerRef.value = { style: {} }
  drawer.handleTouchStart({ touches: [{ clientY: 0 }] })
  drawer.handleTouchMove({ touches: [{ clientY: 200 }] })
  drawer.handleTouchEnd()
  await new Promise(resolve => setTimeout(resolve, 350))
  assert.equal(closed, true)
})

const enabled = { passwordEnabled: true, smsLoginEnabled: true }
const disabled = { success: false, code: 'SMS_LOGIN_DISABLED', message: 'upstream-private-CANARY' }
const disabledText = '短信登录已停用，请使用账号密码登录'
const sendFailure = '验证码发送失败，请稍后重试'
const json = (data, status = 200) => new Response(JSON.stringify(data), { status })
function collect(node, out = []) {
  if (node == null) return out
  if (Array.isArray(node)) { node.forEach(x => collect(x, out)); return out }
  out.push(node)
  if (typeof node !== 'object') return out
  if (Array.isArray(node.children) || typeof node.children === 'string') collect(node.children, out)
  else if (node.children && typeof node.children === 'object') for (const [k, slot] of Object.entries(node.children)) if (k !== '_' && typeof slot === 'function') collect(slot(), out)
  return out
}
function dialog(portal, handler, extraProps = {}) {
  const lifecycle = [], requests = [], scope = vue.effectScope()
  const h = harness(portal, (url, init = {}) => {
    requests.push({ url, init })
    if (url.includes('check-teacher')) return json({ isTeacher: false })
    return handler(url, init)
  }, lifecycle, { fakeTimers: true })
  const authModule = h.load(path.join(root, `src/${portal}_portal/frontend/src/composables/useAuth.ts`))
  authModule.useAuth = () => h.auth
  const filename = path.join(shared, 'components/common/LoginDialog.vue')
  const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
  const script = compileScript(descriptor, { id: 'login-ui' })
  const template = compileTemplate({ source: descriptor.template.content, filename, id: 'login-ui', compilerOptions: { bindingMetadata: script.bindings } })
  assert.deepEqual(template.errors, [])
  const props = { role: portal === 'user' ? 'student' : portal, ...extraProps }
  const ui = scope.run(() => h.load(filename + '.script', script.content).default.setup(props, { expose: () => {} }))
  const render = h.load(filename + '.render', template.code).render
  const view = () => {
    let nodes
    const renderer = vue.createRenderer({ createComment: () => ({}), insert: () => {}, remove: () => {}, parentNode: () => null, nextSibling: () => null })
    const app = renderer.createApp({ render: () => { nodes = collect(render({}, [], props, vue.proxyRefs(ui), {}, {})); return null } })
    app.mount({}); app.unmount()
    return { nodes, text: nodes.filter(x => typeof x === 'string').join(' '), inputs: nodes.filter(x => x?.type === 'input'), buttons: nodes.filter(x => x?.type === 'button'), passwordFields: nodes.filter(x => x?.type?.name?.endsWith('/PasswordField.vue')) }
  }
  return { ...h, ui, requests, view, open: async () => { h.auth.showLogin(); await settle() }, stop: () => { lifecycle.forEach(fn => fn()); scope.stop() } }
}
function fillPassword(d, username = password.username) { d.ui.username.value = username; d.ui.password.value = password.password }
function fillSms(d) { d.ui.switchMethod('sms'); d.ui.phone.value = sms.phone; d.ui.code.value = sms.code }
function noPrivateOutput(d) {
  const output = JSON.stringify({ logs: d.logs, storage: [...d.storage], error: d.ui.errorMessage.value })
  for (const secret of [password.password, sms.phone, sms.code, disabled.message]) assert.equal(output.includes(secret), false)
}

for (const portal of ['user', 'teacher']) {
  for (const method of ['password', 'sms']) {
    test(`${portal}: a teacher using ${method} enters the teacher site despite a student preference`, async () => {
      const calls = [], navigation = []
      const h = harness(portal, async url => { calls.push(url); return response(reply()) })
      h.context.window.location = { replace: path => navigation.push(path) }
      h.storage.set('defaultPortal:identity-1', 'student')
      await h.auth.login(method === 'sms' ? sms : password)
      assert.deepEqual(navigation, portal === 'user' ? ['/teacher/'] : [])
      assert.equal(calls.filter(url => url.endsWith('/sso')).length, portal === 'user' ? 1 : 0)
    })
  }
}

test('MCP consent keeps teacher-only sessions on the consent page without opening the student workspace', async () => {
  const navigation = [], calls = []
  let membership = reply({ studentPortalEnabled: false, studentLookupConfirmed: false })
  const h = harness('user', async url => {
    calls.push(url)
    return response(membership)
  })
  h.context.window.location = { pathname: '/mcp/authorize', replace: path => navigation.push(path) }
  await h.auth.login(password)
  assert.equal(h.auth.studentLanding.value, 'mcpOnly')
  assert.equal(h.auth.dualPortalAccess.value, false)
  await h.auth.restoreSession()
  assert.ok(calls.includes('/api/auth/me'))
  assert.equal(h.auth.studentLanding.value, 'mcpOnly')
  assert.equal(h.auth.selectedStudent.value, null)
  membership = reply({ studentPortalEnabled: true })
  await h.auth.retryStudentLanding()
  assert.equal(h.auth.studentLanding.value, 'noLinkedLearner')
  membership = reply({ studentPortalEnabled: true, students: [{ id: 'linked' }], hasStudent: true })
  await h.auth.retryStudentLanding()
  assert.equal(h.auth.studentLanding.value, 'ready')
  assert.equal(h.auth.selectedStudent.value.id, 'linked')
  assert.equal(calls.some(url => url.endsWith('/sso')), false)
  assert.deepEqual(navigation, [])
})

test('MCP teacher consent loads only linked choices and keeps revocation available after unlinking', async () => {
  const h = harness('user', async () => response(reply()))
  const filename = path.join(root, 'src/user_portal/frontend/src/components/McpGrants.vue')
  const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
  const component = h.load(filename + '.test', compileScript(descriptor, { id: 'mcp-test' }).content).default
  const choices = [{ id: 'a', name: 'A' }, { id: 'b', name: 'B' }]
  const grants = []
  const approvals = []
  const tools = [
    { name: 'mistake_summary', group: '错题本', label: '错题统计', available: true },
    { name: 'list_homework', group: '作业', label: '作业列表', available: true },
    { name: 'get_homework', group: '作业', label: '作业详情', available: true },
    { name: 'get_analysis_file', group: '学情分析', label: '附件', available: false },
  ]
  let lookupFailed = true
  const fetcher = async (url, options) => {
    if (url === '/api/mcp/grants') return response({ enabled: true, grants, tools })
    if (url === '/api/mcp/students') return lookupFailed ? new Response(null, { status: 503 }) : response(choices)
    if (url === '/api/mcp/approve') {
      approvals.push(JSON.parse(options.body))
      grants.push({ id: 'grant', allStudents: true })
      return response({})
    }
    if (url === '/api/mcp/grants/grant' && options.method === 'DELETE') {
      grants.pop()
      return new Response(null, { status: 204 })
    }
    throw new Error('Unexpected request ' + url)
  }
  const ui = component.setup({ dedicated: true, fetcher }, { expose: () => {} })
  await ui.refresh()
  assert.equal(ui.lookupFailed.value, true)
  assert.equal(ui.groups.value.length, 1)
  const homework = ui.groups.value[0]
  ui.toggleGroup(homework.items, true)
  assert.equal(ui.groups.value[0].selected, 2)
  ui.toggleReads()
  assert.equal(ui.describe(ui.tools.value), '错题统计、作业列表、作业详情')
  ui.toggleGroup(homework.items, false)
  assert.equal(ui.groups.value[0].selected, 0)
  lookupFailed = false
  await ui.refresh()
  assert.equal(ui.students.value.length, 2)
  assert.equal(ui.covered.value.length, 2)
  await ui.approve()
  assert.equal(approvals.length, 0)
  ui.code.value = 'abcdef123456'
  await ui.approve()
  assert.deepEqual(approvals, [{ code: 'ABCDEF123456', allStudents: true, tools: ['mistake_summary'] }])
  assert.equal(h.auth.students.value.length, 0)
  ui.replace({ id: 'original', studentId: 'b', tools: ['mistake_summary'] })
  assert.equal(ui.covered.value.length, 1)
  assert.equal(ui.scopeName.value, 'B')
  choices.pop()
  await ui.refresh()
  ui.code.value = 'abcdef123456'
  await ui.approve()
  assert.equal(approvals.length, 1)
  ui.cancelReplacement()
  assert.equal(ui.covered.value.length, 1)
  choices.pop()
  await ui.refresh()
  assert.equal(ui.covered.value.length, 0)
  assert.equal(ui.grants.value.length, 1)
  assert.equal(ui.nameOf(ui.grants.value[0]), '所有关联学生')
  await ui.revoke('grant')
  assert.equal(ui.grants.value.length, 0)
})

test('restoring a cached learner profile rechecks membership before opening the workspace', async () => {
  const membership = deferred(), started = deferred(), navigation = []
  const h = harness('user', async url => {
    if (url.endsWith('/me')) { started.resolve(); return membership.promise }
    return response(reply())
  })
  h.context.window.location = { replace: path => navigation.push(path) }
  h.storage.set('authToken', 'test-token')
  h.storage.set('userRefreshToken', 'test-refresh')
  h.storage.set('userData', JSON.stringify(reply({ isTeacher: false, students: [{ id: 'old-student' }] })))
  const restore = h.auth.restoreSession()
  await started.promise
  assert.equal(h.auth.studentLanding.value, 'checking')
  membership.resolve(response(reply()))
  await restore
  assert.deepEqual(navigation, ['/teacher/'])
  assert.equal(h.storage.has('userData'), false)
})

test('logout during a teacher exchange discards its late answer', async () => {
  const exchange = deferred(), started = deferred(), navigation = []
  const h = harness('user', async url => {
    if (url.endsWith('/sso')) { started.resolve(); return exchange.promise }
    return response(reply())
  })
  h.context.window.location = { replace: path => navigation.push(path) }
  const login = h.auth.login(sms)
  await started.promise
  h.auth.logout()
  exchange.resolve(response(reply()))
  await login
  assert.equal(h.auth.isLoggedIn.value, false)
  assert.deepEqual(navigation, [])
  assert.equal(h.storage.has('teacherAuthToken'), false)
})

test('a learner with an old teacher preference stays in the student workspace', async () => {
  const d = dialog('user', url => url.includes('login-options') ? json(enabled) :
    json(reply({ isTeacher: false, students: [{ id: 'linked', name: 'Student' }], hasStudent: true })))
  try {
    d.storage.set('defaultPortal:identity-1', 'teacher')
    await d.open(); fillPassword(d); await d.ui.handleLogin()
    assert.equal(d.auth.studentLanding.value, 'ready')
    assert.equal(d.requests.some(r => r.url.endsWith('/sso')), false)
  } finally { d.stop() }
})

test('student login copy points at 错题 for every entry; staff copy is unchanged', async () => {
  const stale = /个人中心|我的页面|学习记录|学习资料/
  const d = dialog('user', url => url.includes('login-options') ? json({ passwordEnabled: true, smsLoginEnabled: false }) : json(reply()))
  try {
    for (const [action, subtitle, tip] of [
      [null, '登录后查看错题、作业和单词', '登录后直接进入错题页'],
      ['upload', '登录后开始上传错题', '您正在上传错题图片，登录后自动开始上传'],
      ['view-list', '登录后查看错题与处理进度', '登录后自动进入错题页'],
    ]) {
      d.auth.showLogin(action); await settle()
      const text = d.view().text
      assert.ok(text.includes(subtitle), `${action} subtitle`)
      assert.ok(text.includes(tip), `${action} tip`)
      assert.doesNotMatch(text, stale)
      d.ui.closeLogin(); await settle()
    }
  } finally { d.stop() }
  for (const [portal, subtitle, tip] of [['teacher', '登录后访问教师专属功能', '仅限教师账号登录']]) {
    const staff = dialog(portal, url => url.includes('login-options') ? json({ passwordEnabled: true, smsLoginEnabled: false }) : json(reply()))
    try {
      await staff.open()
      const text = staff.view().text
      assert.ok(text.includes(subtitle) && text.includes(tip), `${portal} copy`)
      assert.doesNotMatch(text, /错题页/)
    } finally { staff.stop() }
  }
})

for (const portal of ['user', 'teacher']) {
  test(`${portal}: real template hides SMS for loading, malformed and failed discovery; every open retries`, async () => {
    const bad = [json({ passwordEnabled: true, smsLoginEnabled: false }), json(null), json([]), json({ ...enabled, other: true }), json({ passwordEnabled: true }), json({ passwordEnabled: true, smsLoginEnabled: 1 }), json({ PasswordEnabled: true, smsLoginEnabled: true }), json(enabled, 201), json(enabled, 502), new Response('{bad'), new Error('private-capability-error')]
    const cap = deferred(); let outcome = cap.promise
    const d = dialog(portal, url => url.includes('login-options') ? (outcome instanceof Error ? Promise.reject(outcome) : outcome) : json(reply()))
    try {
      await d.open()
      const hidden = () => {
        const v = d.view()
        assert.equal(v.inputs.some(x => ['login-phone', 'login-code'].includes(x.props.id)), false)
        assert.equal(v.buttons.some(x => x.props?.class === 'verify-btn' || x.props?.['aria-pressed'] !== undefined), false)
        assert.equal(v.text.includes('手机号'), false)
        assert.equal(v.passwordFields.find(x => x.props.id === 'login-password').props.disabled, false)
      }
      hidden()
      for (const value of bad) {
        d.ui.closeLogin(); outcome = value; await d.open(); hidden()
      }
      d.ui.closeLogin(); outcome = json(enabled); await d.open()
      assert.equal(d.ui.method.value, 'password')
      assert.equal(d.view().buttons.filter(x => x.props?.['aria-pressed'] !== undefined).length, 2)
      fillSms(d)
      assert.equal(d.view().inputs.find(x => x.props.id === 'login-code').props.autocomplete, 'one-time-code')
      assert.equal(d.view().text.includes('自动创建'), false)
      assert.match(d.view().text, /使用手机号和验证码登录/)
      assert.equal(d.requests.filter(x => x.url.endsWith('login-options')).length, bad.length + 2)
      for (const call of d.requests) { assert.equal(call.url, `${portal === 'user' ? '/' : './'}api/auth/login-options`); assert.equal(call.init.cache, 'no-store') }
      cap.resolve(json(enabled)); await settle()
      noPrivateOutput(d)
    } finally { d.stop() }
  })

  test(`${portal}: arriving capabilities leave active password login and exact password untouched; initialization occurs once`, async () => {
    const cap = deferred(), login = deferred()
    const d = dialog(portal, url => url.includes('login-options') ? cap.promise : login.promise)
    try {
      await d.open(); fillPassword(d)
      const pending = d.ui.handleLogin()
      const call = d.requests.find(x => x.url.endsWith('password-login'))
      assert.equal(JSON.parse(call.init.body).password, password.password)
      cap.resolve(json(enabled)); await settle()
      assert.equal(d.ui.method.value, 'password'); assert.equal(d.ui.isSubmitting.value, true)
      assert.equal(d.ui.password.value, password.password); assert.equal(call.init.signal.aborted, false)
      d.ui.switchMethod('sms'); assert.equal(d.ui.method.value, 'password')
      login.resolve(json(reply())); await pending
      assert.equal(d.auth.isLoggedIn.value, true); assert.equal(d.auth.showLoginDialog.value, false)
      assert.equal(d.ui.password.value, ''); assert.equal(d.ui.code.value, '')
      const tokenKey = portal === 'user' ? 'authToken' : `${portal}AuthToken`
      assert.equal(d.writes.filter(x => x === tokenKey).length, 1)
      noPrivateOutput(d)
    } finally { d.stop() }
  })

  test(`${portal}: pending send blocks duplicates and SMS login; only confirmed success owns one 60-second countdown`, async () => {
    const sent = deferred(), body = deferred(); let sends = 0
    const d = dialog(portal, url => url.includes('login-options') ? json(enabled) : url.includes('send-sms-code') ? (++sends === 1 ? sent.promise : json({ success: true })) : json(reply()))
    try {
      await d.open(); fillSms(d)
      const pending = d.ui.sendCode(); await d.ui.sendCode(); await d.ui.handleLogin()
      assert.equal(sends, 1); assert.equal(d.requests.filter(x => x.url.endsWith('sms-login')).length, 0)
      assert.equal(d.ui.isSending.value, true); assert.equal(d.ui.countdown.value, 0); assert.equal(d.timers.size, 0)
      assert.equal(d.view().buttons.find(x => x.props?.type === 'submit').props.disabled, true)
      sent.resolve({ status: 200, json: () => body.promise }); await settle()
      assert.equal(d.timers.size, 0); assert.equal(d.ui.isSending.value, true)
      body.resolve({ success: true }); await pending
      assert.equal(d.ui.isSending.value, false); assert.equal(d.ui.countdown.value, 60); assert.equal(d.timers.size, 1)
      assert.equal(d.view().buttons.find(x => x.props?.type === 'submit').props.disabled, false)
      await d.ui.sendCode(); assert.equal(sends, 1)
      for (let i = 0; i < 60; i++) [...d.timers.values()].forEach(fn => fn())
      assert.equal(d.timers.size, 0); assert.equal(d.ui.countdown.value, 0); assert.equal(sends, 1)
      await d.ui.sendCode(); assert.equal(sends, 2); assert.equal(d.timers.size, 1)
      d.ui.phone.value = '13900000000'
      assert.equal(d.timers.size, 0); assert.equal(d.ui.code.value, '')
      noPrivateOutput(d)
    } finally { d.stop() }
  })

  test(`${portal}: failed sends remain safe, retryable and timer-free; valid disabled send/login resets only the current SMS form`, async () => {
    const cases = [json({ success: false, message: disabled.message }), json({}), json({ success: 'true' }), json(null), json([]), json({ success: true }, 201), json({ success: true }, 500), new Response('{bad'), new Error(disabled.message)]
    let outcome
    const d = dialog(portal, url => url.includes('login-options') ? json(enabled) : outcome instanceof Error ? Promise.reject(outcome) : outcome)
    try {
      await d.open(); fillSms(d)
      for (const value of cases) {
        outcome = value; await d.ui.sendCode()
        assert.equal(d.ui.errorMessage.value, sendFailure); assert.equal(d.timers.size, 0); assert.equal(d.ui.isSending.value, false)
        assert.equal(d.ui.method.value, 'sms'); assert.equal(d.ui.countdown.value, 0)
        noPrivateOutput(d)
      }
      for (const action of ['send', 'login']) {
        outcome = json(disabled, 403)
        if (action === 'send') await d.ui.sendCode(); else await d.ui.handleLogin()
        assert.equal(d.ui.errorMessage.value, disabledText); assert.equal(d.ui.method.value, 'password')
        assert.equal(d.ui.code.value, ''); assert.equal(d.timers.size, 0); assert.equal(d.ui.smsLoginEnabled.value, false)
        assert.equal(d.storage.size, 0); noPrivateOutput(d)
        d.ui.closeLogin(); await d.open(); fillSms(d)
      }
    } finally { d.stop() }
  })

  for (const stage of ['fetch', 'json']) for (const lateFailure of [false, true]) {
    test(`${portal}: ${stage} late ${lateFailure ? 'failure' : 'success'} cannot restore obsolete capability/send or unlock a newer send`, async () => {
      for (const action of ['capability', 'send']) for (const transition of ['reopen', 'unmount', 'phone', 'method', 'account']) {
        if (action === 'capability' && ['phone', 'method'].includes(transition)) continue
        const old = deferred(), newer = deferred(); let delayed = false, delayedCalls = 0, oldSignal
        const target = action === 'capability' ? 'login-options' : 'send-sms-code'
        const d = dialog(portal, (url, init) => {
          if (url.endsWith(target) && delayed) {
            if (++delayedCalls > 1) return newer.promise
            oldSignal = init.signal
            return stage === 'fetch' ? old.promise : { status: 200, json: () => old.promise }
          }
          return json(url.includes('login-options') ? enabled : url.endsWith('-login') ? reply({ userInfo: { userId: 'new-account', subjects: [2] } }) : { success: true })
        })
        try {
          if (action === 'capability') { delayed = true; await d.open() }
          else { await d.open(); fillSms(d); delayed = true; void d.ui.sendCode(); await settle() }
          if (transition === 'unmount') d.stop()
          if (transition === 'reopen') { d.ui.closeLogin(); await d.open() }
          if (transition === 'phone') d.ui.phone.value = '13900000000'
          if (transition === 'method') { d.ui.switchMethod('password'); d.ui.switchMethod('sms') }
          if (transition === 'account') await d.auth.login(password)
          assert.equal(oldSignal.aborted, true)
          if (action === 'send' && ['reopen', 'phone', 'method'].includes(transition)) { fillSms(d); void d.ui.sendCode() }
          const snapshot = JSON.stringify([...d.storage])
          if (lateFailure) old.reject(new Error(disabled.message))
          else old.resolve(stage === 'fetch' ? json(action === 'capability' ? enabled : { success: true }) : action === 'capability' ? enabled : { success: true })
          await settle()
          assert.equal(d.ui.countdown.value, 0); assert.equal(d.timers.size, 0); assert.equal(d.ui.errorMessage.value, '')
          assert.equal(JSON.stringify([...d.storage]), snapshot)
          if (action === 'send' && ['reopen', 'phone', 'method'].includes(transition)) {
            assert.equal(d.ui.isSending.value, true)
            newer.resolve(json({ success: true })); await settle(); assert.equal(d.ui.countdown.value, 60); assert.equal(d.timers.size, 1)
          } else if (action === 'capability' && transition === 'reopen') {
            assert.equal(d.ui.smsLoginEnabled.value, false)
            newer.resolve(json(enabled)); await settle(); assert.equal(d.ui.smsLoginEnabled.value, true)
          }
          noPrivateOutput(d)
        } finally { newer.resolve(json({ success: true })); d.stop() }
      }
    })

    test(`${portal}: actual useAuth ${stage} late ${lateFailure ? 'failure' : 'success'} cannot overwrite a newly created account or session`, async () => {
      for (const transition of ['reopen', 'unmount', 'account']) for (const credentials of [password, sms]) {
        const old = deferred(); let oldSignal, delayed = true
        const d = dialog(portal, (url, init) => {
          if (url.includes('login-options')) return json(enabled)
          if (url.endsWith('-login') && delayed) { oldSignal = init.signal; return stage === 'fetch' ? old.promise : { ok: true, status: 200, json: () => old.promise } }
          return json(reply({ accessToken: 'new-account-token', userInfo: { userId: 'new-account', subjects: [2] } }))
        })
        try {
          await d.open(); credentials.method === 'sms' ? fillSms(d) : fillPassword(d)
          const pending = d.ui.handleLogin(); await settle()
          if (transition === 'unmount') d.stop()
          if (transition === 'reopen') { d.ui.closeLogin(); await d.open() }
          delayed = false
          await d.auth.login(password)
          assert.equal(oldSignal.aborted, true)
          const snapshot = JSON.stringify([...d.storage]), writes = d.writes.length
          if (lateFailure) old.reject(new Error(disabled.message))
          else old.resolve(stage === 'fetch' ? json(reply()) : reply())
          await pending; await settle()
          assert.equal(JSON.stringify([...d.storage]), snapshot); assert.equal(d.writes.length, writes)
          assert.equal(d.auth.userInfo.value.userId, 'new-account'); assert.equal(d.auth.authToken.value, 'new-account-token')
          assert.equal(d.ui.password.value, ''); assert.equal(d.ui.code.value, ''); assert.equal(d.ui.errorMessage.value, '')
          assert.equal(d.timers.size, 0); noPrivateOutput(d)
        } finally { d.stop() }
      }
    })
  }
}

test('shared disabled recognizer accepts only exact SMS403 fields; password and malformed/other-status errors stay generic', async () => {
  const good = { status: 403, data: disabled }
  const cases = [good, ...[200, 201, 400, 401, 500].map(status => ({ status, data: disabled })),
    ...[null, [], {}, { ...disabled, success: true }, { ...disabled, success: 'false' }, { ...disabled, success: undefined }, { ...disabled, code: undefined }, { ...disabled, code: null }, { ...disabled, code: 1 }, { ...disabled, code: 'sms_login_disabled' }, { ...disabled, message: undefined }, { ...disabled, message: null }, { ...disabled, message: 1 }].map(data => ({ status: 403, data }))]
  for (const c of cases) for (const action of ['sms', 'password', 'send']) {
    const h = harness('user', () => json(c.data, c.status))
    const helper = h.load(path.join(shared, 'utils/login.ts'))
    const request = action === 'send' ? helper.requestSmsCode(sms.phone, x => '/' + x, new AbortController().signal) : helper.requestLogin(action === 'sms' ? sms : password, x => '/' + x)
    await assert.rejects(request, error => {
      assert.equal(error instanceof helper.SmsLoginDisabledError, c === good && action !== 'password')
      assert.equal(error.message.includes(disabled.message), false)
      if (error instanceof helper.SmsLoginDisabledError) { assert.equal(error.code, 'SMS_LOGIN_DISABLED'); assert.equal(error.message, disabledText) }
      return true
    })
    assert.equal(h.storage.size, 0); assert.equal(h.logs.length, 0)
  }
})

for (const portal of ['user', 'teacher']) {
  test(`${portal}: a disabled send JSON arriving after an explicit password switch cannot cancel that password login`, async () => {
    const oldBody = deferred(), passwordResult = deferred()
    const d = dialog(portal, url => url.includes('login-options') ? json(enabled)
      : url.includes('send-sms-code') ? { status: 403, json: () => oldBody.promise } : passwordResult.promise)
    try {
      await d.open(); fillSms(d)
      const oldSend = d.ui.sendCode(); await settle()
      const send = d.requests.find(x => x.url.endsWith('send-sms-code'))
      d.ui.switchMethod('password'); fillPassword(d)
      const pendingLogin = d.ui.handleLogin()
      const login = d.requests.find(x => x.url.endsWith('password-login'))
      assert.equal(send.init.signal.aborted, true); assert.equal(login.init.signal.aborted, false)
      oldBody.resolve(disabled); await oldSend
      assert.equal(d.ui.method.value, 'password'); assert.equal(d.ui.isSubmitting.value, true)
      assert.equal(login.init.signal.aborted, false); assert.equal(d.ui.errorMessage.value, '')
      passwordResult.resolve(json(reply())); await pendingLogin
      assert.equal(d.auth.isLoggedIn.value, true); assert.equal(d.auth.showLoginDialog.value, false)
      assert.equal(d.timers.size, 0); noPrivateOutput(d)
    } finally { d.stop() }
  })
}

test('controlled HTTP fixture keeps two application options independent and preserves password-change scenarios', async () => {
  const { createFixture } = require('./login-fixture.cjs')
  const fixture = createFixture()
  await new Promise(resolve => fixture.server.listen(0, '127.0.0.1', resolve))
  const base = `http://127.0.0.1:${fixture.server.address().port}`
  const control = values => fetch(base + '/__control', { method: 'POST', body: JSON.stringify(values) })
  try {
    await control({ portal: 'user', smsLoginEnabled: false })
    for (const [prefix, expected] of [['/', false], ['/teacher/', true]]) {
      const response = await fetch(base + prefix + 'api/auth/login-options')
      assert.equal(response.headers.get('cache-control'), 'no-store')
      assert.deepEqual(await response.json(), { passwordEnabled: true, smsLoginEnabled: expected })
    }
    await control({ changeScenario: 'wrong' })
    const changed = await fetch(base + '/teacher/api/auth/change-password', { method: 'POST', body: JSON.stringify({ currentPassword: ' fixture ', newPassword: ' fixture-next ' }) })
    assert.equal(changed.status, 400); assert.equal((await changed.json()).code, 'CURRENT_PASSWORD_INCORRECT')
    const denied = await fetch(base + '/api/auth/send-sms-code', { method: 'POST', body: JSON.stringify({ phone: sms.phone }) })
    assert.equal(denied.status, 403); assert.equal((await denied.json()).code, 'SMS_LOGIN_DISABLED')
    assert.equal(JSON.stringify(fixture.requests).includes(sms.phone), false)
    assert.equal(JSON.stringify(fixture.requests).includes('fixture-next'), false)
  } finally { fixture.server.closeAllConnections(); await new Promise(resolve => fixture.server.close(resolve)) }
})
