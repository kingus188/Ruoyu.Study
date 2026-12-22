// The shared daily-amount card (VocabularyPlanCount) of the student plan page and the teacher drawer.
// Compiles and runs the real SFC; the owner is played by props and a recorded save.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const portal = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const ts = portal('typescript')
const vue = portal('vue')
const compiler = portal('@vue/compiler-sfc')
const { renderToString } = portal('@vue/server-renderer')

function mount(initial = {}) {
  const emitted = [], saves = []
  const props = vue.reactive({ value: 20, minimum: 1, persisted: true, save: async count => { saves.push(count); return true }, ...initial })
  const filename = path.join(root, 'src/ruoyu.common/frontend/shared/components/data/VocabularyPlanCount.vue')
  const { descriptor } = compiler.parse(fs.readFileSync(filename, 'utf8'), { filename })
  const script = compiler.compileScript(descriptor, { id: 'plan-count' })
  const template = compiler.compileTemplate({ source: descriptor.template.content, filename, id: 'plan-count', compilerOptions: { bindingMetadata: script.bindings } })
  assert.deepEqual(template.errors, [])
  const context = vm.createContext({})
  const evaluate = source => {
    const exports = {}
    const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(name => { if (name === 'vue') return vue; throw Error(`Unexpected import ${name}`) }, exports)
    return exports
  }
  const scope = vue.effectScope()
  const ui = scope.run(() => evaluate(script.content).default.setup(props, { expose() {}, emit: (...args) => emitted.push(args) }))
  const render = evaluate(template.code).render
  const html = async () => (await renderToString(vue.createSSRApp({ setup: () => ui, render: () => render(vue.proxyRefs(ui), [], props, vue.proxyRefs(ui), {}, {}) }))).replace(/<!--.*?-->/g, '')
  return { props, ui, emitted, saves, html, text: async () => (await html()).replace(/<[^>]+>/g, ''), stop: () => scope.stop() }
}

test('the card shows the total, its halves and, when the words are known, the days for one pass', async () => {
  const c = mount({ words: 486 })
  assert.match(await c.text(), /每天40词/)
  assert.match(await c.text(), /新词 20 个复习 20 个/)
  assert.match(await c.text(), /约 25 天学完一遍/)
  c.props.words = undefined
  assert.doesNotMatch(await c.text(), /学完一遍/, 'the teacher drawer has no word total')
  c.stop()
})

test('the stepper moves by tens inside the range and the estimate follows the draft', async () => {
  const c = mount({ words: 600 })
  c.ui.toggle()
  assert.deepEqual(c.emitted, [['editing', true]])
  c.ui.step(1); assert.equal(c.ui.draft.value, 50)
  assert.match(await c.text(), /约 24 天学完一遍/)
  c.ui.draft.value = 46; c.ui.step(-1); assert.equal(c.ui.draft.value, 40, 'an amount between tens snaps to the next ten')
  c.ui.draft.value = 4; c.ui.step(-1); assert.equal(c.ui.draft.value, 2)
  c.ui.draft.value = 396; c.ui.step(1); assert.equal(c.ui.draft.value, 400)
  c.ui.draft.value = ''; c.ui.step(1); assert.equal(c.ui.draft.value, 50, 'an empty field steps from the saved amount')
  c.stop()
})

test('an odd or empty amount explains itself and is not saved; a valid one saves the per-group count', async () => {
  const c = mount({ words: 600 })
  c.ui.toggle()
  for (const draft of [41, '', 0, 402]) {
    c.ui.draft.value = draft
    const text = await c.text()
    assert.match(text, /请输入 2–400 之间的偶数/); assert.doesNotMatch(text, /NaN|学完一遍/)
    await c.ui.submit()
  }
  assert.deepEqual(c.saves, [])
  c.ui.draft.value = 50; await c.ui.submit()
  assert.deepEqual(c.saves, [25]); assert.equal(c.ui.editing.value, false)
  c.stop()
})

test('a teacher minimum offers only amounts that can be saved', () => {
  const c = mount({ value: 25, minimum: 25, restricted: true })
  assert.deepEqual([...c.ui.choices.value], [50, 60, 80, 100, 150])
  c.ui.toggle(); c.ui.step(-1); assert.equal(c.ui.draft.value, 50)
  c.props.minimum = 1
  assert.deepEqual([...c.ui.choices.value], [10, 20, 30, 40, 50])
  c.stop()
})
