const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const ts = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))('typescript')
const file = path.join(root, 'src/ruoyu.common/frontend/shared/utils/consoleApi.ts')

// Execute the actual shared module; only the network is replaced.
function load() {
  const exports = {}
  const ctx = vm.createContext({ Error, JSON, Response })
  const code = ts.transpileModule(fs.readFileSync(file, 'utf8'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext(`(function(exports){${code}\n})`, ctx)(exports)
  return exports
}

const json = (status, body) => new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

function client(answer) {
  const { createConsoleApi } = load()
  const calls = []
  let expired = 0
  const api = createConsoleApi(async (url, init) => { calls.push({ url, ...init }); return answer() }, () => { expired++ })
  return { api, calls, expired: () => expired }
}

test('returns data from the success envelope and sends JSON bodies', async () => {
  const { api, calls } = client(() => json(200, { success: true, data: { id: 's1' } }))

  assert.deepEqual({ ...await api.post('/api/console/students', { name: '小明' }) }, { id: 's1' })
  assert.equal(calls[0].method, 'POST')
  assert.equal(calls[0].headers['Content-Type'], 'application/json')
  assert.equal(calls[0].body, '{"name":"小明"}')

  await api.get('/api/console/students')
  assert.equal(calls[1].method, 'GET')
  assert.equal(calls[1].body, undefined)
})

test('a failure carries the server message and error code', async () => {
  const { api } = client(() => json(400, { success: false, errorCode: 'invalid_request', message: '请填写学生姓名' }))

  await assert.rejects(api.put('/x', {}), (error) => error.name === 'ConsoleApiError' && error.status === 400 && error.code === 'invalid_request' && error.message === '请填写学生姓名')
})

test('401 marks the session expired', async () => {
  const { api, expired } = client(() => json(401, { success: false, errorCode: 'unauthorized', message: 'x' }))

  await assert.rejects(api.get('/x'), (error) => error.status === 401)
  assert.equal(expired(), 1)
})

test('unreadable answers and network failures get fixed messages', async () => {
  const html = client(() => new Response('<html>bad gateway</html>', { status: 502 }))
  await assert.rejects(html.api.get('/x'), (error) => error.status === 502 && error.code === null && error.message === '管理端服务暂时不可用，请稍后重试')

  const { createConsoleApi, consoleErrorMessage } = load()
  const offline = createConsoleApi(async () => { throw new TypeError('Failed to fetch') }, () => {})
  await assert.rejects(offline.get('/x'), (error) => error.status === 0 && error.message === '无法连接管理端服务，请检查网络后重试')
  assert.equal(consoleErrorMessage(new TypeError('boom')), '无法连接管理端服务，请检查网络后重试')

  const notSuccess = client(() => json(200, { success: false }))
  await assert.rejects(notSuccess.api.get('/x'), (error) => error.message === '管理端服务暂时不可用，请稍后重试')
})
