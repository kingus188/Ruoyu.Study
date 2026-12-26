const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..'), portal = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const ts = portal('typescript'), vue = portal('vue'), compiler = portal('@vue/compiler-sfc'), { renderToString } = portal('@vue/server-renderer')
const flush = async () => { for (let i = 0; i < 8; i++) { await new Promise(resolve => setImmediate(resolve)); await vue.nextTick() } }
const response = (data, status = 200) => new Response(JSON.stringify({ success: status === 200, data }), { status })
const deferred = () => { let resolve, reject; const promise = new Promise((r, j) => { resolve = r; reject = j }); return { promise, resolve, reject } }
// Deterministic scheduler for recovery/retry tests: engine timers run against a manually advanced clock.
function fakeClock(start = Date.parse('2034-01-01T00:00:00Z')) {
  let now = start, nextId = 1
  const pending = new Map()
  class Clock extends Date { static now() { return now } }
  return {
    Date: Clock,
    setTimeout(fn, delay = 0) { const id = nextId++; pending.set(id, { fn, at: now + Math.max(0, Number(delay) || 0) }); return id },
    clearTimeout(id) { pending.delete(id) },
    advance(ms) {
      now += ms
      for (;;) {
        const due = [...pending.entries()].filter(([, timer]) => timer.at <= now).sort((a, b) => a[1].at - b[1].at)
        if (!due.length) break
        for (const [id, timer] of due) { if (pending.has(id)) { pending.delete(id); timer.fn() } }
      }
    },
    get now() { return now }, get pending() { return pending.size },
    get delays() { return [...pending.values()].map(timer => timer.at - now) }
  }
}
// Every buffered next recording is fetched through the same-origin content route; tests supply these bytes.
const audioBlob = () => new Blob([new Uint8Array(1024)], { type: 'audio/mpeg' })
const node = (id, audioCount, children = [], name = id) => ({ id, levelName: 'Section', name, path: 'Unit 1 > ' + name, audioCount, children })
const tree = () => [{ id: 'unit-1', levelName: 'Unit', name: 'Unit 1', path: 'Unit 1', audioCount: 0, children: [node('node-a', 2), node('node-b', 1)] }]
const audio = id => ({ id, fileName: id + '.mp3', contentType: 'audio/mpeg', sizeBytes: 1024 })
const content = (nodeId, audioId) => `/api/textbook-audio/nodes/${nodeId}/audio/${audioId}/content?token=synthetic-canary_Token-1`
const playback = (nodeId = 'node-a', audioId = 'audio-1', expiresAt = '2035-01-01T12:00:00Z') => ({ audioId, url: content(nodeId, audioId), expiresAt })
const lists = { 'node-a': [audio('audio-1'), audio('audio-2')], 'node-b': [audio('audio-3')] }
const parts = url => url.split('?')[0].split('/')
// A Unit queue asks every member node for its own recordings; each answer must name the node it was asked for.
const audioList = (url, own = lists) => response({ nodeId: parts(url)[4], items: own[parts(url)[4]] ?? [] })
const basic = url => {
  const p = parts(url)
  if (url.includes('/playback?')) return response(playback(p[4], p[6]))
  if (/\/nodes\/[^/]+\/audio\?/.test(url)) return audioList(url)
  if (url.includes('/structure?')) return response({ documentId: p[4], nodes: tree() })
  return response({ items: [{ id: 'doc-a', title: 'Audio only', subject: '英语', grade: '七年级', audioCount: 3 }, { id: 'doc-b', title: 'Second book', subject: null, grade: null, audioCount: 1 }] })
}

