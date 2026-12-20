const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const ts = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))('typescript')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')

// Execute the actual shared module; only browser storage, network and Web Locks are replaced.
function loadModule(f) {
  const ctx = vm.createContext({ Map, Set, Error, JSON, Date, AbortController, setTimeout, clearTimeout, atob, fetch: f?.request, localStorage: f?.storage })
  const cache = new Map()
  function load(file) {
    if (cache.has(file)) return cache.get(file)
    const exports = {}
    cache.set(file, exports)
    const code = ts.transpileModule(fs.readFileSync(file, 'utf8'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    vm.runInContext(`(function(require,exports){${code}\n})`, ctx)(name => {
      if (name.startsWith('@shared/')) return load(path.join(shared, name.slice(8) + '.ts'))
      throw new Error('Unexpected import ' + name)
    }, exports)
    return exports
  }
  return load(path.join(shared, 'utils/sessionRefresh.ts'))
}

const jwt = (secondsFromNow, sub = 'account-1') =>
  'e30.' + Buffer.from(JSON.stringify({ sub, exp: Math.floor(Date.now() / 1000) + secondsFromNow })).toString('base64url') + '.sig'
const json = (status, body) => new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })
const keys = { student: ['authToken', 'userRefreshToken'], teacher: ['teacherAuthToken', 'teacherRefreshToken'] }

function fixture(portal = 'teacher', values = {}) {
  const map = new Map(Object.entries(values)), calls = []
  const storage = { getItem: k => map.get(k) ?? null, setItem: (k, v) => map.set(k, String(v)), removeItem: k => map.delete(k) }
  let responder = () => json(200, { success: true, accessToken: jwt(7200), refreshToken: 'rotated-refresh', expiresIn: 7200, expiresAt: 0 })
  const request = async (url, init) => { calls.push({ url, init }); return responder(url, init) }
  const [access, refresh] = keys[portal]
  return { map, calls, storage, request, access, refresh, respond: fn => { responder = fn } }
}

test('renewal posts only the stored refresh token and stores the rotated pair for each Portal', async () => {
  for (const portal of Object.keys(keys)) {
    const { renewSession } = loadModule()
    const old = jwt(-10)
    const f = fixture(portal, { [keys[portal][0]]: old, [keys[portal][1]]: 'stored-refresh', other: 'kept' })
    const result = await renewSession(portal, old, './api/auth/refresh', f.request, f.storage, undefined)
    assert.equal(result.status, 'renewed')
    assert.equal(f.calls.length, 1)
    const { url, init } = f.calls[0]
    assert.equal(url, './api/auth/refresh')
    assert.equal(init.method, 'POST'); assert.equal(init.credentials, 'omit'); assert.equal(init.cache, 'no-store')
    assert.equal(init.headers.Authorization, undefined)
    assert.deepEqual(JSON.parse(init.body), { refreshToken: 'stored-refresh' })
    assert.equal(f.map.get(f.refresh), 'rotated-refresh')
    assert.equal(f.map.get(f.access), result.accessToken)
    assert.equal(f.map.get('other'), 'kept')
  }
})

test('a refused refresh token is rejected; transient and malformed outcomes keep stored credentials', async () => {
  const cases = [
    [() => json(401, { success: false, code: 'SESSION_EXPIRED' }), 'rejected'],
    [() => json(502, { success: false }), 'unavailable'],
    [() => Promise.reject(new TypeError('offline')), 'unavailable'],
    [() => new Response('{broken'), 'unavailable'],
    [() => json(200, { success: true, accessToken: jwt(7200), refreshToken: ' ' }), 'unavailable'],
  ]
  for (const [responder, status] of cases) {
    const { renewSession } = loadModule()
    const old = jwt(-10)
    const f = fixture('student', { authToken: old, userRefreshToken: 'stored-refresh' })
    f.respond(responder)
    assert.equal((await renewSession('student', old, '/api/auth/refresh', f.request, f.storage, undefined)).status, status)
    assert.equal(f.map.get('authToken'), old)
    assert.equal(f.map.get('userRefreshToken'), 'stored-refresh')
  }
})

