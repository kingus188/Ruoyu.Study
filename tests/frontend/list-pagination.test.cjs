const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')

const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/user_portal/frontend')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')
const req = createRequire(path.join(frontend, 'package.json'))
const vue = req('vue')
const ts = req('typescript')
const compiler = req('@vue/compiler-sfc')
const { renderToString } = req('@vue/server-renderer')
const filename = path.join(shared, 'components/common/ListPagination.vue')
const { descriptor } = compiler.parse(fs.readFileSync(filename, 'utf8'), { filename })
const script = compiler.compileScript(descriptor, { id: 'list-pagination', inlineTemplate: true })

function loadPagination(desktop) {
  const listeners = []
  const window = { matchMedia: query => ({
    matches: query === '(max-width: 480px)' ? !desktop : false,
    addEventListener: (...args) => listeners.push(args),
    removeEventListener: () => {},
  }) }
  const load = (file, source) => {
    const exports = {}
    const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    const context = vm.createContext({ console, window })
    const resolve = name => {
      if (name === 'vue') return vue
      if (name === '../../composables/useMediaQuery') return load(file, fs.readFileSync(path.join(shared, 'composables/useMediaQuery.ts'), 'utf8'))
      throw new Error(`Unexpected import ${name}`)
    }
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(resolve, exports)
    return exports
  }
  return { component: load(filename, script.content).default, listeners }
}

async function render(props, desktop = false) {
  const { component, listeners } = loadPagination(desktop)
  const html = await renderToString(vue.createSSRApp(component, props))
  assert.equal(listeners.length, 1, 'the responsive page window listens for viewport changes')
  return html
}

const pages = html => [...html.matchAll(/aria-label="第 (\d+) 页"/g)].map(match => Number(match[1]))
const direction = (html, label) => html.match(new RegExp(`<button[^>]*aria-label="${label}"[^>]*>`))?.[0] || ''

test('desktop keeps five numbered pages and disables only the boundary direction', async () => {
  const html = await render({ currentPage: 1, totalPages: 12, totalCount: 240, countUnit: '份', label: '作业分页' }, true)
  assert.deepEqual(pages(html), [1, 2, 3, 4, 5])
  assert.match(html, /aria-label="作业分页"/)
  assert.match(direction(html, '上一页'), /disabled/)
  assert.doesNotMatch(direction(html, '下一页'), /disabled/)
  assert.match(html, /aria-label="第 1 页" aria-current="page"/)
  assert.match(html.replace(/<!--.*?-->/g, ''), /第 1 \/ 12 页 · 共 240 份/)
})

test('the numbered window follows the current page and marks only one page current', async () => {
  const html = await render({ currentPage: 7, totalPages: 12 }, true)
  assert.deepEqual(pages(html), [5, 6, 7, 8, 9])
  assert.match(html, /aria-label="第 7 页" aria-current="page"/)
  assert.equal((html.match(/aria-current="page"/g) || []).length, 1)
})

test('phones use three 40px page targets and retain the current/total context at the last page', async () => {
  const html = await render({ currentPage: 12, totalPages: 12, totalCount: 240 })
  assert.deepEqual(pages(html), [10, 11, 12])
  assert.match(direction(html, '下一页'), /disabled/)
  assert.doesNotMatch(direction(html, '上一页'), /disabled/)
  assert.match(html, /aria-label="第 12 页" aria-current="page"/)
  assert.match(html.replace(/<!--.*?-->/g, ''), /第 12 \/ 12 页 · 共 240 条/)
  const { descriptor: parsed } = compiler.parse(fs.readFileSync(filename, 'utf8'), { filename })
  assert.match(parsed.styles[0].content, /\.list-pagination-button \{[^}]*min-width: 40px;[^}]*height: 40px;/s)
  assert.match(parsed.styles[0].content, /@media \(max-width: 480px\)[\s\S]*?\.list-pagination-direction \{[^}]*width: 40px;/)
})

test('only a different in-range page emits change from a button activation', async () => {
  const { component } = loadPagination(false)
  const ops = {
    createElement: type => ({ type, props: {}, children: [], parent: null }),
    createText: text => ({ type: '#text', text }),
    createComment: text => ({ type: '#comment', text }),
    setText: (node, text) => { node.text = text },
    setElementText: (node, text) => { node.text = text; node.children = [] },
    insert: (node, parent) => { node.parent = parent; parent.children.push(node) },
    remove: node => { if (node.parent) node.parent.children = node.parent.children.filter(child => child !== node) },
    parentNode: node => node.parent,
    nextSibling: () => null,
    patchProp: (node, key, previous, next) => { node.props[key] = next },
    querySelector: () => null,
  }
  const host = { type: 'root', props: {}, children: [] }
  const selected = []
  const app = vue.createRenderer(ops).createApp(component, { currentPage: 2, totalPages: 3, onChange: page => selected.push(page) })
  app.mount(host)
  const buttons = []
  const visit = node => {
    if (node.type === 'button') buttons.push(node)
    node.children?.forEach(visit)
  }
  visit(host)
  assert.equal(buttons.length, 5)
  buttons.find(button => button.props['aria-label'] === '第 2 页').props.onClick()
  assert.deepEqual(selected, [], 'the selected page does not reload')
  buttons.find(button => button.props['aria-label'] === '第 3 页').props.onClick()
  assert.deepEqual(selected, [3])
  app.unmount()
})

test('short page ranges do not create blank or out-of-range page numbers', async () => {
  for (const currentPage of [1, 2]) {
    const html = await render({ currentPage, totalPages: 2 })
    assert.deepEqual(pages(html), [1, 2])
    assert.match(html, new RegExp(`aria-label="第 ${currentPage} 页" aria-current="page"`))
  }
})
