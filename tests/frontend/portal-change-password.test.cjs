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
const { parse, compileScript, compileTemplate } = req('@vue/compiler-sfc')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')
const current = '  fixture-current-CANARY  '
const next = ' fixture-new-CANARY '
const unknown = '暂时无法修改密码，请稍后再试。如果旧密码已无法登录，请使用新密码登录'
const changed = { success: true, code: 'PASSWORD_CHANGED', message: '密码已修改，所有设备都需要重新登录' }
const failures = {
  CURRENT_PASSWORD_INCORRECT: [400, '当前密码不正确，多次输错会暂时锁定账号登录'],
  NEW_PASSWORD_WEAK: [400, '新密码至少 8 位，且须包含大写字母、小写字母和数字'],
  PASSWORD_REQUIRED: [400, '请输入当前密码和新密码'],
  PASSWORD_CHANGE_NOT_ALLOWED: [403, '仅账号密码登录的用户可以修改密码，请使用账号密码登录后再试'],
}
const json = (data, status = 200) => new Response(JSON.stringify(data), { status })
const deferred = () => { let resolve, reject; const promise = new Promise((a, b) => { resolve = a; reject = b }); return { promise, resolve, reject } }
const settle = async () => { await new Promise(r => setImmediate(r)); await vue.nextTick() }
const loginData = (method = 'Password') => ({ success: true, accessToken: 'fixture-token', refreshToken: 'fixture-refresh', userInfo: { userId: 'fixture-id', authMethod: method, subjects: [2] }, isTeacher: true, hasStudent: true, students: [{ id: 'fixture-student', name: 'Fixture', isDefault: true }] })
const plain = value => JSON.parse(JSON.stringify(value))