test('without a stored refresh token renewal is rejected without a request', async () => {
  const { renewSession } = loadModule()
  const f = fixture('teacher', { teacherAuthToken: jwt(-10) })
  assert.equal((await renewSession('teacher', jwt(-10), 'r', f.request, f.storage, undefined)).status, 'rejected')
  assert.equal(f.calls.length, 0)
})

test('concurrent callers in one tab share a single rotation', async () => {
  const { renewSession } = loadModule()
  const old = jwt(-10)
  const f = fixture('teacher', { teacherAuthToken: old, teacherRefreshToken: 'stored-refresh' })
  const results = await Promise.all([1, 2, 3].map(() => renewSession('teacher', old, 'r', f.request, f.storage, undefined)))
  assert.equal(f.calls.length, 1)
  assert.ok(results.every(r => r.status === 'renewed' && r.accessToken === f.map.get('teacherAuthToken')))
})

test('a tab waiting on the cross-tab lock reuses the pair another tab already stored', async () => {
  const { renewSession } = loadModule()
  const old = jwt(-10), fresh = jwt(7200)
  const f = fixture('teacher', { teacherAuthToken: old, teacherRefreshToken: 'stored-refresh' })
  const names = []
  const locks = { request: async (name, callback) => {
    names.push(name)
    // Another tab held the lock and finished its rotation first.
    f.map.set('teacherAuthToken', fresh); f.map.set('teacherRefreshToken', 'other-tab-refresh')
    return callback()
  } }
  const result = await renewSession('teacher', old, 'r', f.request, f.storage, locks)
  assert.deepEqual(names, ['ruoyu-session-renewal:teacher'])
  assert.deepEqual({ ...result }, { status: 'renewed', accessToken: fresh })
  assert.equal(f.calls.length, 0)
})

test('a consumed token refused after another tab rotated adopts the stored pair instead of signing out', async () => {
  const { renewSession } = loadModule()
  const old = jwt(-10), fresh = jwt(7200)
  const f = fixture('student', { authToken: old, userRefreshToken: 'stored-refresh' })
  f.respond(() => {
    f.map.set('authToken', fresh); f.map.set('userRefreshToken', 'other-tab-refresh')
    return json(401, { success: false })
  })
  assert.deepEqual({ ...await renewSession('student', old, 'r', f.request, f.storage, undefined) }, { status: 'renewed', accessToken: fresh })
  assert.equal(f.map.get('userRefreshToken'), 'other-tab-refresh')
})

test('logout or another account during renewal discards the late result', async () => {
  for (const change of ['logout', 'other-account']) {
    const { renewSession } = loadModule()
    const old = jwt(-10)
    const f = fixture('teacher', { teacherAuthToken: old, teacherRefreshToken: 'stored-refresh' })
    f.respond(() => {
      if (change === 'logout') { f.map.delete('teacherAuthToken'); f.map.delete('teacherRefreshToken') }
      else { f.map.set('teacherAuthToken', jwt(7200, 'account-2')); f.map.set('teacherRefreshToken', 'account-2-refresh') }
      return json(200, { success: true, accessToken: jwt(7200), refreshToken: 'late-refresh' })
    })
    const result = await renewSession('teacher', old, 'r', f.request, f.storage, undefined)
    assert.equal(result.status, change === 'logout' ? 'rejected' : 'unavailable')
    assert.notEqual(f.map.get('teacherRefreshToken'), 'late-refresh')
  }
})

function session(f, portal, token, signal) {
  const log = []
  return { log, value: { portal, refreshUrl: 'r', token, signal, renewed: t => log.push('renewed'), expired: () => { log.push('expired'); f.map.clear() } } }
}

