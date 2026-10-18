const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const portal = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const ts = portal('typescript'), vue = portal('vue'), compiler = portal('@vue/compiler-sfc')

function harness(key = 'account-a:student-a') {
  const owner = vue.ref(key), timers = new Map(), created = [], revoked = [], effects = []
  let now = 0, timerId = 0
  const context = vm.createContext({ exports: {},
    setTimeout: (fn, delay) => { timers.set(++timerId, { fn, at: now + delay }); return timerId },
    clearTimeout: id => timers.delete(id),
    URL: { createObjectURL: file => { created.push(file.name); return `blob:fixture-${created.length}` }, revokeObjectURL: url => revoked.push(url) },
    fetch: (...args) => effects.push(['fetch', ...args]),
    localStorage: { setItem: (...args) => effects.push(['storage', ...args]) },
    sessionStorage: { setItem: (...args) => effects.push(['storage', ...args]) },
    console: { log: (...args) => effects.push(['log', ...args]), error: (...args) => effects.push(['log', ...args]) },
  })
  const source = fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/composables/useAiTutorDemo.ts'), 'utf8')
  const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext(`(function(require,exports){${code}\n})`, context)(() => vue, context.exports)
  const scope = vue.effectScope(), state = scope.run(() => context.exports.useAiTutorDemo(owner))
  function advance(ms) {
    const until = now + ms
    while (true) {
      const entry = [...timers].filter(([, value]) => value.at <= until).sort((a, b) => a[1].at - b[1].at)[0]
      if (!entry) break
      timers.delete(entry[0]); now = entry[1].at; entry[1].fn()
    }
    now = until
  }
  return { state, owner, timers, created, revoked, effects, advance, stop: () => scope.stop(), example: context.exports.tutorExample }
}
function settle(h) { h.advance(20000); assert.equal(h.state.busy.value, false) }
function say(h, text) { h.state.send(text); settle(h) }
function last(h) { return h.state.messages.value.at(-1)?.text }
const image = { name: 'fixture.png', type: 'image/png', size: 100 }

test('production tutor SFC compiles with the existing Vue compiler', () => {
  const filename = path.join(root, 'src/user_portal/frontend/src/components/AiTutor.vue')
  const { descriptor, errors } = compiler.parse(fs.readFileSync(filename, 'utf8'), { filename })
  assert.deepEqual(errors, [])
  const script = compiler.compileScript(descriptor, { id: 'ai-tutor' })
  const template = compiler.compileTemplate({ source: descriptor.template.content, filename, id: 'ai-tutor', compilerOptions: { bindingMetadata: script.bindings } })
  assert.deepEqual(template.errors, [])
})

test('recognition, thinking and character-by-character guidance are distinct stages', () => {
  const h = harness(), s = h.state
  s.example(); assert.equal(s.phase.value, 'recognizing'); assert.equal(s.questionReady.value, false)
  s.send('duplicate'); s.hint(); s.solution(); s.example(); s.samplePhoto()
  assert.equal(s.messages.value.length, 1, 'busy actions do not duplicate the scenario')
  h.advance(1000); assert.equal(s.phase.value, 'thinking'); assert.equal(s.questionReady.value, true)
  h.advance(1000); assert.equal(s.phase.value, 'guiding'); assert.equal(last(h), '')
  h.advance(24); assert.equal(Array.from(last(h)).length, 1)
  h.advance(240); assert.equal(Array.from(last(h)).length, 11)
  settle(h); assert.match(last(h), /表示长吗/); assert.equal(s.suggestion.value, '长是 x + 5')
  assert.match(s.announcement.value, /若愚老师/); assert.deepEqual(h.effects, []); h.stop()
})

test('the fixed question guides wrong answers, equation formation, solution and verification', () => {
  const h = harness(), s = h.state
  s.example(); settle(h)
  say(h, '长是 x + 50'); assert.equal(s.step.value, 0)
  say(h, '长是 x - 5'); assert.equal(s.step.value, 0); assert.match(last(h), /加 5/)
  s.hint(); settle(h); assert.match(last(h), /x \+ 5/)
  say(h, s.suggestion.value); assert.equal(s.step.value, 1)
  say(h, 'x + 5 = 34'); assert.equal(s.step.value, 1)
  say(h, '2 × （x + x + 5） = 34'); assert.equal(s.step.value, 2); assert.match(last(h), /2x = 12/)
  say(h, 'x = 16'); assert.equal(s.step.value, 2); assert.equal(s.completed.value, false)
  say(h, '宽是 6 cm，长是 11 cm'); assert.equal(s.completed.value, true); assert.match(last(h), /11 − 6 = 5/)
  say(h, '为什么周长要除以 2？'); assert.match(last(h), /两条长和两条宽/)
  s.solution(); assert.equal(s.busy.value, true); settle(h)
  assert.match(last(h), /① 设未知数[\s\S]*④ 求长并验算[\s\S]*长 11 cm，宽 6 cm/)
  assert.equal(s.draft.value, ''); assert.deepEqual(h.effects, []); h.stop()
})

