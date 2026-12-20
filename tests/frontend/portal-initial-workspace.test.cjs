const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const ts = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))('typescript')
const source = fs.readFileSync(path.join(root, 'src/ruoyu.common/frontend/shared/composables/useAgentContext.ts'), 'utf8')
const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText

test('an interrupted first publish transfers preference and sibling binding exactly once', async () => {
  const keys = {
    student: { path: '/', access: 'student', session: 'userPortalSession' },
    teacher: { path: '/teacher/', access: 'teacher', session: 'teacherPortalSession', data: 'profile' },
  }
  const values = { student: 'access', teacher: 'other', profile: JSON.stringify({ userInfo: { userId: 'me' } }),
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
  const mod = {}
  vm.runInContext('(function(require,exports){' + code + '\n})', ctx)(name =>
    name === 'vue' ? vue : { portalStorageKeys: keys }, mod)
  mod.useAgentContext('student', current)
  handler(current())
  await new Promise(resolve => setImmediate(resolve))
  handler(current())
  await new Promise(resolve => setImmediate(resolve))
  assert.deepEqual(calls, [
    ['/api/agent-questions/selection', 'handle', true],
    ['/api/agent-questions/selection', 'handle', true],
    ['/teacher/api/agent-questions/selection', 'sibling', false],
    ['/api/agent-questions/selection', 'handle', false],
  ])
})