test('sendWithSession renews an expired token first, then retries a 401 once with the next pair', async () => {
  const old = jwt(-10)
  const f = fixture('student', { authToken: old, userRefreshToken: 'stored-refresh' })
  let n = 0
  f.respond(() => json(200, { success: true, accessToken: jwt(7200, 'account-1') + ++n, refreshToken: 'rotated-' + n }))
  const mod = loadModule(f), s = session(f, 'student', old), sent = []
  const response = await mod.sendWithSession(s.value, async token => {
    sent.push(token)
    return new Response(sent.length === 1 ? '' : 'ok', { status: sent.length === 1 ? 401 : 200 })
  })
  assert.equal(await response.text(), 'ok')
  assert.equal(f.calls.length, 2)
  assert.deepEqual(JSON.parse(f.calls[1].init.body), { refreshToken: 'rotated-1' })
  assert.equal(sent.length, 2); assert.notEqual(sent[0], sent[1])
  assert.equal(sent[1], f.map.get('authToken'))
  assert.deepEqual(s.log, ['renewed', 'renewed'])
})

test('sendWithSession expires the session when renewal is refused or the retried request is still 401', async () => {
  for (const refused of [true, false]) {
    const f = fixture('teacher', { teacherAuthToken: jwt(3600), teacherRefreshToken: 'stored-refresh' })
    if (refused) f.respond(() => json(401, { success: false }))
    const mod = loadModule(f), s = session(f, 'teacher', jwt(3600))
    let sends = 0
    await assert.rejects(mod.sendWithSession(s.value, async () => { sends++; return new Response('', { status: 401 }) }),
      { message: mod.SESSION_EXPIRED_MESSAGE })
    assert.equal(sends, refused ? 1 : 2)
    assert.equal(s.log.at(-1), 'expired')
    assert.equal(f.map.size, 0)
  }
})

test('a missing access token with no refresh token expires immediately without sending', async () => {
  const f = fixture('teacher', {})
  const mod = loadModule(f), s = session(f, 'teacher', null)
  await assert.rejects(mod.sendWithSession(s.value, async () => assert.fail('must not send')), { message: mod.SESSION_EXPIRED_MESSAGE })
  assert.deepEqual(s.log, ['expired']); assert.equal(f.calls.length, 0)
})

test('a transient renewal failure keeps a still-valid token but never sends an expired one or signs out', async () => {
  for (const [token, usable] of [[jwt(30), true], [jwt(-10), false]]) {
    const f = fixture('student', { authToken: token, userRefreshToken: 'stored-refresh' })
    f.respond(() => json(502, { success: false }))
    const mod = loadModule(f), s = session(f, 'student', token)
    if (usable) assert.equal(await mod.usableAccessToken(s.value), token)
    else await assert.rejects(mod.usableAccessToken(s.value), { message: mod.SESSION_UNAVAILABLE_MESSAGE })
    assert.deepEqual(s.log, [])
    assert.equal(f.map.get('userRefreshToken'), 'stored-refresh')
  }
})

test('a request cancelled before its 401 is handled cannot sign out a replacement session', async () => {
  const f = fixture('teacher', { teacherAuthToken: jwt(3600), teacherRefreshToken: 'stored-refresh' })
  const mod = loadModule(f), controller = new AbortController(), s = session(f, 'teacher', jwt(3600), controller.signal)
  await assert.rejects(mod.sendWithSession(s.value, async () => { controller.abort(); return new Response('', { status: 401 }) }))
  assert.deepEqual(s.log, []); assert.equal(f.calls.length, 0)
  assert.equal(f.map.get('teacherRefreshToken'), 'stored-refresh')
})