// Execute actual useAuth, App and dialog script/render output. Replace only network,
// storage, lifecycle registration and unrelated child components, using real Vue refs.
function harness(portal = 'user', { realTimers = false } = {}) {
  const session = new Map()
  const storage = new Map(), requests = [], logs = [], toasts = [], cache = new Map(), timers = new Map(), raf = new Map()
  let clockId = 0, handler = () => json(changed), restored = 'Password'
  const scope = vue.effectScope()
  const context = vm.createContext({ Response, AbortController, Error, FormData, atob, URLSearchParams,
    console: Object.fromEntries(['log', 'warn', 'error'].map(k => [k, (...args) => logs.push(args)])),
    setTimeout: realTimers ? setTimeout : fn => { timers.set(++clockId, fn); return clockId }, clearTimeout: realTimers ? clearTimeout : id => timers.delete(id),
    requestAnimationFrame: fn => { raf.set(++clockId, fn); return clockId }, cancelAnimationFrame: id => raf.delete(id),
    window: { innerHeight: 844, location: { search: '' }, addEventListener: () => {}, removeEventListener: () => {} }, document: { querySelector: () => null, addEventListener: () => {}, removeEventListener: () => {} },
    sessionStorage: { getItem: k => session.get(k) ?? null, setItem: (k, v) => session.set(k, String(v)), removeItem: k => session.delete(k) },
    localStorage: { getItem: k => storage.get(k) ?? null, setItem: (k, v) => storage.set(k, String(v)), removeItem: k => storage.delete(k) },
    fetch: async (url, init = {}) => {
      if (url.includes('change-password')) { requests.push({ url, init }); return handler(url, init) }
      // Session renewal (ADR-0020) is refused here, so expiry keeps the existing sign-out behavior.
      if (url.includes('api/auth/refresh')) return json({ success: false, code: 'SESSION_EXPIRED' }, 401)
      if (url.includes('check-teacher')) return json({ isTeacher: false })
      if (/\/api\/(?:mistake\/list|pending\/list)/.test(url)) return json({ success: true, data: [{ id: 'fixture-record', imageCount: 1, status: 'pending' }], total: 1, totalPages: 1 })
      return json({ ...loginData(url.includes('/me') ? restored : 'Password'), isTeacher: portal === 'teacher', studentLookupConfirmed: true })
    },
  })
  function load(filename, source = fs.readFileSync(filename, 'utf8')) {
    if (cache.has(filename)) return cache.get(filename)
    const exports = {}; cache.set(filename, exports)
    const code = ts.transpileModule(source.replaceAll('import.meta.env.BASE_URL', JSON.stringify(portal === 'user' ? '/' : './')), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    const resolve = name => {
      if (name === 'vue') return { ...vue, provide: () => {}, onMounted: () => {}, onUnmounted: fn => vue.onScopeDispose(fn) }
      if (name === '@/composables/useAuth' || name === './composables/useAuth') return load(path.join(root, `src/${portal}_portal/frontend/src/composables/useAuth.ts`))
      if (name.endsWith('/useEnumOptions')) return { useEnumOptions: () => ({ enumOptions: vue.ref({ subjects: [] }), loadEnumOptions: async () => {} }) }
      // The Apps read navigation counts; this suite only covers the account entry.
      if (name.endsWith('/useNavBadges')) return { useNavBadges: () => ({ homeworkBadge: vue.ref(0), refreshBadges: async () => {}, publishHomeworkSubmittedCount: () => {} }) }
      if (name.endsWith('/useMistakeBadge')) return { useMistakeBadge: () => ({ count: vue.ref(0), uploadStatuses: vue.ref({}) }) }
      if (name.endsWith('/useHomeworkBadge')) return { useHomeworkBadge: () => ({ pendingCount: vue.ref(0), refreshHomeworkBadge: async () => {}, publishPendingCount: () => {} }) }
      if (name.endsWith('/useHomework')) return { useHomework: () => ({ fetchTeacherTasks: async () => ({ success: false }) }) }
      if (name === '@/composables/useModalManager') return { useModalManager: () => ({ openModal: () => {}, closeModal: () => {} }) }
      if (name === '@shared/components/practice/feed') return {
        providePractice: () => vue.ref(0),
        usePractice: () => ({ type: vue.ref('all'), only: vue.ref(false), active: vue.ref([]), state: vue.ref('ready') }),
      }
      if (name === '@shared/components/practice/practice') return {}
      if (name === '@shared/composables/useToast') return { useToast: () => ({ showToast: (...args) => toasts.push(args) }) }
      if (name === '@shared/composables/useStudentContext') return { STUDENT_CONTEXT_KEY: Symbol('student') }
      if (name === './composables/useTextbookAudio') return { unlockTextbookAudio: () => {} }
      if (name === './composables/useAiTutor') return { useAiTutor: () => ({ leavePage: () => {} }) }
      if (name === '../../utils/nameInitial') return load(path.join(shared, 'utils/nameInitial.ts'))
      if (name === './workspace') return load(path.join(root, `src/${portal}_portal/frontend/src/workspace.ts`))
      if (name === './landing') return load(path.join(root, `src/${portal}_portal/frontend/src/landing.ts`))
      if (name === './composables/useLinkedHomework') return load(path.join(root, 'src/user_portal/frontend/src/composables/useLinkedHomework.ts'))
      // The skin is the browser's; these renders keep the default 纸墨.
      if (name.endsWith('/usePortalSkin')) return { usePortalSkin: () => ({ skin: vue.ref('paper'), setSkin: () => {} }) }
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
  function component(filename, props = vue.reactive({}), onClose = () => {}) {
    const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
    const script = compileScript(descriptor, { id: 'password-test' })
    const template = compileTemplate({ source: descriptor.template.content, filename, id: 'password-test', compilerOptions: { bindingMetadata: script.bindings } })
    assert.deepEqual(template.errors, [])
    const ui = scope.run(() => load(filename + '.script', script.content).default.setup(props, { expose: () => {}, emit: onClose }))
    const render = load(filename + '.render', template.code).render
    return { ui, props, render: () => rendered(() => render({ $emit: onClose }, [], props, vue.proxyRefs(ui), {}, {})) }
  }
  const dialog = () => {
    const props = vue.reactive({ visible: false })
    return component(path.join(shared, 'components/common/ChangePasswordDialog.vue'), props, () => { props.visible = false })
  }
  return { auth, requests, storage, logs, toasts, timers, raf, component, dialog,
    app: () => component(path.join(root, `src/${portal}_portal/frontend/src/App.vue`)),
    profile: (props = {}, onEmit = () => {}) => component(path.join(shared, 'components/layout/ProfilePanel.vue'), vue.reactive({ userName: 'Fixture', roleName: '教师', roleLabel: '教师', students: [], ...props }), onEmit),
    setHandler: fn => { handler = fn }, setRestored: value => { restored = value }, stop: () => scope.stop() }
}
function collect(node, out = []) {
  if (node == null) return out
  if (Array.isArray(node)) { node.forEach(x => collect(x, out)); return out }
  out.push(node)
  if (typeof node !== 'object') return out
  if (Array.isArray(node.children) || typeof node.children === 'string') collect(node.children, out)
  else if (node.children && typeof node.children === 'object') for (const [k, slot] of Object.entries(node.children)) if (k !== '_' && typeof slot === 'function') collect(slot({}), out)
  return out
}
function rendered(render) {
  let nodes
  const renderer = vue.createRenderer({ createComment: () => ({}), insert: () => {}, remove: () => {}, parentNode: () => null, nextSibling: () => null })
  const app = renderer.createApp({ render: () => { nodes = collect(render()); return null } })
  app.mount({}); app.unmount()
  return { nodes, text: nodes.filter(x => typeof x === 'string').join(' '), button: label => nodes.find(x => x?.type === 'button' && x.props?.['aria-label'] === label) }
}
function fill(d) { d.ui.currentPassword.value = current; d.ui.newPassword.value = next; d.ui.confirmation.value = next }
function cleared(d) { for (const key of ['currentPassword', 'newPassword', 'confirmation']) assert.equal(d.ui[key].value, '') }
function privateValues(h, d) {
  const output = JSON.stringify({ storage: [...h.storage], logs: h.logs, toasts: h.toasts, error: d.ui.errorMessage.value })
  for (const canary of [current, next]) assert.equal(output.includes(canary), false)
}
async function signedIn(h) { await h.auth.login({ method: 'password', username: 'fixture', password: 'fictional-login' }) }

for (const portal of ['user', 'teacher']) {
  test(`${portal}: profile keeps the current student actionable and preserves every account and student event`, () => {
    const h = harness(portal)
    try {
      const students = [{ id: 'a', name: '学生甲', gradeName: '七年级', isDefault: true }, { id: 'b', name: '学生乙', gradeName: '八年级' }]
      const events = []
      const profile = h.profile({ students, currentStudentId: 'a', authMethod: 'Password', showTeacherEntry: true }, (...args) => events.push(args))
      const view = profile.render()
      const textOf = node => Array.isArray(node) ? node.map(textOf).join('') : typeof node === 'string' ? node : node && typeof node === 'object' ? textOf(node.children) : ''
      const findNode = (node, predicate) => {
        if (Array.isArray(node)) {
          for (const child of node) { const found = findNode(child, predicate); if (found) return found }
          return null
        }
        if (!node || typeof node !== 'object') return null
        return predicate(node) ? node : findNode(node.children, predicate)
      }
      const markup = textOf(view.nodes)
      assert.equal(view.button('更换当前学生').props.class, 'profile-current-switch')
      assert.equal(markup.includes('仅保留真实可用的账号与登录操作'), false)
      assert.equal(markup.includes('学生名单与账号权限由管理员维护'), false)
      assert.equal(markup.includes('名单、账号和科目权限由管理员维护'), true)
      assert.equal(markup.includes('七年级'), true)
      view.button('更换当前学生').props.onClick()
      assert.deepEqual(events, [['open-students']])
      const alternate = findNode(view.nodes, node => node.props?.class === 'student-switch-btn')
      assert.equal(alternate.type, 'button')
      alternate.props.onClick()
      assert.deepEqual(events[1], ['select-student', students[1]])
      view.button('修改密码').props.onClick()
      findNode(view.nodes, node => node.type === 'button' && node.props?.class === 'account-row' && textOf(node).includes('进入教师端')).props.onClick()
      findNode(view.nodes, node => node.props?.class === 'profile-logout').props.onClick()
      assert.deepEqual(events.slice(2), [['change-password'], ['teacher-portal'], ['logout']])
      const empty = h.profile({ students: [], currentStudentId: null })
      assert.equal(empty.render().button('如何关联').props.class, 'profile-current-switch')
    } finally { h.stop() }
  })
  test(`${portal}: actual App render gates exact-case claim and fresh /me; accessible entry opens shared dialog`, async () => {
    const h = harness(portal)
    try {
      await signedIn(h)
      const app = h.app(); await settle()
      app.ui.activeTab.value = 'me'; await settle()
      const profileNode = () => app.render().nodes.find(x => x?.type?.name?.endsWith('/ProfilePanel.vue'))
      for (const method of ['Password', 'Sms', 'RefreshToken', 'WeChat', 'LDAP', 'password', 'PASSWORD', undefined]) {
        h.auth.userInfo.value = { ...h.auth.userInfo.value, authMethod: method }
        const node = profileNode()
        assert.ok(node, `profile missing for ${String(method)}`)
        assert.equal(node.props['auth-method'] || '', method || '', String(method))
        const profile = h.profile({ authMethod: method })
        const button = profile.render().button('修改密码')
        assert.equal(!!button, method === 'Password', String(method))
        if (button) {
          app.ui.showChangePassword.value = false
          node.props.onChangePassword(); assert.equal(app.ui.showChangePassword.value, true)
          const dialog = app.render().nodes.find(x => x?.type?.name?.endsWith('/ChangePasswordDialog.vue'))
          assert.equal(dialog.props.visible, true)
          dialog.props.onClose(); assert.equal(app.ui.showChangePassword.value, false)
        }
      }
      h.auth.userInfo.value.authMethod = 'Password'
      h.setRestored('RefreshToken'); await h.auth.restoreSession(); await settle()
      assert.equal(profileNode().props['auth-method'], 'RefreshToken')
      h.setRestored('Password'); await h.auth.restoreSession(); await settle()
      assert.equal(profileNode().props['auth-method'], 'Password')
      h.auth.logout(); await settle(); assert.equal(!!profileNode(), false)
    } finally { h.stop() }
  })
  test(`${portal}: real request preserves whitespace/two fields/Bearer; success signs out only this site and opens login once`, async () => {
    const h = harness(portal)
    try {
      await signedIn(h)
      const otherKeys = ['authToken', 'teacherAuthToken'].filter(k => k !== (portal === 'user' ? 'authToken' : `${portal}AuthToken`))
      otherKeys.forEach(k => h.storage.set(k, 'other-site-session'))
      const d = h.dialog(); d.props.visible = true
      await d.ui.submit(); assert.equal(d.ui.errorMessage.value, '请填写当前密码'); assert.equal(h.requests.length, 0)
      assert.equal(d.ui.invalidField.value, 'change-current-password')
      d.ui.currentPassword.value = current
      await d.ui.submit()
      assert.equal(d.ui.invalidField.value, 'change-new-password')
      assert.equal(d.render().nodes.find(x => x?.props?.id === 'change-new-password').props['aria-describedby'], 'password-field-error password-policy-hint')
      fill(d); d.ui.confirmation.value = 'different'
      await d.ui.submit(); assert.equal(d.ui.errorMessage.value, '两次输入的新密码不一致'); assert.equal(h.requests.length, 0); assert.equal(d.ui.currentPassword.value, current)
      assert.equal(d.ui.invalidField.value, 'change-confirm-password')
      fill(d)
      assert.equal(d.ui.errorMessage.value, '')
      const view = d.render()
      assert.deepEqual(view.nodes.filter(x => x?.type?.name?.endsWith('/PasswordField.vue')).map(x => [x.props.id, x.props.autocomplete, x.props['toggle-label']]), [['change-current-password', 'current-password', '当前密码'], ['change-new-password', 'new-password', '新密码'], ['change-confirm-password', 'new-password', '确认新密码']])
      assert.equal(view.nodes.find(x => x?.type?.name?.endsWith('/PasswordField.vue') && x.props.id === 'change-new-password').props['aria-describedby'], 'password-policy-hint')
      assert.ok(view.text.includes('至少 8 位') && view.text.includes('大写与小写字母'))
      await d.ui.submit()
      assert.equal(h.requests.length, 1)
      const { url, init } = h.requests[0]
      assert.equal(url, `${portal === 'user' ? '/' : './'}api/auth/change-password`)
      assert.equal(init.method, 'POST'); assert.equal(init.headers.Authorization, 'Bearer fixture-token')
      assert.deepEqual(JSON.parse(init.body), { currentPassword: current, newPassword: next })
      assert.equal(d.props.visible, false); cleared(d)
      assert.equal(h.auth.isLoggedIn.value, false); assert.equal(h.auth.showLoginDialog.value, true)
      assert.deepEqual([...h.storage.keys()].sort(), otherKeys.sort())
      assert.deepEqual(h.toasts, [['密码已修改，请使用新密码重新登录', 'success']])
      await d.ui.submit(); assert.equal(h.requests.length, 1)
      privateValues(h, d)
    } finally { h.stop() }
  })
  test(`${portal}: documented failures clear all fields, show safe message and allow re-entry/retry`, async () => {
    const h = harness(portal)
    try {
      await signedIn(h); const d = h.dialog(); d.props.visible = true
      for (const [code, [status, message]] of Object.entries(failures)) {
        h.setHandler(() => json({ success: false, code, message }, status)); fill(d); await d.ui.submit()
        assert.equal(d.ui.errorMessage.value, message); cleared(d); assert.equal(d.props.visible, true); assert.equal(d.ui.isSubmitting.value, false); privateValues(h, d)
      }
      h.setHandler(() => json(changed)); fill(d); await d.ui.submit()
      assert.equal(h.requests.length, 5); assert.equal(h.toasts.length, 1)
    } finally { h.stop() }
  })
  test(`${portal}: unknown/malformed/false-success/status mismatch and network failures never echo server values`, async () => {
    const h = harness(portal)
    try {
      await signedIn(h); const d = h.dialog(); d.props.visible = true
      const outcomes = [() => json(changed, 502), () => json(null), () => json([]), () => json({}), () => json({ ...changed, success: false }), () => json({ ...changed, success: 'true' }), () => json({ ...changed, code: 'UNKNOWN' }), () => json({ success: true, code: 'PASSWORD_CHANGED' }), () => json(changed, 201), () => json({ success: false, code: 'CURRENT_PASSWORD_INCORRECT', message: current }, 400), () => json({ success: true, code: 'NEW_PASSWORD_WEAK', message: failures.NEW_PASSWORD_WEAK[1] }, 400), () => json({ success: false, code: 'PASSWORD_CHANGE_NOT_ALLOWED', message: failures.PASSWORD_CHANGE_NOT_ALLOWED[1] }, 400), () => json({ success: false, code: '__proto__', message: next }, 400), () => new Response('{bad'), () => { throw new Error(current) }]
      for (const outcome of outcomes) { h.setHandler(outcome); fill(d); await d.ui.submit(); cleared(d); assert.equal(d.ui.errorMessage.value, unknown); assert.equal(d.props.visible, true); assert.equal(h.auth.isLoggedIn.value, true); privateValues(h, d) }
      assert.equal(h.toasts.length, 0)
    } finally { h.stop() }
  })
  test(`${portal}: 401 and preflight missing/expired session follow existing auth behavior and close/clear`, async () => {
    for (const scenario of ['401', 'missing', 'expired']) {
      const h = harness(portal)
      try {
        await signedIn(h); const d = h.dialog(); d.props.visible = true; fill(d)
        const tokenKey = portal === 'user' ? 'authToken' : `${portal}AuthToken`
        if (scenario === 'missing') { h.auth.authToken.value = null; h.storage.delete(tokenKey) }
        if (scenario === 'expired') { const token = `a.${Buffer.from(JSON.stringify({ exp: 1 })).toString('base64url')}.b`; h.auth.authToken.value = token; h.storage.set(tokenKey, token) }
        // Account replacement closes immediately; reopening exercises the existing preflight.
        d.props.visible = true; fill(d); h.setHandler(() => new Response('', { status: 401 }))
        await d.ui.submit(); cleared(d)
        assert.equal(d.props.visible, false); assert.equal(h.auth.isLoggedIn.value, false); assert.equal(h.storage.has(tokenKey), false); assert.equal(h.toasts.length, 0)
      } finally { h.stop() }
    }
  })
  test(`${portal}: duplicate/busy close blocked; logout/account/token/eligibility/unmount invalidate late fetch and late JSON`, async () => {
    for (const stage of ['fetch', 'json']) for (const transition of ['logout', 'account', 'token', 'eligibility', 'unmount']) {
      const h = harness(portal)
      try {
        await signedIn(h); const d = h.dialog(); d.props.visible = true; fill(d)
        const late = deferred()
        h.setHandler(() => stage === 'fetch' ? late.promise : ({ status: 200, json: () => late.promise }))
        const pending = d.ui.submit(); await settle()
        await d.ui.submit(); d.ui.closeDialog()
        assert.equal(h.requests.length, 1); assert.equal(d.props.visible, true); assert.equal(d.ui.isSubmitting.value, true)
        const busy = d.render().nodes
        assert.equal(busy.find(x => x?.type?.name?.endsWith('/BaseDrawer.vue')).props['dismissal-locked'], true)
        assert.equal(busy.find(x => x?.type?.name?.endsWith('/CloseButton.vue')).props.disabled, true)
        assert.equal(busy.find(x => x?.type === 'button' && x.props.type === 'submit').props.disabled, true)
        if (transition === 'logout') h.auth.logout()
        if (transition === 'account') h.auth.userInfo.value = { ...h.auth.userInfo.value, userId: 'replacement' }
        if (transition === 'token') h.auth.authToken.value = 'replacement-token'
        if (transition === 'eligibility') h.auth.userInfo.value.authMethod = 'Sms'
        if (transition === 'unmount') h.stop()
        cleared(d); assert.equal(h.requests[0].init.signal.aborted, true)
        if (transition !== 'unmount') assert.equal(d.props.visible, false)
        const before = plain({ storage: [...h.storage], loggedIn: h.auth.isLoggedIn.value, token: h.auth.authToken.value, login: h.auth.showLoginDialog.value })
        // An aborted fetch may still resolve 401; apiFetch must not expire a new session.
        late.resolve(stage === 'fetch' ? new Response('', { status: 401 }) : changed); await pending
        assert.deepEqual(plain({ storage: [...h.storage], loggedIn: h.auth.isLoggedIn.value, token: h.auth.authToken.value, login: h.auth.showLoginDialog.value }), before)
        assert.equal(h.toasts.length, 0); assert.equal(d.ui.errorMessage.value, ''); assert.equal(d.ui.isSubmitting.value, false); privateValues(h, d)
      } finally { h.stop() }
    }
  })
  test(`${portal}: idle close and old response/finally cannot clear or unlock a new request`, async () => {
    const h = harness(portal)
    try {
      await signedIn(h); const d = h.dialog(); d.props.visible = true; fill(d); d.ui.closeDialog(); cleared(d)
      d.props.visible = true; fill(d); const first = deferred(); h.setHandler(() => first.promise); const old = d.ui.submit()
      h.auth.authToken.value = 'replacement-token'; d.props.visible = true; fill(d)
      const second = deferred(); h.setHandler(() => second.promise); const newer = d.ui.submit()
      first.resolve(json(changed)); await old
      assert.equal(d.ui.isSubmitting.value, true); assert.equal(d.ui.currentPassword.value, current); assert.equal(h.toasts.length, 0)
      second.resolve(json(changed)); await newer; cleared(d); assert.equal(h.toasts.length, 1)
    } finally { h.stop() }
  })
}

test('real BaseDrawer default swipe remains; lock gates overlay/Esc/swipe and cancels mid-drag/queued callbacks across generations', () => {
  const h = harness()
  try {
    let closed = 0
    const props = vue.reactive({ visible: true, dismissalLocked: false })
    const d = h.component(path.join(shared, 'components/data/BaseDrawer.vue'), props, () => { closed++ })
    d.ui.drawerRef.value = { style: {} }
    const style = d.ui.drawerRef.value.style
    const swipe = () => { d.ui.handleTouchStart({ touches: [{ clientY: 0 }] }); d.ui.handleTouchMove({ touches: [{ clientY: 200 }] }); [...h.raf.values()].forEach(fn => fn()); d.ui.handleTouchEnd() }
    const overlay = {}; d.ui.handleOverlayClick({ target: overlay, currentTarget: overlay }); d.ui.handleEscapeKey({ key: 'Escape' }); assert.equal(closed, 2)
    swipe(); [...h.timers.values()].forEach(fn => fn()); assert.equal(closed, 3)
    props.visible = false; props.visible = true; props.dismissalLocked = true
    d.ui.close(); d.ui.handleEscapeKey({ key: 'Escape' }); d.ui.handleOverlayClick({ target: overlay, currentTarget: overlay }); swipe()
    assert.equal(closed, 3); assert.equal(style.transform, '')
    props.dismissalLocked = false
    d.ui.handleTouchStart({ touches: [{ clientY: 0 }] }); d.ui.handleTouchMove({ touches: [{ clientY: 200 }] })
    const staleRaf = [...h.raf.values()]; props.dismissalLocked = true; staleRaf.forEach(fn => fn()); d.ui.handleTouchEnd()
    assert.equal(style.transform, ''); assert.equal(d.ui.isDragging.value, false)
    props.dismissalLocked = false; swipe(); const staleTimers = [...h.timers.values()]
    props.dismissalLocked = true; assert.equal(style.transform, ''); assert.equal(d.ui.isDragClosing.value, false)
    props.dismissalLocked = false; props.visible = false; props.visible = true; staleTimers.forEach(fn => fn())
    assert.equal(closed, 3); assert.equal(style.transform, '')
    swipe(); const unmountedTimers = [...h.timers.values()]; h.stop(); unmountedTimers.forEach(fn => fn()); assert.equal(closed, 3)
  } finally { h.stop() }
})


test('default swipe remains offscreen during parent close; reopening resets before any old callback', () => {
  const h = harness()
  try {
    const props = vue.reactive({ visible: true })
    const d = h.component(path.join(shared, 'components/data/BaseDrawer.vue'), props, () => { props.visible = false })
    d.ui.drawerRef.value = { style: {} }
    d.ui.handleTouchStart({ touches: [{ clientY: 0 }] })
    d.ui.handleTouchMove({ touches: [{ clientY: 200 }] })
    d.ui.handleTouchEnd()
    const old = [...h.timers.values()]
    old.forEach(fn => fn())
    assert.equal(props.visible, false)
    assert.equal(d.ui.isDragClosing.value, true)
    assert.equal(d.ui.drawerRef.value.style.transform, 'translateY(844px)')
    props.visible = true
    assert.equal(d.ui.isDragClosing.value, false)
    assert.equal(d.ui.drawerRef.value.style.transform, '')
    old.forEach(fn => fn())
    assert.equal(props.visible, true)
  } finally { h.stop() }
})
