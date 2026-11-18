const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/user_portal/frontend')
const vue = require(path.join(frontend, 'node_modules/vue'))
const ts = require(path.join(frontend, 'node_modules/typescript'))
const route = '/api/mistake/22222222-2222-4222-8222-222222222222/images/0?studentId=student'
const flush = async () => { for (let n = 0; n < 8; n++) await new Promise(resolve => setImmediate(resolve)) }
function fixture(initial = route) {
  const source = fs.readFileSync(path.join(root, 'src/ruoyu.common/frontend/shared/composables/useProtectedMistakeImage.ts'), 'utf8')
  const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  const created = [], revoked = [], exported = {}
  const context = vm.createContext({ AbortController, AbortSignal, URL: {
    createObjectURL: image => { created.push(image); return `blob:owned-${created.length}` },
    revokeObjectURL: url => revoked.push(url),
  } })
  vm.runInContext(`(function(require,exports){${code}\n})`, context)(() => vue, exported)
  const src = vue.ref(initial), session = vue.ref('token'), student = vue.ref('student'), calls = [], pending = []
  const scope = vue.effectScope()
  const state = scope.run(() => exported.useProtectedMistakeImage(src, session, student, (url, init) => {
    calls.push({ url, init }); return new Promise(resolve => pending.push(resolve))
  }))
  const respond = (body = new Uint8Array([255, 216, 255]), status = 200, type = 'image/jpeg') => pending.shift()(new Response(body, { status, headers: { 'Content-Type': type } }))
  return { state, src, session, student, calls, created, revoked, respond, exported, stop: () => scope.stop() }
}

test('protected image reads authenticated bytes rather than loading an anonymous signing redirect', async () => {
  const f = fixture()
  assert.equal(f.calls[0].url, route)
  assert.equal(f.calls[0].init.redirect, 'error')
  assert.equal(f.calls[0].init.cache, 'no-store')
  assert.equal(f.state.display.value, undefined)
  f.respond(); await flush()
  assert.equal(f.state.display.value, 'blob:owned-1')
  f.stop(); assert.deepEqual(f.revoked, ['blob:owned-1'])
})

test('late image bodies cannot survive logout, context replacement or unmount', async () => {
  for (const close of [f => { f.session.value = null }, f => { f.src.value = undefined }, f => f.stop()]) {
    const f = fixture(); close(f)
    assert.equal(f.calls[0].init.signal.aborted, true)
    f.respond(); await flush()
    assert.equal(f.state.display.value, undefined)
    assert.deepEqual(f.created, []); f.stop()
  }
})

test('unavailable or non-image responses never expose gateway content; legacy upload URLs are unchanged', async () => {
  for (const [status, type] of [[403, 'text/html'], [200, 'text/html']]) {
    const f = fixture(); f.respond('private-gateway', status, type); await flush()
    assert.equal(f.state.display.value, undefined); assert.equal(f.state.failed.value, true); f.stop()
  }
  const old = '/api/image?path=uploads%2Fexisting.jpg&size=small', f = fixture(old)
  assert.equal(f.state.display.value, old); assert.equal(f.calls.length, 0)
  assert.equal(f.exported.isProtectedMistakeImage('https://remote.invalid' + route), false)
  assert.equal(f.exported.isProtectedMistakeImage(route + '&path=private'), false)
  f.stop()
})