test('token timing: renew within 60 seconds of exp; a token without exp keeps the existing non-expired rule', () => {
  const mod = loadModule()
  assert.equal(mod.needsRenewal(null), true)
  assert.equal(mod.needsRenewal(jwt(30)), true)
  assert.equal(mod.needsRenewal(jwt(3600)), false)
  assert.equal(mod.needsRenewal('not-a-jwt'), false)
  assert.equal(mod.isAccessTokenExpired(jwt(-10)), true)
  assert.equal(mod.isAccessTokenExpired('not-a-jwt'), false)
})

// Real useAuth of each Portal with only storage, network and Vue lifecycle replaced.
const vue = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))('vue')
const portals = [
  { dir: 'user', role: 'student', access: 'authToken', refresh: 'userRefreshToken', data: 'userData', refreshUrl: '/api/auth/refresh', me: '/api/auth/me' },
  { dir: 'teacher', role: 'teacher', access: 'teacherAuthToken', refresh: 'teacherRefreshToken', data: 'teacherData', refreshUrl: './api/auth/refresh', me: './api/auth/me' },
]
function authHarness(p, handler, globals = {}) {
  const storage = new Map(), requests = []
  const ctx = vm.createContext({ Map, Set, Error, JSON, Date, Response, AbortController, FormData, setTimeout, clearTimeout, atob, console,
    localStorage: { getItem: k => storage.get(k) ?? null, setItem: (k, v) => storage.set(k, String(v)), removeItem: k => storage.delete(k) },
    fetch: async (url, init = {}) => { requests.push({ url, init }); return handler(url, init) }, ...globals })
  const cache = new Map()
  function load(file) {
    if (cache.has(file)) return cache.get(file)
    const exports = {}; cache.set(file, exports)
    const source = fs.readFileSync(file, 'utf8').replaceAll('import.meta.env.BASE_URL', JSON.stringify(p.dir === 'user' ? '/' : './'))
    const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    vm.runInContext(`(function(require,exports){${code}\n})`, ctx)(name => {
      if (name === 'vue') return { ...vue, provide: () => {} }
      if (name === '@shared/composables/useStudentContext') return { STUDENT_CONTEXT_KEY: Symbol('student') }
      if (name.startsWith('@shared/')) return load(path.join(shared, name.slice(8) + '.ts'))
      throw new Error('Unexpected import ' + name)
    }, exports)
    return exports
  }
  const auth = load(path.join(root, `src/${p.dir}_portal/frontend/src/composables/useAuth.ts`)).useAuth()
  return { auth, storage, requests }
}
const me = p => json(200, { success: true, userInfo: { userId: 'account-1', authMethod: 'Password', subjects: [2] }, isTeacher: p.role === 'teacher', studentLookupConfirmed: true, students: [], hasStudent: false })

