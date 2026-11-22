const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/user_portal/frontend')
const vue = require(path.join(frontend, 'node_modules/vue'))
const ts = require(path.join(frontend, 'node_modules/typescript'))

function fixture(enabled, status = 200) {
  const source = fs.readFileSync(path.join(root, 'src/teacher_portal/frontend/src/composables/useReanalyzePolling.ts'), 'utf8')
  const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS } }).outputText
  const calls = [], exported = {}
  const apiFetch = async url => {
    calls.push(url)
    return new Response(JSON.stringify({ success: true, data: url === '/api/emenda/options'
      ? { canLegacyReanalyze: enabled } : [] }), { status })
  }
  const context = vm.createContext({ console, setInterval() { throw new Error('Unexpected polling timer') }, clearInterval() {} })
  vm.runInContext(`(function(require,exports){${code}\n})`, context)(name => {
    if (name === 'vue') return vue
    if (name === './useAuth') return { useAuth: () => ({ apiFetch }) }
    if (name === '@/types') return { toReanalyzeUiStatus: value => value }
    throw new Error('Unexpected import: ' + name)
  }, exported)
  return { state: exported.useReanalyzePolling(), calls }
}

test('retired reanalysis never requests the removed active-jobs endpoint', async () => {
  const f = fixture(false)
  await Promise.all([f.state.loadActiveOnMount(), f.state.loadActiveOnMount()])
  assert.deepEqual(f.calls, ['/api/emenda/options'])
  assert.equal(f.state.canReanalyze.value, false)
})

test('an explicitly available legacy provider can still restore active jobs', async () => {
  const f = fixture(true)
  await f.state.loadActiveOnMount()
  assert.deepEqual(f.calls, ['/api/emenda/options', '/api/mistake/reanalyze/active-jobs'])
  assert.equal(f.state.canReanalyze.value, true)
})

test('capability failure does not expose or poll reanalysis', async () => {
  const f = fixture(true, 503)
  await f.state.loadActiveOnMount()
  assert.deepEqual(f.calls, ['/api/emenda/options'])
  assert.equal(f.state.canReanalyze.value, false)
})
