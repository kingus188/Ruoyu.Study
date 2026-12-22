const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const portalRequire = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const ts = portalRequire('typescript')
const vue = portalRequire('vue')
const { parse, compileScript } = portalRequire('@vue/compiler-sfc')
const shared = 'src/ruoyu.common/frontend/shared/'
const read = file => fs.readFileSync(path.join(root, file), 'utf8')
const transpile = code => ts.transpileModule(code, {
  compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022, esModuleInterop: true },
}).outputText

const context = vm.createContext({ Set, Date, Math })
function loadModule(file) {
  const exports = {}
  vm.runInContext(`(function(exports){${transpile(read(file))}\n})`, context)(exports)
  return exports
}
const pool = loadModule(`${shared}utils/loginQuotePool.ts`)
const lists = loadModule(`${shared}utils/consoleLists.ts`)
const quote = loadModule(`${shared}utils/loginQuote.ts`)
const plain = value => JSON.parse(JSON.stringify(value))

test('a pasted text becomes one line per row, and each unusable row says why', () => {
  const lines = pool.parseDraft(`  第一句话 \n\n慢慢来，比较快。\r\n第一句话\n${'长'.repeat(41)}\n一\n${'满'.repeat(40)}`, new Set(['慢慢来，比较快。']), 40)
  assert.deepEqual(plain(lines).map(line => [line.row, line.issue]), [[1, null], [3, 'pooled'], [4, 'repeated'], [5, 'long'], [6, 'short'], [7, null]])
  assert.equal(lines[0].text, '第一句话')
  // Only rows that need a rewrite stay; repeats have nothing left to do.
  assert.equal(pool.remainingDraft(lines), `${'长'.repeat(41)}\n一`)
})

test('a line is compared as the server stores it', () => {
  assert.equal(pool.normalizeLine('\uFEFF慢慢\u200B来，\t 比较快。 '), '慢慢来， 比较快。')
  assert.equal(pool.parseDraft('慢慢来，\u200B比较快。', new Set(['慢慢来，比较快。']), 40)[0].issue, 'pooled')
})

test('the preview follows the row the caret is in', () => {
  assert.equal(pool.lineAtCaret('第一句\n第二句\n第三句', 5), '第二句')
  assert.equal(pool.lineAtCaret('第一句\n第二句', 0), '第一句')
  assert.equal(pool.lineAtCaret('第一句\n', 4), '第一句')
  assert.equal(pool.lineAtCaret(' \n ', 0), '')
})

/** Runs the page's own setup code over a stubbed API. */
function mountPanel(api) {
  const { descriptor } = parse(read(`${shared}components/console/LoginQuotesPanel.vue`))
  const code = transpile(compileScript(descriptor, { id: 'quotes' }).content)
  class ConsoleApiError extends Error {
    constructor(status, message) { super(message); this.status = status }
  }
  const stub = new Proxy({ __esModule: true }, { get: (target, key) => (key in target ? target[key] : {}) })
  const exports = {}
  const resolve = id => {
    if (id === 'vue') return { ...vue, onMounted: () => {}, onBeforeUnmount: () => {}, nextTick: async () => {} }
    if (id.endsWith('loginQuotePool')) return pool
    if (id.endsWith('consoleLists')) return lists
    if (id.endsWith('/loginQuote')) return quote
    if (id.endsWith('consoleApi')) return { ConsoleApiError, consoleErrorMessage: e => e.message }
    if (id.endsWith('useMediaQuery')) return { useMediaQuery: () => vue.ref(true) }
    return stub
  }
  new Function('exports', 'require', 'setTimeout', code)(exports, resolve, () => 0)
  const props = { api, landing: { overline: '', title: '默认的一句', description: '' }, readers: '教师' }
  const state = exports.default.setup(props, { expose() {}, emit() {}, attrs: {}, slots: {} })
  return { state, get: key => vue.unref(state[key]), gone: new ConsoleApiError(404, '可能已被删除') }
}

/** A pool in memory that answers as the console routes do. */
function fakeApi(...texts) {
  const server = {
    rows: texts.map((text, i) => ({ id: `q${i}`, text, enabled: true, source: 'manual' })),
    calls: [],
    async get() { return { items: server.rows.map(row => ({ ...row })), aiConfigured: true, maxLength: 40 } },
    async post(url, body) {
      server.calls.push([url, body])
      if (url.endsWith('/generate')) return { candidates: server.candidates }
      const added = body.texts.filter(text => !server.rows.some(row => row.text === text))
      server.rows.unshift(...added.map(text => ({ id: `n-${text}`, text, enabled: true, source: body.source })))
      return { added, skipped: body.texts.length - added.length }
    },
    async put(url, body) { server.rows.find(row => url.endsWith(`/${row.id}`)).enabled = body.enabled },
    async del(url) { server.rows = server.rows.filter(row => !url.endsWith(`/${row.id}`)) },
  }
  return server
}

