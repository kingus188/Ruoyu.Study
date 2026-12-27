const { test } = require('node:test')
const { emptyStateModule } = require('./empty-state-fixture.cjs')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const portal = createRequire(path.join(root, 'src/teacher_portal/frontend/package.json'))
const vue = portal('vue'), ts = portal('typescript'), compiler = portal('@vue/compiler-sfc')
const { renderToString } = portal('@vue/server-renderer')
const flush = async () => { for (let i = 0; i < 8; i++) { await new Promise(resolve => setImmediate(resolve)); await vue.nextTick() } }
const wait = ms => new Promise(resolve => setTimeout(resolve, ms))

const meaning = (key, stage = 'mastered', extra = {}) => ({ meaningKey: key, meaning: key, snapshotIncomplete: false, stage, dueAt: '2026-11-07T08:00:00Z', reps: 6, lapses: 1, firstLearnedAt: '2026-09-05T00:00:00Z', lastReviewedAt: '2026-11-08T00:00:00Z', ...extra })
function page(url) {
  const parsed = new URL(url, 'http://fixture'), studentId = parsed.pathname.split('/')[5]
  const view = parsed.searchParams.get('view'), q = parsed.searchParams.get('q'), number = Number(parsed.searchParams.get('page')), size = Number(parsed.searchParams.get('size'))
  const all = Array.from({ length: 45 }, (_, i) => view === 'due'
    ? { wordKey: `w${i}`, word: `Word${i}`, snapshotIncomplete: false, meanings: [meaning(`m${i}`, 'familiar')] }
    : { wordKey: `w${i}`, word: `Word${i}`, snapshotIncomplete: false, meanings: [meaning('n. 灯'), meaning('adj. 轻的', 'learning')] })
  const matched = q ? all.filter(item => item.wordKey.includes(q)) : all
  return { studentId, requestNow: '2026-11-10T08:00:00Z', view, query: q, page: number, size, total: matched.length, counts: { mastered: 45, due: 45 }, items: matched.slice((number - 1) * size, number * size) }
}
const response = (data, status = 200) => new Response(JSON.stringify({ success: status === 200, data }), { status })
function load(source, imports) {
  const exports = {}, context = vm.createContext({ console, AbortController, URLSearchParams, Date, Promise, setTimeout, clearTimeout })
  const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext(`(function(require,exports){${code}\n})`, context)(imports, exports)
  return exports
}
function harness(fetcher, { english = true, view = 'mastered', student = 'student-a' } = {}) {
  const requests = [], lifecycle = []
  const auth = { isLoggedIn: vue.ref(true), teacherSubjects: vue.ref(english ? [3] : [1]), apiFetch(url, options) { requests.push({ url, options }); return fetcher(url, options) } }
  const source = fs.readFileSync(path.join(root, 'src/teacher_portal/frontend/src/composables/useVocabularyWords.ts'), 'utf8')
  const module = load(source, name => name === 'vue' ? { ...vue, onUnmounted: fn => lifecycle.push(fn) } : { useAuth: () => auth })
  const target = { student: vue.ref(student), view: vue.ref(view) }
  const scope = vue.effectScope(), state = scope.run(() => module.useVocabularyWords(() => target.student.value, () => target.view.value))
  return { requests, target, state, dispose() { lifecycle.forEach(fn => fn()); scope.stop() } }
}
async function render(state, view) {
  const filename = path.join(root, 'src/teacher_portal/frontend/src/components/VocabularyWordList.vue')
  const descriptor = compiler.parse(fs.readFileSync(filename, 'utf8')).descriptor
  const script = compiler.compileScript(descriptor, { id: 'words', inlineTemplate: true })
  const module = load(script.content, name => {
    if (name === 'vue') return vue
    if (name.endsWith('/EmptyState.vue')) return emptyStateModule(vue)
    if (name.endsWith('/useMediaQuery')) return { useMediaQuery: () => vue.ref(false) }
    return { useVocabularyWords: () => state, WORD_SEARCH_MAX: 50 }
  })
  return renderToString(vue.createSSRApp(module.default, { view, studentId: 'student-a' }))
}

test('first page requests the chosen view with an abort signal and renders every learned meaning', async () => {
  const h = harness(url => response(page(url))); await flush()
  assert.equal(h.requests.length, 1)
  assert.match(h.requests[0].url, /^\/api\/admin\/vocabulary\/students\/student-a\/words\?view=mastered&page=1&size=30$/)
  assert.ok(h.requests[0].options.signal instanceof AbortSignal)
  assert.equal(h.state.items.value.length, 30); assert.equal(h.state.total.value, 45); assert.equal(h.state.hasMore.value, true)
  const html = await render(h.state, 'mastered')
  for (const text of ['共 45 个词', 'Word0', 'n. 灯', 'adj. 轻的', '学习中', '2 个词义', '复习次数</dt><dd>6 次', '已显示 30 / 45', '加载更多', '首次学习', '遗忘次数']) assert.ok(html.includes(text), text)
  assert.doesNotMatch(html, /复习 6 次<\/b>/, 'a single meaning does not represent the entire word')
  h.dispose()
})

