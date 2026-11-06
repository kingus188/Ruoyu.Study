const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const ts = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))('typescript')
const file = path.join(root, 'src/ruoyu.common/frontend/shared/utils/consoleSession.ts')

// Execute the actual shared module; only the network is replaced.
function load() {
  const exports = {}
  const ctx = vm.createContext({ Error, JSON, URLSearchParams, Headers, Response, encodeURIComponent })
  const code = ts.transpileModule(fs.readFileSync(file, 'utf8'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext(`(function(exports){${code}\n})`, ctx)(exports)
  return exports
}

const json = (status, body) => new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

function server(routes) {
  const calls = []
  const request = async (url, init = {}) => {
    calls.push({ url, method: init.method ?? 'GET', csrf: new Headers(init.headers).get('X-SignaCore-CSRF'), credentials: init.credentials, cache: init.cache })
    const handler = routes[`${init.method ?? 'GET'} ${url}`]
    if (!handler) throw new Error('unexpected ' + url)
    return handler(calls)
  }
  return { calls, request }
}

test('session status reads the envelope and never trusts missing fields', async () => {
  const { readConsoleSession } = load()
  const signedIn = server({ 'GET /api/console/auth/session': () => json(200, { success: true, data: { authenticated: true, displayName: '管理员甲', requiresReauthentication: false } }) })
  assert.deepEqual({ ...await readConsoleSession(signedIn.request) }, { authenticated: true, displayName: '管理员甲', requiresReauthentication: false })
  assert.equal(signedIn.calls[0].credentials, 'same-origin')
  assert.equal(signedIn.calls[0].cache, 'no-store')

  const sparse = server({ 'GET /teacher/api/console/auth/session': () => json(200, { success: true, data: { displayName: '' } }) })
  assert.deepEqual({ ...await readConsoleSession(sparse.request, '/teacher') }, { authenticated: false, displayName: null, requiresReauthentication: false })

  const failed = server({ 'GET /api/console/auth/session': () => json(503, { success: false }) })
  await assert.rejects(readConsoleSession(failed.request))
})

test('sign-in URL lands back on the console page', () => {
  const { consoleSignInUrl } = load()
  assert.equal(consoleSignInUrl('', '/console/'), '/api/console/auth/start?returnUrl=%2Fconsole%2F')
  assert.equal(consoleSignInUrl('/teacher', '/teacher/console/'), '/teacher/api/console/auth/start?returnUrl=%2Fteacher%2Fconsole%2F')
})

test('authError is shown once and removed from the address, keeping other parameters', () => {
  const { takeConsoleAuthError, consoleAuthErrorMessage } = load()
  const replaced = []
  const code = takeConsoleAuthError({ pathname: '/console/', search: '?tab=a&authError=denied', hash: '#x' }, url => replaced.push(url))
  assert.equal(code, 'denied')
  assert.deepEqual(replaced, ['/console/?tab=a#x'])
  assert.match(consoleAuthErrorMessage('denied'), /没有管理员权限/)
  assert.equal(consoleAuthErrorMessage('<script>'), consoleAuthErrorMessage('sign_in_failed'))
  assert.equal(consoleAuthErrorMessage(null), null)
  assert.equal(takeConsoleAuthError({ pathname: '/console/', search: '', hash: '' }, () => assert.fail('no rewrite')), null)
})

test('writes carry the antiforgery token, fetched once and refreshed once when stale', async () => {
  const { createConsoleClient } = load()
  let tokens = 0, posts = 0
  const s = server({
    'GET /api/console/auth/csrf': () => json(200, { token: 'token-' + ++tokens }),
    'POST /api/console/items': () => ++posts === 2 ? json(403, { success: false, errorCode: 'csrf_invalid' }) : json(200, { success: true }),
    'GET /api/console/items': () => json(200, { success: true, data: [] }),
  })
  const client = createConsoleClient(s.request)

  assert.equal((await client.fetch('/api/console/items')).status, 200)
  assert.equal(s.calls.at(-1).csrf, null)
  assert.equal((await client.fetch('/api/console/items', { method: 'POST' })).status, 200)
  assert.equal(s.calls.at(-1).csrf, 'token-1')
  // The second write is rejected as stale: one new token, one retry.
  assert.equal((await client.fetch('/api/console/items', { method: 'POST' })).status, 200)
  assert.equal(tokens, 2)
  assert.equal(s.calls.at(-1).csrf, 'token-2')
  assert.ok(s.calls.every(call => call.credentials === 'same-origin'))
})

test('a forbidden write that is not a CSRF failure is not retried', async () => {
  const { createConsoleClient } = load()
  const s = server({
    'GET /api/console/auth/csrf': () => json(200, { token: 'token' }),
    'POST /api/console/items': () => json(403, { success: false, errorCode: 'forbidden' }),
  })
  const response = await createConsoleClient(s.request).fetch('/api/console/items', { method: 'POST' })
  assert.equal(response.status, 403)
  assert.equal(s.calls.filter(call => call.method === 'POST').length, 1)
})

test('logout fetches a fresh token once when the package rejects a stale one', async () => {
  const { createConsoleClient } = load()
  let tokens = 0, logouts = 0
  const s = server({
    'GET /api/console/auth/csrf': () => json(200, { token: 'token-' + ++tokens }),
    'POST /api/console/items': () => json(200, { success: true }),
    'POST /api/console/auth/logout': () => ++logouts === 1 ? json(400, { outcome: 'csrf_rejected' }) : json(200, { success: true, data: { logoutUrl: null } }),
  })
  const client = createConsoleClient(s.request)
  await client.fetch('/api/console/items', { method: 'POST' })
  assert.equal(await client.logout(), null)
  assert.equal(logouts, 2)
  assert.equal(s.calls.at(-1).csrf, 'token-2')

  const other = server({
    'GET /api/console/auth/csrf': () => json(200, { token: 'token' }),
    'POST /api/console/items': () => json(400, { success: false, errorCode: 'invalid_request' }),
  })
  assert.equal((await createConsoleClient(other.request).fetch('/api/console/items', { method: 'POST' })).status, 400)
  assert.equal(other.calls.filter(call => call.method === 'POST').length, 1)
})

test('logout returns the sign-out page, or null when only the local session ended', async () => {
  const { createConsoleClient } = load()
  const prepared = server({
    'GET /api/console/auth/csrf': () => json(200, { token: 'token' }),
    'POST /api/console/auth/logout': () => json(200, { success: true, data: { logoutUrl: 'https://identity.example.test/logout?handle=h' } }),
  })
  assert.equal(await createConsoleClient(prepared.request).logout(), 'https://identity.example.test/logout?handle=h')
  assert.equal(prepared.calls.at(-1).csrf, 'token')

  const localOnly = server({
    'GET /api/console/auth/csrf': () => json(200, { token: 'token' }),
    'POST /api/console/auth/logout': () => json(200, { success: true, data: { logoutUrl: null } }),
  })
  assert.equal(await createConsoleClient(localOnly.request).logout(), null)
})
