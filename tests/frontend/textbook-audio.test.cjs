const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..'), portal = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const ts = portal('typescript'), vue = portal('vue'), compiler = portal('@vue/compiler-sfc'), { renderToString } = portal('@vue/server-renderer')
const flush = async () => { for (let i = 0; i < 8; i++) { await new Promise(resolve => setImmediate(resolve)); await vue.nextTick() } }
const response = (data, status = 200) => new Response(JSON.stringify({ success: status === 200, data }), { status })
const deferred = () => { let resolve, reject; const promise = new Promise((r, j) => { resolve = r; reject = j }); return { promise, resolve, reject } }
const track = (id = 'track-1', bookId = 'book-a', unitId = 'unit-a') => ({ id, bookId, unitId, title: '录音 ' + id, displayOrder: 0, durationSeconds: 60, version: 'version' })
const playback = (id = 'track-1', expiresAt = '2035-01-01T12:00:00Z') => ({ trackId: id, url: 'https://media.invalid/tone.mp3?signature=synthetic-canary', expiresAt })
const list = (items = [track(), track('track-2')], totalCount = items.length) => ({ items, totalCount, totalPage: Math.ceil(totalCount / 20) })
const basic = url => response(url.includes('/playback?') ? playback(decodeURIComponent(url.split('/').at(-2))) : url.includes('/tracks?') ? list() : url.includes('/units?') ? { units: [{ id: 'unit-a', number: 1, title: 'Audio only', wordCount: 0, meaningCount: 0 }] } : { books: [{ id: 'book-a', bookName: 'Audio only' }] })

