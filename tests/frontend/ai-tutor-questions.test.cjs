const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const frontend = path.resolve(__dirname, '../../src/user_portal/frontend')
const vue = require(path.join(frontend, 'node_modules/vue'))
const ts = require(path.join(frontend, 'node_modules/typescript'))
const id = '22222222-2222-4222-8222-222222222222'
function load(file, imports = {}) {
  const source = fs.readFileSync(path.join(frontend, 'src', file), 'utf8')
  const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  const exported = {}
  vm.runInThisContext(`(function(require,exports){${code}\n})`)(name => name === 'vue' ? vue : imports[name], exported)
  return exported
}
const metadata = load('utils/tutorQuestionMeta.ts')
const question = { id, statement: '<script>2 + 2?</script>', assetIds: [id], outcome: 'incorrect' }

test('question metadata projects literal display fields without forwarding private evidence', () => {
  const result = metadata.readQuestionMeta({ version: 1, status: 'prepared', problems: [{ ...question, privateOwner: 'hidden' }] })
  assert.equal(result.problems[0].statement, question.statement)
  assert.equal(result.problems[0].privateOwner, undefined)
  assert.throws(() => metadata.readQuestionMeta({ version: 1, status: 'prepared', problems: [{ ...question, assetIds: ['https://remote.invalid'] }] }))
})

function fixture() {
  const exported = load('composables/useTutorQuestions.ts', { '../utils/tutorQuestionMeta': metadata })
  const session = vue.ref('account'), student = vue.ref('student'), conversation = vue.ref(id), operation = vue.ref(null)
  const busy = vue.ref(false), messages = vue.ref([{ role: 'user', content: '2 + 2?' }]), ready = vue.ref(true)
  const calls = [], pending = [], scope = vue.effectScope()
  const state = scope.run(() => exported.useTutorQuestions(session, student, conversation, operation, busy, messages, ready,
    (url, init) => { calls.push({ url, init }); return new Promise(resolve => pending.push(resolve)) }, projected => { messages.value = projected }))
  const respond = value => pending.shift()(new Response(JSON.stringify(value)))
  return { state, session, student, operation, messages, calls, respond, stop: () => scope.stop() }
}
const flush = async () => { for (let n = 0; n < 12; n++) await new Promise(resolve => setImmediate(resolve)) }

test('operation status updates question metadata and reports only acknowledged collection counts', async () => {
  const f = fixture(); f.operation.value = id
  assert.equal(f.calls.length, 2)
  assert.ok(f.calls.every(call => call.url.endsWith('?studentId=student')))
  f.respond({ id, messages: [{ role: 'user', content: '2 + 2?', meta: { version: 1, status: 'prepared', problems: [question] } }] })
  f.respond({ status: 'completed', collected: 1, updated: 0 }); await flush()
  assert.equal(f.messages.value[0].meta.problems[0].statement, question.statement)
  assert.equal(f.state.notice.value, '已收录 1 道错题'); f.stop()
})

test('late metadata and asset results cannot cross a student change or unmount', async () => {
  for (const close of [f => { f.student.value = null }, f => f.stop()]) {
    const f = fixture(); f.operation.value = id
    close(f); assert.equal(f.calls[0].init.signal.aborted, true)
    f.respond({ id, messages: [{ role: 'user', content: '2 + 2?', meta: { version: 1, status: 'prepared', problems: [question] } }] })
    f.respond({ status: 'completed', collected: 1, updated: 0 }); await flush()
    assert.equal(f.messages.value[0].meta, undefined); assert.equal(f.state.notice.value, ''); f.stop()
  }
  const f = fixture(), image = f.state.openImages([id]); f.student.value = null
  f.respond({ id, image: 'data:image/jpeg;base64,AAAA' })
  assert.deepEqual(await image, []); f.stop()
})