test('text input, escalating hints and a full-solution request work without a photo', () => {
  const h = harness(), s = h.state
  s.draft.value = '  我不会这道示例题  '; s.send(); settle(h)
  assert.equal(s.messages.value[0].text, '我不会这道示例题')
  for (const expected of [/x \+ 5/, /34 ÷ 2/, /两边先减 5/]) { s.hint(); settle(h); assert.match(last(h), expected) }
  say(h, '给我提示'); assert.match(last(h), /两边先减 5/)
  say(h, '查看完整解答'); assert.equal(s.completed.value, true)
  s.reset(); s.send('x'.repeat(1200)); assert.equal(s.messages.value[0].text.length, 1000)
  h.stop()
})

test('local image validation, replacement, preview errors and disposal release owned URLs', () => {
  const h = harness(), s = h.state
  s.selectImage({ ...image, type: 'text/plain' }); assert.match(s.error.value, /15 MB/); assert.equal(h.created.length, 0)
  s.selectImage({ ...image, size: 15 * 1024 * 1024 + 1 }); assert.equal(h.created.length, 0)
  s.selectImage(image); assert.equal(s.preview.value.name, 'fixture.png'); settle(h)
  s.selectImage({ ...image, name: 'second.png' }); assert.equal(h.revoked.length, 1); assert.equal(s.messages.value.length, 1)
  s.previewFailed('blob:fixture-1'); assert.equal(s.preview.value.name, 'second.png', 'late preview errors cannot clear the new image')
  s.previewFailed(s.preview.value.url); assert.equal(h.revoked.length, 2); assert.equal(s.preview.value, null); assert.match(s.error.value, /无法预览/)
  settle(h); s.samplePhoto(); assert.match(s.preview.value.url, /^data:image\/svg\+xml/); settle(h)
  s.selectImage(image); h.stop(); assert.equal(h.revoked.length, 3); assert.deepEqual(h.effects, [])
})

for (const stage of ['recognizing', 'thinking', 'typing']) {
  for (const action of ['new', 'student', 'account', 'logout', 'dispose']) {
    test(`${action} during ${stage} cancels all timers and rejects manually delivered stale callbacks`, () => {
      const h = harness(), s = h.state
      s.selectImage(image)
      if (stage === 'thinking') h.advance(1000)
      if (stage === 'typing') h.advance(2048)
      const stale = [...h.timers.values()].map(value => value.fn)
      if (action === 'new') s.reset()
      else if (action === 'student') h.owner.value = 'account-a:student-b'
      else if (action === 'account') h.owner.value = 'account-b:student-a'
      else if (action === 'logout') h.owner.value = null
      else h.stop()
      for (const callback of stale) callback()
      h.advance(30000)
      assert.equal(h.timers.size, 0); assert.equal(s.messages.value.length, 0)
      assert.equal(s.phase.value, 'idle'); assert.equal(s.questionReady.value, false)
      assert.equal(s.preview.value, null); assert.equal(h.revoked.length, 1); assert.equal(s.busy.value, false)
      s.send('新学生的新题'); s.samplePhoto()
      if (action === 'logout' || action === 'dispose') assert.equal(s.messages.value.length, 0)
      else { settle(h); assert.equal(s.messages.value.length, 2) }
      h.stop()
    })
  }
}

test('an account without a student cannot start a tutor session', () => {
  const h = harness(null), s = h.state
  s.draft.value = '示例题'; assert.equal(s.canSend.value, false)
  s.send(); s.example(); s.selectImage(image); s.samplePhoto(); s.hint(); s.solution()
  assert.equal(s.messages.value.length, 0); assert.equal(h.timers.size, 0); assert.equal(h.created.length, 0)
  h.stop()
})
