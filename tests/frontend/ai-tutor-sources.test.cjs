const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/user_portal/frontend')
const vue = require(path.join(frontend, 'node_modules/vue'))
const ts = require(path.join(frontend, 'node_modules/typescript'))
const id = '22222222-2222-4222-8222-222222222222'
const route = `/api/mistake/${id}/images/0?studentId=student`
const item = { id, description: '<script>untrusted</script>', createdAt: '2026-11-03', subjectName: '数学', imageUrls: [route + "&size=small"], thumbnailUrls: [route + "&size=thumbnail"], fullscreenUrls: [route + "&size=medium"], originalUrls: [route] }
function fixture() {
  const source = fs.readFileSync(path.join(frontend, 'src/composables/useTutorMistakeSource.ts'), 'utf8')
  const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  const exported = {}
  vm.runInThisContext(`(function(require,exports){${code}\n})`)(() => vue, exported)
  const calls = [], pending = [], key = vue.ref('account:student'), student = vue.ref('student')
  const scope = vue.effectScope()
  const state = scope.run(() => exported.useTutorMistakeSource(key, student, (url, init) => {
    calls.push({ url, init }); return new Promise(resolve => pending.push(resolve))
  }))
  const respond = (data, status = 200) => pending.shift()(new Response(JSON.stringify(data), { status }))
  return { state, calls, key, student, respond, stop: () => scope.stop() }
}

test('source entries re-read only the selected student and preserve literal source data', async () => {
  const f = fixture(), pending = f.state.open(id)
  assert.equal(f.state.loading.value, true)
  assert.equal(f.calls[0].url, `/api/ai-tutor/tutoring/mistakes/${id}?studentId=student`)
  f.respond(item); await pending
  assert.equal(f.state.record.value.description, item.description)
  assert.equal(f.state.record.value.type, 'mistake')
  assert.equal(f.state.record.value.status, 'confirmed')
  f.state.close(); assert.equal(f.state.record.value, null); f.stop()
})

test('legacy source variants share the same local temporary-signing resource', async () => {
  const f = fixture(), pending = f.state.open(id)
  const prefix = '/api/image?path=mistakes%2Fpage.png&size='
  f.respond({ ...item, imageUrls: [prefix + 'small'], thumbnailUrls: [prefix + 'thumbnail'], fullscreenUrls: [prefix + 'medium'], originalUrls: [prefix + 'full'] })
  await pending
  assert.equal(f.state.record.value.originalUrls[0], prefix + 'full')
  f.stop()
})

test('late source responses cannot restore closed, superseded, switched or signed out data', async () => {
  for (const action of [f => f.state.close(), f => { f.student.value = 'other' }, f => { f.key.value = null }, f => f.stop()]) {
    const f = fixture(), pending = f.state.open(id)
    action(f); assert.equal(f.calls[0].init.signal.aborted, true)
    f.respond(item); await pending
    assert.equal(f.state.record.value, null); assert.equal(f.state.visible.value, false); f.stop()
  }
  const f = fixture(), first = f.state.open(id), second = f.state.open(id)
  f.respond(item); await first; assert.equal(f.state.record.value, null)
  f.respond(item); await second; assert.equal(f.state.record.value.id, id); f.stop()
})

test('foreign, missing and malformed source results show safe errors without stale records', async () => {
  for (const [data, status] of [[{ secret: 'private' }, 403], [{ secret: 'private' }, 404], [{ ...item, id: 'other' }, 200], [{ ...item, imageUrls: ['https://remote.invalid/track'] }, 200]]) {
    const f = fixture(), pending = f.state.open(id)
    f.respond(data, status); await pending
    assert.equal(f.state.visible.value, false); assert.equal(f.state.record.value, null)
    assert.ok(f.state.error.value); assert.doesNotMatch(f.state.error.value, /private|remote.invalid/); f.stop()
  }
  const f = fixture(); await f.state.open('javascript:alert(1)'); assert.equal(f.calls.length, 0); f.stop()
})


test('a text-only source shows its description without synthetic images or conversation evidence', async () => {
  const f = fixture(), pending = f.state.open(id)
  f.respond({ ...item, imageUrls: [], thumbnailUrls: [], fullscreenUrls: [], originalUrls: [], questionText: '<b>2 + 2?</b>', studentAnswer: '5', automaticCollection: true })
  await pending
  assert.equal(f.state.record.value.description, item.description)
  for (const name of ['questionText', 'studentAnswer', 'automaticCollection']) assert.equal(name in f.state.record.value, false, name)
  assert.deepEqual(f.state.record.value.imageUrls, [])
  f.stop()
})