test('meaning details show the latest linked question type', async () => {
  const h = harness(url => {
    const value = page(url)
    value.items[0].meanings[0].latestLinkedQuestionType = 'RelationChoice'
    return response(value)
  })
  await flush()
  assert.match(await render(h.state, 'mastered'), /最近题型<\/dt><dd>关系辨认<\/dd>/)
  h.dispose()
})

test('load more appends the next page without duplicates and stops at the total', async () => {
  const h = harness(url => response(page(url))); await flush()
  h.state.loadMore(); await flush()
  assert.match(h.requests[1].url, /page=2&size=30$/)
  assert.equal(h.state.items.value.length, 45); assert.equal(h.state.hasMore.value, false)
  h.state.loadMore(); await flush(); assert.equal(h.requests.length, 2)
  assert.doesNotMatch(await render(h.state, 'mastered'), /加载更多/)
  h.dispose()
})

test('search is debounced, trimmed, replaces the list and an empty match explains itself', async () => {
  const h = harness(url => response(page(url))); await flush()
  h.state.query.value = ' w4'; await flush(); h.state.query.value = ' w44 '; await flush()
  assert.equal(h.requests.length, 1)
  await wait(350); await flush()
  assert.equal(h.requests.length, 2); assert.match(h.requests[1].url, /&q=w44$/)
  assert.deepEqual(h.state.items.value.map(item => item.wordKey), ['w44'])
  h.state.query.value = 'zzz'; await wait(350); await flush()
  assert.equal(h.state.total.value, 0)
  assert.match(await render(h.state, 'mastered'), /没有包含“zzz”的单词/)
  h.dispose()
})

test('due view shows one meaning per word with overdue label and stage', async () => {
  const h = harness(url => response(page(url)), { view: 'due' }); await flush()
  assert.match(h.requests[0].url, /view=due/)
  const html = await render(h.state, 'due')
  for (const text of ['共 45 个词义待复习', '逾期 3 天', '熟悉']) assert.ok(html.includes(text), text)
  assert.doesNotMatch(html, /复习 6 次<\/b>/)
  h.dispose()
})

test('switching student or view cancels the old request and rejects late answers', async () => {
  let release
  const h = harness(url => url.includes('student-a') ? new Promise(resolve => { release = () => resolve(response(page(url))) }) : response(page(url)))
  await flush()
  h.target.student.value = 'student-b'; await flush()
  assert.ok(h.requests[0].options.signal.aborted)
  release(); await flush()
  assert.equal(h.state.items.value.length, 30)
  assert.ok(h.requests.at(-1).url.includes('student-b'))
  h.target.view.value = 'due'; await flush()
  assert.match(h.requests.at(-1).url, /student-b\/words\?view=due/)
  h.dispose()
})

test('wrong owner or page and server failures never show another list; retry recovers', async () => {
  let mode = 'owner'
  const h = harness(url => {
    if (mode === 'owner') return response({ ...page(url), studentId: 'student-x' })
    if (mode === 'fail') return response(null, 503)
    return response(page(url))
  })
  await flush()
  assert.equal(h.state.items.value.length, 0); assert.equal(h.state.error.value, '单词列表暂时不可用，请重试')
  mode = 'ok'; h.state.retry(); await flush(); assert.equal(h.state.items.value.length, 30)
  mode = 'fail'; h.state.loadMore(); await flush()
  assert.equal(h.state.items.value.length, 30); assert.match(h.state.error.value, /暂时不可用/)
  assert.match(await render(h.state, 'mastered'), /重试/)
  mode = 'ok'; h.state.retry(); await flush(); assert.equal(h.state.items.value.length, 45)
  h.dispose()
})

for (const status of [403, 404]) test(`HTTP ${status} clears the list with a fixed message`, async () => {
  let fail = false
  const h = harness(url => fail ? response(null, status) : response(page(url))); await flush()
  fail = true; h.state.reload(); await flush()
  assert.equal(h.state.items.value.length, 0); assert.match(h.state.error.value, status === 404 ? /学生不存在/ : /无权查看/)
  h.dispose()
})

test('non-English teachers never request word lists', async () => {
  const h = harness(url => response(page(url)), { english: false }); await flush()
  assert.equal(h.requests.length, 0); h.dispose()
})

