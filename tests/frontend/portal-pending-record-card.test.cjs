// Pending-review cards in the Teacher Portal keep the AI root-cause summary
// (`description`) next to the student name.
// Compiles and server-renders the real RecordCard SFC of each portal with its own Vue;
// only the lazy image hook, date/subject helpers and child component are fake.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')

function loadCard(portal, { imagesLoaded = false } = {}) {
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
    if (name === '@shared/utils/record' || name === '@/utils/record') return { formatTime: () => '今天', getSubjectClass: () => 'subject-math', getTaskEmoji: () => '' }
    if (name === '@shared/utils/dateTime') return { momentLabel: () => '今天 16:00' }
    if (name === '@shared/composables/useLazyImage') return { useLazyImage: () => ({ state: { loading: vue.ref(false), shouldLoad: vue.ref(imagesLoaded) }, onLoad() {}, onError() {} }) }
    if (name.endsWith('.vue')) return { default: { render: () => null } }
    throw new Error(`Unexpected import: ${name}`)
  }
  const exports = {}
  vm.runInContext(`(function(require,exports){${code}\n})`, vm.createContext({ console }))(resolve, exports)
  const component = exports.default
  return record => renderToString(vue.createSSRApp({ render: () => vue.h(component, { record }) }))
}

const pending = extra => ({ id: 'item-1', type: 'pending', status: 'pending', subject: '数学', studentName: 'Alice', imageCount: 1, createdAt: '2026-10-17T08:00:00Z', ...extra })

for (const portal of ['teacher']) {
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

// Student mistake cards read as the question: never the crop with the learner's own working.
const student = loadCard('user', { imagesLoaded: true })
const mistake = extra => ({ id: 'item-3', type: 'mistake', status: '2', subject: '数学', gradeName: '八年级', imageCount: 1,
  thumbnailUrl: '/crop.png', createdAt: '2026-10-17T08:00:00Z', description: '移项时没有变号', ...extra })

test('student mistake card shows the statement and labelled cause without the crop', async () => {
  const html = await student(mistake({ questionText: '解方程：2(x − 1) = 3x + 4' }))
  assert.match(html, /class="mistake-stem"[^>]*>解方程：2\(x − 1\) = 3x \+ 4</)
  assert.match(html, /错因<\/span>移项时没有变号/)
  assert.doesNotMatch(html, /mistake-slice|card-image|原图/)
  assert.doesNotMatch(html, /subject-pill/, 'the list is already filtered by subject')
  assert.match(html, /八年级/)
})

test('student mistake card without a statement shows only the top of the crop', async () => {
  const html = await student(mistake())
  assert.match(html, /class="mistake-slice"/)
  assert.match(html, /class="mistake-tag"[^>]*>原图</)
  assert.match(html, /移项时没有变号/)
  assert.doesNotMatch(html, /错因<\/span>/, 'a legacy description is not necessarily a reviewed cause')
})

