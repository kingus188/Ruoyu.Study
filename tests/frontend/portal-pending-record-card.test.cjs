// Pending-review cards in the Teacher and Assistant Portals keep the AI root-cause summary
// (`description`) next to the student name; the reanalysis flow updates that field in place.
// Compiles and server-renders the real RecordCard SFC of each portal with its own Vue;
// only the reanalysis poller, lazy image hook, date/subject helpers and child component are fake.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')

function loadCard(portal) {
  const frontend = path.join(root, `src/${portal}_portal/frontend`)
  const req = createRequire(path.join(frontend, 'package.json'))
  const vue = req('vue'), ts = req('typescript'), { parse, compileScript } = req('@vue/compiler-sfc')
  const { renderToString } = req('@vue/server-renderer')
  const filename = path.join(frontend, 'src/components/RecordCard.vue')
  const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
  const script = compileScript(descriptor, { id: `${portal}-record-card`, inlineTemplate: true })
  const code = ts.transpileModule(script.content, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  const resolve = name => {
    if (name === 'vue') return vue
    if (name === '@/types') return {}
    if (name === '@shared/utils/record') return { formatTime: () => '今天', getSubjectClass: () => 'subject-math' }
    if (name === '@/composables/useReanalyzePolling') return { useReanalyzePolling: () => ({ getStatusForItem: () => null }) }
    if (name === '@shared/composables/useLazyImage') return { useLazyImage: () => ({ state: { loading: vue.ref(false), shouldLoad: vue.ref(false) }, onLoad() {}, onError() {} }) }
    if (name.endsWith('.vue')) return { default: { render: () => null } }
    throw new Error(`Unexpected import: ${name}`)
  }
  const exports = {}
  vm.runInContext(`(function(require,exports){${code}\n})`, vm.createContext({ console }))(resolve, exports)
  const component = exports.default
  return record => renderToString(vue.createSSRApp({ render: () => vue.h(component, { record }) }))
}

const pending = extra => ({ id: 'item-1', type: 'pending', status: 'pending', subject: '数学', studentName: 'Alice', imageCount: 1, createdAt: '2026-10-17T08:00:00Z', ...extra })

for (const portal of ['teacher', 'assistant']) {
  const render = loadCard(portal)

  test(`${portal} pending card shows the student name and the AI root-cause summary`, async () => {
    const html = await render(pending({ description: '概念混淆：通分与约分规则' }))
    assert.match(html, /待审核/)
    assert.match(html, /Alice/)
    assert.match(html, /概念混淆：通分与约分规则/)
    assert.doesNotMatch(html, /逐条核对原图与 AI 错因/)
  })

  test(`${portal} pending card without a summary falls back to the review hint`, async () => {
    const html = await render(pending({ description: '' }))
    assert.match(html, /Alice/)
    assert.match(html, /逐条核对原图与 AI 错因/)
  })

  test(`${portal} mistake card still shows its description`, async () => {
    const html = await render({ id: 'item-2', type: 'mistake', status: '2', subject: '数学', imageCount: 1, createdAt: '2026-10-17T08:00:00Z', description: '审题不清' })
    assert.match(html, /审题不清/)
    assert.doesNotMatch(html, /逐条核对原图与 AI 错因/)
  })
}
