// The browser's Back, which is also the phone's back gesture, takes away one open layer at a time.
// Runs the real useBackClose.ts against a small history: entries, state and popstate, no browser.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')

const root = path.resolve(__dirname, '../..')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')
const req = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const ts = req('typescript')
const vue = req('vue')
const { parse, compileScript } = req('@vue/compiler-sfc')

function browser() {
  const entries = [{ state: null }]
  let at = 0
  let onPop
  const history = {
    get state() { return entries[at].state },
    pushState(state) { entries.splice(++at, Infinity, { state }) },
    go(by) { setImmediate(() => { at = Math.max(0, at + by); onPop?.() }) },
  }
  const window = { history, addEventListener: (type, handler) => { if (type === 'popstate') onPop = handler } }
  const evaluate = source => {
    const exports = {}
    const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    vm.runInNewContext(`(function(require,exports){${code}\n})`, { window, Number, Promise, Array, document: { activeElement: null }, HTMLElement: class {} })(name => {
      if (name === 'vue') return { ...vue, onMounted() {}, onBeforeUnmount: vue.onScopeDispose, useId: () => 'id' }
      if (name === '@shared/composables/useBackClose') return backClose
      if (name === '@shared/composables/usePortalSkin') return { usePortalSkin: () => ({ skin: vue.ref('paper') }) }
      if (name.endsWith('.vue')) return { __esModule: true, default: {} }
      throw new Error(`Unexpected import ${name}`)
    }, exports)
    return exports
  }
  const backClose = evaluate(fs.readFileSync(path.join(shared, 'composables/useBackClose.ts'), 'utf8'))
  const flush = async () => { for (let i = 0; i < 6; i++) { await new Promise(done => setImmediate(done)); await vue.nextTick() } }
  return {
    depth: () => at,
    flush,
    async back() { history.go(-1); await flush() },
    layer(close) {
      const open = vue.ref(false)
      const scope = vue.effectScope()
      scope.run(() => backClose.useBackClose(open, () => (close ? close(open) : (open.value = false))))
      return { open, stop: () => scope.stop() }
    },
    /** The script of a real component, without its template. */
    component(file, props) {
      const component = evaluate(compileScript(parse(fs.readFileSync(path.join(shared, file), 'utf8')).descriptor, { id: 'layer' }).content).default
      const events = [], scope = vue.effectScope()
      const ui = scope.run(() => component.setup(props, { expose() {}, emit: (...event) => events.push(event) }))
      return { ui, events, stop: () => scope.stop() }
    },
  }
}

test('Back closes the topmost layer only, and a layer closed in the page takes its entry along', async () => {
  const b = browser()
  const drawer = b.layer(), question = b.layer()
  drawer.open.value = true
  await b.flush()
  question.open.value = true
  await b.flush()
  assert.equal(b.depth(), 2)
  await b.back()
  assert.equal(question.open.value, false)
  assert.equal(drawer.open.value, true, 'the drawer under a question stays')
  assert.equal(b.depth(), 1)
  question.open.value = true
  await b.flush()
  question.open.value = false
  await b.flush()
  assert.equal(b.depth(), 1, 'its own button leaves no entry behind')
  await b.back()
  assert.equal(drawer.open.value, false)
  assert.equal(b.depth(), 0)
})

test('a layer that declines to close, or is replaced, keeps the entries in step with what is open', async () => {
  const b = browser()
  const locked = b.layer(() => {})
  locked.open.value = true
  await b.flush()
  await b.back()
  assert.equal(b.depth(), 1, 'the entry comes back, so the next Back does not leave the portal either')
  const next = b.layer()
  locked.open.value = false
  next.open.value = true
  await b.flush()
  assert.equal(b.depth(), 1)
  next.stop()
  await b.flush()
  assert.equal(b.depth(), 0, 'a layer that is unmounted while open is gone, too')
})

test('Back over a drawer answers the question or steps back in the practice window; the drawer stays', async () => {
  const b = browser()
  const drawer = b.layer()
  drawer.open.value = true
  await b.flush()

  const props = vue.reactive({ visible: false, title: '', description: '' })
  const question = b.component('components/common/ConfirmDialog.vue', props)
  props.visible = true
  await b.flush()
  assert.equal(b.depth(), 2)
  await b.back()
  assert.deepEqual(question.events, [['cancel']])
  assert.equal(drawer.open.value, true)
  props.visible = false
  await b.flush()

  const practice = b.component('components/practice/PracticeDialog.vue', { title: '重练记录' })
  await b.flush()
  const answer = practice.ui.confirmAction('离开？', '', '离开')
  await b.back()
  assert.equal(await answer, false, 'a question inside the window comes first')
  assert.deepEqual(practice.events, [])
  await b.back()
  assert.deepEqual(practice.events, [['close', true]])
  assert.equal(drawer.open.value, true)
  practice.stop()
  await b.flush()
  assert.equal(b.depth(), 1)
})