test('the preview shows an enabled line first, and the default line once none is enabled', async () => {
  const api = fakeApi('第一句', '第二句')
  api.rows[0].enabled = false
  const { state, get } = mountPanel(api)
  await state.load()
  assert.equal(get('staged').text, '第二句')
  await state.setEnabled(get('items')[1], false)
  state.stage.value = null
  assert.equal(get('staged').text, '默认的一句')
})

test('a switch moves at once and returns when saving fails', async () => {
  const api = fakeApi('第一句')
  let reject
  api.put = () => new Promise((_, no) => { reject = no })
  const { state, get } = mountPanel(api)
  await state.load()
  const saving = state.setEnabled(get('items')[0], false)
  assert.equal(get('items')[0].enabled, false)
  reject(new Error('没有保存成功'))
  await saving
  assert.equal(get('items')[0].enabled, true)
  assert.equal(get('listError'), '没有保存成功')
})

test('a list read before a switch was saved does not undo the switch', async () => {
  const api = fakeApi('第一句')
  const { state, get } = mountPanel(api)
  await state.load()
  const fresh = api.get
  let release
  api.get = () => new Promise(resolve => { release = resolve })
  const loading = state.load()
  const stale = await fresh()
  await state.setEnabled(get('items')[0], false)
  api.get = fresh
  release(stale)
  await loading
  assert.equal(get('items')[0].enabled, false)
})

test('typed lines are sent together, and rows to rewrite stay in the field', async () => {
  const api = fakeApi('已经有的')
  const { state, get } = mountPanel(api)
  await state.load()
  state.draft.value = `新的一句\n已经有的\n${'长'.repeat(41)}`
  await state.addDraft(pool.parseDraft(state.draft.value, get('pooled'), 40))
  assert.deepEqual(plain(api.calls[0][1]), { texts: ['新的一句'], source: 'manual' })
  assert.equal(get('draft'), '长'.repeat(41))
  assert.equal(get('staged').text, '新的一句')
})

test('a failed add keeps what was typed', async () => {
  const api = fakeApi()
  api.post = async () => { throw new Error('服务暂时不可用') }
  const { state, get } = mountPanel(api)
  await state.load()
  state.draft.value = '新的一句'
  await state.addDraft(pool.parseDraft('新的一句', new Set(), 40))
  assert.equal(get('draft'), '新的一句')
  assert.equal(get('composerError'), '服务暂时不可用')
  assert.equal(get('adding'), false)
})

test('words typed while a line is being added are not lost', async () => {
  const api = fakeApi()
  const { state, get } = mountPanel(api)
  await state.load()
  state.draft.value = '新的一句'
  const adding = state.addDraft(pool.parseDraft('新的一句', new Set(), 40))
  state.draft.value = '新的一句\n接着写的'
  await adding
  assert.equal(get('draft'), '新的一句\n接着写的')
})

test('a new batch keeps ticked candidates, and only ticked ones are added', async () => {
  const api = fakeApi()
  const { state, get } = mountPanel(api)
  await state.load()
  api.candidates = ['甲甲', '乙乙']
  await state.generate()
  state.ticked.value = ['乙乙']
  api.candidates = ['丙丙', '乙乙']
  await state.generate()
  assert.deepEqual(plain(get('candidates')), ['乙乙', '丙丙'])
  await state.addTicked()
  assert.deepEqual(plain(api.calls.at(-1)[1]), { texts: ['乙乙'], source: 'ai' })
  assert.deepEqual(plain(get('candidates')), ['丙丙'])
})

test('deleting a line that is already gone still removes it here; other failures stay in the dialog', async () => {
  const api = fakeApi('第一句', '第二句')
  const { state, get, gone } = mountPanel(api)
  await state.load()
  api.del = async () => { throw new Error('稍后重试') }
  state.askRemove(get('items')[0])
  await state.remove()
  assert.equal(get('removeError'), '稍后重试')
  assert.equal(get('removing').text, '第一句')
  api.del = async () => { api.rows.shift(); throw gone }
  await state.remove()
  assert.equal(get('removing'), null)
  assert.deepEqual(plain(get('items')).map(item => item.text), ['第二句'])
})

test('the preview draws the sign-in page itself, and both read the same words', () => {
  assert.match(read(`${shared}components/console/LoginPreview.vue`), /<LoginLanding :overline="landing\.overline" :title="title"/)
  for (const portal of ['teacher_portal', 'user_portal']) {
    const dir = `src/${portal}/frontend/src/`
    assert.match(read(`${dir}App.vue`), /landingTitleLines\(text\) : LANDING\.title/)
    assert.match(read(`${dir}console/ConsoleWorkspace.vue`), /<QuotesPanel [^>]*:landing="LANDING"/)
  }
})
