// The student Mistakes page defaults to extraction; legacy uploads and confirmed
// mistakes remain separate readable history on the same page.
// Executes the actual App.vue, RecordList.vue and useAuth with real Vue refs; only network,
// storage, lifecycle registration and child components are replaced.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/user_portal/frontend')
const req = createRequire(path.join(frontend, 'package.json'))
const ts = req('typescript')
const vue = req('vue')
const { parse, compileScript, compileTemplate } = req('@vue/compiler-sfc')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')
const json = data => new Response(JSON.stringify(data))
const plain = value => JSON.parse(JSON.stringify(value))
const settle = async () => { await new Promise(r => setImmediate(r)); await vue.nextTick() }
const loginData = { success: true, accessToken: 'fixture-token', refreshToken: 'fixture-refresh', userInfo: { userId: 'fixture-id', authMethod: 'Password', subjects: [2] },
  isTeacher: false, studentLookupConfirmed: true, hasStudent: true, students: [{ id: 'fixture-student', name: 'Fixture', isDefault: true }] }

function harness() {
  const session = new Map()
  const storage = new Map(), cache = new Map(), toasts = [], requests = []
  const scope = vue.effectScope(), unlocks = []
  const context = vm.createContext({ Response, AbortController, AbortSignal, Error, URLSearchParams, URL, atob, FormData, console,
    setTimeout: () => 0, clearTimeout: () => {},
    window: { innerHeight: 844, location: { search: '' }, addEventListener: () => {}, removeEventListener: () => {} }, document: { addEventListener: () => {}, removeEventListener: () => {} },
    sessionStorage: { getItem: k => session.get(k) ?? null, setItem: (k, v) => session.set(k, String(v)), removeItem: k => session.delete(k) },
    localStorage: { getItem: k => storage.get(k) ?? null, setItem: (k, v) => storage.set(k, String(v)), removeItem: k => storage.delete(k) },
    fetch: async url => {
      const target = String(url); requests.push(target)
      if (target.includes('check-teacher')) return json({ isTeacher: false })
      if (target.includes('/api/homework?')) return json({ success: true, data: { items: [], statusCounts: { 0: 3, 1: 2, 2: 1 }, pageMeta: { page: 1, size: 1, totalCount: 2, totalPages: 1 } } })
      return json(loginData)
    },
  })
  function load(filename, source = fs.readFileSync(filename, 'utf8')) {
    if (cache.has(filename)) return cache.get(filename)
    const exports = {}; cache.set(filename, exports)
    const code = ts.transpileModule(source.replaceAll('import.meta.env.BASE_URL', '"/"'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
    const resolve = name => {
      if (name === 'vue') return { ...vue, provide: () => {}, onBeforeMount: () => {}, onMounted: () => {}, onUnmounted: fn => vue.onScopeDispose(fn) }
      if (name === '@/composables/useAuth' || name === './composables/useAuth' || name.endsWith('/useAuth') || name === './useAuth') return load(path.join(frontend, 'src/composables/useAuth.ts'))
      if (name === '@shared/components/practice/feed') return {
        providePractice: () => vue.ref(0),
        usePractice: () => ({ type: vue.ref('all'), only: vue.ref(false), active: vue.ref([]), state: vue.ref('ready') }),
      }
      if (name === '@shared/components/practice/practice') return {}
      if (name === '@shared/composables/useToast') return { useToast: () => ({ showToast: (...args) => toasts.push(args) }) }
      if (name === '@shared/composables/useStudentContext') return { STUDENT_CONTEXT_KEY: Symbol('student') }
      if (name === './composables/useTextbookAudio') return { unlockTextbookAudio: () => { unlocks.push(true) } }
      if (name.endsWith('.vue')) return { __esModule: true, default: { name, render: () => null } }
      if (name.startsWith('@shared/')) return load(path.join(shared, name.slice(8) + '.ts'))
      if (name.startsWith('.')) return load(path.resolve(path.dirname(filename), name) + '.ts')
      throw new Error(`Unexpected import ${name}`)
    }
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(resolve, exports)
    return exports
  }
  const authModule = load(path.join(frontend, 'src/composables/useAuth.ts'))
  const auth = authModule.useAuth()
  authModule.useAuth = () => auth
  function component(filename, props = vue.reactive({}), emit = () => {}) {
    const { descriptor } = parse(fs.readFileSync(filename, 'utf8'), { filename })
    const script = compileScript(descriptor, { id: 'mistakes-landing' })
    const template = compileTemplate({ source: descriptor.template.content, filename, id: 'mistakes-landing', compilerOptions: { bindingMetadata: script.bindings } })
    assert.deepEqual(template.errors, [])
    const ui = scope.run(() => load(filename + '.script', script.content).default.setup(props, { expose: () => {}, emit }))
    const render = load(filename + '.render', template.code).render
    return { ui, render: () => rendered(() => render({}, [], props, vue.proxyRefs(ui), {}, {})) }
  }
  return { auth, toasts, unlocks, requests, stop: () => scope.stop(),
    app: () => component(path.join(frontend, 'src/App.vue')),
    records: props => component(path.join(frontend, 'src/components/RecordList.vue'), vue.reactive(props)),
    card: (record, emit, extra = {}) => component(path.join(shared, 'components/data/UploadRecordCard.vue'), vue.reactive({ record, canUpload: true, ...extra }), emit),
    login: () => auth.login({ method: 'password', username: 'fixture', password: 'fictional-login' }) }
}
function collect(node, out = []) {
  if (node == null) return out
  if (Array.isArray(node)) { node.forEach(x => collect(x, out)); return out }
  out.push(node)
  if (typeof node !== 'object') return out
  if (Array.isArray(node.children) || typeof node.children === 'string') collect(node.children, out)
  else if (node.children && typeof node.children === 'object') for (const [k, slot] of Object.entries(node.children)) if (k !== '_' && typeof slot === 'function') collect(slot({ files: [], busy: false, error: '' }), out)
  return out
}
function rendered(render) {
  let nodes
  const renderer = vue.createRenderer({ createComment: () => ({}), createText: () => ({}), createElement: () => ({}), setElementText: () => {}, patchProp: () => {}, insert: () => {}, remove: () => {}, parentNode: () => null, nextSibling: () => null })
  const app = renderer.createApp({ render: () => { nodes = collect(render()); return null } })
  app.mount({}); app.unmount()
  const named = suffix => nodes.filter(x => x?.type?.name?.endsWith(suffix))
  return { nodes, named, text: nodes.filter(x => typeof x === 'string').join(' ') }
}

test('navigation has five destinations without 记录, and login lands on 错题', async () => {
  const h = harness()
  try {
    const app = h.app()
    assert.deepEqual(plain(app.ui.tabs.value.map(tab => tab.id)), ['tutor', 'mistakes', 'homework', 'daily', 'me'])
    assert.deepEqual(plain(app.ui.tabs.value.map(tab => tab.label)), ['答疑', '收录', '作业', '日常', '我的'])
    const shell = app.render().named('/PortalShell.vue')[0]
    assert.equal(shell.props.tabs.some(tab => tab.id === 'records' || tab.label === '记录'), false)
    assert.equal(app.render().named('/LoginLanding.vue').length, 1)
    assert.doesNotMatch(app.render().named('/LoginLanding.vue')[0].props.description, /记录/)

    await h.login(); await settle()
    assert.equal(app.ui.activeTab.value, 'mistakes')
    assert.equal(app.render().named('/PortalShell.vue')[0].props['active-tab'], 'mistakes')
  } finally { h.stop() }
})

test('Mistakes counts legacy failures only and never polls extraction failures', async () => {
  const h = harness()
  try {
    await h.login()
    const first = [{ id: 'front', status: 'Failed' }]
    let extractionReads = 0
    h.auth.apiFetch = async url => {
      if (url === '/api/emenda/options') return json({ data: { enabled: true } })
      if (url.includes('/api/emenda/extractions')) {
        extractionReads++
        const second = url.includes('page=2')
        return json({ success: true, data: second ? [{ id: 'older', status: 'Failed' }] : first, hasMore: !second })
      }
      return json({ success: true, data: [{ id: 'front', status: 'failed' }, { id: 'r', status: 'returned' }], totalPages: 1 })
    }
    const app = h.app(); await settle()
    const badge = () => app.ui.tabs.value.find(tab => tab.id === 'mistakes').badge
    app.ui.uploadStatuses.value = { extraction: first, legacy: [{ id: 'front', status: 'failed' }], nextExtraction: 2, nextLegacy: 0 }
    await settle()
    assert.equal(badge(), 1)
    app.ui.setTab('me'); await settle()
    assert.equal(badge(), 1)
    app.ui.setTab('mistakes'); await settle()
    app.ui.uploadStatuses.value = { extraction: [{ id: 'front', status: 'Queued' }], legacy: [], nextExtraction: 0, nextLegacy: 0 }
    await settle()
    assert.equal(badge(), 0)
    app.ui.uploadStatuses.value = { extraction: first, legacy: [], nextExtraction: 0, nextLegacy: 0 }
    assert.equal(badge(), 0)
    assert.equal(extractionReads, 0)
    h.auth.selectStudent({ id: 'other-student', name: 'Second' }); await settle()
    assert.equal(badge(), 0)
  } finally { h.stop() }
})

test('the badge retains a failed upload displaced onto the next page by a new upload', async () => {
  const h = harness()
  try {
    await h.login()
    const failed = { id: 'previous-last', status: 'failed' }
    let older = []
    h.auth.apiFetch = async () => json({ success: true, data: older, totalPages: 2 })
    const app = h.app(); await settle()
    const badge = () => app.ui.tabs.value.find(tab => tab.id === 'mistakes').badge
    const publish = legacy => { app.ui.uploadStatuses.value = { extraction: [], legacy, nextExtraction: 0, nextLegacy: 2 } }
    publish([failed]); await settle()
    assert.equal(badge(), 1)
    older = [failed]
    publish([{ id: 'new', status: 'Queued' }]); await settle()
    assert.equal(badge(), 1)
  } finally { h.stop() }
})

test('the homework tab shows the pending-submission count as its badge', async () => {
  const h = harness()
  try {
    await h.login(); await settle()
    const app = h.app(); await settle()
    const badge = () => app.ui.tabs.value.find(tab => tab.id === 'homework').badge
    assert.equal(badge(), 2, 'login away from the homework page reads the pending count')
    const query = new URL(h.requests.find(url => url.includes('/api/homework?')), 'http://fixture').searchParams
    assert.equal(query.get('status'), '1'); assert.equal(query.get('size'), '1')
    assert.equal(query.get('studentId'), 'fixture-student')

    // On the homework page the badge comes from the mounted page's own list response, so a
    // student change never triggers a second count query.
    app.ui.activeTab.value = 'homework'
    const countQueries = () => h.requests.filter(url => url.includes('/api/homework?') && new URL(url, 'http://fixture').searchParams.get('size') === '1').length
    const before = countQueries()
    h.auth.selectStudent({ id: 'fixture-student-2', name: 'Second', isDefault: false }); await settle()
    assert.equal(countQueries(), before,
      'the mounted homework page does not re-query the badge count on student changes')

    // Sign-out always resets the badge so it never survives into the next session.
    h.auth.logout(); await settle()
    assert.equal(badge(), 0)
  } finally { h.stop() }
})

test('日常 shows its modules above the vocabulary sections and 听课文 hosts the textbook player', async () => {
  const h = harness()
  try {
    await h.login()
    const app = h.app(); await settle()
    app.ui.setTab('daily'); await settle()
    let view = app.render()
    assert.equal(view.named('/PageHead.vue').length, 0)
    assert.match(view.text, /每日学习/); assert.match(view.text, /DAILY/)
    assert.doesNotMatch(view.text, /每天一点|之后还会有每日知识点|数据来自学习记录/)
    assert.equal(view.named('/DailyModules.vue').length, 1)
    assert.equal(view.named('/DailyModules.vue')[0].props.active, 'vocabulary')
    assert.equal(view.named('/VocabularyLearning.vue').length, 1)
    assert.equal(view.named('/TextbookAudio.vue').length, 0)
    assert.match(view.text, /今日/); assert.match(view.text, /学习计划/); assert.match(view.text, /统计/)
    assert.doesNotMatch(view.text, /教材录音/)
    assert.equal(h.unlocks.length, 0)
    app.ui.setDailyModule('listening'); await settle()
    assert.equal(h.unlocks.length, 1, 'opening 听课文 unlocks audio inside the tap')
    view = app.render()
    assert.equal(view.named('/DailyModules.vue')[0].props.active, 'listening')
    assert.equal(view.named('/TextbookAudio.vue').length, 1)
    assert.equal(view.named('/VocabularyLearning.vue').length, 0)
    app.ui.setDailyModule('vocabulary'); await settle()
    view = app.render()
    assert.equal(view.named('/DailyModules.vue')[0].props.active, 'vocabulary')
    assert.equal(view.named('/VocabularyLearning.vue').length, 1)
  } finally { h.stop() }
})

test('错题 makes extraction the only default upload while retaining legacy records', async () => {
  const h = harness()
  try {
    await h.login()
    const app = h.app(); await settle()
    const view = app.render()
    assert.equal(view.named('/UploadZone.vue').length, 0, 'the whole-image uploader must not compete with extraction')
    const workspace = view.named('/MistakeBook.vue')
    assert.equal(workspace.length, 1)
    assert.equal(workspace[0].props['student-id'], 'fixture-student')
    assert.equal(workspace[0].props.fetcher, h.auth.apiFetch)
    const lists = view.named('/RecordList.vue')
    assert.deepEqual(plain(lists.map(list => list.props.category)), ['pending', 'mistake'])
    assert.equal(typeof workspace[0].children.processing, 'function')
    assert.equal(typeof workspace[0].children.archive, 'function')
  } finally { h.stop() }
})

test('upload requested before login lands on extraction without replaying an old upload', async () => {
  const h = harness()
  try {
    const app = h.app()
    app.ui.activeTab.value = 'homework'
    h.auth.showLogin('upload')
    await h.login(); await settle()
    assert.equal(app.ui.activeTab.value, 'mistakes')
    assert.equal(app.render().named('/MistakeBook.vue').length, 1)
    assert.equal(app.render().named('/UploadZone.vue').length, 0)
    assert.equal(h.requests.some(url => url.includes('/api/image/upload')), false)

    h.auth.selectStudent({ id: 'fixture-student-2', name: 'Second', isDefault: false }); await settle()
    assert.equal(app.render().named('/MistakeBook.vue')[0].props['student-id'], 'fixture-student-2')
  } finally { h.stop() }
})

test('logout returns to 错题 and AI tutoring exits back to 错题 by default', async () => {
  const h = harness()
  try {
    await h.login()
    const app = h.app(); await settle()
    assert.equal(app.ui.tabBeforeTutor.value, 'mistakes')
    app.ui.setTab('tutor')
    app.render().named('/AiTutor.vue')[0].props.onExit()
    assert.equal(app.ui.activeTab.value, 'mistakes')

    app.ui.setTab('me'); await settle()
    app.render().named('/ProfilePanel.vue')[0].props.onLogout(); await settle()
    assert.equal(h.auth.isLoggedIn.value, false)
    assert.equal(app.ui.activeTab.value, 'mistakes')
    await h.login(); await settle()
    assert.equal(app.ui.activeTab.value, 'mistakes')

    // An expired session (401) clears the login without the explicit logout handler.
    app.ui.setTab('daily'); await settle()
    h.auth.isLoggedIn.value = false; await settle()
    await h.login(); await settle()
    assert.equal(app.ui.activeTab.value, 'mistakes', 'signing in again after expiry starts on 错题')
  } finally { h.stop() }
})

test('compact 上传记录 list shows one compact empty row, and cards when present', async () => {
  const empties = view => view.named('/EmptyState.vue').map(node => [node.props.title, node.props.compact === '' || node.props.compact === true])
  const h = harness()
  try {
    await h.login()
    const compact = h.records({ category: 'pending', embedded: true, compactEmpty: true })
    compact.ui.isLoading.value = true
    let view = compact.render()
    assert.match(view.text, /正在读取(历史上传|处理进度)/)
    assert.equal(view.named('/SkeletonCard.vue').length, 0)
    compact.ui.isLoading.value = false
    view = compact.render()
    assert.deepEqual(empties(view), [['暂无上传记录', true]], 'one compact row stands in for the cards')
    assert.doesNotMatch(view.text, /共/)
    compact.ui.listError.value = '列表暂不可用，请重试'
    view = compact.render()
    assert.match(view.text, /列表暂不可用，请重试/)
    assert.deepEqual(empties(view), [], 'a failed read is not an empty upload list')
    compact.ui.listError.value = ''

    compact.ui.recordList.value = [{ id: 'fixture-record', status: 'processing', type: 'upload', imageCount: 1 }]
    compact.ui.totalCount.value = 1
    view = compact.render()
    assert.equal(view.named('/UploadRecordCard.vue').length, 1, '上传记录 uses the upload record card')
    assert.equal(view.named('/RecordCard.vue').length, 0)
    assert.deepEqual(empties(view), [])
    assert.doesNotMatch(view.text, /共/, 'the section title carries the count instead of a list row')
    assert.doesNotMatch(view.text, /需要你处理/, 'no attention notice while nothing needs the student')

    compact.ui.recordList.value = [
      { id: 'fixture-processing', status: 'processing', type: 'upload', imageCount: 1 },
      { id: 'fixture-returned', status: 'returned', type: 'upload', imageCount: 2 },
      { id: 'fixture-failed', status: 'failed', type: 'upload', imageCount: 1 },
    ]
    view = compact.render()
    assert.doesNotMatch(view.text, /条需要你处理/)
    assert.equal(view.named('/UploadRecordCard.vue').length, 3)

    const regular = h.records({ category: 'mistake', embedded: true, compactEmpty: false })
    view = regular.render()
    assert.equal(view.named('/EmptyState.vue').length, 1, 'other lists keep their empty state')
    regular.ui.listError.value = '列表暂不可用，请重试'
    view = regular.render()
    assert.equal(view.named('/EmptyState.vue').length, 0, 'a failed read is not an empty list')
    regular.ui.listError.value = ''
    view = regular.render()
    assert.notEqual(empties(view)[0][0], '暂无上传记录')

    const compactArchive = h.records({ category: 'mistake', embedded: true, compactEmpty: true })
    compactArchive.ui.isLoading.value = true
    view = compactArchive.render()
    assert.match(view.text, /正在读取错题/)
    assert.equal(view.named('/EmptyState.vue').length, 0)
    compactArchive.ui.isLoading.value = false
    view = compactArchive.render()
    assert.match(empties(view)[0][0], /还没有收录错题/)
    assert.equal(empties(view)[0][1], true, 'the archive section stays compact while empty')
  } finally { h.stop() }
})

test('the archive reads as loading while its open subjects are still on the way', async () => {
  const h = harness()
  try {
    await h.login()
    let releaseSubjects, failSubjects
    const reads = []
    h.auth.apiFetch = url => {
      reads.push(url)
      if (url.startsWith('/api/student/open-subjects')) return new Promise((resolve, reject) => {
        releaseSubjects = () => resolve(json({ data: [{ subject: 2, subjectName: '数学' }] }))
        failSubjects = () => reject(new TypeError('fixture network failure'))
      })
      return new Promise(() => {})
    }
    const archive = h.records({ category: 'mistake', embedded: true, compactEmpty: true })
    void archive.ui.loadArchive()
    let view = archive.render()
    assert.equal(archive.ui.isLoading.value, true)
    assert.match(view.text, /正在读取错题/)
    assert.doesNotMatch(view.text, /还没有收录错题/, 'no empty archive before the first read')
    assert.match(view.text, /共\s+–\s+条记录/, 'the total is unknown, not zero')
    releaseSubjects(); await settle()
    assert(reads.some(url => url.startsWith('/api/mistake/list')), 'the records follow the subjects')

    const failing = h.records({ category: 'mistake', embedded: true, compactEmpty: true })
    const read = failing.ui.loadArchive()
    failSubjects(); await read
    assert.equal(failing.ui.isLoading.value, false)
    assert.equal(failing.ui.listError.value, '列表暂不可用，请重试', 'a failed subject read offers the retry instead of an empty archive')
    view = failing.render()
    assert.match(view.text, /列表暂不可用，请重试/)
    assert.doesNotMatch(view.text, /还没有收录错题/, 'a failed read is not an empty archive')
    assert.match(view.text, /共\s+–\s+条记录/, 'a failed read leaves the total unknown, not zero')
  } finally { h.stop() }
})

test('the processing list uses the original card for each extraction and preserves distinct legacy IDs', async () => {
  const h = harness()
  try {
    const job = { id: 'shared-id', createdAt: '2026-11-19T10:00:00Z', status: 'Running', sources: Array(30).fill({}) }
    const list = h.records({ category: 'pending', embedded: true, compactEmpty: true, extractionJobs: [job] })
    list.ui.recordList.value = [{ id: job.id, createdAt: '2026-11-18T08:00:00Z', status: 'completed', type: 'upload', imageCount: 1 }]
    const cards = list.render().named('/UploadRecordCard.vue')
    assert.deepEqual(plain(cards.map(card => [card.props.record.type, card.props.record.status, card.props.record.imageCount])), [
      ['extraction', 'processing', 30], ['upload', 'completed', 1],
    ])
    assert.notEqual(cards[0].key, cards[1].key)
  } finally { h.stop() }
})

test('extraction cards lazily preview the first original and fall back to the worksheet icon on failure', async () => {
  const h = harness()
  try {
    await h.login()
    const job = {
      id: '22222222-2222-4222-8222-222222222222', status: 'Succeeded', createdAt: '2026-11-19T10:00:00Z',
      sources: [{ id: '33333333-3333-4333-8333-333333333333' }, { id: '44444444-4444-4444-8444-444444444444' }],
    }
    job.studentId = 'fixture-student'
    job.sources[0].links = { thumbnailUrl: `/api/emenda/extractions/${job.id}/sources/${job.sources[0].id}?studentId=fixture-student&size=thumbnail` }
    const list = h.records({ category: 'pending', extractionJobs: [job] })
    const record = list.render().named('/UploadRecordCard.vue')[0].props.record
    const calls = []
    let response = new Response(new Uint8Array([255, 216, 255]), { headers: { 'Content-Type': 'image/jpeg' } })
    h.auth.apiFetch = async url => { calls.push(url); return response }
    const hasIcon = card => card.render().nodes.some(node => node?.props?.class === 'worksheet-icon')
    const image = card => card.render().nodes.find(node => node?.type === 'img')
    const card = h.card(record)
    assert.equal(calls.length, 0)
    card.ui.imgState.shouldLoad.value = true
    await settle()
    assert.deepEqual(calls, [`/api/emenda/extractions/${job.id}/sources/${job.sources[0].id}?studentId=fixture-student&size=thumbnail`])
    const preview = image(card)
    assert.match(preview.props.src, /^blob:/)
    assert.equal(hasIcon(card), false)
    preview.props.onError({ currentTarget: { src: preview.props.src } })
    assert.equal(hasIcon(card), true)
    assert.equal(image(card), undefined)

    response = new Response(null, { status: 404 })
    const unavailable = h.card(record)
    unavailable.ui.imgState.shouldLoad.value = true
    await settle()
    assert.equal(hasIcon(unavailable), true)
    assert.equal(image(unavailable), undefined)
    const noSource = h.card({ ...record, imageCount: 0, thumbnailUrl: undefined })
    noSource.ui.imgState.shouldLoad.value = true
    assert.equal(hasIcon(noSource), true)
    assert.equal(calls.length, 2)
  } finally { h.stop() }
})

test('an upload waiting for analysis starts only from its 分析 button and cannot open details', async () => {
  const h = harness()
  try {
    const job = { id: 'waiting', studentId: 'fixture-student', createdAt: '2026-11-19T10:00:00Z', status: 'AwaitingStart', sources: [{}, {}] }
    const list = h.records({ category: 'pending', embedded: true, extractionJobs: [job], canStart: true, startingExtractions: ['other'] })
    const [listed] = list.render().named('/UploadRecordCard.vue')
    assert.deepEqual(plain([listed.props.record.status, listed.props.canStart, listed.props.starting]), ['awaitingStart', true, false])
    assert.equal(h.records({ category: 'pending', embedded: true, extractionJobs: [job], canStart: true, startingExtractions: ['other', 'waiting'] })
      .render().named('/UploadRecordCard.vue')[0].props.starting, true)

    const events = []
    const record = listed.props.record
    const view = h.card(record, (name, payload) => events.push([name, payload.id]), { canStart: true }).render()
    assert.match(view.text, /待分析/)
    const root = view.nodes.find(x => String(x?.props?.class).startsWith('upload-card status-awaitingStart'))
    assert.equal(root.props['aria-disabled'], true)
    root.props.onClick()
    const [button] = view.nodes.filter(x => x?.type === 'button')
    assert.equal(collect(button.children).filter(x => typeof x === 'string').join('').trim(), '分析')
    assert.equal(button.props.disabled, undefined)
    button.props.onClick({ stopPropagation: () => {} })
    assert.deepEqual(events, [['start', 'waiting']])

    const busy = h.card(record, () => {}, { canStart: true, starting: true }).render().nodes.find(x => x?.type === 'button')
    assert.equal(busy.props.disabled, true)
    assert.match(collect(busy.children).filter(x => typeof x === 'string').join(''), /正在开始/)
    for (const extra of [{ canStart: false }, { canStart: true, reviewer: true }]) {
      const readOnly = h.card(record, () => {}, extra).render()
      assert.equal(readOnly.nodes.filter(x => x?.type === 'button').length, 0)
      assert.match(readOnly.text, /等待开始分析/)
    }
  } finally { h.stop() }
})

test('upload cards show status, image count, time and the applicable action or return reason', async () => {
  const h = harness()
  try {
    const today = new Date(); today.setHours(10, 24, 0, 0)
    const yesterday = new Date(today); yesterday.setDate(today.getDate() - 1); yesterday.setHours(16, 40)
    const older = new Date(2026, 9, 3, 8, 5)
    const cases = [
      { record: { id: 'q', type: 'extraction', status: 'pending', imageCount: 1, createdAt: today.toISOString() }, status: '等待处理', title: '1 张图片', time: '今天 10:24', activity: '排队中', tone: 'active' },
      { record: { id: 'p', status: 'processing', imageCount: 3, createdAt: today.toISOString() }, status: '系统处理中', title: '3 张图片', time: '今天 10:24', tone: 'active' },
      { record: { id: 'c', status: 'completed', imageCount: 2, createdAt: yesterday.toISOString() }, status: '待老师确认', title: '2 张图片', time: '昨天 16:40', tone: 'waiting' },
      { record: { id: 'a', status: 'recognized', imageCount: 1, createdAt: today.toISOString() }, status: '识别完成', title: '1 张图片', time: '今天 10:24', activity: '去核对', tone: 'ready' },
      { record: { id: 'u', status: 'unknown', imageCount: 1, createdAt: today.toISOString() }, status: '状态待确认', title: '1 张图片', time: '今天 10:24', activity: '查看结果', tone: 'neutral' },
      { record: { id: 'r', status: 'returned', imageCount: 2, returnReason: '第 2 张照片模糊', createdAt: older.toISOString() }, status: '老师已退回', title: '2 张图片', time: '10月3日 08:05', action: '处理', event: 'view-detail', tone: 'returned' },
      { record: { id: 'f', status: 'failed', imageCount: 1, createdAt: older.toISOString() }, status: '处理失败', title: '1 张图片', time: '10月3日 08:05', action: '重新上传照片', event: 'reupload', tone: 'attention' },
    ]
    cases.push({record:{id:'failed-task', type:'extraction', status:'failed', imageCount:2, createdAt:today.toISOString()},
      status:'处理失败', title:'2 张图片', time:'今天 10:24', action:'查看并处理', event:'view-detail', tone:'attention'})
    cases.push({record:{id:'worksheet', type:'extraction', status:'recognized', imageCount:1, createdAt:today.toISOString()},
      status:'识别完成', title:'1 张图片', time:'今天 10:24', activity:'查看结果', tone:'ready'})
    for (const c of cases) {
      const events = []
      const card = h.card(c.record, (name, payload) => events.push([name, payload.id]))
      const view = card.render()
      for (const text of [c.status, c.title, c.time]) assert.match(view.text, new RegExp(text), `${c.record.status}: ${text}`)
      assert.doesNotMatch(view.text, /学科由 AI 识别|需要你处理/)
      const root = view.nodes.find(x => String(x?.props?.class).startsWith('upload-card '))
      assert.match(String(root.props.class), new RegExp(`\\btone-${c.tone}\\b`), `${c.record.status} tone`)
      assert.equal(view.nodes.some(x => x?.props?.class === 'upload-progress'), c.tone === 'active', `${c.record.status}: progress line only while queued or recognizing`)
      assert.equal(view.nodes.find(x => x?.props?.class === 'upload-desc')?.children, c.record.returnReason)
      assert.equal(view.nodes.some(x => x?.props?.class === 'upload-foot'), Boolean(c.action || c.activity))
      const buttons = view.nodes.filter(x => x?.type === 'button')
      if (c.action) {
        assert.equal(buttons.length, 1, `${c.record.status} has one action`)
        assert.match(collect(buttons[0].children).filter(x => typeof x === 'string').join(''), new RegExp(c.action))
        buttons[0].props.onClick({ stopPropagation: () => {} })
        assert.deepEqual(events, [[c.event, c.record.id]])
      } else {
        assert.equal(buttons.length, 0)
        if (c.activity) assert.match(view.text, new RegExp(c.activity))
      }
      assert.equal(view.nodes.some(x => typeof x === 'string' && /删除/.test(x)), false, 'deleting stays in the record detail')
    }
  } finally { h.stop() }
})