test('duplicate submits during a search do not restart it and clearing invalidates its response', async () => {
  const pending = Promise.withResolvers()
  const h = harness(url => url.includes('&q=') ? pending.promise : response(page(url)))
  await flush()
  h.state.query.value = 'w4'
  await flush()
  h.state.reload()
  h.state.reload()
  await flush()
  assert.equal(h.requests.length, 2)
  assert.equal(h.state.loading.value, true)
  h.state.query.value = ''
  await flush()
  assert.ok(h.requests[1].options.signal.aborted)
  pending.resolve(response(page(h.requests[1].url)))
  await flush()
  assert.equal(h.state.total.value, 45)
  assert.equal(h.state.appliedQuery.value, null)
  h.dispose()
})

test('a forbidden append with no JSON clears the old rows and retries from the first page', async () => {
  const h = harness(url => url.includes('page=2') ? new Response('', { status: 403 }) : response(page(url)))
  await flush()
  await h.state.loadMore()
  assert.equal(h.state.total.value, null)
  assert.equal(h.state.items.value.length, 0)
  assert.match(h.state.error.value, /无权查看/)
  await h.state.retry()
  assert.match(h.requests.at(-1).url, /page=1&/)
  assert.equal(h.state.items.value.length, 30)
  h.dispose()
})

test('a changing due total restarts the current query without mixing pages', async () => {
  let shrinking = false
  const h = harness(url => {
    const data = page(url)
    if (shrinking) {
      data.total = data.counts.due = 26
      data.items = data.page === 1 ? data.items.slice(0, 26) : []
    }
    return response(data)
  }, { view: 'due' })
  await flush()
  h.state.query.value = 'w'
  await flush()
  await h.state.reload()
  shrinking = true
  await h.state.loadMore()
  assert.match(h.requests.at(-1).url, /page=1&size=30&q=w$/)
  assert.equal(h.state.items.value.length, 26)
  assert.equal(h.state.total.value, 26)
  assert.ok(h.state.refreshed.value)
  assert.match(await render(h.state, 'due'), /词表有变化/)
  h.dispose()
})

test('inconsistent first-page totals and repeated rows show a recoverable error', async () => {
  for (const invalid of [
    data => { data.items = [] },
    data => { data.total = data.counts.mastered = 2 },
    data => { data.items[1] = data.items[0] },
  ]) {
    let bad = true
    const h = harness(url => {
      const data = page(url)
      if (bad) invalid(data)
      return response(data)
    })
    await flush()
    assert.equal(h.state.items.value.length, 0)
    assert.equal(h.state.total.value, null)
    assert.match(await render(h.state, 'mastered'), /重试/)
    bad = false
    await h.state.retry()
    assert.equal(h.state.items.value.length, 30)
    h.dispose()
  }
})

test('an unconfirmed query and a repeated page cannot silently replace or extend results', async () => {
  const h = harness(url => {
    const data = page(url)
    if (data.page === 2) data.items = page(url.replace('page=2', 'page=1')).items
    if (data.query) data.query = 'unexpected'
    return response(data)
  })
  await flush()
  await h.state.loadMore()
  assert.equal(h.state.items.value.length, 30)
  assert.ok(h.state.appendError.value)
  h.state.query.value = 'w4'
  await flush()
  await h.state.reload()
  assert.equal(h.state.items.value.length, 0)
  assert.ok(h.state.error.value)
  h.dispose()
})

test('editing invalidates an in-flight append and retry repeats the failed search', async () => {
  let failNext = false
  const h = harness(url => { if (failNext) { failNext = false; return response(null, 503) } return response(page(url)) }); await flush()
  // An append issued in the same tick belongs to the old results and must not replace the new search.
  h.state.query.value = 'w4'; h.state.loadMore(); await flush()
  assert.doesNotMatch(h.requests[1].url, /&q=/)
  assert.ok(h.requests[1].options.signal.aborted)
  assert.equal(h.state.items.value.length, 0)
  await wait(350); await flush()
  assert.match(h.requests[2].url, /page=1&size=30&q=w4$/)
  // A failed search reload retries that same first page, never the next page of the old list.
  failNext = true; h.state.query.value = 'w1'; await wait(350); await flush()
  assert.match(h.state.error.value, /暂时不可用/)
  assert.equal(h.state.total.value, null)
  assert.equal(h.state.items.value.length, 0)
  assert.equal(h.state.query.value, 'w1')
  h.state.retry(); await flush()
  assert.match(h.requests.at(-1).url, /page=1&size=30&q=w1$/)
  assert.ok(h.state.items.value.every(item => item.wordKey.includes('w1')))
  h.dispose()
})
