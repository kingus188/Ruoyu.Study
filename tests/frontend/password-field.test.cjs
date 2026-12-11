const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const req = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const ts = req('typescript')
const vue = req('vue')
const { parse, compileScript, compileTemplate } = req('@vue/compiler-sfc')
const filename = path.join(root, 'src/ruoyu.common/frontend/shared/components/common/PasswordField.vue')

function createField(initial = {}) {
  const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
  const script = compileScript(descriptor, { id: 'password-field' })
  const template = compileTemplate({ source: descriptor.template.content, filename, id: 'password-field', compilerOptions: { bindingMetadata: script.bindings } })
  assert.deepEqual(template.errors, [])
  const load = code => {
    const exports = {}
    const transformed = ts.transpileModule(code, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    vm.runInNewContext(`(function(require,exports){${transformed}\n})`, { exports })(name => {
      assert.equal(name, 'vue')
      return vue
    }, exports)
    return exports
  }
  const component = load(script.content).default
  const render = load(template.code).render
  const resolved = { id: 'current-password', modelValue: 'fixture secret', autocomplete: 'current-password', toggleLabel: '当前密码', disabled: false, ...initial }
  for (const [name, definition] of Object.entries(component.props)) {
    if (resolved[name] === undefined && definition && typeof definition === 'object' && Object.hasOwn(definition, 'default')) resolved[name] = definition.default
  }
  const props = vue.reactive(resolved)
  const emitted = []
  const scope = vue.effectScope()
  const ui = scope.run(() => component.setup(props, { expose: () => {}, emit: (...args) => emitted.push(args) }))
  const view = () => {
    const root = render({ $attrs: { class: 'input-field', 'aria-describedby': 'password-policy' } }, [], props, vue.proxyRefs(ui), {}, {})
    const input = root.children[0]
    const button = root.children[1]
    return { root, input, button }
  }
  return { props, emitted, ui, view, stop: () => scope.stop() }
}

test('PasswordField keeps the existing label, autocomplete and exact input payload while toggling deliberately', async () => {
  const field = createField()
  try {
    let view = field.view()
    assert.equal(view.input.props.id, 'current-password')
    assert.equal(view.input.props.type, 'password')
    assert.equal(view.input.props.autocomplete, 'current-password')
    assert.equal(view.input.props.class.includes('input-field'), true)
    assert.equal(view.input.props['aria-describedby'], 'password-policy')
    assert.equal(view.button.props.type, 'button')
    assert.equal(view.button.props['aria-label'], '显示当前密码')
    assert.equal(view.button.props['aria-controls'], 'current-password')
    assert.equal(view.button.props['aria-pressed'], false)
    view.input.props.onInput({ target: { value: '  Fixture Pass 1  ' } })
    assert.deepEqual(field.emitted, [['update:modelValue', '  Fixture Pass 1  ']])
    field.props.modelValue = '  Fixture Pass 1  '
    view.button.props.onClick()
    await vue.nextTick()
    view = field.view()
    assert.equal(view.input.props.type, 'text')
    assert.equal(view.input.props.value, '  Fixture Pass 1  ')
    assert.equal(view.button.props['aria-label'], '隐藏当前密码')
    assert.equal(view.button.props['aria-pressed'], true)
    view.button.props.onClick()
    await vue.nextTick()
    assert.equal(field.view().input.props.type, 'password')
  } finally { field.stop() }
})

test('PasswordField masks again after clearing, dialog reuse, disabling or changing field identity', async () => {
  const field = createField()
  try {
    for (const [stage, { prepare, change }] of [
      { prepare: () => {}, change: () => { field.props.modelValue = '' } },
      { prepare: () => { field.props.modelValue = 'another secret' }, change: () => { field.props.disabled = true } },
      { prepare: () => { field.props.modelValue = 'another secret'; field.props.disabled = false }, change: () => { field.props.id = 'new-password' } },
    ].entries()) {
      prepare()
      field.view().button.props.onClick()
      await vue.nextTick()
      assert.equal(field.ui.revealed.value, true)
      change()
      await vue.nextTick()
      assert.equal(field.view().input.props.type, 'password', `mask after ${stage}: ${JSON.stringify({ props: field.props, revealed: field.ui.revealed.value })}`)
    }
    field.props.modelValue = 'pending secret'
    field.props.disabled = true
    field.view().button.props.onClick()
    await vue.nextTick()
    const view = field.view()
    assert.equal(view.button.props.disabled, true)
    assert.equal(view.input.props.type, 'password')
  } finally { field.stop() }
})

test('PasswordField can be customized without losing its safe defaults', () => {
  const field = createField({ modelValue: '', toggleLabel: undefined, autocomplete: undefined })
  try {
    const view = field.view()
    assert.equal(view.input.props.autocomplete, 'current-password')
    assert.equal(view.input.props.type, 'password')
    assert.equal(view.button.props['aria-label'], '显示密码')
  } finally { field.stop() }
})
