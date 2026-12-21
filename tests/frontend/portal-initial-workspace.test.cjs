const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const ts = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))('typescript')
const source = fs.readFileSync(path.join(root, 'src/ruoyu.common/frontend/shared/composables/useAgentContext.ts'), 'utf8')
const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText

test('an interrupted first publish transfers preference and sibling binding exactly once', async () => {
  const values = { authToken: 'access', teacherAuthToken: 'other', teacherData: JSON.stringify({ userInfo: { userId: 'me' } }),
    'browser-session-enabled': '1', userPortalSession: 'handle', teacherPortalSession: 'sibling' }
  const calls = []
  const current = () => ['access', 'me', 'learner', null, false]
  let handler
  const vue = { ref: value => ({ value }), onBeforeUnmount() {}, watch: (fn, cb) => { handler = cb; cb(fn()) } }
  const ctx = vm.createContext({
    AbortController, AbortSignal, window: { addEventListener() {} }, document: { visibilityState: 'visible' },
    localStorage: { getItem: k => values[k] }, sessionStorage: { getItem: () => 'student', removeItem() {} },
    fetch: async (url, init) => {
      calls.push([url, init.headers['X-Portal-Session'], JSON.parse(init.body).prefer])
      return { ok: true, json: async () => ({ contextId: 'a'.repeat(64) }) }
    },
  })
  const helpers = {}
  for (const name of ['portalSwitch', 'browserChannel']) {
    const filename = path.join(root, 'src/ruoyu.common/frontend/shared/utils', name + '.ts')
    const js = ts.transpileModule(fs.readFileSync(filename, 'utf8'), {
      compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
    }).outputText
    helpers[name] = {}
    vm.runInContext('(function(exports){' + js + '\n})', ctx)(helpers[name])
  }
  const mod = {}
  vm.runInContext('(function(require,exports){' + code + '\n})', ctx)(name =>
    name === 'vue' ? vue : helpers[name.split('/').pop()], mod)
  const launch = mod.useAgentContext('student', current)
  handler(current())
  await new Promise(resolve => setImmediate(resolve))
  handler(current())
  await new Promise(resolve => setImmediate(resolve))
  assert.equal(launch.value, '/chat/#context=' + 'a'.repeat(64))
  assert.deepEqual(calls, [
    ['/api/agent-questions/selection', 'handle', true],
    ['/api/agent-questions/selection', 'handle', true],
    ['/teacher/api/agent-questions/selection', 'sibling', false],
    ['/api/agent-questions/selection', 'handle', false],
  ])

  // A failed refresh must clear a previous launch link. A later selection can recover.
  const publish = ctx.fetch
  ctx.fetch = async () => ({ ok: false })
  handler(current())
  await new Promise(resolve => setImmediate(resolve))
  assert.equal(launch.value, '')
  ctx.fetch = publish
  handler(current())
  await new Promise(resolve => setImmediate(resolve))
  assert.equal(launch.value, '/chat/#context=' + 'a'.repeat(64))
  assert.equal(calls.at(-1)[2], false)
})