for (const p of portals) {
  test(`${p.dir}: restore renews an expired access token through this Portal's refresh URL, then reads /me with it`, async () => {
    const renewed = jwt(7200)
    const h = authHarness(p, url => url === p.refreshUrl ? json(200, { success: true, accessToken: renewed, refreshToken: 'rotated' }) : url.includes('check-teacher') ? json(200, { isTeacher: false }) : me(p))
    h.storage.set(p.access, jwt(-10)); h.storage.set(p.refresh, 'stored-refresh')
    // Cached profile data is what restoreSession already uses to show the signed-in state.
    h.storage.set(p.data, JSON.stringify({ userInfo: { userId: 'account-1', authMethod: 'Password' }, students: [], hasStudent: false }))
    await h.auth.restoreSession()
    assert.equal(h.requests[0].url, p.refreshUrl)
    assert.deepEqual(JSON.parse(h.requests[0].init.body), { refreshToken: 'stored-refresh' })
    assert.equal(h.requests[1].url, p.me); assert.equal(h.requests[1].init.headers.Authorization, 'Bearer ' + renewed)
    assert.equal(h.auth.authToken.value, renewed); assert.equal(h.auth.isLoggedIn.value, true)
    assert.equal(h.storage.get(p.access), renewed); assert.equal(h.storage.get(p.refresh), 'rotated')
  })

  test(`${p.dir}: a refused refresh token clears only this Portal's credentials; a transient failure keeps them`, async () => {
    for (const [status, cleared] of [[401, true], [502, false]]) {
      const h = authHarness(p, url => url === p.refreshUrl ? json(status, { success: false }) : me(p))
      h.storage.set(p.access, jwt(-10)); h.storage.set(p.refresh, 'stored-refresh'); h.storage.set('otherPortalToken', 'kept')
      await h.auth.restoreSession()
      assert.equal(h.requests.length, 1)
      assert.equal(h.auth.isLoggedIn.value, false)
      assert.equal(h.storage.has(p.refresh), !cleared); assert.equal(h.storage.has(p.access), !cleared)
      assert.equal(h.storage.get('otherPortalToken'), 'kept')
    }
  })

  test(`${p.dir}: apiFetch renews once after a 401 and repeats the request with the new token`, async () => {
    const renewed = jwt(7200)
    let business = 0
    const h = authHarness(p, url => url === p.refreshUrl ? json(200, { success: true, accessToken: renewed, refreshToken: 'rotated' })
      : ++business === 1 ? new Response('', { status: 401 }) : json(200, { ok: true }))
    h.storage.set(p.access, jwt(3600)); h.storage.set(p.refresh, 'stored-refresh')
    const response = await h.auth.apiFetch(p.dir === 'user' ? '/api/fixture' : 'api/fixture', { method: 'POST', body: JSON.stringify({ a: 1 }) })
    assert.deepEqual(await response.json(), { ok: true })
    const sent = h.requests.filter(r => r.url !== p.refreshUrl)
    assert.equal(sent.length, 2); assert.equal(sent[1].init.headers.Authorization, 'Bearer ' + renewed); assert.equal(sent[1].init.body, '{"a":1}')
    assert.equal(h.auth.authToken.value, renewed)
  })
}

for (const p of portals) {
  test(`${p.dir}: restore is marked in progress only while the stored credentials are being renewed`, async () => {
    for (const [status, signedIn] of [[200, true], [401, false], [502, false]]) {
      let answer
      const h = authHarness(p, url => url === p.refreshUrl
        ? new Promise(resolve => { answer = () => resolve(status === 200
          ? json(200, { success: true, accessToken: jwt(7200), refreshToken: 'rotated' }) : json(status, { success: false })) })
        : url.includes('check-teacher') ? json(200, { isTeacher: false }) : me(p))
      h.storage.set(p.access, jwt(-10)); h.storage.set(p.refresh, 'stored-refresh')
      h.storage.set(p.data, JSON.stringify({ userInfo: { userId: 'account-1', authMethod: 'Password' }, students: [], hasStudent: false }))
      // A batched watcher sees what a render would: never the plain sign-in state between restoring and signed in.
      const seen = []
      vue.watch(() => [h.auth.isRestoringSession.value, h.auth.isLoggedIn.value], ([restoring, loggedIn]) => seen.push({ restoring, loggedIn }))
      assert.equal(h.auth.isRestoringSession.value, false)
      const restoring = h.auth.restoreSession()
      assert.equal(h.auth.isRestoringSession.value, true)
      await vue.nextTick()
      assert.equal(h.requests.length, 1); assert.equal(h.auth.isLoggedIn.value, false)
      answer()
      await restoring
      await vue.nextTick()
      assert.equal(h.auth.isRestoringSession.value, false)
      assert.equal(h.auth.isLoggedIn.value, signedIn)
      assert.deepEqual(seen, [{ restoring: true, loggedIn: false }, { restoring: false, loggedIn: signedIn }])
    }
  })

  test(`${p.dir}: a still-valid access token or no stored credentials never leaves restore in progress`, async () => {
    for (const stored of [true, false]) {
      const h = authHarness(p, url => url.includes('check-teacher') ? json(200, { isTeacher: false }) : me(p))
      if (stored) { h.storage.set(p.access, jwt(3600)); h.storage.set(p.refresh, 'stored-refresh') }
      await h.auth.restoreSession()
      assert.equal(h.auth.isRestoringSession.value, false)
      assert.ok(h.requests.every(r => r.url !== p.refreshUrl))
    }
  })
}