function harness(fetcher = basic, media = {}) {
  const lifecycle = [], requests = [], audio = [], writes = [], logs = []
  const auth = { isLoggedIn: vue.ref(true), selectedStudent: vue.ref({ id: 'student-a' }), apiFetch: (url, options) => { requests.push({ url, options }); return fetcher(url, options) } }
  class AudioStub {
    constructor() { this.src = ''; this.currentTime = 0; this.duration = 60; this.readyState = 0; this.playbackRate = 1; this.loop = false; this.error = null; this.playCount = 0; this.pauseCount = 0; this.loadCount = 0; audio.push(this) }
    metadata() { this.readyState = 1; this.onloadedmetadata?.() }
    play() { this.playCount++; return media.play ? media.play(this) : Promise.resolve() }
    pause() { this.pauseCount++; this.onpause?.() }
    removeAttribute(name) { if (name === 'src') this.src = '' }
    load() { this.loadCount++ }
    fail(code = 2) { this.error = { code }; this.onerror?.() }
  }
  const storage = { setItem: (...values) => writes.push(values), getItem: () => null, removeItem: () => {} }
  const context = vm.createContext({ exports: {}, Error, Date: media.Date ?? Date, URL, AbortController, Audio: AudioStub,
    localStorage: storage, sessionStorage: storage, console: Object.fromEntries(['log', 'error', 'warn'].map(key => [key, (...values) => logs.push(values)])) })
  const code = ts.transpileModule(fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/composables/useTextbookAudio.ts'), 'utf8'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext(`(function(require,exports){${code}\n})`, context)(name => name === 'vue' ? { ...vue, onUnmounted: fn => lifecycle.push(fn) } : { useAuth: () => auth }, context.exports)
  const scope = vue.effectScope(), state = scope.run(() => context.exports.useTextbookAudio())
  return { state, auth, requests, audio, writes, logs, async select() { await flush(); await state.selectBook('book-a'); await state.selectUnit('unit-a') }, dispose() { lifecycle.forEach(fn => fn()); scope.stop() } }
}
async function rendered(state) {
  const source = fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/components/TextbookAudio.vue'), 'utf8')
  const parsed = compiler.parse(source); assert.deepEqual(parsed.errors, [])
  const script = compiler.compileScript(parsed.descriptor, { id: 'textbook-ssr', inlineTemplate: true })
  const code = ts.transpileModule(script.content, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  const context = vm.createContext({ exports: {} })
  vm.runInContext(`(function(require,exports){${code}\n})`, context)(name => name === 'vue' ? vue : { useTextbookAudio: () => state }, context.exports)
  return renderToString(vue.createSSRApp(context.exports.default))
}
test('audio-only catalog needs no plan, retains server order and requests links only on click', async () => {
  const h = harness(); await h.select()
  assert.equal(h.state.units.value[0].wordCount, 0); assert.deepEqual(Array.from(h.state.tracks.value, t => t.id), ['track-1', 'track-2'])
  assert.equal(h.audio.length, 0); assert.equal(h.requests.filter(r => /plan|playback/.test(r.url)).length, 0)
  const html = await rendered(h.state); assert.match(html, /不需要先创建单词计划/); assert.match(html, /播放 录音 track-1/)
  await h.state.startTrack(h.state.tracks.value[0]); assert.equal(h.audio.length, 1); assert.equal(h.audio[0].playCount, 0)
  h.audio[0].metadata(); await flush(); assert.equal(h.audio[0].playCount, 1); assert.equal(h.state.playing.value, true)
  assert.equal(h.audio[0].crossOrigin, 'anonymous'); assert.ok(h.requests.every(r => r.options.cache === 'no-store'))
  assert.equal(h.writes.length, 0); assert.equal(h.logs.length, 0); h.dispose(); assert.equal(h.audio[0].src, '')
})
test('real SFC exposes labeled native controls and current five top-level navigation remains', async () => {
  const h = harness(); await h.select(); await h.state.startTrack(h.state.tracks.value[0])
  const html = await rendered(h.state)
  for (const label of ['当前录音播放器', '播放进度', '速度', '单曲循环', '上一首', '下一首', '停止', '暂停']) assert.ok(html.includes(label), label)
  assert.match(html, /type="range"/); assert.match(html, /aria-live="polite"/)
  const app = fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/App.vue'), 'utf8')
  for (const id of ['mistakes', 'homework', 'vocabulary', 'tutor', 'me']) assert.ok(app.includes(`{ id: '${id}'`))
  assert.equal(app.includes(`{ id: 'records'`), false)
  assert.match(app, /vocabularySection === 'audio'/); assert.match(app, /<TextbookAudio v-else/); h.dispose()
})
test('pause, seek, speed, loop, resume and ended preserve intent without automatically advancing', async () => {
  const h = harness(); await h.select(); await h.state.startTrack(h.state.tracks.value[0]); const a = h.audio[0]; a.metadata(); await flush()
  h.state.pause(); h.state.seek(23); h.state.setSpeed(1.5); h.state.setLoop(true)
  assert.equal(h.state.playing.value, false); assert.equal(a.currentTime, 23); assert.equal(a.playbackRate, 1.5); assert.equal(a.loop, true)
  await h.state.play(); assert.equal(a.playCount, 2); h.state.setLoop(false); a.onended(); await flush()
  assert.equal(h.state.playing.value, false); assert.equal(h.state.position.value, 60); assert.equal(h.audio.length, 1)
  assert.equal(h.requests.filter(r => r.url.includes('/playback?')).length, 1); assert.equal(h.state.canPrevious.value, false); assert.equal(h.state.canNext.value, true)
  await h.state.next(); assert.equal(h.state.selectedTrack.value.id, 'track-2'); assert.equal(a.src, ''); assert.equal(h.state.canNext.value, false)
  await h.state.next(); assert.equal(h.audio.length, 2); await h.state.previous(); assert.equal(h.state.selectedTrack.value.id, 'track-1'); h.dispose()
})
test('previous/next cross pages sequentially using stable server order with no wrap', async () => {
  const first = Array.from({ length: 20 }, (_, i) => track(`track-${i + 1}`))
  const h = harness(url => url.includes('/tracks?') ? response(list(url.includes('page=2') ? [track('track-21')] : first, 21)) : basic(url))
  await h.select(); await h.state.startTrack(h.state.tracks.value.at(-1)); await h.state.next()
  assert.equal(h.state.page.value, 2); assert.equal(h.state.selectedTrack.value.id, 'track-21'); assert.equal(h.state.canNext.value, false)
  await h.state.previous(); assert.equal(h.state.page.value, 1); assert.equal(h.state.selectedTrack.value.id, 'track-20')
  await h.state.loadPage(2); assert.equal(h.state.selectedTrack.value, null); assert.equal(h.audio.at(-1).src, ''); h.dispose()
})
test('expired initial links renew at most once and a future link is required before media creation', async () => {
  let count = 0
  const h = harness(url => url.includes('/playback?') ? response(playback('track-1', ++count === 1 ? '2000-01-01T12:00:00Z' : '2035-01-01T12:00:00+00:00')) : basic(url))
  await h.select(); await h.state.startTrack(h.state.tracks.value[0]); assert.equal(count, 2); assert.equal(h.audio.length, 1)
  h.audio[0].fail(); await flush(); assert.equal(count, 2); assert.equal(h.audio[0].src, ''); assert.match(h.state.mediaMessage.value, /重新点击/); h.dispose()
  const bad = harness(url => url.includes('/playback?') ? response(playback('track-1', '2000-01-01T12:00:00Z')) : basic(url)); await bad.select()
  await bad.state.startTrack(bad.state.tracks.value[0]); assert.equal(bad.requests.filter(r => r.url.includes('/playback?')).length, 2); assert.equal(bad.audio.length, 0); assert.ok(bad.state.mediaMessage.value); bad.dispose()
})
for (const paused of [false, true]) test(`network renewal preserves latest seek, speed, loop and ${paused ? 'paused' : 'playing'} intent`, async () => {
  const pending = deferred(); let links = 0
  const h = harness(url => url.includes('/playback?') && ++links > 1 ? pending.promise : basic(url)); await h.select(); await h.state.startTrack(h.state.tracks.value[0])
  const old = h.audio[0]; old.metadata(); await flush(); old.currentTime = 12; old.ontimeupdate(); old.fail(); await flush()
  assert.equal(old.src, ''); h.state.seek(27); h.state.setSpeed(2); h.state.setLoop(true); if (paused) h.state.pause()
  pending.resolve(response(playback())); await flush(); const fresh = h.audio[1]; assert.equal(fresh.currentTime, 0); fresh.metadata(); await flush()
  assert.equal(fresh.currentTime, 27); assert.equal(fresh.playbackRate, 2); assert.equal(fresh.loop, true); assert.equal(fresh.playCount, paused ? 0 : 1)
  fresh.fail(); await flush(); assert.equal(links, 2); assert.match(h.state.mediaMessage.value, /重新点击/); h.dispose()
})
test('stop while renewal is pending cancels it and cannot restore a URL or position', async () => {
  const pending = deferred(); let links = 0
  const h = harness(url => url.includes('/playback?') && ++links > 1 ? pending.promise : basic(url)); await h.select(); await h.state.startTrack(h.state.tracks.value[0]); h.audio[0].metadata(); h.audio[0].fail(); await flush()
  h.state.stop(); pending.resolve(response(playback())); await flush(); assert.equal(h.audio.length, 1); assert.equal(h.state.position.value, 0); assert.equal(h.state.playing.value, false)
  assert.equal(h.requests.filter(r => r.url.includes('/playback?')).at(-1).options.signal.aborted, true); h.dispose()
})
test('NotAllowedError is visible and manual retry does not renew or report false success', async () => {
  let denied = true; const rejection = Object.assign(new Error('synthetic'), { name: 'NotAllowedError' })
  const h = harness(basic, { play: () => denied ? Promise.reject(rejection) : Promise.resolve() }); await h.select(); await h.state.startTrack(h.state.tracks.value[0]); h.audio[0].metadata(); await flush()
  assert.equal(h.state.playing.value, false); assert.match(h.state.mediaMessage.value, /浏览器阻止/); assert.equal(h.audio.length, 1)
  denied = false; await h.state.play(); assert.equal(h.state.playing.value, true); assert.equal(h.state.mediaMessage.value, ''); assert.equal(h.requests.filter(r => r.url.includes('/playback?')).length, 1); h.dispose()
})
for (const status of [401, 403, 404, 422, 429, 503]) test(`directory HTTP ${status} is distinct from an empty successful directory and retry works`, async () => {
  let failed = true
  const h = harness(url => url.includes('/tracks?') ? response(list([]), failed ? status : 200) : basic(url)); await h.select()
  assert.ok(h.state.error.value); const html = await rendered(h.state); assert.match(html, /role="alert"/); assert.doesNotMatch(html, /本页暂无录音/)
  failed = false; await h.state.retryCatalog(); assert.equal(h.state.error.value, ''); assert.match(await rendered(h.state), /本页暂无录音/); h.dispose()
})
for (const invalid of [null, { ...playback(), trackId: 'other' }, { ...playback(), url: '/relative' }, { ...playback(), url: 'javascript:alert(1)' }, { ...playback(), expiresAt: '2035-01-01T12:00:00+08:00' }, { ...playback(), expiresAt: '2035-02-30T12:00:00Z' }, { ...playback(), expiresAt: 'invalid' }]) test(`malformed playback ${JSON.stringify(invalid)} fails without a player or leaked provider data`, async () => {
  const h = harness(url => url.includes('/playback?') ? response(invalid) : basic(url)); await h.select(); await h.state.startTrack(h.state.tracks.value[0]); assert.equal(h.audio.length, 0); assert.ok(h.state.mediaMessage.value); assert.equal(h.writes.length, 0); assert.equal(h.logs.length, 0); h.dispose()
})
for (const action of ['book', 'unit', 'track', 'page', 'student', 'logout', 'unmount']) test(`${action} invalidates an in-flight link, late JSON and old media callbacks`, async () => {
  const pending = deferred(); let hold = false
  const h = harness(url => hold && url.includes('/playback?') ? pending.promise : basic(url)); await h.select(); await h.state.startTrack(h.state.tracks.value[0]); const old = h.audio[0]
  const callbacks = [old.onloadedmetadata, old.ontimeupdate, old.ondurationchange, old.onplay, old.onpause, old.onended, old.onerror]; old.metadata(); await flush()
  hold = true; const operation = h.state.startTrack(h.state.tracks.value[0]); await flush(); hold = false
  if (action === 'book') await h.state.selectBook('book-a')
  if (action === 'unit') await h.state.selectUnit('unit-a')
  if (action === 'track') await h.state.startTrack(h.state.tracks.value[1])
  if (action === 'page') await h.state.loadPage(1)
  if (action === 'student') h.auth.selectedStudent.value = { id: 'student-b' }
  if (action === 'logout') h.auth.isLoggedIn.value = false
  if (action === 'unmount') h.dispose()
  await flush(); const before = h.audio.length, selected = h.state.selectedTrack.value?.id ?? null
  pending.resolve({ ok: true, json: async () => ({ success: true, data: playback() }) }); await operation; callbacks.forEach(fn => fn?.()); await flush()
  assert.equal(h.audio.length, before); assert.equal(h.state.selectedTrack.value?.id ?? null, selected); assert.equal(old.src, ''); assert.equal(old.onloadedmetadata, null)
  assert.ok(h.requests.some(r => r.url.includes('/playback?') && r.options.signal.aborted)); h.dispose()
})
for (const phase of ['books', 'units', 'tracks']) test(`late ${phase} JSON after a student switch cannot restore the old catalog`, async () => {
  const pending = deferred(); let hold = phase === 'books'
  const h = harness(url => hold && url.includes(phase === 'books' ? '/books?' : phase === 'units' ? '/units?' : '/tracks?') ? pending.promise : basic(url))
  if (phase !== 'books') await flush(); hold = true
  const op = phase === 'units' ? h.state.selectBook('book-a') : phase === 'tracks' ? (await h.state.selectBook('book-a'), h.state.selectUnit('unit-a')) : Promise.resolve()
  await flush(); hold = false; h.auth.selectedStudent.value = { id: 'student-b' }; await flush()
  pending.resolve(response(phase === 'books' ? { books: [{ id: 'old', bookName: 'OLD' }] } : phase === 'units' ? { units: [{ id: 'old', number: 99 }] } : list([track('old')]))); await op; await flush()
  assert.equal(h.state.bookId.value, ''); assert.equal(h.state.unitId.value, ''); assert.equal(h.state.tracks.value.length, 0); assert.equal(h.state.books.value[0].id, 'book-a'); h.dispose()
})
for (const resolution of ['resolve', 'reject']) test(`late media play ${resolution} cannot update a replacement player or override newer pause/resume`, async () => {
  const pending = deferred(); let hold = true
  const h = harness(basic, { play: () => hold ? pending.promise : Promise.resolve() }); await h.select(); await h.state.startTrack(h.state.tracks.value[0]); h.audio[0].metadata(); await flush()
  h.state.pause(); hold = false; await h.state.play(); assert.equal(h.state.playing.value, true)
  if (resolution === 'resolve') pending.resolve(); else pending.reject(new Error('old'))
  await flush(); assert.equal(h.state.playing.value, true); assert.equal(h.state.mediaMessage.value, '')
  await h.state.next(); assert.equal(h.audio[0].src, ''); assert.equal(h.state.selectedTrack.value.id, 'track-2'); h.dispose()
})
test('expiry before resuming renews once, retaining the paused position until new metadata', async () => {
  let now = Date.parse('2034-01-01T00:00:00Z'), links = 0
  class Clock extends Date { static now() { return now } }
  const h = harness(url => url.includes('/playback?') ? response(playback('track-1', ++links === 1 ? '2035-01-01T00:00:00Z' : '2040-01-01T00:00:00Z')) : basic(url), { Date: Clock })
  await h.select(); await h.state.startTrack(h.state.tracks.value[0]); h.audio[0].metadata(); await flush(); h.state.pause(); h.state.seek(31)
  now = Date.parse('2036-01-01T00:00:00Z'); await h.state.play(); assert.equal(links, 2); assert.equal(h.audio[0].src, ''); assert.equal(h.state.position.value, 31)
  h.audio[1].metadata(); await flush(); assert.equal(h.audio[1].currentTime, 31); assert.equal(h.audio[1].playCount, 1)
  now = Date.parse('2041-01-01T00:00:00Z'); h.state.pause(); await h.state.play(); assert.equal(links, 2); assert.equal(h.audio[1].src, ''); assert.match(h.state.mediaMessage.value, /已过期/); h.dispose()
})
test('non-network native errors are visible without renewal, and controls clamp invalid values', async () => {
  const h = harness(); await h.select(); await h.state.startTrack(h.state.tracks.value[0]); const a = h.audio[0]; a.metadata(); await flush()
  h.state.seek(-10); assert.equal(a.currentTime, 0); h.state.seek(500); assert.equal(a.currentTime, 60); h.state.seek(NaN); assert.equal(a.currentTime, 60)
  h.state.setSpeed(9); assert.equal(h.state.speed.value, 1); assert.equal(h.state.loop.value, false)
  a.fail(4); await flush(); assert.equal(h.requests.filter(r => r.url.includes('/playback?')).length, 1); assert.match(h.state.mediaMessage.value, /格式/); assert.equal(a.src, ''); h.dispose()
})
for (const invalid of [null, { ...list(), totalCount: 3 }, { ...list(), totalPage: 9 }, list([{ ...track(), bookId: 'other' }]), list([{ ...track(), durationSeconds: -1 }])]) test(`malformed directory ${JSON.stringify(invalid)} is never a successful empty list`, async () => {
  const h = harness(url => url.includes('/tracks?') ? response(invalid) : basic(url)); await h.select()
  assert.equal(h.state.ready.value, false); assert.ok(h.state.error.value); assert.equal(h.audio.length, 0); assert.doesNotMatch(await rendered(h.state), /本页暂无录音/); h.dispose()
})
for (const status of [403, 404, 422, 429, 503]) test(`playback HTTP ${status} stays visible and never starts another track`, async () => {
  const h = harness(url => url.includes('/playback?') ? response(null, status) : basic(url)); await h.select(); await h.state.startTrack(h.state.tracks.value[0])
  assert.equal(h.audio.length, 0); assert.equal(h.state.playing.value, false); assert.equal(h.state.selectedTrack.value.id, 'track-1'); assert.ok(h.state.mediaMessage.value); assert.equal(h.requests.filter(r => r.url.includes('/playback?')).length, 1); h.dispose()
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
  h.state.pause(); const fresh = h.audio[1]; fresh.metadata(); await flush(); assert.equal(fresh.currentTime, 18.75); assert.equal(fresh.playCount, 0)
  fresh.currentTime = 19.25; h.state.pause(); assert.equal(h.state.position.value, 19.25); h.dispose()
})
for (const action of ['unit-refresh', 'student-switch', 'copied']) test(`retained old row after ${action} cannot start playback even when the ID is reused`, async () => {
  const h = harness(); await h.select(); let old = h.state.tracks.value[0]
  if (action === 'unit-refresh') await h.state.selectUnit('unit-a')
  if (action === 'student-switch') { h.auth.selectedStudent.value = { id: 'student-b' }; await h.select() }
  if (action === 'copied') old = { ...old }
  old.title = 'OLD ROW'
  const before = h.requests.length; await h.state.startTrack(old)
  assert.equal(h.requests.length, before); assert.equal(h.state.selectedTrack.value, null); assert.equal(h.audio.length, 0)
  await h.state.startTrack(h.state.tracks.value[0]); assert.equal(h.state.selectedTrack.value.id, 'track-1'); assert.equal(h.audio.length, 1); h.dispose()
})