function harness(fetcher = basic, media = {}) {
  const lifecycle = [], requests = [], players = [], writes = [], logs = [], fetches = [], objectUrls = [], revoked = [], blobs = []
  let blobCount = 0
  // The engine only downloads the next recording when fetch and object URLs exist; these record that work.
  const urlApi = media.urlApi ?? (media.fetch ? {
    createObjectURL(blob) { blobs.push(blob); const url = `blob:test-${++blobCount}`; objectUrls.push(url); return url },
    revokeObjectURL(url) { revoked.push(url) }
  } : URL)
  const fetchAudio = media.fetch ? (url, options = {}) => { fetches.push({ url, options }); return media.fetch(url, options) } : undefined
  const clock = media.clock ?? null
  const auth = { isLoggedIn: vue.ref(true), selectedStudent: vue.ref({ id: 'student-a' }), apiFetch: (url, options) => { requests.push({ url, options }); return fetcher(url, options) } }
  class AudioStub {
    constructor() { this.src = ''; this.currentTime = 0; this.duration = 60; this.readyState = 0; this.playbackRate = 1; this.loop = false; this.error = null; this.paused = true; this.playCount = 0; this.pauseCount = 0; this.loadCount = 0; players.push(this) }
    metadata() { this.readyState = 1; this.onloadedmetadata?.() }
    play() {
      this.playCount++; this.paused = false
      return Promise.resolve(media.play ? media.play(this) : undefined).then(value => value, failure => { this.paused = true; throw failure })
    }
    pause() { this.pauseCount++; this.paused = true; this.onpause?.() }
    tick(seconds) { this.currentTime += seconds; this.ontimeupdate?.() }
    removeAttribute(name) { if (name === 'src') this.src = '' }
    load() { this.loadCount++; this.currentTime = 0; this.readyState = 0; this.paused = true }
    fail(code = 2) { this.error = { code }; this.onerror?.() }
  }
  const saved = new Map(Object.entries(media.storage ?? {}))
  const storage = { setItem: (...values) => { writes.push(values); saved.set(values[0], values[1]) }, getItem: key => saved.get(key) ?? null,
    removeItem: key => { writes.push([key, null]); saved.delete(key) } }
  const navigatorStub = media.navigator ?? (fetchAudio ? { connection: { saveData: false } } : null)
  const context = vm.createContext({ exports: {}, Error, Date: media.Date ?? clock?.Date ?? Date,
    setTimeout: clock?.setTimeout ?? setTimeout, clearTimeout: clock?.clearTimeout ?? clearTimeout,
    URL: urlApi, AbortController, Audio: AudioStub, btoa,
    ...(fetchAudio ? { fetch: fetchAudio } : {}),
    ...(navigatorStub ? { navigator: navigatorStub, MediaMetadata: class { constructor(value) { Object.assign(this, value) } } } : {}),
    ...(media.document ? { document: media.document, window: media.window, Event } : {}),
    localStorage: storage, sessionStorage: storage, console: Object.fromEntries(['log', 'error', 'warn'].map(key => [key, (...values) => logs.push(values)])) })
  const ids = {}, idsCode = ts.transpileModule(fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/utils/uuid.ts'), 'utf8'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext(`(function(exports){${idsCode}\n})`, context)(ids)
  const code = ts.transpileModule(fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/composables/useTextbookAudio.ts'), 'utf8'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext(`(function(require,exports){${code}\n})`, context)(name => name === 'vue' ? { ...vue, onUnmounted: fn => lifecycle.push(fn) } : name.endsWith('/utils/uuid') ? ids : { useAuth: () => auth }, context.exports)
  const scope = vue.effectScope(), state = scope.run(() => context.exports.useTextbookAudio())
  return { state, auth, requests, audio: players, writes, saved, logs, module: context.exports, fetches, objectUrls, revoked, blobs, clock,
    // Without autoplay the tests exercise one recording at a time, so continuous playback (and its prefetch) is off.
    async select(id = 'node-a', autoplay = false) { await flush(); if (!autoplay) state.setContinuous(false); await state.selectDocument('doc-a'); await state.selectNode(id, autoplay) },
    dispose() { lifecycle.forEach(fn => fn()); scope.stop() } }
}
async function rendered(h) {
  const source = fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/components/TextbookAudio.vue'), 'utf8')
  const parsed = compiler.parse(source); assert.deepEqual(parsed.errors, [])
  const script = compiler.compileScript(parsed.descriptor, { id: 'textbook-ssr', inlineTemplate: true })
  const code = ts.transpileModule(script.content, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  const context = vm.createContext({ exports: {} })
  vm.runInContext(`(function(require,exports){${code}\n})`, context)(name => name === 'vue' ? vue : { useTextbookAudio: () => h.state, audioTitle: h.module.audioTitle }, context.exports)
  return renderToString(vue.createSSRApp(context.exports.default))
}
const playbacks = h => h.requests.filter(r => r.url.includes('/playback?'))

test('documents, pruned tree and node audio need no plan, keep server order and request links only on click', async () => {
  const h = harness(); await h.select()
  // Selecting any node loads the whole enclosing top-level Unit queue: every audible member, in directory order.
  assert.deepEqual(h.requests.map(r => r.url.split('?')[0]), ['/api/textbook-audio/documents', '/api/textbook-audio/documents/doc-a/structure',
    '/api/textbook-audio/nodes/node-a/audio', '/api/textbook-audio/nodes/node-b/audio'])
  assert.ok(h.requests.every(r => r.url.endsWith('?studentId=student-a') && r.options.cache === 'no-store'))
  assert.equal(h.state.queueNodeId.value, 'unit-1'); assert.equal(h.state.nodeId.value, 'node-a')
  assert.deepEqual(Array.from(h.state.outline.value, row => [row.node.id, row.depth]), [['unit-1', 0], ['node-a', 1], ['node-b', 1]])
  assert.deepEqual(Array.from(h.state.audioNodes.value, n => n.id), ['node-a', 'node-b'])
  assert.deepEqual(Array.from(h.state.tracks.value, t => [t.id, t.nodeId, t.nodePath]), [['audio-1', 'node-a', 'Unit 1 > node-a'],
    ['audio-2', 'node-a', 'Unit 1 > node-a'], ['audio-3', 'node-b', 'Unit 1 > node-b']])
  assert.equal(h.audio.length, 0)
  const html = await rendered(h)
  assert.match(html, /<strong>Audio only<\/strong><small>英语 · 七年级 · 3 条录音<\/small>/); assert.match(html, /role="radio"[^>]*aria-checked="true"[^>]*data-document-id="doc-a"/)
  assert.match(html, /aria-label="播放 audio-1"/); assert.doesNotMatch(html, />audio-1\.mp3</)
  assert.match(html, /<strong>Unit 1<\/strong>(<!--v-if-->)?<\/span>\s*<span class="lesson-count">3 条/); assert.match(html, /node-a<\/span><span class="lesson-count">2</)
  // The queue is the Unit, so each row names the Section its recording belongs to.
  assert.match(html, /<strong>audio-1<\/strong><small>node-a<\/small>/); assert.match(html, /<strong>audio-2<\/strong><small>node-a<\/small>/)
  assert.match(html, /<strong>audio-3<\/strong><small>node-b<\/small>/)
  await h.state.startTrack(h.state.tracks.value[0]); assert.equal(h.audio.length, 1); assert.equal(h.audio[0].playCount, 0)
  assert.equal(h.audio[0].src, content('node-a', 'audio-1')); assert.equal(h.audio[0].crossOrigin, undefined)
  assert.equal(h.state.duration.value, 0); assert.match(await rendered(h), /0:00 \/ --:--/)
  h.audio[0].metadata(); await flush(); assert.equal(h.audio[0].playCount, 1); assert.equal(h.state.playing.value, true); assert.equal(h.state.duration.value, 60)
  assert.equal(h.writes.length, 0); assert.equal(h.logs.length, 0); h.dispose(); assert.equal(h.audio[0].src, '')
})
test('file names show without their extension', () => {
  const { audioTitle } = harness().module
  assert.equal(audioTitle('Unit1 SectionA 1a.mp3'), 'Unit1 SectionA 1a'); assert.equal(audioTitle('a.b.m4a'), 'a.b')
  assert.equal(audioTitle('no-extension'), 'no-extension'); assert.equal(audioTitle('.mp3'), '.mp3')
})
test('real SFC exposes labeled native controls; 听课文 is a live 日常 module and 背单词 keeps three sections', async () => {
  const h = harness(); await h.select(); await h.state.startTrack(h.state.tracks.value[0])
  const html = await rendered(h)
  for (const label of ['当前录音播放器', '课文目录', '课文录音', '播放进度', '速度', '自动连播', '单曲循环', '上一首', '下一首', '停止']) assert.ok(html.includes(label), label)
  assert.match(html, />(播放|暂停)<\/button>/)
  assert.match(html, /type="range"/); assert.match(html, /aria-live="polite"/)
  // The 听课文 module card names the page, so there is no second title; the Unit step's hint explains the loop,
  // the resume and the mid-Unit start in one line, and the player carries no prose.
  assert.doesNotMatch(html, /<h2|选一个单元就会整单元循环连播/)
  assert.match(html, /<h3 class="ip-group-title step-label">选择单元<\/h3><p class="step-hint">整单元循环连播，下次进来接着播；点 Section 从那里开始<\/p>/)
  assert.doesNotMatch(html, /audio-note|锁屏时也会继续播放/)
  const app = fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/App.vue'), 'utf8')
  for (const id of ['tutor', 'mistakes', 'homework', 'daily', 'me']) assert.ok(app.includes(`{ id: '${id}'`))
  assert.equal(app.includes(`{ id: 'records'`), false); assert.equal(app.includes('教材录音'), false); assert.equal(app.includes(`vocabularySection === 'audio'`), false)
  assert.match(app, /<section v-if="dailyModule === 'listening'" class="listening-area" aria-label="听课文">\s*<ListeningCalendar[^>]+\/>\s*<TextbookAudio \/>/)
  const modules = fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/components/DailyModules.vue'), 'utf8')
  assert.match(modules, /id: 'listening', name: '听课文', sub: \['[^']+'(, '[^']+')*\], soon: false/); assert.match(modules, /id: 'knowledge', name: '每日知识点', sub: \[\], soon: true/)
  h.dispose()
})
test('with continuous playback off, pause, seek, speed, loop, resume and ended preserve intent without advancing', async () => {
  const h = harness(); await h.select(); h.state.setContinuous(false); await h.state.startTrack(h.state.tracks.value[0]); const a = h.audio[0]; a.metadata(); await flush()
  h.state.pause(); h.state.seek(23); h.state.setSpeed(1.5); h.state.setLoop(true)
  assert.equal(h.state.playing.value, false); assert.equal(a.currentTime, 23); assert.equal(a.playbackRate, 1.5); assert.equal(a.loop, true)
  await h.state.play(); assert.equal(a.playCount, 2); h.state.setLoop(false); a.onended(); await flush()
  assert.equal(h.state.playing.value, false); assert.equal(h.state.position.value, 60); assert.equal(h.audio.length, 1)
  assert.equal(h.state.selectedTrack.value.id, 'audio-1', 'manual mode does not advance when a recording ends')
  assert.equal(h.state.mediaMessage.value, ''); assert.equal(playbacks(h).length, 1, 'manual mode never prefetches')
  // The whole Unit queue stays navigable; only a queue with one recording disables the directions.
  assert.equal(h.state.canPrevious.value, true); assert.equal(h.state.canNext.value, true)
  await h.state.next(); assert.equal(h.state.selectedTrack.value.id, 'audio-2'); assert.equal(a.src, content('node-a', 'audio-2')); assert.equal(h.audio.length, 1)
  assert.equal(h.state.canNext.value, true)
  await h.state.previous(); assert.equal(h.state.selectedTrack.value.id, 'audio-1'); h.dispose()
})
test('previous/next walk the whole Unit queue with wrap and never cross into another Unit', async () => {
  const nested = [{ ...node('unit-a', 1, [node('node-c', 1)]), levelName: 'Unit', path: 'Unit A' }, { ...node('unit-b', 1), levelName: 'Unit', path: 'Unit B' }]
  const own = { 'unit-a': [audio('audio-a')], 'node-c': [audio('audio-c')], 'unit-b': [audio('audio-b')] }
  const h = harness(url => url.includes('/structure?') ? response({ documentId: 'doc-a', nodes: nested })
    : /\/nodes\/[^/]+\/audio\?/.test(url) ? audioList(url, own) : basic(url))
  await h.select('node-c'); assert.deepEqual(Array.from(h.state.audioNodes.value, n => n.id), ['unit-a', 'node-c', 'unit-b'])
  assert.equal(h.state.queueNodeId.value, 'unit-a')
  assert.deepEqual(Array.from(h.state.tracks.value, t => [t.id, t.nodeId]), [['audio-a', 'unit-a'], ['audio-c', 'node-c']])
  await h.state.startTrack(h.state.tracks.value[1]); assert.equal(h.state.canPrevious.value, true); assert.equal(h.state.canNext.value, true)
  await h.state.next(); assert.equal(h.state.nodeId.value, 'unit-a'); assert.equal(h.state.selectedTrack.value.id, 'audio-a'); assert.equal(h.audio[0].src, content('unit-a', 'audio-a'))
  await h.state.next(); assert.equal(h.state.nodeId.value, 'node-c'); assert.equal(h.state.selectedTrack.value.id, 'audio-c')
  await h.state.previous(); assert.equal(h.state.selectedTrack.value.id, 'audio-a')
  await h.state.previous(); assert.equal(h.state.selectedTrack.value.id, 'audio-c', 'previous wraps from the first recording to the last')
  assert.ok(h.requests.every(r => !r.url.includes('/nodes/unit-b/')), 'navigation never touches another Unit')
  await h.state.selectNode('unit-b', false); assert.deepEqual(Array.from(h.state.tracks.value, t => t.id), ['audio-b'])
  assert.equal(h.state.selectedTrack.value, null); assert.equal(h.state.canPrevious.value, false); assert.equal(h.state.canNext.value, false)
  const before = h.requests.length; await h.state.next(); await h.state.previous(); assert.equal(h.requests.length, before)
  await h.state.startTrack(h.state.tracks.value[0]); assert.equal(h.state.selectedTrack.value.id, 'audio-b'); h.dispose()
})
test('a single-recording Unit loops that recording and disables previous and next', async () => {
  const solo = [{ id: 'unit-solo', levelName: 'Unit', name: 'Unit Solo', path: 'Unit Solo', audioCount: 0, children: [node('node-solo', 1)] }]
  const own = { 'node-solo': [audio('audio-solo')] }
  const h = harness(url => url.includes('/structure?') ? response({ documentId: 'doc-a', nodes: solo })
    : /\/nodes\/[^/]+\/audio\?/.test(url) ? audioList(url, own) : basic(url))
  await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-solo')
  // Continuous playback is on by default: the queue's only recording is also its own wrap target.
  assert.deepEqual(Array.from(h.state.tracks.value, t => t.id), ['audio-solo'])
  assert.equal(h.state.selectedTrack.value.id, 'audio-solo'); const a = h.audio[0]
  a.metadata(); await flush()
  assert.deepEqual(playbacks(h).map(r => parts(r.url)[6]), ['audio-solo', 'audio-solo'], 'the single recording prefetches itself for the endless replay')
  assert.equal(h.state.canPrevious.value, false); assert.equal(h.state.canNext.value, false)
  const html = await rendered(h)
  assert.match(html, /<button[^>]*\bdisabled\b[^>]*>上一首<\/button>/); assert.match(html, /<button[^>]*\bdisabled\b[^>]*>下一首<\/button>/)
  const before = playbacks(h).length; a.onended()
  assert.equal(playbacks(h).length, before, 'the replay uses the prefetched link without another request')
  assert.equal(h.state.selectedTrack.value.id, 'audio-solo')
  await flush(); assert.equal(h.state.playing.value, true); assert.equal(playbacks(h).length, before + 1, 'the following replay is prefetched again')
  assert.equal(h.state.mediaMessage.value, '')
  // Turning continuous playback off stops the loop after the current recording.
  h.state.setContinuous(false); a.onended(); await flush()
  assert.equal(h.state.playing.value, false); assert.equal(h.state.selectedTrack.value.id, 'audio-solo')
  await h.state.next(); await h.state.previous(); assert.equal(h.state.selectedTrack.value.id, 'audio-solo'); h.dispose()
})
test('selecting a Section starts at its own first recording and continuous playback continues across Sections', async () => {
  const h = harness(); await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-b')
  // A Section still loads the whole Unit queue but starts at the Section's own first recording.
  assert.equal(h.state.queueNodeId.value, 'unit-1'); assert.equal(h.state.nodeId.value, 'node-b')
  assert.deepEqual(Array.from(h.state.tracks.value, t => t.id), ['audio-1', 'audio-2', 'audio-3'])
  assert.equal(h.state.selectedTrack.value.id, 'audio-3'); const a = h.audio[0]; assert.equal(a.src, content('node-b', 'audio-3'))
  a.metadata(); await flush(); assert.equal(h.state.playing.value, true)
  // The wrap target, the Unit's first recording, is fetched while the last Section recording still plays.
  assert.deepEqual(playbacks(h).map(r => parts(r.url)[6]), ['audio-3', 'audio-1'])
  const before = playbacks(h).length
  a.onended()
  assert.equal(playbacks(h).length, before, 'the wrap switch uses the prefetched link without another request')
  assert.equal(h.state.selectedTrack.value.id, 'audio-1'); assert.equal(a.src, content('node-a', 'audio-1')); assert.equal(a.playCount, 2)
  assert.equal(h.state.nodeId.value, 'node-a', 'the selected node follows the recording that is playing')
  await flush(); assert.equal(h.state.playing.value, true)
  assert.deepEqual(playbacks(h).map(r => parts(r.url)[6]).slice(2), ['audio-2'], 'the following recording is prefetched for the next switch')
  assert.equal(h.state.mediaMessage.value, '', 'the Unit loop never shows an end-of-textbook message')
  const html = await rendered(h)
  assert.match(html, /class="lesson-node chip selected"[^>]*title="Unit 1 &gt; node-a"/, 'the picker highlights the node of the playing recording')
  assert.match(html, /Unit 1 &gt; node-a/, 'the current-lesson line follows the playing recording')
  h.dispose()
})
test('a recording row continues into the next Unit recording, not just the next row of its Section', async () => {
  const h = harness(); await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-a')
  const a = h.audio[0]; a.metadata(); await flush()
  // The second row of Section A is clicked; the first recording of Section B is the next recording of the Unit.
  await h.state.startTrack(h.state.tracks.value[1]); a.metadata(); await flush()
  assert.equal(h.state.selectedTrack.value.id, 'audio-2'); assert.equal(h.state.nodeId.value, 'node-a')
  a.onended(); await flush()
  assert.equal(h.state.selectedTrack.value.id, 'audio-3'); assert.equal(h.state.nodeId.value, 'node-b'); assert.equal(a.src, content('node-b', 'audio-3'))
  assert.equal(h.state.mediaMessage.value, ''); h.dispose()
})
test('the single-recording loop overrides the Unit advance', async () => {
  const h = harness(url => url.includes('/listening-passes/') ? new Response(null, { status: 204 }) : basic(url))
  await flush(); await h.state.selectDocument('doc-a'); h.state.setLoop(true); await h.state.selectNode('node-a')
  const a = h.audio[0]; a.metadata(); await flush()
  assert.equal(a.loop, true); assert.deepEqual(playbacks(h).map(r => parts(r.url)[6]), ['audio-1'], 'loop mode prefetches no next link')
  a.onended(); await flush()
  assert.equal(h.state.selectedTrack.value.id, 'audio-1'); assert.equal(h.state.playing.value, false, 'the native loop, not the Unit advance, owns the ended event')
  assert.equal(h.state.mediaMessage.value, ''); h.dispose()
})
test('the last Unit recording wraps to the first with the prefetched link and keeps cycling', async () => {
  const h = harness(); await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-a')
  const a = h.audio[0]; a.metadata(); await flush()
  assert.equal(h.state.selectedTrack.value.id, 'audio-1')
  const sequence = ['audio-2', 'audio-3', 'audio-1', 'audio-2', 'audio-3', 'audio-1']
  for (const expected of sequence) {
    const before = playbacks(h).length
    a.onended()
    assert.equal(playbacks(h).length, before, `switching to ${expected} needs no additional link request`)
    assert.equal(h.state.selectedTrack.value.id, expected)
    assert.equal(h.state.mediaMessage.value, '')
    await flush()
  }
  // Section B came after Section A, then the wrap returned to the Unit's first recording and started a second cycle.
  const requested = playbacks(h).map(r => parts(r.url)[6])
  assert.deepEqual([...new Set(requested)].sort(), ['audio-1', 'audio-2', 'audio-3'])
  assert.deepEqual(requested.slice(0, 4), ['audio-1', 'audio-2', 'audio-3', 'audio-1'], 'the wrap target was prefetched before the last recording ended')
  assert.equal(h.state.nodeId.value, 'node-a'); assert.equal(h.state.playing.value, true); h.dispose()
})
test('a Unit queue starts with its own recordings, then each Section in directory order, and loops', async () => {
  const unit = [{ id: 'unit-1', levelName: 'Unit', name: 'Unit 1', path: 'Unit 1', audioCount: 1, children: [node('node-a', 2), node('node-b', 1)] }]
  const own = { ...lists, 'unit-1': [audio('words')] }
  const h = harness(url => url.includes('/structure?') ? response({ documentId: 'doc-a', nodes: unit })
    : /\/nodes\/[^/]+\/audio\?/.test(url) ? audioList(url, own) : basic(url))
  await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('unit-1')
  assert.deepEqual(h.requests.filter(r => /\/nodes\/[^/]+\/audio\?/.test(r.url)).map(r => parts(r.url)[4]), ['unit-1', 'node-a', 'node-b'])
  assert.deepEqual(Array.from(h.state.tracks.value, t => t.id), ['words', 'audio-1', 'audio-2', 'audio-3'])
  assert.deepEqual(Array.from(h.state.outline.value, row => row.total), [4, 2, 1])
  assert.equal(h.state.queueNodeId.value, 'unit-1'); assert.equal(h.state.selectedTrack.value.id, 'words')
  const a = h.audio[0]; a.metadata(); await flush()
  assert.deepEqual(playbacks(h).map(r => parts(r.url)[6]), ['words', 'audio-1'])
  for (const expected of ['audio-1', 'audio-2', 'audio-3', 'words']) {
    const before = playbacks(h).length; a.onended()
    assert.equal(playbacks(h).length, before); assert.equal(h.state.selectedTrack.value.id, expected); await flush()
  }
  assert.equal(h.state.mediaMessage.value, '')
  const html = await rendered(h)
  assert.match(html, /<small>node-a<\/small>/)
  // The Unit's own row belongs to the queue scope itself, so it carries no Section label.
  assert.doesNotMatch(html, /<strong>words<\/strong><small>/)
  h.dispose()
})
test('a tap unlocks one shared element with silence, later tracks reuse it, and a refused unlock can retry', async () => {
  let refuse = true
  const h = harness(basic, { play: audio => audio.src.startsWith('data:audio/wav;base64,') && refuse ? Promise.reject(new Error('synthetic')) : Promise.resolve() })
  await flush(); await h.state.selectDocument('doc-a')
  h.state.unlock(); assert.equal(h.audio.length, 1); assert.match(h.audio[0].src, /^data:audio\/wav;base64,UklGR/); assert.equal(h.audio[0].playCount, 1)
  await flush(); refuse = false; h.state.unlock(); assert.equal(h.audio[0].playCount, 2); await flush(); assert.equal(h.audio[0].pauseCount, 1)
  h.state.unlock(); assert.equal(h.audio[0].playCount, 2)
  await h.state.selectNode('node-a'); assert.equal(h.audio.length, 1); assert.equal(h.audio[0].src, content('node-a', 'audio-1'))
  h.dispose(); assert.equal(h.audio[0].src, '')
})
test('a Unit whose recordings disappeared shows the empty hint without a player or autoplay', async () => {
  const h = harness(url => /\/nodes\/[^/]+\/audio\?/.test(url) ? response({ nodeId: parts(url)[4], items: [] }) : basic(url))
  await h.select('node-a'); assert.equal(h.state.selectedTrack.value, null); assert.equal(h.audio.length, 0)
  assert.equal(await h.state.selectNode('node-a'), true)
  // The queue stays empty and no recording is started; the hint explains it.
  assert.match(await rendered(h), /这篇课文暂无录音/); assert.equal(h.state.canPrevious.value, false); assert.equal(h.state.canNext.value, false)
  h.dispose()
})
test('selecting a Section in a deeper tree loads the whole Unit in depth-first order and starts at that Section', async () => {
  const unit = [{ id: 'unit-1', levelName: 'Unit', name: 'Unit 1', path: 'Unit 1', audioCount: 0, children: [
    node('node-a', 2, [node('node-c', 1)]), node('node-b', 1)] }]
  const own = { 'node-a': [audio('audio-1'), audio('audio-2')], 'node-c': [audio('audio-c')], 'node-b': [audio('audio-b')] }
  const h = harness(url => url.includes('/structure?') ? response({ documentId: 'doc-a', nodes: unit })
    : /\/nodes\/[^/]+\/audio\?/.test(url) ? audioList(url, own) : basic(url))
  await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-c')
  assert.deepEqual(h.requests.filter(r => /\/nodes\/[^/]+\/audio\?/.test(r.url)).map(r => parts(r.url)[4]), ['node-a', 'node-c', 'node-b'],
    'the Unit itself has no audio, so only its audible members are asked')
  assert.deepEqual(Array.from(h.state.tracks.value, t => [t.id, t.nodeId]), [['audio-1', 'node-a'], ['audio-2', 'node-a'], ['audio-c', 'node-c'], ['audio-b', 'node-b']])
  assert.equal(h.state.queueNodeId.value, 'unit-1'); assert.equal(h.state.nodeId.value, 'node-c'); assert.equal(h.state.selectedTrack.value.id, 'audio-c')
  h.audio[0].metadata(); await flush()
  // The recording after node-c in the Unit queue is node-b's, so the queue continues across Sections.
  assert.deepEqual(playbacks(h).map(r => parts(r.url)[6]), ['audio-c', 'audio-b'])
  h.audio[0].onended(); await flush()
  assert.equal(h.state.selectedTrack.value.id, 'audio-b'); assert.equal(h.state.nodeId.value, 'node-b'); h.dispose()
})
test('expired initial links renew at most once and a future link is required before media creation', async () => {
  let count = 0
  const h = harness(url => url.includes('/playback?') ? response(playback('node-a', 'audio-1', ++count === 1 ? '2000-01-01T12:00:00Z' : '2035-01-01T12:00:00+00:00')) : basic(url))
  await h.select(); await h.state.startTrack(h.state.tracks.value[0]); assert.equal(count, 2); assert.equal(h.audio.length, 1)
  h.audio[0].fail(); await flush(); assert.equal(count, 2); assert.equal(h.audio[0].src, ''); assert.match(h.state.mediaMessage.value, /重新点击/); h.dispose()
  const bad = harness(url => url.includes('/playback?') ? response(playback('node-a', 'audio-1', '2000-01-01T12:00:00Z')) : basic(url)); await bad.select()
  await bad.state.startTrack(bad.state.tracks.value[0]); assert.equal(playbacks(bad).length, 2); assert.equal(bad.audio.length, 0); assert.ok(bad.state.mediaMessage.value); bad.dispose()
})
for (const paused of [false, true]) test(`network renewal preserves latest seek, speed, loop and ${paused ? 'paused' : 'playing'} intent`, async () => {
  const pending = deferred(); let links = 0
  const h = harness(url => url.includes('/playback?') && ++links > 1 ? pending.promise : basic(url)); await h.select(); await h.state.startTrack(h.state.tracks.value[0])
  const old = h.audio[0]; old.metadata(); await flush(); old.currentTime = 12; old.ontimeupdate(); old.fail(); await flush()
  assert.equal(old.src, ''); h.state.seek(27); h.state.setSpeed(2); h.state.setLoop(true); if (paused) h.state.pause()
  pending.resolve(response(playback())); await flush(); const fresh = h.audio[0]; assert.equal(h.audio.length, 1); assert.equal(fresh.src, content('node-a', 'audio-1'))
  assert.equal(fresh.currentTime, 0); fresh.metadata(); await flush()
  assert.equal(fresh.currentTime, 27); assert.equal(fresh.playbackRate, 2); assert.equal(fresh.loop, true); assert.equal(fresh.playCount, paused ? 1 : 2)
  fresh.fail(); await flush(); assert.equal(links, 2); assert.match(h.state.mediaMessage.value, /重新点击/); h.dispose()
})
test('stop while renewal is pending cancels it and cannot restore a URL or position', async () => {
  const pending = deferred(); let links = 0
  const h = harness(url => url.includes('/playback?') && ++links > 1 ? pending.promise : basic(url)); await h.select(); await h.state.startTrack(h.state.tracks.value[0]); h.audio[0].metadata(); h.audio[0].fail(); await flush()
  h.state.stop(); pending.resolve(response(playback())); await flush(); assert.equal(h.audio.length, 1); assert.equal(h.state.position.value, 0); assert.equal(h.state.playing.value, false)
  assert.equal(playbacks(h).at(-1).options.signal.aborted, true); h.dispose()
})
test('NotAllowedError is visible and manual retry does not renew or report false success', async () => {
  let denied = true; const rejection = Object.assign(new Error('synthetic'), { name: 'NotAllowedError' })
  const h = harness(basic, { play: () => denied ? Promise.reject(rejection) : Promise.resolve() }); await h.select(); await h.state.startTrack(h.state.tracks.value[0]); h.audio[0].metadata(); await flush()
  assert.equal(h.state.playing.value, false); assert.match(h.state.mediaMessage.value, /点击「播放」开始收听/); assert.equal(h.audio.length, 1)
  denied = false; await h.state.play(); assert.equal(h.state.playing.value, true); assert.equal(h.state.mediaMessage.value, ''); assert.equal(playbacks(h).length, 1); h.dispose()
})
const stagePattern = { documents: /\/documents\?/, structure: /\/structure\?/, audio: /\/nodes\/[^/]+\/audio\?/ }
const emptyData = { documents: { items: [] }, structure: { documentId: 'doc-a', nodes: [] }, audio: { items: [] } }
const emptyText = { documents: /暂无带录音的教材/, structure: /这本教材暂无录音/, audio: /这篇课文暂无录音/ }
for (const stage of ['documents', 'structure', 'audio']) for (const status of [401, 403, 404, 503]) test(`${stage} HTTP ${status} is distinct from an empty successful directory and retry works`, async () => {
  let failed = true
  const reply = (url, fail) => stage === 'audio'
    ? response({ nodeId: parts(url)[4], items: [] }, fail ? status : 200)
    : response(emptyData[stage], fail ? status : 200)
  const h = harness(url => stagePattern[stage].test(url) ? reply(url, failed) : basic(url))
  if (stage === 'documents') await flush(); else await h.select()
  if (stage === 'audio') { assert.equal(h.state.nodeId.value, 'node-a') } else if (stage === 'documents') { assert.equal(h.state.documents.value.length, 0) }
  assert.ok(h.state.error.value); const html = await rendered(h); assert.match(html, /role="alert"/); assert.doesNotMatch(html, emptyText[stage])
  if (status === 404) assert.match(h.state.error.value, /已下架或不存在/)
  failed = false; await h.state.retryCatalog(); assert.equal(h.state.error.value, '')
  if (stage === 'documents') assert.match(await rendered(h), emptyText.documents)
  else { if (stage === 'audio') assert.equal(h.state.nodeId.value, 'node-a'); assert.match(await rendered(h), emptyText[stage]) }
  h.dispose()
})
for (const invalid of [null, { ...playback(), audioId: 'other' }, { ...playback(), url: 'https://media.invalid/tone.mp3?signature=synthetic-canary' },
  { ...playback(), url: content('node-b', 'audio-1') }, { ...playback(), url: content('node-a', 'audio-2') }, { ...playback(), url: content('node-a', 'audio-1') + '&extra=1' },
  { ...playback(), url: '/api/textbook-audio/nodes/node-a/audio/audio-1/content?token=' }, { ...playback(), url: '//evil.invalid' + content('node-a', 'audio-1') },
  { ...playback(), url: 'javascript:alert(1)' }, { ...playback(), url: 42 }, { ...playback(), url: content('node-a', 'audio-1').replace('synthetic', 'x'.repeat(2049)) },
  { ...playback(), expiresAt: '2035-01-01T12:00:00+08:00' }, { ...playback(), expiresAt: '2035-02-30T12:00:00Z' }, { ...playback(), expiresAt: 'invalid' }]) test(`malformed playback ${JSON.stringify(invalid)?.slice(0, 160)} fails without a player or leaked provider data`, async () => {
  const h = harness(url => url.includes('/playback?') ? response(invalid) : basic(url)); await h.select(); await h.state.startTrack(h.state.tracks.value[0])
  assert.equal(h.audio.length, 0); assert.ok(h.state.mediaMessage.value); assert.equal(h.writes.length, 0); assert.equal(h.logs.length, 0); h.dispose()
})
for (const action of ['document', 'node', 'track', 'student', 'logout', 'unmount']) test(`${action} invalidates an in-flight link, late JSON and old media callbacks`, async () => {
  const pending = deferred(); let hold = false
  const h = harness(url => hold && url.includes('/playback?') ? pending.promise : basic(url)); await h.select(); await h.state.startTrack(h.state.tracks.value[0]); const old = h.audio[0]
  const callbacks = [old.onloadedmetadata, old.ontimeupdate, old.ondurationchange, old.onplay, old.onpause, old.onended, old.onerror]; old.metadata(); await flush()
  hold = true; const operation = h.state.startTrack(h.state.tracks.value[0]); await flush(); hold = false
  if (action === 'document') await h.state.selectDocument('doc-a')
  if (action === 'node') await h.state.selectNode('node-b', false)
  if (action === 'track') await h.state.startTrack(h.state.tracks.value[1])
  if (action === 'student') h.auth.selectedStudent.value = { id: 'student-b' }
  if (action === 'logout') h.auth.isLoggedIn.value = false
  if (action === 'unmount') h.dispose()
  await flush(); const before = h.audio.length, selected = h.state.selectedTrack.value?.id ?? null
  pending.resolve({ ok: true, json: async () => ({ success: true, data: playback() }) }); await operation; callbacks.forEach(fn => fn?.()); await flush()
  assert.equal(h.audio.length, before); assert.equal(h.state.selectedTrack.value?.id ?? null, selected)
  if (action === 'track') { assert.equal(old.src, content('node-a', 'audio-2')); assert.equal(h.state.playing.value, false) }
  else { assert.equal(old.src, ''); assert.equal(old.onloadedmetadata, null) }
  assert.ok(h.requests.some(r => r.url.includes('/playback?') && r.options.signal.aborted)); h.dispose()
})
for (const phase of ['documents', 'structure', 'audio']) test(`late ${phase} JSON after a student switch cannot restore the old directory`, async () => {
  const pending = deferred(); let hold = phase === 'documents'
  const h = harness(url => hold && stagePattern[phase].test(url) ? pending.promise : basic(url))
  if (phase !== 'documents') await flush(); hold = true
  const op = phase === 'structure' ? h.state.selectDocument('doc-a') : phase === 'audio' ? (await h.state.selectDocument('doc-a'), h.state.selectNode('node-a')) : Promise.resolve()
  await flush(); hold = false; h.auth.selectedStudent.value = { id: 'student-b' }; await flush()
  pending.resolve(response(phase === 'documents' ? { items: [{ id: 'old', title: 'OLD', subject: null, grade: null, audioCount: 1 }] }
    : phase === 'structure' ? { documentId: 'doc-a', nodes: [node('old', 1)] } : { nodeId: 'node-a', items: [audio('old')] })); await op; await flush()
  assert.equal(h.state.documentId.value, ''); assert.equal(h.state.nodeId.value, ''); assert.equal(h.state.structure.value.length, 0); assert.equal(h.state.tracks.value.length, 0)
  assert.equal(h.state.documents.value[0].id, 'doc-a'); h.dispose()
})
for (const resolution of ['resolve', 'reject']) test(`late media play ${resolution} cannot update a replacement player or override newer pause/resume`, async () => {
  const pending = deferred(); let hold = true
  const h = harness(basic, { play: () => hold ? pending.promise : Promise.resolve() }); await h.select(); await h.state.startTrack(h.state.tracks.value[0]); h.audio[0].metadata(); await flush()
  h.state.pause(); hold = false; await h.state.play(); assert.equal(h.state.playing.value, true)
  if (resolution === 'resolve') pending.resolve(); else pending.reject(new Error('old'))
  await flush(); assert.equal(h.state.playing.value, true); assert.equal(h.state.mediaMessage.value, '')
  await h.state.next(); assert.equal(h.audio[0].src, content('node-a', 'audio-2')); assert.equal(h.state.selectedTrack.value.id, 'audio-2'); h.dispose()
})
test('expiry before resuming renews once, retaining the paused position until new metadata', async () => {
  let now = Date.parse('2034-01-01T00:00:00Z'), links = 0
  class Clock extends Date { static now() { return now } }
  const h = harness(url => url.includes('/playback?') ? response(playback('node-a', 'audio-1', ++links === 1 ? '2035-01-01T00:00:00Z' : '2040-01-01T00:00:00Z')) : basic(url), { Date: Clock })
  await h.select(); await h.state.startTrack(h.state.tracks.value[0]); h.audio[0].metadata(); await flush(); h.state.pause(); h.state.seek(31)
  now = Date.parse('2036-01-01T00:00:00Z'); await h.state.play(); assert.equal(links, 2); assert.equal(h.audio.length, 1); assert.equal(h.audio[0].currentTime, 0); assert.equal(h.state.position.value, 31)
  h.audio[0].metadata(); await flush(); assert.equal(h.audio[0].currentTime, 31); assert.equal(h.audio[0].playCount, 2)
  now = Date.parse('2041-01-01T00:00:00Z'); h.state.pause(); await h.state.play(); assert.equal(links, 2); assert.equal(h.audio[0].src, ''); assert.match(h.state.mediaMessage.value, /已过期/); h.dispose()
})
test('non-network native errors are visible without renewal, and controls clamp invalid values', async () => {
  const h = harness(); await h.select(); await h.state.startTrack(h.state.tracks.value[0]); const a = h.audio[0]; a.metadata(); await flush()
  h.state.seek(-10); assert.equal(a.currentTime, 0); h.state.seek(500); assert.equal(a.currentTime, 60); h.state.seek(NaN); assert.equal(a.currentTime, 60)
  h.state.setSpeed(9); assert.equal(h.state.speed.value, 1); assert.equal(h.state.loop.value, false)
  a.fail(4); await flush(); assert.equal(playbacks(h).length, 1); assert.match(h.state.mediaMessage.value, /格式/); assert.equal(a.src, ''); h.dispose()
})
const doc = { id: 'doc-a', title: 'Audio only', subject: null, grade: null, audioCount: 1 }
for (const [stage, invalid] of [['documents', null], ['documents', { items: [{ ...doc, audioCount: 0 }] }], ['documents', { items: [{ ...doc, title: ' ' }] }], ['documents', { items: [{ ...doc, grade: 7 }] }],
  ['structure', { documentId: 'other', nodes: tree() }], ['structure', { documentId: 'doc-a', nodes: [{ ...node('node-a', 1), children: [{ ...node('node-b', 1), path: '' }] }] }],
  ['structure', { documentId: 'doc-a', nodes: [{ ...node('node-a', 1), audioCount: -1 }] }], ['structure', { documentId: 'doc-a', nodes: [{ ...node('node-a', 1), children: null }] }],
  ['audio', { nodeId: 'node-b', items: [audio('audio-1')] }], ['audio', { nodeId: 'node-a', items: [{ ...audio('audio-1'), sizeBytes: 0 }] }], ['audio', { nodeId: 'node-a', items: [{ ...audio('audio-1'), fileName: '' }] }]])
  test(`malformed ${stage} ${JSON.stringify(invalid)} is never a successful empty directory`, async () => {
    const h = harness(url => stagePattern[stage].test(url) ? response(invalid) : basic(url))
    if (stage === 'documents') await flush(); else await h.select()
    assert.equal(h.state.ready.value, false); assert.ok(h.state.error.value); assert.equal(h.audio.length, 0); assert.doesNotMatch(await rendered(h), /暂无/); h.dispose()
  })
test('a tree deeper than the 50 supported levels is refused', async () => {
  let deep = node('leaf', 1); for (let i = 0; i < 50; i++) deep = node('level-' + i, 0, [deep])
  const h = harness(url => url.includes('/structure?') ? response({ documentId: 'doc-a', nodes: [deep] }) : basic(url)); await flush(); await h.state.selectDocument('doc-a')
  assert.ok(h.state.error.value); assert.equal(h.state.structure.value.length, 0); h.dispose()
})
for (const status of [403, 404, 503]) test(`playback HTTP ${status} stays visible and never starts another track`, async () => {
  const h = harness(url => url.includes('/playback?') ? response(null, status) : basic(url)); await h.select(); await h.state.startTrack(h.state.tracks.value[0])
  assert.equal(h.audio.length, 0); assert.equal(h.state.playing.value, false); assert.equal(h.state.selectedTrack.value.id, 'audio-1'); assert.ok(h.state.mediaMessage.value); assert.equal(playbacks(h).length, 1); h.dispose()
})
test('student switch between fetch and JSON completion rejects the old parsed playback', async () => {
  const parsed = deferred()
  const h = harness(url => url.includes('/playback?') ? { ok: true, json: () => parsed.promise } : basic(url)); await h.select()
  const operation = h.state.startTrack(h.state.tracks.value[0]); await flush(); h.auth.selectedStudent.value = { id: 'student-b' }; await flush()
  parsed.resolve({ success: true, data: playback() }); await operation; assert.equal(h.audio.length, 0); assert.equal(h.state.selectedTrack.value, null); assert.equal(h.state.linkLoading.value, false); h.dispose()
})
test('network renewal captures native progress between timeupdate events', async () => {
  const h = harness(); await h.select(); await h.state.startTrack(h.state.tracks.value[0]); const old = h.audio[0]; old.metadata(); await flush()
  old.currentTime = 18.75; old.fail(); await flush(); assert.equal(h.state.position.value, 18.75)
  h.state.pause(); const fresh = h.audio[0]; assert.equal(h.audio.length, 1); fresh.metadata(); await flush(); assert.equal(fresh.currentTime, 18.75); assert.equal(fresh.playCount, 1)
  fresh.currentTime = 19.25; h.state.pause(); assert.equal(h.state.position.value, 19.25); h.dispose()
})
for (const action of ['node-refresh', 'student-switch', 'copied', 'other-node']) test(`retained old row after ${action} cannot start playback even when the ID is reused`, async () => {
  const h = harness(); await h.select(); let old = h.state.tracks.value[0]
  if (action === 'node-refresh') await h.state.selectNode('node-a', false)
  if (action === 'student-switch') { h.auth.selectedStudent.value = { id: 'student-b' }; await h.select() }
  if (action === 'copied') old = { ...old }
  if (action === 'other-node') old = { ...old, nodeId: 'node-b' }
  old.fileName = 'OLD ROW.mp3'
  const before = h.requests.length; await h.state.startTrack(old)
  assert.equal(h.requests.length, before); assert.equal(h.state.selectedTrack.value, null); assert.equal(h.audio.length, 0)
  await h.state.startTrack(h.state.tracks.value[0]); assert.equal(h.state.selectedTrack.value.id, 'audio-1'); assert.equal(h.audio.length, 1); h.dispose()
})
test('an unknown node cannot be selected; a Unit without its own audio plays its Sections', async () => {
  const h = harness(); await flush(); await h.state.selectDocument('doc-a'); const before = h.requests.length
  assert.equal(await h.state.selectNode('missing'), false)
  assert.equal(h.requests.length, before); assert.equal(h.state.nodeId.value, ''); assert.match(await rendered(h), /请选择一个单元开始收听/)
  assert.equal(await h.state.selectNode('unit-1', false), true); assert.equal(h.state.nodeId.value, 'unit-1')
  assert.deepEqual(Array.from(h.state.tracks.value, t => t.id), ['audio-1', 'audio-2', 'audio-3']); h.dispose()
})

const reports = h => h.requests.filter(r => r.url.includes('/listening-passes/') && JSON.parse(r.options.body).listenedMs > 0).map(r => ({ id: r.url.split('/listening-passes/')[1].split('?')[0], query: r.url.split('?')[1],
  method: r.options.method, keepalive: r.options.keepalive, cache: r.options.cache, ...JSON.parse(r.options.body) }))
const play = async (h, a) => { a.metadata(); await flush() }
const ticks = (a, count, step = 0.25) => { for (let i = 0; i < count; i++) a.tick(step) }
test('listening passes keep the Unit as scope while nodeId names the Section recording that is playing', async () => {
  const h = harness(url => url.includes('/listening-passes/') ? new Response(null, { status: 204 }) : basic(url))
  await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-a')
  const a = h.audio[0]; a.metadata(); await flush()
  a.tick(0.25); await flush()
  let sent = reports(h)
  assert.equal(sent.at(-1).scopeNodeId, 'unit-1'); assert.equal(sent.at(-1).nodeId, 'node-a'); assert.equal(sent.at(-1).audioId, 'audio-1')
  // Walk the Unit queue into the other Section; every pass stays scoped to the Unit it belongs to.
  for (const expected of ['audio-2', 'audio-3', 'audio-1']) {
    a.currentTime = 60; a.paused = true; a.onended(); await flush()
    assert.equal(h.state.selectedTrack.value.id, expected)
    a.currentTime = 0; a.paused = true; a.metadata(); await flush(); a.tick(0.25); await flush()
  }
  const byAudio = new Map(reports(h).map(row => [row.audioId, row]))
  assert.deepEqual(Object.fromEntries([...byAudio].map(([id, row]) => [id, [row.scopeNodeId, row.nodeId]])), {
    'audio-1': ['unit-1', 'node-a'], 'audio-2': ['unit-1', 'node-a'], 'audio-3': ['unit-1', 'node-b'] })
  assert.ok(reports(h).every(row => row.scopeNodeId === 'unit-1' && row.documentId === 'doc-a' && row.query === 'studentId=student-a'))
  assert.equal(new Set(reports(h).map(row => row.visitId)).size, 1); h.dispose()
})
test('listening counts played content at any speed and reports cumulative values for one pass', async () => {
  const unit = [{ id: 'unit-1', levelName: 'Unit', name: 'Unit 1', path: 'Unit 1', audioCount: 0, children: [node('node-a', 2), node('node-b', 1)] }]
  const h = harness(url => url.includes('/listening-passes/') ? new Response(null, { status: 204 }) : url.includes('/structure?') ? response({ documentId: 'doc-a', nodes: unit }) : basic(url))
  await h.select('unit-1'); await h.state.startTrack(h.state.tracks.value[0]); const a = h.audio[0]; a.duration = 120
  assert.equal(reports(h).length, 0)
  await play(h, a); a.tick(0.25); await flush()
  let sent = reports(h)
  assert.equal(sent.length, 1)
  assert.match(sent[0].id, /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/)
  assert.deepEqual({ ...sent[0], id: undefined, visitId: undefined }, { id: undefined, visitId: undefined, query: 'studentId=student-a', method: 'PUT', keepalive: false, cache: 'no-store',
    documentId: 'doc-a', scopeNodeId: 'unit-1', nodeId: 'node-a', audioId: 'audio-1', listenedMs: 250, coveredMs: 250, durationMs: 120000, completed: false })
  h.state.seek(30.25); a.tick(0.25); h.state.pause(); a.tick(1); await flush()
  sent = reports(h); assert.equal(sent.at(-1).listenedMs, 500, 'a forward seek and a paused seek add nothing'); assert.equal(sent.at(-1).coveredMs, 500)
  // At double speed, 0.5 s of audio per tick is 0.25 s actually spent; 30 s spent triggers the next periodic report.
  await h.state.play(); h.state.setSpeed(2); ticks(a, 59, 0.5); await flush()
  assert.equal(reports(h).length, sent.length, 'no report before 30 s of further listening')
  a.tick(0.5); await flush(); sent = reports(h)
  assert.equal(sent.at(-1).listenedMs, 500 + 60 * 500, 'double speed counts the played content')
  a.onended(); await flush(); sent = reports(h)
  assert.equal(sent.at(-1).completed, true); assert.equal(new Set(sent.map(r => r.id)).size, 1); assert.equal(new Set(sent.map(r => r.visitId)).size, 1)
  h.dispose()
})
test('a new recording or a student switch closes the session; leaving reports with keepalive; silence is never reported', async () => {
  const h = harness(url => url.includes('/listening-passes/') ? new Response(null, { status: 204 }) : basic(url))
  await h.select(); await h.state.startTrack(h.state.tracks.value[0]); const a = h.audio[0]
  await play(h, a); h.state.stop(); await flush(); assert.equal(reports(h).length, 0, 'zero registration is not listening progress')
  await h.state.startTrack(h.state.tracks.value[0]); await play(h, a); ticks(a, 4); await flush()
  const first = reports(h).at(-1).id
  await h.state.startTrack(h.state.tracks.value[1]); await flush()
  assert.equal(reports(h).at(-1).id, first, 'switching sends the final value of the previous recording')
  await play(h, a); ticks(a, 4); h.state.pause(); await flush()
  const second = reports(h).at(-1); assert.notEqual(second.id, first); assert.equal(second.audioId, 'audio-2'); assert.equal(second.listenedMs, 1000)
  h.auth.selectedStudent.value = { id: 'student-b' }; await flush()
  assert.equal(reports(h).at(-1).query, 'studentId=student-a', 'the closing report keeps the student it belongs to')
  await h.select(); await h.state.startTrack(h.state.tracks.value[0]); await play(h, a); ticks(a, 4); await flush()
  const third = reports(h).at(-1); assert.equal(third.query, 'studentId=student-b'); assert.notEqual(third.visitId, second.visitId)
  h.dispose(); await flush()
  const last = reports(h).at(-1); assert.equal(last.id, third.id); assert.equal(last.keepalive, true)
})
test('a failed report never interrupts playback and the next report carries the cumulative value', async () => {
  let fail = true
  const h = harness(url => url.includes('/listening-passes/') ? (fail ? Promise.reject(new Error('offline')) : new Response(null, { status: 204 })) : basic(url))
  await h.select(); await h.state.startTrack(h.state.tracks.value[0]); const a = h.audio[0]; await play(h, a)
  a.tick(0.25); await flush(); assert.equal(h.state.playing.value, true); assert.equal(h.state.mediaMessage.value, '')
  fail = false; ticks(a, 3); h.state.pause(); await flush()
  const sent = reports(h); assert.equal(sent.at(-1).listenedMs, 1000); h.dispose()
})

const choiceKey = student => `textbookAudio:lastChoice:${student}`
test('an explicit choice is remembered per student and reopened, playing the remembered lesson', async () => {
  const h = harness(); await flush(); await h.state.selectDocument('doc-a'); h.state.rememberChoice()
  assert.deepEqual(JSON.parse(h.saved.get(choiceKey('student-a'))), { documentId: 'doc-a', nodeId: '' })
  await h.state.selectNode('node-b', false); h.state.rememberChoice()
  assert.deepEqual(JSON.parse(h.saved.get(choiceKey('student-a'))), { documentId: 'doc-a', nodeId: 'node-b' }); h.dispose()
  const back = harness(basic, { storage: { [choiceKey('student-a')]: JSON.stringify({ documentId: 'doc-a', nodeId: 'node-b' }) } }); await flush()
  assert.equal(back.state.documentId.value, 'doc-a'); assert.equal(back.state.nodeId.value, 'node-b')
  assert.equal(back.state.queueNodeId.value, 'unit-1'); assert.equal(back.state.continuous.value, true)
  assert.equal(back.state.selectedTrack.value.id, 'audio-3'); assert.equal(back.audio[0].src, content('node-b', 'audio-3'))
  back.audio[0].metadata(); await flush()
  assert.deepEqual(playbacks(back).map(r => parts(r.url)[6]), ['audio-3', 'audio-1'], 'a resumed Section keeps playing the Unit and wraps at its end')
  back.auth.selectedStudent.value = { id: 'student-b' }; await flush()
  assert.equal(back.state.documentId.value, ''); assert.equal(back.state.selectedTrack.value, null, 'another student has no remembered lesson'); back.dispose()
})
test('a remembered book or lesson that no longer exists is forgotten, and a single book opens by itself', async () => {
  const gone = harness(basic, { storage: { [choiceKey('student-a')]: JSON.stringify({ documentId: 'doc-x', nodeId: 'node-a' }) } }); await flush()
  assert.equal(gone.state.documentId.value, ''); assert.equal(gone.saved.has(choiceKey('student-a')), false); gone.dispose()
  const moved = harness(basic, { storage: { [choiceKey('student-a')]: JSON.stringify({ documentId: 'doc-a', nodeId: 'node-x' }) } }); await flush()
  assert.equal(moved.state.documentId.value, 'doc-a'); assert.equal(moved.state.nodeId.value, '')
  assert.deepEqual(JSON.parse(moved.saved.get(choiceKey('student-a'))), { documentId: 'doc-a', nodeId: '' }); moved.dispose()
  const broken = harness(basic, { storage: { [choiceKey('student-a')]: '{broken' } }); await flush(); assert.equal(broken.state.documentId.value, ''); broken.dispose()
  const single = harness(url => /\/documents\?/.test(url) ? response({ items: [{ id: 'doc-a', title: 'Only', subject: null, grade: null, audioCount: 3 }] }) : basic(url)); await flush()
  assert.equal(single.state.documentId.value, 'doc-a'); assert.equal(single.state.nodeId.value, ''); assert.equal(single.audio.length, 0); single.dispose()
})
test('the next link is prefetched while playing and the ended event switches and plays at once with nothing awaited', async () => {
  const h = harness(); await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-a'); const a = h.audio[0]
  a.metadata(); await flush()
  assert.deepEqual(playbacks(h).map(r => parts(r.url)[6]), ['audio-1', 'audio-2'], 'audio-2 is fetched while audio-1 plays')
  a.onended()
  assert.equal(h.state.selectedTrack.value.id, 'audio-2'); assert.equal(a.src, content('node-a', 'audio-2')); assert.equal(a.playCount, 2, 'play() runs inside the ended event')
  assert.equal(playbacks(h).length, 2, 'no link request for the switch itself')
  await flush(); assert.equal(h.state.playing.value, true); assert.equal(playbacks(h).length, 3, 'the next recording is prefetched for the following switch')
  a.metadata(); await flush(); assert.equal(a.playCount, 2, 'metadata does not start it twice'); h.dispose()
})
test('without a usable prefetched link the ended event falls back to fetching the next link', async () => {
  let links = 0
  const failing = harness(url => url.includes('/playback?') && ++links === 2 ? Promise.reject(new Error('offline')) : basic(url))
  await flush(); await failing.state.selectDocument('doc-a'); await failing.state.selectNode('node-a'); failing.audio[0].metadata(); await flush()
  failing.audio[0].onended(); await flush()
  assert.equal(failing.state.selectedTrack.value.id, 'audio-2')
  // The failed prefetch never stored a link, so the boundary fetches audio-2 in place and then prepares audio-3.
  assert.deepEqual(playbacks(failing).map(r => parts(r.url)[6]), ['audio-1', 'audio-2', 'audio-2', 'audio-3'], 'the failed prefetch falls back to a real link request')
  assert.equal(failing.state.playing.value, true); assert.equal(failing.state.mediaMessage.value, '')
  failing.dispose()
  let now = Date.parse('2034-01-01T00:00:00Z')
  class Clock extends Date { static now() { return now } }
  const stale = harness(url => url.includes('/playback?') ? response(playback(parts(url)[4], parts(url)[6], '2034-01-01T00:00:05Z')) : basic(url), { Date: Clock })
  await flush(); await stale.state.selectDocument('doc-a'); await stale.state.selectNode('node-a'); stale.audio[0].metadata(); await flush()
  assert.equal(playbacks(stale).length, 2); stale.audio[0].onended(); await flush()
  assert.equal(stale.state.selectedTrack.value.id, 'audio-2')
  assert.deepEqual(playbacks(stale).map(r => parts(r.url)[6]), ['audio-1', 'audio-2', 'audio-2', 'audio-3'], 'a link expiring within 10 s is not used and audio-3 is prepared next')
  stale.dispose()
})
test('a prefetched next link is refreshed before it expires and a failed refresh backs off', async () => {
  let now = Date.parse('2034-01-01T00:00:00Z'), fail = false
  class Clock extends Date { static now() { return now } }
  const h = harness(url => {
    if (!url.includes('/playback?')) return basic(url)
    if (fail) return Promise.reject(new Error('offline'))
    const lifetime = parts(url)[6] === 'audio-2' ? 50_000 : 120_000
    return response(playback(parts(url)[4], parts(url)[6], new Date(now + lifetime).toISOString()))
  }, { Date: Clock })
  await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-a'); const a = h.audio[0]
  a.metadata(); await flush()
  assert.deepEqual(playbacks(h).map(r => parts(r.url)[6]), ['audio-1', 'audio-2'])
  a.tick(0.25); await flush()
  assert.equal(playbacks(h).length, 2, 'the retry back-off suppresses an immediate refresh')
  now += 31_000; fail = true
  a.tick(0.25); await flush()
  assert.equal(playbacks(h).length, 3, 'a next link that expires within a minute is refreshed while the recording plays')
  a.tick(0.25); await flush()
  assert.equal(playbacks(h).length, 3, 'a failed refresh is not retried within the back-off window')
  now += 31_000; fail = false
  a.tick(0.25); await flush()
  assert.equal(playbacks(h).length, 4, 'the earlier failure is retried after the back-off')
  const before = playbacks(h).length; a.onended()
  assert.equal(playbacks(h).length, before, 'the switched recording uses the refreshed prefetched link')
  assert.equal(h.state.selectedTrack.value.id, 'audio-2'); h.dispose()
})
test('a failed prefetch refresh keeps the still-usable prefetched link', async () => {
  let now = Date.parse('2034-01-01T00:00:00Z'), fail = false
  class Clock extends Date { static now() { return now } }
  const h = harness(url => {
    if (!url.includes('/playback?')) return basic(url)
    if (fail) return Promise.reject(new Error('offline'))
    const lifetime = parts(url)[6] === 'audio-2' ? 50_000 : 120_000
    return response(playback(parts(url)[4], parts(url)[6], new Date(now + lifetime).toISOString()))
  }, { Date: Clock })
  await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-a'); const a = h.audio[0]
  a.metadata(); await flush()
  assert.deepEqual(playbacks(h).map(r => parts(r.url)[6]), ['audio-1', 'audio-2'])
  now += 31_000; fail = true
  a.tick(0.25); await flush()
  assert.equal(playbacks(h).length, 3, 'the expiring prefetch triggers one refresh attempt')
  // The old link still has 19 s, so the ended switch must use it instead of discarding it with the failed refresh.
  const before = playbacks(h).length; a.onended()
  assert.equal(playbacks(h).length, before, 'a failed refresh does not discard the still-usable link')
  assert.equal(h.state.selectedTrack.value.id, 'audio-2'); h.dispose()
})
// Buffering: the next recording's bytes are downloaded while the current one plays, so the switch itself needs no network.
test('the next recording is downloaded while the current one plays and the ended switch uses its blob URL without network', async () => {
  const h = harness(basic, { fetch: () => new Response(audioBlob(), { status: 200 }) })
  await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-a')
  const a = h.audio[0]; a.metadata(); await flush()
  // The next link, then its bytes, are fetched while audio-1 still plays.
  assert.deepEqual(playbacks(h).map(r => parts(r.url)[6]), ['audio-1', 'audio-2'])
  assert.equal(h.fetches.length, 1); assert.equal(h.fetches[0].url, content('node-a', 'audio-2'))
  assert.deepEqual([h.fetches[0].options.credentials, h.fetches[0].options.cache, h.fetches[0].options.redirect], ['omit', 'no-store', 'error'])
  assert.equal(h.fetches[0].options.signal.aborted, false)
  assert.deepEqual(h.objectUrls, ['blob:test-1']); assert.equal(h.blobs[0].size, 1024)
  const beforeLinks = playbacks(h).length, beforeFetches = h.fetches.length, beforeLoads = a.loadCount
  a.onended()
  // The switch is synchronous, hands the element the downloaded object URL and never tears it down.
  assert.equal(h.state.selectedTrack.value.id, 'audio-2'); assert.equal(a.src, 'blob:test-1')
  assert.equal(playbacks(h).length, beforeLinks, 'the switch requests no playback link')
  assert.equal(h.fetches.length, beforeFetches, 'the switch requests no audio bytes')
  assert.equal(a.loadCount, beforeLoads, 'the element is not torn down and loaded again')
  assert.equal(a.pauseCount, 0, 'the element is never paused at the recording boundary')
  assert.equal(h.state.playing.value, true); assert.deepEqual(h.revoked, [], 'the blob now playing is not revoked')
  await flush()
  // audio-3 is prepared while audio-2 plays; audio-2's blob only becomes garbage after the next switch.
  assert.deepEqual(playbacks(h).map(r => parts(r.url)[6]), ['audio-1', 'audio-2', 'audio-3'])
  assert.deepEqual(h.fetches.map(row => parts(row.url)[6]), ['audio-2', 'audio-3'])
  assert.deepEqual(h.objectUrls, ['blob:test-1', 'blob:test-2'])
  a.onended(); await flush()
  assert.equal(h.state.selectedTrack.value.id, 'audio-3'); assert.equal(a.src, 'blob:test-2')
  assert.deepEqual(h.revoked, ['blob:test-1'], 'the previous recording blob is revoked after the switch')
  h.dispose()
})
test('a recording is streamed instead of buffered when it is too large or save data is requested', async () => {
  const oversized = { 'node-a': [audio('audio-1'), { ...audio('audio-2'), sizeBytes: 12 * 1024 * 1024 + 1 }], 'node-b': [audio('audio-3')] }
  const big = harness(url => url.includes('/structure?') ? response({ documentId: 'doc-a', nodes: tree() })
    : /\/nodes\/[^/]+\/audio\?/.test(url) ? audioList(url, oversized) : basic(url), { fetch: () => new Response(audioBlob(), { status: 200 }) })
  await flush(); await big.state.selectDocument('doc-a'); await big.state.selectNode('node-a')
  const bigAudio = big.audio[0]; bigAudio.metadata(); await flush()
  assert.equal(big.fetches.length, 0, 'oversized recordings are not downloaded into page memory')
  bigAudio.onended()
  assert.equal(big.state.selectedTrack.value.id, 'audio-2'); assert.equal(bigAudio.src, content('node-a', 'audio-2'))
  big.dispose()
  const saveData = harness(basic, { fetch: () => new Response(audioBlob(), { status: 200 }), navigator: { connection: { saveData: true } } })
  await flush(); await saveData.state.selectDocument('doc-a'); await saveData.state.selectNode('node-a')
  const slimAudio = saveData.audio[0]; slimAudio.metadata(); await flush()
  assert.equal(saveData.fetches.length, 0, 'save-data connections skip the download')
  slimAudio.onended()
  assert.equal(saveData.state.selectedTrack.value.id, 'audio-2'); assert.equal(slimAudio.src, content('node-a', 'audio-2'))
  saveData.dispose()
})
test('a failed buffer download still advances to the streamed link without tearing the element down', async () => {
  const h = harness(basic, { fetch: () => Promise.reject(new Error('offline')) })
  await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-a')
  const a = h.audio[0]; a.metadata(); await flush()
  assert.equal(h.fetches.length, 1); assert.deepEqual(h.objectUrls, [])
  const beforeLinks = playbacks(h).length, beforeFetches = h.fetches.length, beforeLoads = a.loadCount
  a.onended()
  assert.equal(h.state.selectedTrack.value.id, 'audio-2'); assert.equal(a.src, content('node-a', 'audio-2'))
  assert.equal(playbacks(h).length, beforeLinks, 'the prefetched link is used instead of refetching it')
  assert.equal(h.fetches.length, beforeFetches, 'no byte request happens at the switch')
  assert.equal(a.loadCount, beforeLoads); assert.equal(a.pauseCount, 0)
  assert.equal(h.state.playing.value, true); assert.equal(h.state.mediaMessage.value, '')
  h.dispose()
})
test('an automatic switch waits for an in-flight next link before falling back', async () => {
  const clock = fakeClock(), link = deferred(); let audio2Links = 0
  const h = harness(url => {
    if (url.includes('/playback?') && parts(url)[6] === 'audio-2' && ++audio2Links === 1) return link.promise
    return basic(url)
  }, { clock })
  await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-a')
  const a = h.audio[0]; a.metadata(); await flush()
  // The prefetch for audio-2 is still waiting for its playback link when audio-1 ends.
  assert.equal(audio2Links, 1); assert.equal(clock.pending, 1)
  a.onended(); await flush()
  assert.equal(h.state.selectedTrack.value.id, 'audio-1', 'the boundary waits for the in-flight prefetch instead of tearing the element down')
  assert.equal(a.src, content('node-a', 'audio-1'))
  assert.equal(clock.pending, 2, 'the wait polls until the prefetch settles')
  link.resolve(response(playback('node-a', 'audio-2'))); await flush()
  clock.advance(100); await flush()
  assert.equal(h.state.selectedTrack.value.id, 'audio-2'); assert.equal(a.src, content('node-a', 'audio-2'))
  assert.equal(playbacks(h).filter(row => parts(row.url)[6] === 'audio-2').length, 1, 'the boundary did not fetch the link a second time')
  assert.equal(a.loadCount, 1); assert.equal(a.pauseCount, 0); assert.equal(h.state.playing.value, true)
  h.dispose()
})
test('an automatic switch waits for an in-flight byte download and uses the buffered recording', async () => {
  const clock = fakeClock(), body = deferred(); let fetches = 0
  const h = harness(basic, { clock, fetch: () => ++fetches === 1 ? body.promise : new Response(audioBlob(), { status: 200 }) })
  await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-a')
  const a = h.audio[0]; a.metadata(); await flush()
  // The audio-2 link is prepared while its bytes are still downloading.
  assert.deepEqual(playbacks(h).map(r => parts(r.url)[6]), ['audio-1', 'audio-2'])
  assert.equal(h.fetches.length, 1); assert.equal(h.fetches[0].url, content('node-a', 'audio-2'))
  a.onended(); await flush()
  assert.equal(h.state.selectedTrack.value.id, 'audio-1', 'a link alone does not end the wait when its audio is still downloading')
  assert.equal(a.src, content('node-a', 'audio-1'))
  body.resolve(new Response(audioBlob(), { status: 200 })); await flush()
  clock.advance(100); await flush()
  assert.equal(h.state.selectedTrack.value.id, 'audio-2'); assert.equal(a.src, 'blob:test-1')
  assert.equal(h.fetches.filter(row => parts(row.url)[6] === 'audio-2').length, 1, 'the buffered switch needs no second byte request')
  assert.equal(playbacks(h).filter(row => parts(row.url)[6] === 'audio-2').length, 1, 'the buffered switch needs no playback link')
  assert.equal(a.loadCount, 1); assert.equal(a.pauseCount, 0); assert.equal(h.state.playing.value, true)
  h.dispose()
})
test('an automatic switch keeps Media Session playing and publishes the next metadata before it', async () => {
  const states = []
  const mediaSession = { metadata: null, _state: 'none', setActionHandler() {},
    get playbackState() { return this._state }, set playbackState(value) { this._state = value; states.push(value) } }
  const h = harness(basic, { navigator: { mediaSession } })
  await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-a'); const a = h.audio[0]; a.metadata(); await flush()
  assert.equal(mediaSession.playbackState, 'playing'); assert.equal(mediaSession.metadata.title, 'audio-1')
  const before = states.length
  a.onended()
  assert.equal(mediaSession.metadata.title, 'audio-2', 'the next metadata is set before the switch')
  assert.equal(mediaSession.playbackState, 'playing', 'the notification never pauses at the recording boundary')
  await flush()
  assert.ok(!states.slice(before).includes('paused'), `no paused state between tracks: ${states.slice(before)}`)
  assert.equal(mediaSession.playbackState, 'playing')
  // An explicit pause is the student's intent, so the notification does pause.
  h.state.pause(); await flush()
  assert.equal(mediaSession.playbackState, 'paused'); assert.equal(states.at(-1), 'paused')
  h.dispose()
})
test('Media Session position state follows playback, throttled to about a second', async () => {
  const clock = fakeClock(), states = []
  const mediaSession = { metadata: null, playbackState: 'none', setActionHandler() {}, setPositionState(state) { states.push(state) } }
  const h = harness(basic, { navigator: { mediaSession }, clock })
  await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-a'); const a = h.audio[0]; a.metadata(); await flush()
  assert.deepEqual({ ...states.at(-1) }, { duration: 60, playbackRate: 1, position: 0 })
  const sent = states.length
  a.tick(0.5); await flush()
  assert.equal(states.length, sent, 'position updates are throttled')
  clock.advance(1_000); a.tick(0.5); await flush()
  assert.deepEqual({ ...states.at(-1) }, { duration: 60, playbackRate: 1, position: 1 })
  h.dispose()
})
test('a failed boundary link fetch is retried in place until the next recording starts', async () => {
  const clock = fakeClock(); let audio2Links = 0
  const h = harness(url => {
    if (url.includes('/playback?')) {
      const id = parts(url)[6]
      if (id === 'audio-2' && ++audio2Links <= 3) return Promise.reject(new Error('offline'))
    }
    return basic(url)
  }, { clock })
  await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-a')
  const a = h.audio[0]; a.metadata(); await flush()
  assert.equal(audio2Links, 1, 'the prefetch already failed once')
  a.onended(); await flush()
  assert.equal(a.src, content('node-a', 'audio-1'), 'the first retry does not clear the playing source')
  assert.equal(a.loadCount, 1, 'the element is not released while the boundary link is retried')
  clock.advance(1_000); await flush()
  assert.equal(a.src, content('node-a', 'audio-1'), 'the second retry still keeps the element alive')
  assert.equal(audio2Links, 3)
  clock.advance(3_000); await flush()
  assert.equal(h.state.selectedTrack.value.id, 'audio-2'); assert.equal(audio2Links, 4, 'the third attempt succeeds')
  assert.equal(a.src, content('node-a', 'audio-2'))
  assert.equal(a.loadCount, 1); assert.equal(a.pauseCount, 0)
  assert.equal(h.state.playing.value, true); assert.equal(h.state.mediaMessage.value, '')
  h.dispose()
})
test('an unreachable boundary link gives up honestly without tearing the element down', async () => {
  const clock = fakeClock(); let audio2Links = 0
  const h = harness(url => {
    if (url.includes('/playback?')) { const id = parts(url)[6]; if (id === 'audio-2') { audio2Links++; return Promise.reject(new Error('offline')) } }
    return basic(url)
  }, { clock })
  await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-a')
  const a = h.audio[0]; a.metadata(); await flush()
  a.onended(); await flush()
  for (const delay of [1_000, 3_000, 8_000, 15_000]) { clock.advance(delay); await flush() }
  assert.equal(audio2Links, 6, 'the prefetch plus five boundary attempts are all tried')
  assert.equal(a.src, content('node-a', 'audio-1'), 'the old recording is never torn down while retrying')
  assert.equal(a.loadCount, 1); assert.equal(a.pauseCount, 0)
  assert.equal(h.state.playing.value, false); assert.match(h.state.mediaMessage.value, /网络中断/)
  h.dispose()
})
test('an unexpected pause is retried while the playing intent holds, and an explicit pause cancels it', async () => {
  const clock = fakeClock()
  const h = harness(basic, { clock }); await h.select(); await h.state.startTrack(h.state.tracks.value[0])
  const a = h.audio[0]; a.metadata(); await flush()
  assert.equal(a.playCount, 1); assert.equal(h.state.playing.value, true)
  // An interruption (not the student) pauses the element: the intent survives and a resume is scheduled.
  a.pause(); await flush()
  assert.equal(h.state.playing.value, false); assert.equal(clock.pending, 1)
  assert.equal(clock.delays[0], 1_000, 'the first recovery attempt is scheduled quickly')
  clock.advance(clock.delays[0]); await flush()
  assert.equal(a.playCount, 2, 'the scheduled resume plays the recording again'); assert.equal(a.paused, false)
  // A later interruption is recovered too; the back-off grows with the retry count.
  a.pause(); await flush()
  assert.equal(clock.pending, 1); assert.ok(clock.delays[0] >= 1_000)
  clock.advance(clock.delays[0]); await flush()
  assert.equal(a.playCount, 3, 'a later interruption is retried as well')
  // A student pause is intent, not an interruption: recovery stops.
  a.pause(); await flush(); h.state.pause()
  const plays = a.playCount; clock.advance(30_000); await flush()
  assert.equal(a.playCount, plays, 'an explicit pause cancels the recovery attempts')
  h.dispose()
})
test('an explicit choice during an in-flight boundary retry wins over the automatic switch', async () => {
  const clock = fakeClock(); let audio2Links = 0
  const h = harness(url => url.includes('/playback?') && parts(url)[6] === 'audio-2'
    ? (audio2Links++, Promise.reject(new Error('offline'))) : basic(url), { clock })
  await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-a')
  const a = h.audio[0]; a.metadata(); await flush()
  // Both the prefetch and the first boundary attempt for audio-2 fail; the retry loop is now sleeping.
  assert.equal(audio2Links, 1)
  a.onended(); await flush()
  assert.equal(audio2Links, 2); assert.equal(h.state.selectedTrack.value.id, 'audio-1')
  // The student explicitly chooses another recording while that automatic retry is still in flight.
  await h.state.startTrack(h.state.tracks.value[2])
  h.audio[0].metadata(); await flush()
  assert.equal(h.state.selectedTrack.value.id, 'audio-3')
  assert.equal(h.audio[0].src, content('node-b', 'audio-3'))
  assert.equal(h.state.playing.value, true)
  assert.equal(audio2Links, 2, 'the stale automatic transition never issues another request')
  clock.advance(30_000); await flush()
  assert.equal(h.state.selectedTrack.value.id, 'audio-3', 'the stale automatic transition cannot hijack the explicit choice')
  assert.equal(h.audio[0].src, content('node-b', 'audio-3'))
  h.dispose()
})
test('a stale boundary retry cannot override an explicit stop and replay of the same recording', async () => {
  const clock = fakeClock(); let audio2Links = 0
  const h = harness(url => url.includes('/playback?') && parts(url)[6] === 'audio-2'
    ? (audio2Links++, Promise.reject(new Error('offline'))) : basic(url), { clock })
  await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-a')
  const a = h.audio[0]; a.metadata(); await flush()
  a.onended(); await flush()
  assert.equal(audio2Links, 2, 'the prefetch and the first boundary attempt both failed')
  // The student stops and presses play again on the same recording while the retry is in flight.
  h.state.stop(); await h.state.play()
  a.metadata(); await flush()
  assert.equal(h.state.selectedTrack.value.id, 'audio-1'); assert.equal(h.state.playing.value, true)
  const afterRestart = audio2Links
  clock.advance(30_000); await flush()
  assert.equal(h.state.selectedTrack.value.id, 'audio-1', 'the stale retry must not switch to the automatic next recording')
  assert.equal(h.state.playing.value, true); assert.equal(audio2Links, afterRestart)
  h.dispose()
})
test('resume retries exhausted report a paused Media Session and a later foreground event recovers', async () => {
  const clock = fakeClock(), states = [], handlers = new Map()
  const mediaSession = { metadata: null, _state: 'none', setActionHandler() {},
    get playbackState() { return this._state }, set playbackState(value) { this._state = value; states.push(value) } }
  const document = { visibilityState: 'visible', addEventListener: (event, fn) => handlers.set(event, fn), removeEventListener: event => handlers.delete(event) }
  const window = { addEventListener: (event, fn) => handlers.set(event, fn), removeEventListener: event => handlers.delete(event), dispatchEvent() {} }
  let failing = false
  const h = harness(basic, { clock, navigator: { mediaSession }, document, window, play: () => failing ? Promise.reject(new Error('interrupted')) : undefined })
  await h.select(); await h.state.startTrack(h.state.tracks.value[0]); const a = h.audio[0]; a.metadata(); await flush()
  assert.equal(mediaSession.playbackState, 'playing')
  // An interruption pauses the element; all three recovery attempts are refused.
  failing = true
  a.pause(); await flush()
  for (const delay of [1_000, 3_000, 8_000]) { clock.advance(delay); await flush() }
  assert.equal(h.state.playing.value, false)
  assert.equal(mediaSession.playbackState, 'paused', 'an exhausted recovery must not claim to be playing')
  // A later foreground event retries and, once the interruption clears, playback and the media session recover.
  failing = false
  handlers.get('pageshow')(); await flush()
  assert.equal(a.paused, false); assert.equal(mediaSession.playbackState, 'playing')
  h.dispose()
})
test('pageshow, visibility-visible and Page Lifecycle resume re-play an interrupted recording', async () => {
  const clock = fakeClock(), handlers = new Map()
  const document = { visibilityState: 'hidden', addEventListener: (event, fn) => handlers.set(event, fn), removeEventListener: event => handlers.delete(event) }
  const window = { addEventListener: (event, fn) => handlers.set(event, fn), removeEventListener: event => handlers.delete(event), dispatchEvent() {} }
  const h = harness(basic, { clock, document, window }); await h.select(); await h.state.startTrack(h.state.tracks.value[0])
  const a = h.audio[0]; a.metadata(); await flush()
  assert.equal(a.playCount, 1)
  // A frozen page can leave the element paused without a user pause; each foreground signal re-aligns it.
  a.paused = true; handlers.get('pageshow')(); await flush()
  assert.equal(a.playCount, 2); assert.equal(a.paused, false)
  a.paused = true; document.visibilityState = 'visible'; handlers.get('visibilitychange')(); await flush()
  assert.equal(a.playCount, 3)
  a.paused = true; handlers.get('resume')(); await flush()
  assert.equal(a.playCount, 4)
  h.dispose()
})
test('buffered object URLs are revoked on stop, node change, student switch and unmount', async () => {
  const fetch = () => new Response(audioBlob(), { status: 200 })
  const opened = async () => {
    const h = harness(basic, { fetch }); await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-a')
    h.audio[0].metadata(); await flush()
    assert.deepEqual(h.objectUrls, ['blob:test-1']); return h
  }
  const stopped = await opened(); stopped.state.stop(); assert.deepEqual(stopped.revoked, ['blob:test-1']); stopped.dispose()
  const changed = await opened(); await changed.state.selectNode('node-b', false); assert.deepEqual(changed.revoked, ['blob:test-1']); changed.dispose()
  const switched = await opened(); switched.auth.selectedStudent.value = { id: 'student-b' }; await flush()
  assert.deepEqual(switched.revoked, ['blob:test-1']); switched.dispose()
  const unmounted = await opened(); unmounted.dispose(); assert.deepEqual(unmounted.revoked, ['blob:test-1'])
  // Stop releases both the blob being played and the one prepared for the next recording.
  const playing = await opened(); playing.audio[0].onended(); await flush()
  assert.equal(playing.audio[0].src, 'blob:test-1'); assert.deepEqual(playing.objectUrls, ['blob:test-1', 'blob:test-2'])
  playing.state.stop(); assert.deepEqual([...playing.revoked].sort(), ['blob:test-1', 'blob:test-2'])
  playing.dispose()
})
test('a single-recording Unit loops itself through buffered audio', async () => {
  const solo = [{ id: 'unit-solo', levelName: 'Unit', name: 'Unit Solo', path: 'Unit Solo', audioCount: 0, children: [node('node-solo', 1)] }]
  const own = { 'node-solo': [audio('audio-solo')] }
  const h = harness(url => url.includes('/structure?') ? response({ documentId: 'doc-a', nodes: solo })
    : /\/nodes\/[^/]+\/audio\?/.test(url) ? audioList(url, own) : basic(url), { fetch: () => new Response(audioBlob(), { status: 200 }) })
  await flush(); await h.state.selectDocument('doc-a'); await h.state.selectNode('node-solo')
  const a = h.audio[0]; a.metadata(); await flush()
  assert.deepEqual(playbacks(h).map(r => parts(r.url)[6]), ['audio-solo', 'audio-solo'], 'the recording prefetches itself for the endless replay')
  assert.deepEqual(h.objectUrls, ['blob:test-1'])
  const beforeLinks = playbacks(h).length, beforeFetches = h.fetches.length
  a.onended()
  assert.equal(h.state.selectedTrack.value.id, 'audio-solo'); assert.equal(a.src, 'blob:test-1')
  assert.equal(playbacks(h).length, beforeLinks); assert.equal(h.fetches.length, beforeFetches)
  assert.equal(h.state.playing.value, true); assert.equal(h.state.mediaMessage.value, '')
  await flush()
  assert.equal(playbacks(h).length, beforeLinks + 1, 'the replay is prepared again while it plays')
  assert.deepEqual(h.objectUrls, ['blob:test-1', 'blob:test-2'])
  a.onended(); await flush()
  assert.equal(a.src, 'blob:test-2'); assert.deepEqual(h.revoked, ['blob:test-1'])
  h.dispose()
})
test('lock-screen controls show the recording and drive the player; leaving clears them', async () => {
  const handlers = new Map(), mediaSession = { metadata: null, playbackState: 'none', setActionHandler: (action, handler) => { if (action === 'seekto' && handler === undefined) throw new Error('unsupported'); handlers.set(action, handler) } }
  const h = harness(basic, { navigator: { mediaSession } })
  assert.deepEqual([...handlers.keys()], ['play', 'pause', 'previoustrack', 'nexttrack', 'seekto'])
  await h.select(); await h.state.startTrack(h.state.tracks.value[0]); const a = h.audio[0]; a.metadata(); await flush()
  assert.deepEqual({ ...mediaSession.metadata }, { title: 'audio-1', artist: 'Unit 1 > node-a', album: 'Audio only' }); assert.equal(mediaSession.playbackState, 'playing')
  handlers.get('pause')(); await flush(); assert.equal(h.state.playing.value, false); assert.equal(mediaSession.playbackState, 'paused')
  handlers.get('seekto')({ seekTime: 12 }); assert.equal(a.currentTime, 12)
  handlers.get('nexttrack')(); await flush(); assert.equal(h.state.selectedTrack.value.id, 'audio-2')
  handlers.get('previoustrack')(); await flush(); assert.equal(h.state.selectedTrack.value.id, 'audio-1')
  handlers.get('previoustrack')(); await flush(); assert.equal(h.state.selectedTrack.value.id, 'audio-3', 'lock-screen previous wraps to the last Unit recording')
  handlers.get('nexttrack')(); await flush(); assert.equal(h.state.selectedTrack.value.id, 'audio-1', 'lock-screen next wraps to the first Unit recording')
  h.dispose(); assert.ok([...handlers.values()].every(handler => handler === null)); assert.equal(mediaSession.metadata, null)
})
test('the exported unlock prepares the shared element before the player mounts', async () => {
  const h = harness(); h.module.unlockTextbookAudio()
  assert.equal(h.audio.length, 1); assert.match(h.audio[0].src, /^data:audio\/wav;base64,/); assert.equal(h.state.unlock, h.module.unlockTextbookAudio)
  await h.select(); await h.state.startTrack(h.state.tracks.value[0]); assert.equal(h.audio.length, 1); assert.equal(h.audio[0].src, content('node-a', 'audio-1')); h.dispose()
})

test('each native loop is a separate pass and a short second loop cannot borrow the first completion', async () => {
  const h = harness(url => url.includes('/listening-passes/') ? new Response(null, { status: 204 }) : basic(url))
  await h.select(); await h.state.startTrack(h.state.tracks.value[0]); const a = h.audio[0]; a.duration = 30
  await play(h, a); h.state.setLoop(true); ticks(a, 30, 1); await flush()
  a.currentTime = 0; a.ontimeupdate(); await flush(); ticks(a, 10, 1); h.state.pause(); await flush()
  const sent = reports(h), ids = [...new Set(sent.map(r => r.id))]
  assert.equal(ids.length, 2)
  const first = sent.filter(r => r.id === ids[0]).at(-1), second = sent.filter(r => r.id === ids[1]).at(-1)
  assert.equal(first.listenedMs, 30000); assert.equal(first.completed, true)
  assert.equal(second.listenedMs, 10000); assert.equal(second.completed, false); h.dispose()
})
test('short recording coverage excludes skipped content and includes the final native ended interval', async () => {
  for (const skip of [false, true]) {
    const h = harness(url => url.includes('/listening-passes/') ? new Response(null, { status: 204 }) : basic(url))
    await h.select(); await h.state.startTrack(h.state.tracks.value[0]); const a = h.audio[0]; a.duration = 10
    await play(h, a)
    if (skip) h.state.seek(9); else ticks(a, 9, 1)
    a.currentTime = 10; a.paused = true; a.onended(); await flush()
    const last = reports(h).at(-1)
    assert.equal(last.completed, true); assert.equal(last.coveredMs, skip ? 1000 : 10000)
    assert.equal(last.listenedMs, skip ? 1000 : 10000); h.dispose()
  }
})

test('a decoder duration adjustment on resume keeps the registered pass duration immutable', async () => {
  const h = harness(url => url.includes('/listening-passes/') ? new Response(null, { status: 204 }) : basic(url))
  await h.select(); await h.state.startTrack(h.state.tracks.value[0]); const a = h.audio[0]
  await play(h, a); ticks(a, 4); h.state.pause(); await flush()
  a.duration = 61; a.ondurationchange(); await h.state.play(); a.onplay(); ticks(a, 4); h.state.pause(); await flush()
  assert.equal(reports(h).at(-1).durationMs, 60000)
  assert.equal(new Set(reports(h).map(r => r.id)).size, 1); h.dispose()
})

for (const exit of ['native-pause', 'hidden', 'pagehide', 'unmount', 'stop', 'track-switch', 'student-switch']) test(`${exit} flushes native progress after the last timeupdate at the 20-second boundary`, async () => {
  const handlers = new Map()
  const document = { visibilityState: 'visible', addEventListener: (event, fn) => handlers.set(event, fn), removeEventListener: event => handlers.delete(event) }
  const window = { addEventListener: (event, fn) => handlers.set(event, fn), removeEventListener: event => handlers.delete(event), dispatchEvent() {} }
  const h = harness(url => url.includes('/listening-passes/') ? new Response(null, { status: 204 }) : basic(url), { document, window })
  await h.select(); await h.state.startTrack(h.state.tracks.value[0]); const a = h.audio[0]
  await play(h, a); ticks(a, 79); await flush()
  a.currentTime = 20 // Native playback advanced another 250 ms without dispatching timeupdate yet.
  if (exit === 'native-pause') a.pause()
  else if (exit === 'hidden') { document.visibilityState = 'hidden'; handlers.get('visibilitychange')() }
  else if (exit === 'pagehide') handlers.get('pagehide')()
  else if (exit === 'stop') h.state.stop()
  else if (exit === 'track-switch') await h.state.startTrack(h.state.tracks.value[1])
  else if (exit === 'student-switch') h.auth.selectedStudent.value = { id: 'student-b' }
  else h.dispose()
  await flush()
  assert.equal(reports(h).at(-1).listenedMs, 20000)
  assert.equal(reports(h).at(-1).coveredMs, 20000)
  if (['hidden', 'pagehide', 'unmount'].includes(exit)) assert.equal(reports(h).at(-1).keepalive, true)
  assert.equal(reports(h).at(-1).query, 'studentId=student-a')
  if (exit !== 'unmount') h.dispose()
})

test('a loop detected while switching students keeps both closing passes with the original student and visit', async () => {
  const h = harness(url => url.includes('/listening-passes/') ? new Response(null, { status: 204 }) : basic(url))
  await h.select(); await h.state.startTrack(h.state.tracks.value[0]); const a = h.audio[0]; a.duration = 30
  await play(h, a); h.state.setLoop(true); ticks(a, 29, 1); await flush()
  const first = reports(h).at(-1)
  a.currentTime = 1 // The native loop wrapped since the last timeupdate.
  h.auth.selectedStudent.value = { id: 'student-b' }; await flush()
  const sent = reports(h), ids = [...new Set(sent.map(r => r.id))]
  assert.equal(ids.length, 2)
  const oldPass = sent.filter(r => r.id === ids[0]).at(-1), nextPass = sent.filter(r => r.id === ids[1]).at(-1)
  assert.equal(oldPass.listenedMs, 30000); assert.equal(oldPass.completed, true)
  assert.equal(nextPass.listenedMs, 1000); assert.equal(nextPass.completed, false)
  assert.ok(sent.every(r => r.query === 'studentId=student-a' && r.visitId === first.visitId))
  assert.ok(sent.every(r => r.documentId === first.documentId && r.scopeNodeId === first.scopeNodeId))
  h.dispose()
})
test('one round button plays or pauses, and the heard share fills the bar and the playing row', async () => {
  const h = harness(); await h.select(); await h.state.startTrack(h.state.tracks.value[0]); h.audio[0].metadata(); await flush()
  let html = await rendered(h)
  // Icon buttons keep their words as the accessible name and as a tooltip; the single toggle names the action it takes.
  assert.match(html, /<button type="button" class="transport toggle pause" title="暂停">暂停<\/button>/)
  assert.doesNotMatch(html, />播放<\/button>/)
  const transport = html.split('<div class="player-transport">')[1].split('</div>')[0]
  assert.deepEqual(Array.from(transport.matchAll(/<button[^>]+title="([^"]+)"/g), match => match[1]),
    ['后退 10 秒', '上一首', '暂停', '下一首', '前进 10 秒'])
  assert.match(html, /<div class="player-options"><button[^>]*class="transport stop"[^>]*>停止<\/button>/)
  assert.match(html, /class="player-speed"><span>速度<\/span><select aria-label="速度"/)
  assert.match(html, /<span class="player-time" aria-hidden="true"><span>0:00<\/span><span>1:00<\/span><\/span>/)
  assert.match(html, /class="listen-stage has-player playing" style="--progress:0%;"/)
  assert.match(html, /class="audio-track selected"[^>]*><span class="track-number" aria-hidden="true"><span class="eq">/)
  // The playing row says 播放中; other rows carry only the CSS play mark. Plain play/pause status is quiet on phones.
  assert.match(html, /<span class="track-action" aria-hidden="true">播放中<\/span>/); assert.match(html, /<span class="track-action" aria-hidden="true"><\/span>/)
  assert.match(html, /class="player-status quiet" role="status" aria-live="polite">播放中</)
  h.state.pause(); h.state.seek(15); await flush()
  html = await rendered(h)
  assert.match(html, /<button type="button" class="transport toggle play" title="播放">播放<\/button>/); assert.doesNotMatch(html, />暂停<\/button>/)
  assert.match(html, /<span class="track-action" aria-hidden="true">已暂停<\/span>/)
  assert.match(html, /class="listen-stage has-player" style="--progress:25%;"/)
  h.dispose()
})
test('stop releases the timeline until replay loads fresh metadata', async () => {
  const h = harness()
  await h.select()
  await h.state.startTrack(h.state.tracks.value[0])
  const audio = h.audio[0]
  audio.metadata(); await flush()
  audio.tick(15)
  h.state.stop()
  const stopped = await rendered(h)
  assert.match(stopped, /class="transport skip-ahead"[^>]* disabled/)
  assert.match(stopped, /aria-label="播放进度"[^>]* disabled/)
  assert.match(stopped, /class="track-action" aria-hidden="true">待播放</)
  await h.state.play()
  audio.metadata(); await flush()
  assert.equal(audio.currentTime, 0)
  assert.doesNotMatch(await rendered(h), /class="transport skip-ahead"[^>]* disabled/)
  h.dispose()
})
test('the 听课文 layout: chevron lesson path, dashed hints, a container breakpoint and a short docked phone player', () => {
  const source = fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/components/TextbookAudio.vue'), 'utf8')
  // The current-lesson line keeps the plain " > " text (copy, search, the browser check) but draws a chevron for it.
  assert.match(source, /<template v-if="index">\{\{ ' ' \}\}<span class="path-sep" aria-hidden="true">&gt;<\/span>\{\{ ' ' \}\}<\/template>\{\{ part \}\}/)
  assert.match(source, /\.path-sep \{[^}]*color: transparent; font-size: 0; \}/)
  assert.match(source, /<button type="button" class="summary-change" :aria-expanded="pickerOpen" @click="pickerOpen = true">更换<\/button>/)
  // Waiting, empty and choose-first notes are one dashed slip, not loose paragraphs.
  assert.match(source, /\.audio-hint \{ display: flex;[^}]*border: 1px dashed var\(--color-border\)/)
  // The player sits beside the playlist when the module itself is wide, not when the window is.
  assert.match(source, /\.textbook-audio \{ container-type: inline-size;/)
  assert.match(source, /@container \(min-width: 640px\) \{\s*\.listen-stage\.has-player \{ display: grid;/)
  assert.doesNotMatch(source, /@media \(min-width: 1100px\)/)
  // Docked on phones: playing / paused is on the big button and the row, so only loading and errors are spelled out.
  const phone = source.slice(source.indexOf('@media (max-width: 767px)'))
  assert.match(phone, /\.audio-player \{ position: sticky; bottom: 0;/)
  assert.match(source, /\.player-status\.quiet \{ position: absolute; width: 1px; height: 1px;[^}]*clip-path: inset\(50%\)/)
  // The 日常 page's own gap spaces the check-in strip from the picker.
  const app = fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/App.vue'), 'utf8')
  assert.match(app, /\.listening-area > \.listening-calendar \{ margin-bottom: 6px; \}/)
})
