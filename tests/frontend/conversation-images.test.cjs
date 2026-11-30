const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/user_portal/frontend')
const vue = require(path.join(frontend, 'node_modules/vue'))
const ts = require(path.join(frontend, 'node_modules/typescript'))
const route = '/api/mistake/22222222-2222-4222-8222-222222222222/images/0?studentId=student'
const flush = async () => { for (let n = 0; n < 8; n++) await new Promise(resolve => setImmediate(resolve)) }

test('current extraction thumbnails use authenticated bytes and revoke on disposal', async () => {
  const extraction = '/api/emenda/extractions/22222222-2222-4222-8222-222222222222/questions/33333333-3333-4333-8333-333333333333/images/0?studentId=student'
  const f = fixture(extraction)
  assert.equal(f.calls[0].url, extraction)
  assert.equal(f.calls[0].init.redirect, 'error')
  assert.equal(f.state.display.value, undefined)
  f.respond(new Uint8Array([1, 2, 3]), 200, 'image/png'); await flush()
  assert.equal(f.state.display.value, 'blob:owned-1')
  f.stop(); assert.deepEqual(f.revoked, ['blob:owned-1'])
})
test('upload-record galleries fetch protected originals without following signing redirects', async () => {
  const path = route.replace('/mistake/', '/upload-record/') + '&size=medium'
  const f = fixture(path)
  assert.equal(f.calls[0].url, path); assert.equal(f.calls[0].init.redirect, 'error')
  f.respond(); await flush(); assert.equal(f.state.display.value, 'blob:owned-1')
  f.stop(); assert.deepEqual(f.revoked, ['blob:owned-1'])
})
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
  const fetcher = (url, init) => {
    calls.push({ url, init }); return new Promise(resolve => pending.push(resolve))
  }
  const state = scope.run(() => exported.useProtectedMistakeImage(src, session, student, fetcher))
  const respond = (body = new Uint8Array([255, 216, 255]), status = 200, type = 'image/jpeg') => pending.shift()(new Response(body, { status, headers: { 'Content-Type': type } }))
  return { state, src, session, student, calls, created, revoked, respond, exported, fetcher, stop: () => scope.stop() }
}

test('real image component authenticates extraction URLs after portal base rebasing', async () => {
  const extraction = '/api/emenda/extractions/22222222-2222-4222-8222-222222222222/questions/33333333-3333-4333-8333-333333333333/images/0?studentId=student'
  const compiler = require(path.join(frontend, 'node_modules/@vue/compiler-sfc'))
  for (const base of ['/', './']) {
    const f = fixture('/unprotected.png'), urls = {}, component = {}
    const compile = source => ts.transpileModule(source.replaceAll('import.meta.env.BASE_URL', JSON.stringify(base)),
      { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2020 } }).outputText
    const context = vm.createContext({})
    const urlSource = fs.readFileSync(path.join(root, 'src/ruoyu.common/frontend/shared/utils/url.ts'), 'utf8')
    vm.runInContext(`(function(require,exports){${compile(urlSource)}\n})`, context)(() => {}, urls)
    const filename = path.join(root, 'src/ruoyu.common/frontend/shared/components/common/MistakeImage.vue')
    const script = compiler.compileScript(compiler.parse(fs.readFileSync(filename, 'utf8')).descriptor, { id: 'image-wire' }).content
    vm.runInContext(`(function(require,exports){${compile(script)}\n})`, context)(name => {
      if (name === 'vue') return vue
      if (name === '@/composables/useAuth') return { useAuth: () => ({ apiFetch: f.fetcher, authToken: f.session }) }
      if (name === '@shared/composables/useStudentContext') return { useStudentContext: () => ({ currentStudentId: f.student }) }
      if (name === '@shared/composables/useProtectedMistakeImage') return f.exported
      throw new Error('Unexpected import: ' + name)
    }, component)
    const scope = vue.effectScope()
    const state = scope.run(() => component.default.setup({ src: urls.resolveImageUrl(extraction) }, { expose() {} }))
    assert.equal(f.calls[0]?.url, extraction, 'base=' + base)
    f.respond(); await flush()
    assert.equal(state.display.value, 'blob:owned-1')
    scope.stop(); f.stop()
  }
})

test('full images accept a legal 16MiB extraction PNG while display variants keep a 4MiB limit', async () => {
  const extraction = '/api/emenda/extractions/22222222-2222-4222-8222-222222222222/questions/33333333-3333-4333-8333-333333333333/images/0?studentId=student'
  // The per-mistake route also serves extraction crops, so its full size follows the 64MiB crop budget.
  for (const [source, allowed] of [[extraction, true], [route, true], [route + '&size=small', false], [extraction + '&size=thumbnail', false]]) {
    const f = fixture(source)
    f.respond(new Uint8Array(16 * 1024 * 1024), 200, 'image/png'); await flush()
    assert.equal(f.state.failed.value, !allowed)
    assert.equal(f.state.display.value, allowed ? 'blob:owned-1' : undefined)
    f.stop()
  }
})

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