for (const p of portals) {
  test(`${p.dir}: without cached profile data a successful /me signs in and caches the profile; a failed /me stays signed out`, async () => {
    for (const [status, signedIn] of [[200, true], [502, false]]) {
      const h = authHarness(p, url => url.includes('check-teacher') ? json(200, { isTeacher: false })
        : status === 200 ? me(p) : json(status, { success: false }))
      h.storage.set(p.access, jwt(3600)); h.storage.set(p.refresh, 'stored-refresh')
      await h.auth.restoreSession()
      assert.equal(h.requests[0].url, p.me)
      assert.equal(h.auth.isLoggedIn.value, signedIn)
      assert.equal(h.auth.userInfo.value?.userId, signedIn ? 'account-1' : undefined)
      assert.equal(JSON.parse(h.storage.get(p.data) ?? 'null')?.userInfo.userId, signedIn ? 'account-1' : undefined)
      assert.equal(h.storage.get(p.refresh), 'stored-refresh')
    }
  })

  test(`${p.dir}: a logout while /me is in flight is not undone by its late answer`, async () => {
    let answer
    // Only /me is held; logout's own request (dropping the agent-question grant) answers at once.
    const h = authHarness(p, url => url.includes('auth/me') ? new Promise(resolve => { answer = () => resolve(me(p)) })
      : url.includes('check-teacher') ? json(200, { isTeacher: false }) : json(200, {}))
    h.storage.set(p.access, jwt(3600)); h.storage.set(p.refresh, 'stored-refresh')
    const restoring = h.auth.restoreSession()
    await vue.nextTick()
    h.auth.logout()
    assert.equal(h.requests.filter(r => r.url.includes('agent-questions/forget') && r.init.method === 'POST').length, 1)
    answer()
    await restoring
    assert.equal(h.auth.isLoggedIn.value, false)
    assert.equal(h.auth.userInfo.value, null)
    assert.equal(h.storage.has(p.data), false); assert.equal(h.storage.has(p.access), false)
  })
}

for (const p of portals) {
  const cached = account => JSON.stringify({ userInfo: { userId: account, authMethod: 'Password' }, students: [], hasStudent: false })

  test(`${p.dir}: signing in to another account while /me is in flight keeps the new account's profile`, async () => {
    let answer
    const second = jwt(7200, 'account-2')
    const h = authHarness(p, url => url.includes('check-teacher') ? json(200, { isTeacher: false })
      : url.includes('password-login') ? json(200, { success: true, accessToken: second, refreshToken: 'account-2-refresh',
        userInfo: { userId: 'account-2', authMethod: 'Password', subjects: [2] }, isTeacher: p.role === 'teacher', studentLookupConfirmed: true, students: [], hasStudent: false })
      : url.includes('auth/me') ? new Promise(resolve => { answer = () => resolve(me(p)) }) : json(200, {}))
    h.storage.set(p.access, jwt(3600)); h.storage.set(p.refresh, 'stored-refresh'); h.storage.set(p.data, cached('account-1'))
    const restoring = h.auth.restoreSession()
    await vue.nextTick()
    assert.equal(h.auth.isLoggedIn.value, true)
    h.auth.logout()
    await h.auth.login({ method: 'password', username: 'account-2', password: 'fixture-password' })
    answer()
    await restoring
    assert.equal(h.auth.isLoggedIn.value, true)
    assert.equal(h.auth.authToken.value, second)
    assert.equal(h.auth.userInfo.value.userId, 'account-2')
    assert.equal(JSON.parse(h.storage.get(p.data)).userInfo.userId, 'account-2')
  })

  test(`${p.dir}: a /me that does not answer within 10 seconds is aborted and keeps the cached session`, async () => {
    const delays = []
    const h = authHarness(p, (url, init) => url.includes('check-teacher') ? json(200, { isTeacher: false })
      : new Promise((_, reject) => init.signal.addEventListener('abort', () => reject(new DOMException('aborted', 'AbortError')))),
    { setTimeout: (fn, ms) => { delays.push(ms); return setTimeout(fn, 0) } })
    h.storage.set(p.access, jwt(3600)); h.storage.set(p.refresh, 'stored-refresh'); h.storage.set(p.data, cached('account-1'))
    await h.auth.restoreSession()
    assert.deepEqual(delays, [10000])
    assert.equal(h.requests[0].url, p.me); assert.equal(h.requests[0].init.signal.aborted, true)
    assert.equal(h.auth.isLoggedIn.value, true)
    assert.equal(h.auth.userInfo.value.userId, 'account-1')
    assert.equal(h.storage.get(p.refresh), 'stored-refresh')
  })
}

