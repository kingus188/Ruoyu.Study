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
  const exported = load('composables/useTutorQuestions.ts')
  const session = vue.ref('account'), student = vue.ref('student'), conversation = vue.ref(id), busy = vue.ref(false)
  const calls = [], pending = [], scope = vue.effectScope()
  const state = scope.run(() => exported.useTutorQuestions(session, student, conversation, busy,
    (url, init) => { calls.push({ url, init }); return new Promise(resolve => pending.push(resolve)) }))
  const respond = value => pending.shift()(new Response(JSON.stringify(value)))
  return { state, session, student, calls, respond, stop: () => scope.stop() }
}

test('question images are read for the current student and conversation only', async () => {
  const f = fixture(), image = f.state.openImages([id])
  assert.equal(f.calls.length, 1)
  assert.ok(f.calls[0].url.endsWith(`conversations/${id}/assets/${id}?studentId=student`))
  f.respond({ id, image: 'data:image/jpeg;base64,AAAA' })
  assert.deepEqual(await image, ['data:image/jpeg;base64,AAAA']); f.stop()
})

test('late asset results cannot cross a student change or unmount', async () => {
  for (const close of [f => { f.student.value = null }, f => f.stop()]) {
    const f = fixture(), image = f.state.openImages([id])
    close(f); assert.equal(f.calls[0].init.signal.aborted, true)
    f.respond({ id, image: 'data:image/jpeg;base64,AAAA' })
    assert.deepEqual(await image, []); assert.equal(f.state.notice.value, ''); f.stop()
  }
})
