const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/user_portal/frontend')
const vue = require(path.join(frontend, 'node_modules/vue'))
const ts = require(path.join(frontend, 'node_modules/typescript'))
const id = '44444444-4444-4444-4444-444444444444'
const item = { id, content: '喜欢分步讲解', kind: 'fact', provenance: 'conversation', sourceConversationId: '22222222-2222-2222-2222-222222222222', sourcePosition: 0, sourceQuote: '喜欢分步讲解', version: 1, updatedAt: '2026-11-02T00:00:00.000Z' }
function fixture() {
  const context = vm.createContext({ exports: {}, AbortController, Error, encodeURIComponent })
  const source = fs.readFileSync(path.join(frontend, 'src/composables/useTutorMemories.ts'), 'utf8')
  const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext(`(function(require,exports){${code}\n})`, context)(() => vue, context.exports)
  const requests = [], pending = [], key = vue.ref('account:student'), student = vue.ref('student')
  const apiFetch = (url, init) => { requests.push({ url, init }); return new Promise(resolve => pending.push(resolve)) }
  const scope = vue.effectScope(), state = scope.run(() => context.exports.useTutorMemories(key, student, apiFetch))
  const respond = (data, status = 200) => pending.shift()(new Response(JSON.stringify(data), { status, headers: { 'Content-Type': 'application/json' } }))
  return { state, requests, pending, key, student, respond, stop: () => scope.stop() }
}

test('memory CRUD carries only student scope, edited fields and expected version', async () => {
  const f = fixture(), s = f.state
  let pending = s.refresh(); f.respond([item]); await pending
  assert.match(f.requests[0].url, /memories\?studentId=student$/)
  assert.equal(s.items.value[0].sourceQuote, item.sourceQuote)
  pending = s.save(s.items.value[0], ' 更正内容 ', 'inference')
  assert.deepEqual(JSON.parse(f.requests[1].init.body), { version: 1, content: '更正内容', kind: 'inference' })
  f.respond({ ...item, content: '更正内容', kind: 'inference', provenance: 'user-correction', version: 2, sourceQuote: null, sourceConversationId: null, sourcePosition: null }); await pending
  assert.equal(s.items.value[0].version, 2); assert.equal(s.items.value[0].sourceQuote, null)
  pending = s.remove(s.items.value[0]); assert.equal(f.requests[2].init.method, 'DELETE')
  assert.deepEqual(JSON.parse(f.requests[2].init.body), { version: 2 })
  f.respond({ ok: true }); await pending; assert.equal(s.items.value.length, 0); f.stop()
})

test('late memory reads and mutations cannot repopulate a new student or logged out session', async () => {
  const f = fixture(), s = f.state
  let pending = s.refresh(); f.student.value = 'another'; assert.equal(f.requests[0].init.signal.aborted, true)
  f.respond([item]); await pending; assert.equal(s.items.value.length, 0); assert.equal(s.busy.value, false)
  pending = s.refresh(); f.respond([item]); await pending
  pending = s.save(s.items.value[0], 'change', 'fact'); f.key.value = null
  f.respond({ ...item, version: 2, content: 'late' }); await pending
  assert.equal(s.items.value.length, 0); assert.equal(s.error.value, ''); assert.equal(await s.refresh(), false)
  f.stop()
})

test('memory validation and stale-write errors retain current content', async () => {
  const f = fixture(), s = f.state
  let pending = s.refresh(); f.respond([item]); await pending
  assert.equal(await s.save(s.items.value[0], '😀'.repeat(401), 'fact'), false)
  assert.equal(f.requests.length, 1)
  pending = s.remove(s.items.value[0]); f.respond({ error: { message: 'private upstream canary' } }, 409); await pending
  assert.match(s.error.value, /刷新/); assert.doesNotMatch(s.error.value, /canary/); assert.equal(s.items.value.length, 1)
  pending = s.refresh(); f.respond([{ ...item, kind: 'unknown' }]); await pending
  assert.match(s.error.value, /无法读取/); assert.equal(s.items.value[0].kind, 'fact'); f.stop()
})

test('memory component compiles and renders untrusted evidence as text with inline delete confirmation', () => {
  const compiler = require(path.join(frontend, 'node_modules/@vue/compiler-sfc'))
  const filename = path.join(frontend, 'src/components/AiTutorMemories.vue')
  const { descriptor, errors } = compiler.parse(fs.readFileSync(filename, 'utf8'), { filename })
  assert.deepEqual(errors, [])
  compiler.compileScript(descriptor, { id: 'memory-test' })
  const compiled = compiler.compileTemplate({ source: descriptor.template.content, filename, id: 'memory-test' })
  assert.deepEqual(compiled.errors, []); assert.doesNotMatch(descriptor.template.content, /v-html/)
  assert.match(descriptor.template.content, /确认删除/); assert.match(descriptor.template.content, /查看来源对话/)
})