test('LoginLanding disables sign-in and says the session is being restored while restoring', async () => {
  const req = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
  const compiler = req('@vue/compiler-sfc'), { renderToString } = req('@vue/server-renderer')
  const filename = path.join(shared, 'components/layout/LoginLanding.vue')
  const { descriptor } = compiler.parse(fs.readFileSync(filename, 'utf8'), { filename })
  const script = compiler.compileScript(descriptor, { id: 'login-landing', inlineTemplate: true })
  const code = ts.transpileModule(script.content, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  const exports = {}
  vm.runInContext(`(function(require,exports){${code}\n})`, vm.createContext({}))(name => {
    if (name === 'vue') return vue
    throw new Error('Unexpected import ' + name)
  }, exports)
  const render = restoring => renderToString(vue.createSSRApp(exports.default, { overline: 'O', title: 'T', description: 'D', restoring }))
  const button = html => html.match(/<button[^>]*>[^<]*<\/button>/)[0]

  const idle = await render(false)
  assert.doesNotMatch(button(idle), /disabled/)
  assert.match(button(idle), /aria-busy="false"/)
  assert.match(button(idle), />登录并继续</)
  assert.doesNotMatch(idle, /账号由学校或平台统一配置/)

  const busy = await render(true)
  assert.match(button(busy), /disabled/)
  assert.match(button(busy), /aria-busy="true"/)
  assert.match(button(busy), />正在恢复登录…</)
  assert.match(busy, /aria-live="polite"[^>]*>检测到上次的登录，正在自动恢复</)
})

for (const [portal, handle] of [['teacher', 'teacherPortalSession'], ['student', 'userPortalSession']]) {
  test(portal + ' managed renewal uses a browser binding and never persists a refresh credential', async () => {
    const old = jwt(-10), fresh = jwt(7200), id = 'a'.repeat(32)
    const f = fixture(portal, { [keys[portal][0]]: old, [handle]: id })
    const { renewSession } = loadModule()
    const renew = () => renewSession(portal, old, './api/auth/refresh', f.request, f.storage)
    f.respond(() => {
      const response = json(200, { success: true, accessToken: fresh })
      response.headers.set('X-Portal-Session', id)
      return response
    })
    await Promise.all([renew(), renew(), renew()])
    assert.equal(f.calls.length, 1)
    const { init } = f.calls[0]
    assert.equal(init.credentials, 'same-origin')
    assert.equal(init.headers['X-Portal-Session'], id)
    assert.equal(init.body, '{}')
    assert.equal(f.map.get(f.access), fresh)
    assert.equal(f.map.has(f.refresh), false)
    f.map.set(f.access, old)
    f.respond(() => {
      f.map.clear()
      return json(200, { success: true, accessToken: fresh })
    })
    assert.equal((await renew()).status, 'rejected')
    assert.equal(f.map.size, 0)
  })
}
